using vrs.Interface;
using vrs.Logic;
using vrs.Schema;
// ReSharper disable SuggestVarOrType_Elsewhere
// ReSharper disable InvocationIsCultureSensitive

namespace vrs.Screens;

/// <summary>Fleet; browse and search vehicles, add one, change its rate or state.</summary>
public class FleetScreen(Session session)
{
    /// <summary>Shows the fleet menu.</summary>
    public void Run()
    {
        new Menu("vrs | Fleet", () => $"{session.Db.Vehicles.Values.Count(v => v.State != VehicleState.Retired)} active vehicles")
            .Add("1", "List all vehicles", () => Print(session.Rentals.SearchVehicles(new VehicleFilter())))
            .Add("2", "Search & filter", Search)
            .Add("3", "Find vehicles available for dates", FindAvailable)
            .Add("4", "Vehicle details", Details)
            .Add("5", "Add a vehicle", AddVehicle)
            .Add("6", "Change daily rate", ChangeRate)
            .Add("7", "Change state (service / maintenance / retire)", ChangeState)
            .Run();
    }

    /// <summary>Asks for filters and lists the vehicles that match.</summary>
    private void Search()
    {
        LineInterface.Muted("  Press Enter to skip a filter.");
        VehicleFilter filter = new()
        {
            Text = Input.Text("Text (plate, make or model)", defaultValue: ""),
            Category = Input.Text("Category (car / motorbike / van)", defaultValue: "", validate: IsCategoryOrEmpty),
            MaxDailyPrice = Input.Decimal("Max daily rate", 0, 10_000, 10_000),
            SortBy = Input.Enum<VehicleSort>("Sort by", VehicleSort.Registration),
            IncludeRetired = Input.Confirm("Include retired vehicles?")
        };
        Print(session.Rentals.SearchVehicles(filter));
    }

    /// <summary>Lists vehicles free for the chosen dates, cheapest first.</summary>
    private void FindAvailable()
    {
        DateOnly start = Input.Date("From", session.Today, session.Today, min: session.Today);
        int days = Input.Int("Number of days", 1, Rules.MaxRentalDays, 3);
        DateRange period = DateRange.FromDays(start, days);
        LineInterface.Info($"Free for {period}:");
        Print(session.Rentals.SearchVehicles(new VehicleFilter { FreeFor = period, SortBy = VehicleSort.PriceLowToHigh }));
    }

    /// <summary>Shows one vehicle's details and its last 10 rentals.</summary>
    private void Details()
    {
        Vehicle v = session.PickVehicle();
        Console.WriteLine();
        LineInterface.KeyValue("Registration", v.Registration, LineInterface.Accent);
        LineInterface.KeyValue("Vehicle", Rules.DisplayName(v));
        LineInterface.KeyValue("Category", $"{Rules.Category(v)} - {Rules.Details(v)}");
        LineInterface.KeyValue("Fuel", v.Fuel.ToString());
        decimal multiplier = Rules.RateMultiplier(v);
        LineInterface.KeyValue("Daily rate", $"{Rules.DailyPrice(v):N2}" + (multiplier != 1 ? $" (base {v.DailyRate:N2} * {multiplier})" : ""));
        LineInterface.KeyValue("Insurance / day", Rules.InsurancePerDay(v).ToString("N2"));
        LineInterface.KeyValue("Licence required", Rules.RequiredLicence(v).ToString());
        LineInterface.KeyValue("Odometer", $"{v.Odometer:N0} km");
        LineInterface.KeyValue("State", session.Rentals.DescribeAvailability(v), StateColor(v));

        LineInterface.Header("Recent rentals");
        Table table = new Table()
            .Column("#", true)
            .Column("State")
            .Column("Customer")
            .Column("Period")
            .Column("Charged", true);
        IEnumerable<Rental> history = session.Db.Rentals.Values
            .Where(r => r.VehicleRegistration == v.Registration)
            .OrderByDescending(r => r.Period.Start)
            .Take(10);
        foreach (Rental r in history)
            table.Row(Session.RentalColor(r, session.Today), r.Id.ToString(), r.State.ToString(),
                session.Db.GetCustomer(r.CustomerId).FullName, r.Period.ToString(), r.AmountCharged.ToString("N2"));
        table.Print("This vehicle has never been rented.");
    }

    /// <summary>Asks for a new car, motorbike or van and adds it to the fleet.</summary>
    private void AddVehicle()
    {
        string type = Input.Text("Type (car / motorbike / van)", validate: t =>
        {
            string lower = t.ToLowerInvariant();
            return lower is "car" or "motorbike" or "van" or "c" or "m" or "v" ? null : "Enter car, motorbike or van.";
        }).ToLowerInvariant();

        string reg = Input.Text("Registration", validate: t =>
        {
            try { return session.Db.Vehicles.ContainsKey(Vehicle.CleanRegistration(t)) ? "That registration is already in the fleet." : null; }
            catch (Error ex) { return ex.Message; }
        });
        string make = Input.Text("Make", validate: NotTooLong);
        string model = Input.Text("Model", validate: NotTooLong);
        int year = Input.Int("Year", Vehicle.OldestYear, session.Today.Year + 1, session.Today.Year);
        FuelType fuel = Input.Enum<FuelType>("Fuel");
        decimal rate = Input.Decimal("Daily rate", 1, 10_000);
        int odometer = Input.Int("Odometer (km)", 0, 2_000_000, 0);

        Vehicle vehicle;
        switch (type[0])
        {
            case 'c':
            {
                int seats = Input.Int("Seats", 2, 9, 5);
                bool premium = Input.Confirm("Premium model (+35% rate)?");
                vehicle = new Car(reg, make, model, year, fuel, rate, seats, premium, odometer);
                break;
            }
            case 'm':
            {
                int engineCc = Input.Int("Engine size (cc)", 50, 2500);
                vehicle = new Motorbike(reg, make, model, year, fuel, rate, engineCc, odometer);
                break;
            }
            default:
            {
                decimal volume = Input.Decimal("Cargo volume (m^3)", 1, 40);
                vehicle = new Van(reg, make, model, year, fuel, rate, volume, odometer);
                break;
            }
        }

        session.Rentals.AddVehicle(vehicle);
        LineInterface.Success($"Added {vehicle}. Requires licence {Rules.RequiredLicence(vehicle)}.");
    }

    /// <summary>Changes a vehicle's daily rate.</summary>
    private void ChangeRate()
    {
        Vehicle v = session.PickVehicle();
        decimal rate = Input.Decimal($"New daily rate for {v.Registration}", 1, 10_000, v.DailyRate);
        session.Rentals.UpdateDailyRate(v.Registration, rate);
        LineInterface.Success($"{v.Registration} now costs {rate:N2}/day. Existing bookings keep their agreed price.");
    }

    /// <summary>Moves a vehicle into service, maintenance or retirement.</summary>
    private void ChangeState()
    {
        Vehicle v = session.PickVehicle();
        LineInterface.Info($"Current state: {v.State}");
        VehicleState state = Input.Enum<VehicleState>("New state");
        if (state == VehicleState.Retired && !Input.Confirm($"Retire {v.Registration} permanently?"))
            throw new InputCancelled();
        session.Rentals.SetVehicleState(v.Registration, state);
        LineInterface.Success($"{v.Registration} is now {Input.Humanise(state.ToString()).ToLowerInvariant()}.");
    }

    /// <summary>Prints vehicles as a table, coloured by state.</summary>
    private void Print(List<Vehicle> vehicles)
    {
        Table table = new Table()
            .Column("Reg")
            .Column("Vehicle", maxWidth: 28)
            .Column("Type")
            .Column("Details")
            .Column("Fuel")
            .Column("£/day", rightAlign: true)
            .Column("State", maxWidth: 26);
        foreach (Vehicle v in vehicles)
        {
            table.Row(StateColor(v), v.Registration, Rules.DisplayName(v), Rules.Category(v), Rules.Details(v), v.Fuel.ToString(),
                Rules.DailyPrice(v).ToString("N2"), session.Rentals.DescribeAvailability(v));
        }
        table.Print("No vehicles match.");
    }

    /// <summary>Row colour for a vehicle's availability.</summary>
    private ConsoleColor? StateColor(Vehicle v)
    {
        string state = session.Rentals.DescribeAvailability(v);
        switch (state)
        {
            case "OVERDUE":
                return ConsoleColor.Red;
            case "Maintenance":
                return ConsoleColor.Yellow;
            case "Retired":
                return LineInterface.MutedColor;
        }

        if (state.StartsWith("Free")) return ConsoleColor.Green;
        return null;
    }

    /// <summary>Allows blank, car, motorbike or van.</summary>
    private static string? IsCategoryOrEmpty(string text)
    {
        string t = text.ToLowerInvariant();
        return t is "" or "car" or "motorbike" or "van" ? null : "Enter car, motorbike or van.";
    }

    /// <summary>Allows text of up to 40 characters.</summary>
    private static string? NotTooLong(string text) => text.Length <= 40 ? null : "Keep it under 40 characters.";
}
