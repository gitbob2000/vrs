using vrs.Schema;
// ReSharper disable DefaultStringComparerUsage
// ReSharper disable ForeachCanBePartlyConvertedToQueryUsingAnotherGetEnumerator
// ReSharper disable ForeachCanBeConvertedToQueryUsingAnotherGetEnumerator

namespace vrs.Logic;

/// <summary>Filters for a vehicle search. Leave a field null (or false) to not filter on it.</summary>
public class VehicleFilter
{
    /// <summary>Matches part of the registration, make or model.</summary>
    public string? Text;
    /// <summary>Only vehicles in this category.</summary>
    public string? Category;
    /// <summary>Only vehicles whose daily price is at most this.</summary>
    public decimal? MaxDailyPrice;
    /// <summary>Only vehicles free for the whole of this period.</summary>
    public DateRange? FreeFor;
    /// <summary>Include retired vehicles.</summary>
    public bool IncludeRetired;
    /// <summary>The order of the results.</summary>
    public VehicleSort SortBy = VehicleSort.Registration;
}

/// <summary>Ways to order vehicle search results.</summary>
public enum VehicleSort { Registration, PriceLowToHigh, PriceHighToLow, Newest, Make }

/// <summary>What a returned vehicle was charged.</summary>
public record ReturnSummary(int LateDays, decimal LateFee, int DistanceKm, 
    int ExcessKm, decimal MileageFee, decimal TotalCharged, int PointsEarned);

/// <summary>
/// Every change to the data goes through here. Each method checks all the rules first and
/// only then changes anything. After a successful change it writes to the activity log.
/// </summary>
public class RentalService(Database db, Pricing pricing, Clock clock)
{
    /// <summary>The data being changed.</summary>
    public Database Db { get; } = db;
    /// <summary>Works out prices and fees.</summary>
    public Pricing Pricing { get; } = pricing;
    /// <summary>Gives the current date and time.</summary>
    public Clock Clock { get; } = clock;

    /// <summary>Called after every successful change.</summary>
    public Action? OnChange;

    // fleet //

    /// <summary>Adds a vehicle to the fleet.</summary>
    public Vehicle AddVehicle(Vehicle vehicle)
    {
        Db.AddVehicle(vehicle);
        Changed("vehicle.add", $"{vehicle} at {vehicle.DailyRate:N2}/day");
        return vehicle;
    }

    /// <summary>Changes a vehicle's daily rate.</summary>
    public void UpdateDailyRate(string registration, decimal newRate)
    {
        Vehicle vehicle = Db.GetVehicle(registration);
        decimal oldRate = vehicle.DailyRate;
        vehicle.DailyRate = Vehicle.CheckRate(newRate);
        Changed("vehicle.rate", $"{vehicle.Registration} {oldRate:N2} -> {newRate:N2}");
    }

    /// <summary>Moves a vehicle into service, maintenance or retirement.</summary>
    public void SetVehicleState(string registration, VehicleState state)
    {
        Vehicle vehicle = Db.GetVehicle(registration);
        var open = OpenRentals(vehicle.Registration);

        if (vehicle.State == VehicleState.Retired)
            throw new Error($"{vehicle.Registration} is retired and cannot change state.");
        if (state == VehicleState.Retired && open.Count > 0)
            throw new Error($"{vehicle.Registration} has {open.Count} open booking(s); cancel or complete them before retiring it.");
        if (state != VehicleState.InService && open.Any(r => r.State == RentalState.Active))
            throw new Error($"{vehicle.Registration} is currently out on rent.");

        vehicle.State = state;
        Changed("vehicle.state", $"{vehicle.Registration} -> {state}");
    }

    /// <summary>Vehicles that pass the filter, in the order it asks for.</summary>
    public List<Vehicle> SearchVehicles(VehicleFilter filter)
    {
        var result = new List<Vehicle>();
        foreach (Vehicle v in Db.Vehicles.Values)
        {
            if (!filter.IncludeRetired && v.State == VehicleState.Retired) continue;
            if (!string.IsNullOrWhiteSpace(filter.Text) && !MatchesText(v, filter.Text.Trim())) continue;
            if (!string.IsNullOrWhiteSpace(filter.Category) && !Rules.Category(v).Equals(filter.Category, StringComparison.OrdinalIgnoreCase)) continue;
            if (filter.MaxDailyPrice is { } max && Rules.DailyPrice(v) > max) continue;
            if (filter.FreeFor is { } period && !IsFree(v, period)) continue;
            result.Add(v);
        }

        return filter.SortBy switch
        {
            VehicleSort.PriceLowToHigh => [.. result.OrderBy(Rules.DailyPrice)],
            VehicleSort.PriceHighToLow => [.. result.OrderByDescending(Rules.DailyPrice)],
            VehicleSort.Newest => [.. result.OrderByDescending(v => v.Year).ThenBy(v => v.Registration)],
            VehicleSort.Make => [.. result.OrderBy(v => v.Make).ThenBy(v => v.Model)],
            _ => [.. result.OrderBy(v => v.Registration, StringComparer.Ordinal)]
        };
    }

    /// <summary>A short State for listings: "Free", "On rent until 04 Dec", "OVERDUE", "Maintenance"...</summary>
    public string DescribeAvailability(Vehicle vehicle)
    {
        // ReSharper disable once SwitchStatementMissingSomeEnumCasesNoDefault
        switch (vehicle.State)
        {
            case VehicleState.InMaintainance: return "Maintenance";
            case VehicleState.Retired: return "Retired";
        }

        var open = OpenRentals(vehicle.Registration);
        foreach (Rental r in open)
        {
            if (r.State == RentalState.Active)
                return Rules.IsOverdue(r, Clock.Today) ? "OVERDUE" : $"On rent until {r.Period.End:dd MMM}";
        }
        return open.Count > 0 ? $"Free; {open.Count} booking(s)" : "Free";
    }

    // customers //

    /// <summary>Registers a new customer after checking their email and age.</summary>
    public Customer RegisterCustomer(string fullName, string email, DateOnly dateOfBirth, LicenceClass licences)
    {
        if (EmailInUse(email, exceptId: -1))
            throw new Error($"A customer with email {email.Trim()} is already registered.");

        int age = Rules.Age(dateOfBirth, Clock.Today);
        if (dateOfBirth > Clock.Today || age > 120)
            throw new Error("Date of birth is not plausible.");
        if (age < Rules.MinimumAge)
            throw new Error($"Customers must be at least {Rules.MinimumAge} years old.");

        Customer customer = new(Db.NextCustomerId, fullName, email, dateOfBirth, licences);
        Db.NextCustomerId++;
        Db.AddCustomer(customer);
        Changed("customer.add", customer.ToString());
        return customer;
    }

    /// <summary>Changes the given details; pass null to leave a detail as it is.</summary>
    public void UpdateCustomer(
        int id, 
        string? fullName = null, 
        string? email = null, 
        LicenceClass? licences = null, 
        bool? blocked = null)
    {
        Customer customer = Db.GetCustomer(id);
        if (email != null && EmailInUse(email, exceptId: id))
            throw new Error($"Another customer already uses {email.Trim()}.");

        string newName = fullName != null ? Customer.CleanName(fullName) : customer.FullName;
        string newEmail = email != null ? Customer.CleanEmail(email) : customer.Email;

        customer.FullName = newName;
        customer.Email = newEmail;
        if (licences != null) customer.Licences = licences.Value;
        if (blocked != null) customer.IsBlocked = blocked.Value;
        Changed("customer.update", customer.ToString());
    }

    /// <summary>Customers whose name, email or id matches the text, by id. Null or blank matches all.</summary>
    public List<Customer> SearchCustomers(string? text)
    {
        var result = new List<Customer>();
        foreach (Customer c in Db.Customers.Values)
        {
            if (string.IsNullOrWhiteSpace(text)
                || c.FullName.Contains(text.Trim(), StringComparison.OrdinalIgnoreCase)
                || c.Email.Contains(text.Trim(), StringComparison.OrdinalIgnoreCase)
                || c.Id.ToString() == text.Trim())
                result.Add(c);
        }
        return [.. result.OrderBy(c => c.Id)];
    }

    // rentals //

    /// <summary>Checks every booking rule and returns the price, without booking anything.</summary>
    public PriceQuote Quote(int customerId, string registration, DateRange period, RentalExtras extras = RentalExtras.None)
    {
        Customer customer = Db.GetCustomer(customerId);
        Vehicle vehicle = Db.GetVehicle(Vehicle.CleanRegistration(registration));
        CheckCanBook(customer, vehicle, period);
        return Pricing.Quote(vehicle, customer, period, extras);
    }

    /// <summary>Checks every booking rule, then books the vehicle at the quoted price.</summary>
    public Rental Book(int customerId, string registration, DateRange period, RentalExtras extras = RentalExtras.None)
    {
        Customer customer = Db.GetCustomer(customerId);
        Vehicle vehicle = Db.GetVehicle(Vehicle.CleanRegistration(registration));
        CheckCanBook(customer, vehicle, period);

        PriceQuote quote = Pricing.Quote(vehicle, customer, period, extras);
        Rental rental = new(Db.NextRentalId, vehicle.Registration, customer.Id, period, extras, quote, Clock.Now);
        Db.NextRentalId++;
        Db.AddRental(rental);
        Changed("rental.book", $"#{rental.Id} {vehicle.Registration} for {customer} {period} total {quote.Total:N2}");
        return rental;
    }

    /// <summary>Booked to Active: the customer collects the keys.</summary>
    public Rental PickUp(int rentalId)
    {
        Rental rental = Db.GetRental(rentalId);
        Vehicle vehicle = Db.GetVehicle(rental.VehicleRegistration);
        DateOnly today = Clock.Today;

        if (rental.State != RentalState.Booked)
            throw new Error($"Rental #{rental.Id} is {rental.State} and cannot be picked up.");
        if (today < rental.Period.Start)
            throw new Error($"Rental #{rental.Id} starts on {rental.Period.Start:yyyy-MM-dd}; it cannot be collected early.");
        if (today >= rental.Period.End)
            throw new Error($"Rental #{rental.Id} ended on {rental.Period.End:yyyy-MM-dd}; cancel it instead.");
        if (vehicle.State != VehicleState.InService)
            throw new Error($"{vehicle.Registration} is {vehicle.State} and cannot be handed out.");
        if (OpenRentals(vehicle.Registration).Any(r => r.State == RentalState.Active))
            throw new Error($"{vehicle.Registration} has not been returned by the previous renter yet.");

        rental.State = RentalState.Active;
        rental.PickedUpOn = today;
        rental.StartOdometer = vehicle.Odometer;
        Changed("rental.pickup", $"#{rental.Id} {vehicle.Registration} at {vehicle.Odometer:N0} km");
        return rental;
    }

    /// <summary>Active to Completed: charges late and mileage fees and awards loyalty points.</summary>
    public ReturnSummary Return(int rentalId, int odometer)
    {
        Rental rental = Db.GetRental(rentalId);
        Vehicle vehicle = Db.GetVehicle(rental.VehicleRegistration);
        Customer customer = Db.GetCustomer(rental.CustomerId);
        DateOnly today = Clock.Today;

        if (rental.State != RentalState.Active)
            throw new Error($"Rental #{rental.Id} is {rental.State}; only an active rental can be returned.");
        int startKm = rental.StartOdometer ?? vehicle.Odometer;
        if (odometer < startKm)
            throw new Error($"Odometer reading {odometer:N0} km is below the pick-up reading of {startKm:N0} km.");

        int lateDays = Math.Max(0, today.DayNumber - rental.Period.End.DayNumber);
        decimal lateFee = Pricing.LateFee(vehicle, lateDays);
        int distance = odometer - startKm;
        (int excessKm, decimal mileageFee) = Pricing.MileageFee(rental.Period.Days + lateDays, distance);
        decimal total = rental.Quote.Total + lateFee + mileageFee;
        int points = (int)Math.Floor(total);  // one point per pound spent

        vehicle.Odometer = odometer;
        rental.State = RentalState.Completed;
        rental.ReturnedOn = today;
        rental.EndOdometer = odometer;
        rental.AmountCharged = total;
        customer.LoyaltyPoints += points;

        Changed("rental.return", $"#{rental.Id} {vehicle.Registration} charged {total:N2} (late {lateFee:N2}, mileage {mileageFee:N2})");
        return new ReturnSummary(lateDays, lateFee, distance, excessKm, mileageFee, total, points);
    }

    /// <summary>Booked to Cancelled. Returns the fee charged (0 if cancelled early enough).</summary>
    public decimal Cancel(int rentalId)
    {
        Rental rental = Db.GetRental(rentalId);
        if (rental.State != RentalState.Booked)
            throw new Error($"Rental #{rental.Id} is {rental.State}; only a booking that has not been collected can be cancelled.");

        decimal fee = Pricing.CancellationFee(rental, Clock.Today);
        rental.State = RentalState.Cancelled;
        rental.AmountCharged = fee;
        Changed("rental.cancel", $"#{rental.Id} fee {fee:N2}");
        return fee;
    }

    /// <summary>Rentals in date order, optionally only one state or only the overdue ones.</summary>
    public List<Rental> ListRentals(RentalState? state = null, bool overdueOnly = false)
    {
        var result = new List<Rental>();
        foreach (Rental r in Db.Rentals.Values)
        {
            if (state != null && r.State != state) continue;
            if (overdueOnly && !Rules.IsOverdue(r, Clock.Today)) continue;
            result.Add(r);
        }
        return [.. result.OrderBy(r => r.Period.Start).ThenBy(r => r.Id)];
    }

    // helpers //

    /// <summary>Throws if the customer cannot book the vehicle for the period.</summary>
    private void CheckCanBook(Customer customer, Vehicle vehicle, DateRange period)
    {
        DateOnly today = Clock.Today;

        if (customer.IsBlocked)
            throw new Error($"{customer.FullName} is blocked from making new bookings.");
        if (vehicle.State != VehicleState.InService)
            throw new Error($"{vehicle.Registration} is {vehicle.State} and cannot be booked.");
        if (period.Start < today)
            throw new Error("A booking cannot start in the past.");
        if (period.Start > today.AddDays(Rules.MaxDaysInAdvance))
            throw new Error($"Bookings can be made at most {Rules.MaxDaysInAdvance} days in advance.");
        if (period.Days > Rules.MaxRentalDays)
            throw new Error($"A single rental can last at most {Rules.MaxRentalDays} days.");
        if (!Rules.IsLicensedFor(customer, vehicle))
            throw new Error($"{customer.FullName} needs licence {Rules.RequiredLicence(vehicle)} for {vehicle.Registration} but holds {customer.Licences}.");
        if (Rules.Age(customer, period.Start) < Rules.MinimumAge)
            throw new Error($"Drivers must be at least {Rules.MinimumAge}.");

        Rental? conflict = FindConflict(vehicle.Registration, period, today);
        if (conflict != null)
            throw new Error($"{vehicle.Registration} is already booked {conflict.Period} (rental #{conflict.Id}).");
    }

    /// <summary>Booked or Active rentals of the vehicle, earliest first.</summary>
    private List<Rental> OpenRentals(string registration) =>
    [
        .. Db.Rentals.Values
            .Where(r => Rules.IsOpen(r) &&
                        r.VehicleRegistration.Equals(registration, StringComparison.OrdinalIgnoreCase))
            .OrderBy(r => r.Period.Start)
    ];

    /// <summary>The open rental that clashes with the period, or null. An overdue rental blocks today.</summary>
    private Rental? FindConflict(string registration, DateRange period, DateOnly today)
    {
        foreach (Rental r in OpenRentals(registration))
        {
            if (period.Start <= today && Rules.IsOverdue(r, today) || r.Period.Overlaps(period)) return r;
        }
        return null;
    }

    /// <summary>True if the vehicle is in service and has no clash with the period.</summary>
    private bool IsFree(Vehicle v, DateRange period) =>
        v.State == VehicleState.InService && FindConflict(v.Registration, period, Clock.Today) == null;

    /// <summary>True if the registration, make or model contains the text.</summary>
    private static bool MatchesText(Vehicle v, string text) =>
        v.Registration.Contains(text, StringComparison.OrdinalIgnoreCase)
        || v.Make.Contains(text, StringComparison.OrdinalIgnoreCase)
        || v.Model.Contains(text, StringComparison.OrdinalIgnoreCase);

    /// <summary>True if another customer already uses the email.</summary>
    private bool EmailInUse(string email, int exceptId)
    {
        foreach (Customer c in Db.Customers.Values)
            if (c.Id != exceptId && c.Email.Equals(email.Trim(), StringComparison.OrdinalIgnoreCase))
                return true;
        return false;
    }

    /// <summary>Logs the change and calls OnChange.</summary>
    private void Changed(string action, string details)
    {
        Db.Log(Clock.Now, action, details);
        OnChange?.Invoke();
    }
}
