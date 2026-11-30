using System.Globalization;
using System.Text;
using vrs.Interface;
using vrs.Logic;
using vrs.Schema;
// ReSharper disable SuggestVarOrType_Elsewhere
// ReSharper disable InvocationIsCultureSensitive

namespace vrs.Screens;

/// <summary>Business reports, CSV export and the activity log.</summary>
public class ReportScreen(Session session)
{
    /// <summary>Shows the reports menu.</summary>
    public void Run()
    {
        new Menu("vrs | Reports")
            .Add("1", "Dashboard", Dashboard)
            .Add("2", "Revenue by vehicle category", ByCategory)
            .Add("3", "Revenue by month", ByMonth)
            .Add("4", "Fleet utilisation (last 30 days)", Utilisation)
            .Add("5", "Top customers", TopCustomers)
            .Add("6", "Export rentals to CSV", Export)
            .Add("7", "Activity log", ActivityLog)
            .Run();
    }

    /// <summary>The headline numbers. Also printed by the vrs report command.</summary>
    public void Dashboard()
    {
        FleetSummary s = session.Reports.Summary();
        LineInterface.KeyValue("Fleet", $"{s.Vehicles} vehicles ({s.InService} in service, {s.InMaintenance} in maintenance)");
        LineInterface.KeyValue("On rent now", s.OnRent.ToString(), ConsoleColor.Cyan);
        LineInterface.KeyValue("Upcoming bookings", s.OpenBookings.ToString());
        LineInterface.KeyValue("Overdue", s.Overdue.ToString(), s.Overdue > 0 ? ConsoleColor.Red : ConsoleColor.Green);
        LineInterface.KeyValue("Customers", s.Customers.ToString());
        LineInterface.KeyValue("Revenue to date", $"£{s.TotalRevenue:N2}", ConsoleColor.Green);
        ByCategory();
    }

    /// <summary>Prints revenue by vehicle category, with each one's share as a bar.</summary>
    private void ByCategory()
    {
        LineInterface.Header("Revenue by category");
        List<CategoryRevenue> rows = session.Reports.RevenueByCategory();
        decimal total = rows.Sum(r => r.Revenue);
        Table table = new Table()
            .Column("Category")
            .Column("Rentals", true)
            .Column("Revenue", true)
            .Column("Avg ticket", true)
            .Column("Share");
        foreach (CategoryRevenue r in rows)
            table.Row(r.Category, r.Rentals.ToString(), r.Revenue.ToString("N2"), r.AverageTicket.ToString("N2"), Bar((double)(r.Revenue / Math.Max(total, 1))));
        table.Print("No revenue yet.");
    }

    /// <summary>Prints revenue by month, with a bar against the best month.</summary>
    private void ByMonth()
    {
        List<MonthlyRevenue> rows = session.Reports.RevenueByMonth();
        decimal max = rows.Count > 0 ? rows.Max(r => r.Revenue) : 1;
        Table table = new Table()
            .Column("Month")
            .Column("Rentals", true)
            .Column("Revenue", true)
            .Column("");
        foreach (MonthlyRevenue r in rows)
        {
            string month = new DateOnly(r.Year, r.Month, 1).ToString("MMM yyyy", CultureInfo.InvariantCulture);
            table.Row(month, r.Rentals.ToString(), r.Revenue.ToString("N2"), Bar((double)(r.Revenue / max)));
        }
        table.Print("No completed rentals yet.");
    }

    /// <summary>Prints how much each vehicle was used in the last 30 days.</summary>
    private void Utilisation()
    {
        DateRange window = new(session.Today.AddDays(-30), session.Today);
        LineInterface.Info($"Window: {window}");
        Table table = new Table()
            .Column("Reg")
            .Column("Vehicle")
            .Column("Days", true)
            .Column("Utilisation")
            .Column("Lifetime revenue", true);
        foreach (VehicleUsage u in session.Reports.Utilisation(window))
        {
            ConsoleColor? color = u.Utilisation >= 0.7 ? ConsoleColor.Green : u.Utilisation < 0.2 ? ConsoleColor.Yellow : null;
            table.Row(color, u.Vehicle.Registration, Rules.DisplayName(u.Vehicle), u.DaysRented.ToString(),
                $"{Bar(u.Utilisation)} {u.Utilisation * 100,3:0}%", u.Revenue.ToString("N2"));
        }
        table.Print();
    }

    /// <summary>Prints the customers who spent the most.</summary>
    private void TopCustomers()
    {
        Table table = new Table()
            .Column("#", true)
            .Column("Customer")
            .Column("Tier")
            .Column("Rentals", true)
            .Column("Spent", true);
        int rank = 1;
        foreach (CustomerRanking r in session.Reports.TopCustomers())
        {
            table.Row(rank.ToString(), r.Customer.FullName, Rules.Tier(r.Customer).ToString(), r.Rentals.ToString(), r.Spent.ToString("N2"));
            rank++;
        }
        table.Print("No completed rentals yet.");
    }

    /// <summary>Asks for a file name and exports the rentals to it as CSV.</summary>
    private void Export()
    {
        string path = Input.Text("File name", "rentals.csv", t => t.IndexOfAny(Path.GetInvalidPathChars()) >= 0 ? "That is not a valid path." : null);
        string fullPath = Path.GetFullPath(path);
        if (File.Exists(fullPath) && !Input.Confirm($"{fullPath} exists. Overwrite?"))
            throw new InputCancelled();
        ExportTo(session, fullPath);
    }

    /// <summary>Writes every rental to a CSV file at the path.</summary>
    public static void ExportTo(Session s, string path)
    {
        using (StreamWriter writer = new(path, append: false, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true)))
            s.Reports.ExportRentalsCsv(writer);
        LineInterface.Success($"Exported {s.Db.Rentals.Count} rentals to {Path.GetFullPath(path)}");
        LineInterface.Muted("  Note: the CSV is plain text and not encrypted.");
    }

    /// <summary>Prints the latest 25 activity log entries, newest first.</summary>
    private void ActivityLog()
    {
        Table table = new Table()
            .Column("When")
            .Column("Action")
            .Column("Details", maxWidth: 70);
        foreach (AuditEntry e in session.Db.Audit.OrderByDescending(e => e.At).Take(25))
            table.Row(e.At.ToLocalTime().ToString("yyyy-MM-dd HH:mm"), e.Action, e.Details);
        table.Print("No activity recorded.");
        if (session.Db.Audit.Count > 25) LineInterface.Muted($"  Showing latest 25 of {session.Db.Audit.Count} entries.");
    }

    /// <summary>A small text bar chart.</summary>
    private static string Bar(double fraction, int width = 12)
    {
        if (!double.IsFinite(fraction)) fraction = 0;
        fraction = Math.Clamp(fraction, 0, 1);
        int halves = (int)Math.Round(fraction * width * 2);
        string bar = new string('=', halves / 2) + (halves % 2 == 1 ? "-" : "");
        return bar.PadRight(width, '.');
    }
}
