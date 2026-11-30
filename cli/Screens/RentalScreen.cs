using vrs.Interface;
using vrs.Logic;
using vrs.Schema;
// ReSharper disable MergeIntoLogicalPattern
// ReSharper disable InvocationIsCultureSensitive
// ReSharper disable ForeachCanBeConvertedToQueryUsingAnotherGetEnumerator

namespace vrs.Screens;

/// <summary>The rental place; quote, book, hand over keys, take the vehicle back, cancel.</summary>
public class RentalScreen(Session session)
{
    /// <summary>Shows the rentals menu.</summary>
    public void Run()
    {
        new Menu("vrs | Rentals", Subtitle)
            .Add("1", "New booking", Book)
            .Add("2", "Price quote only", QuoteOnly)
            .Add("3", "Pick up (hand over keys)", PickUp)
            .Add("4", "Return a vehicle", Return)
            .Add("5", "Cancel a booking", Cancel)
            .Add("6", "List rentals", List)
            .Add("7", "Overdue rentals", () => Print(session.Rentals.ListRentals(overdueOnly: true), "No overdue rentals."))
            .Run();
    }

    /// <summary>Counts of rentals on rent, upcoming and overdue, for the menu.</summary>
    private string Subtitle()
    {
        FleetSummary summary = session.Reports.Summary();
        return $"{summary.OnRent} on rent - {summary.OpenBookings} upcoming - {summary.Overdue} overdue";
    }

    /// <summary>Asks for booking details, shows the quote and books after confirmation.</summary>
    private void Book()
    {
        (Customer customer, Vehicle vehicle, DateRange period, RentalExtras extras) = AskBookingDetails();
        PrintQuote(session.Rentals.Quote(customer.Id, vehicle.Registration, period, extras));
        if (!Input.Confirm($"Confirm booking of {vehicle.Registration} for {customer.FullName}?", defaultValue: true))
            throw new InputCancelled();

        Rental rental = session.Rentals.Book(customer.Id, vehicle.Registration, period, extras);
        LineInterface.Success($"Booking #{rental.Id} confirmed: {Rules.DisplayName(vehicle)}, {period}, total £{rental.Quote.Total:N2}.");
    }

    /// <summary>Shows a price quote without booking anything.</summary>
    private void QuoteOnly()
    {
        (Customer customer, Vehicle vehicle, DateRange period, RentalExtras extras) = AskBookingDetails();
        PrintQuote(session.Rentals.Quote(customer.Id, vehicle.Registration, period, extras));
        LineInterface.Muted("  This is a quote only; nothing was booked.");
    }

    /// <summary>Asks for customer and dates, then offers only vehicles that are free and that the customer may drive.</summary>
    private (Customer, Vehicle, DateRange, RentalExtras) AskBookingDetails()
    {
        Customer customer = session.PickCustomer();
        DateOnly start = Input.Date("Start date", session.Today, session.Today, min: session.Today, max: session.Today.AddDays(Rules.MaxDaysInAdvance));
        int days = Input.Int("Number of days", 1, Rules.MaxRentalDays, 3);
        DateRange period = DateRange.FromDays(start, days);

        var choices = new List<Vehicle>();
        foreach (Vehicle v in session.Rentals.SearchVehicles(new VehicleFilter { FreeFor = period, SortBy = VehicleSort.PriceLowToHigh }))
            if (Rules.IsLicensedFor(customer, v))
                choices.Add(v);
        if (choices.Count == 0)
            throw new Error($"No vehicle that {customer.FullName} is licensed for is free for {period}.");

        LineInterface.Info($"{choices.Count} vehicle(s) available for {period}:");
        Vehicle vehicle = Input.Choose("Vehicle", choices,
            v => $"{v.Registration,-10} {Rules.DisplayName(v),-28} {Rules.Category(v),-9} £{Rules.DailyPrice(v),7:N2}/day");
        RentalExtras extras = Input.Flags<RentalExtras>("Extras");
        return (customer, vehicle, period, extras);
    }

    /// <summary>Hands over the keys for a booked rental.</summary>
    private void PickUp()
    {
        Rental rental = session.PickRental("Rental to hand over", RentalState.Booked);
        session.Rentals.PickUp(rental.Id);
        LineInterface.Success($"Rental #{rental.Id}: keys for {rental.VehicleRegistration} handed over at {rental.StartOdometer:N0} km. Due back {rental.Period.End:ddd dd MMM}.");
    }

    /// <summary>Takes a vehicle back and shows what was charged.</summary>
    private void Return()
    {
        Rental rental = session.PickRental("Rental being returned", RentalState.Active);
        int odometer = Input.Int("Odometer reading (km)", rental.StartOdometer ?? 0, 5_000_000);
        ReturnSummary summary = session.Rentals.Return(rental.Id, odometer);

        Console.WriteLine();
        LineInterface.KeyValue("Agreed price", $"£{rental.Quote.Total:N2}");
        LineInterface.KeyValue("Distance", $"{summary.DistanceKm:N0} km");
        if (summary.LateDays > 0)
            LineInterface.KeyValue("Late return", $"{summary.LateDays} day(s) - £{summary.LateFee:N2}", ConsoleColor.Yellow);
        if (summary.ExcessKm > 0)
            LineInterface.KeyValue("Excess mileage", $"{summary.ExcessKm:N0} km - £{summary.MileageFee:N2}", ConsoleColor.Yellow);
        LineInterface.KeyValue("Total charged", $"£{summary.TotalCharged:N2}", ConsoleColor.Green);
        LineInterface.KeyValue("Loyalty points", $"+{summary.PointsEarned:N0}");
        LineInterface.Success($"Rental #{rental.Id} closed.");
    }

    /// <summary>Cancels a booking after showing any fee.</summary>
    private void Cancel()
    {
        Rental rental = session.PickRental("Booking to cancel", RentalState.Booked);
        decimal fee = Pricing.CancellationFee(rental, session.Today);
        string feeText = fee > 0 ? $"A late-cancellation fee of £{fee:N2} applies." : "Cancellation is free.";
        if (!Input.Confirm($"{feeText} Cancel booking #{rental.Id}?"))
            throw new InputCancelled();
        session.Rentals.Cancel(rental.Id);
        LineInterface.Success($"Booking #{rental.Id} cancelled.");
    }

    /// <summary>Lists rentals.</summary>
    private void List()
    {
        LineInterface.Muted("    1) All   2) Booked   3) Active   4) Completed   5) Cancelled");
        int choice = Input.Int("Show", 1, 5, 1);
        RentalState? state = choice == 1 ? null : (RentalState)(choice - 2);
        Print(session.Rentals.ListRentals(state));
    }

    /// <summary>Prints rentals as a table, coloured by state.</summary>
    private void Print(List<Rental> rentals, string emptyMessage = "No rentals to show.")
    {
        Table table = new Table()
            .Column("#", true)
            .Column("Vehicle")
            .Column("Customer", maxWidth: 20)
            .Column("Start")
            .Column("End")
            .Column("State")
            .Column("Total", true);
        foreach (Rental r in rentals)
        {
            string state = Rules.IsOverdue(r, session.Today) ? $"OVERDUE {session.Today.DayNumber - r.Period.End.DayNumber}d" : r.State.ToString();
            bool closed = r.State == RentalState.Completed || r.State == RentalState.Cancelled;
            decimal total = closed ? r.AmountCharged : r.Quote.Total;
            table.Row(Session.RentalColor(r, session.Today), r.Id.ToString(), r.VehicleRegistration, session.Db.GetCustomer(r.CustomerId).FullName,
                r.Period.Start.ToString("yyyy-MM-dd"), r.Period.End.ToString("yyyy-MM-dd"), state, total.ToString("N2"));
        }
        table.Print(emptyMessage);
    }

    /// <summary>Prints a quote's lines, subtotal, VAT and total.</summary>
    private static void PrintQuote(PriceQuote quote)
    {
        LineInterface.Header("Quote");
        Table table = new Table()
            .Column("Item", maxWidth: 48)
            .Column("Amount", rightAlign: true);
        foreach (PriceLine line in quote.Lines)
            table.Row(line.Amount < 0 ? ConsoleColor.Green : null, line.Description, line.Amount.ToString("N2"));
        table.Row("Subtotal", quote.Subtotal.ToString("N2"));
        table.Row("VAT", quote.Tax.ToString("N2"));
        table.Row(ConsoleColor.White, "TOTAL", $"£{quote.Total:N2}");
        table.Print(showCount: false);
    }
}
