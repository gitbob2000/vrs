using System.Globalization;
using vrs.Schema;
// ReSharper disable ConvertIfStatementToSwitchStatement
// ReSharper disable ForeachCanBeConvertedToQueryUsingAnotherGetEnumerator
// ReSharper disable ForeachCanBePartlyConvertedToQueryUsingAnotherGetEnumerator
// ReSharper disable DefaultStringComparerUsage
// ReSharper disable InvocationIsCultureSensitive

namespace vrs.Logic;

/// <summary>Headline counts for the fleet, plus total revenue received.</summary>
public record FleetSummary(int Vehicles, int InService, int OnRent, int InMaintenance, int Customers,
                           int OpenBookings, int Overdue, decimal TotalRevenue);
/// <summary>Paid rentals and revenue for one vehicle category.</summary>
public record CategoryRevenue(string Category, int Rentals, decimal Revenue, decimal AverageTicket);
/// <summary>Completed rentals and revenue for one month, by return date.</summary>
public record MonthlyRevenue(int Year, int Month, int Rentals, decimal Revenue);
/// <summary>How much one vehicle was used in a window, as days and a fraction of it.</summary>
public record VehicleUsage(Vehicle Vehicle, int DaysRented, double Utilisation, decimal Revenue);
/// <summary>A customer's completed rentals and total spent.</summary>
public record CustomerRanking(Customer Customer, int Rentals, decimal Spent);

/// <summary>Read-only figures worked out from the data, plus CSV export. Changes nothing.</summary>
public class Reports(Database db, Clock clock)
{
    /// <summary>Money actually received; completed rentals, plus cancellations that paid a fee.</summary>
    private static bool IsPaid(Rental r) =>
        r.State == RentalState.Completed || (r.State == RentalState.Cancelled && r.AmountCharged > 0);

    /// <summary>Counts vehicles, rentals and customers, and totals the money received.</summary>
    public FleetSummary Summary()
    {
        int vehicles = 0, inService = 0, InMaintenance = 0;
        foreach (Vehicle v in db.Vehicles.Values)
        {
            if (v.State != VehicleState.Retired) vehicles++;
            if (v.State == VehicleState.InService) inService++;
            if (v.State == VehicleState.InMaintenance) InMaintenance++;
        }

        int onRent = 0, booked = 0, overdue = 0;
        decimal revenue = 0;
        foreach (Rental r in db.Rentals.Values)
        {
            if (r.State == RentalState.Active) onRent++;
            if (r.State == RentalState.Booked) booked++;
            if (Rules.IsOverdue(r, clock.Today)) overdue++;
            if (IsPaid(r)) revenue += r.AmountCharged;
        }
        return new FleetSummary(vehicles, inService, onRent, InMaintenance, db.Customers.Count, booked, overdue, revenue);
    }

    /// <summary>Revenue from paid rentals by vehicle category, highest first.</summary>
    public List<CategoryRevenue> RevenueByCategory()
    {
        var count = new Dictionary<string, int>();
        var total = new Dictionary<string, decimal>();
        foreach (Rental r in db.Rentals.Values)
        {
            if (!IsPaid(r)) continue;
            string category = Rules.Category(db.GetVehicle(r.VehicleRegistration));
            count[category] = count.GetValueOrDefault(category) + 1;
            total[category] = total.GetValueOrDefault(category) + r.AmountCharged;
        }

        var rows = new List<CategoryRevenue>();
        foreach (string category in count.Keys)
            rows.Add(new CategoryRevenue(category, count[category], total[category], Math.Round(total[category] / count[category], 2)));
        return [.. rows.OrderByDescending(x => x.Revenue)];
    }

    /// <summary>Revenue from completed rentals by month of return, oldest first.</summary>
    public List<MonthlyRevenue> RevenueByMonth()
    {
        var count = new Dictionary<(int, int), int>();
        var total = new Dictionary<(int, int), decimal>();
        foreach (Rental r in db.Rentals.Values)
        {
            if (r.State != RentalState.Completed || r.ReturnedOn == null) continue;
            (int Year, int Month) month = (r.ReturnedOn.Value.Year, r.ReturnedOn.Value.Month);
            count[month] = count.GetValueOrDefault(month) + 1;
            total[month] = total.GetValueOrDefault(month) + r.AmountCharged;
        }

        var rows = new List<MonthlyRevenue>();
        foreach ((int year, int month) in count.Keys.Order())
            rows.Add(new MonthlyRevenue(year, month, count[(year, month)], total[(year, month)]));
        return rows;
    }

    /// <summary>For each vehicle; how many days of the window it was rented or booked.</summary>
    public List<VehicleUsage> Utilisation(DateRange window)
    {
        var rows = new List<VehicleUsage>();
        foreach (Vehicle v in db.Vehicles.Values)
        {
            if (v.State == VehicleState.Retired) continue;
            int days = 0;
            decimal revenue = 0;
            foreach (Rental r in db.Rentals.Values)
            {
                if (r.State == RentalState.Cancelled || !r.VehicleRegistration.Equals(v.Registration, StringComparison.OrdinalIgnoreCase)) continue;
                days += OverlapDays(UsedPeriod(r), window);
                if (r.State == RentalState.Completed) revenue += r.AmountCharged;
            }
            rows.Add(new VehicleUsage(v, days, (double)days / window.Days, revenue));
        }
        return [.. rows.OrderByDescending(x => x.Utilisation).ThenBy(x => x.Vehicle.Registration)];
    }

    /// <summary>The customers who spent the most on completed rentals, highest first.</summary>
    public List<CustomerRanking> TopCustomers(int count = 10)
    {
        var rows = new List<CustomerRanking>();
        foreach (Customer c in db.Customers.Values)
        {
            int rentals = 0;
            decimal spent = 0;
            foreach (Rental r in db.RentalsOf(c.Id))
            {
                if (r.State != RentalState.Completed) continue;
                rentals++;
                spent += r.AmountCharged;
            }
            if (rentals > 0) rows.Add(new CustomerRanking(c, rentals, spent));
        }
        return rows.OrderByDescending(x => x.Spent).Take(count).ToList();
    }

    /// <summary>Writes every rental as CSV.</summary>
    public void ExportRentalsCsv(TextWriter writer)
    {
        writer.WriteLine("Id,State,Vehicle,Category,CustomerId,Customer,Start,End,Days,Extras,QuotedTotal,AmountCharged,ReturnedOn");
        foreach (Rental r in db.Rentals.Values.OrderBy(r => r.Id))
        {
            Vehicle vehicle = db.GetVehicle(r.VehicleRegistration);
            Customer customer = db.GetCustomer(r.CustomerId);
            string[] fields =
            {
                r.Id.ToString(CultureInfo.InvariantCulture),
                r.State.ToString(),
                Csv(vehicle.Registration),
                Rules.Category(vehicle),
                customer.Id.ToString(CultureInfo.InvariantCulture),
                Csv(customer.FullName),
                r.Period.Start.ToString("yyyy-MM-dd"),
                r.Period.End.ToString("yyyy-MM-dd"),
                r.Period.Days.ToString(CultureInfo.InvariantCulture),
                Csv(r.Extras.ToString()),
                r.Quote.Total.ToString(CultureInfo.InvariantCulture),
                r.AmountCharged.ToString(CultureInfo.InvariantCulture),
                r.ReturnedOn?.ToString("yyyy-MM-dd") ?? "",
            };
            writer.WriteLine(string.Join(',', fields));
        }
    }

    /// <summary>
    /// Makes a value safe for a CSV cell; quotes it if it has a comma, quote or newline.
    /// Also puts an ' in front of = + - @ so spreadsheet apps don't run it as a formula.
    /// </summary>
    public static string Csv(string value)
    {
        if (value.Length > 0 && "=+-@".Contains(value[0]))
            value = "'" + value;
        if (value.IndexOfAny([',', '"', '\r', '\n']) < 0)
            return value;
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }

    /// <summary>The days the vehicle was actually away (or is booked to be).</summary>
    private DateRange UsedPeriod(Rental r)
    {
        DateOnly end = r.Period.End;
        // ReSharper disable once MergeIntoPattern
        if (r.State == RentalState.Completed && r.ReturnedOn != null) end = r.ReturnedOn.Value;
        else if (Rules.IsOverdue(r, clock.Today)) end = clock.Today;
        return end > r.Period.Start 
            ? new DateRange(r.Period.Start, end) 
            : DateRange.FromDays(r.Period.Start, 1);
    }

    /// <summary>The number of days two periods share.</summary>
    private static int OverlapDays(DateRange a, DateRange b)
    {
        int start = Math.Max(a.Start.DayNumber, b.Start.DayNumber);
        int end = Math.Min(a.End.DayNumber, b.End.DayNumber);
        return Math.Max(0, end - start);
    }
}
