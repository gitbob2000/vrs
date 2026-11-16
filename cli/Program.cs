using vrs.Interface;
using vrs.Logic;
using vrs.Screens;
using vrs.Tools;

// Temporary entry point
LineInterface.Init();

if (args.Length > 0 && args[0] == "bench")
    return Benchmark.Run(args.Length > 1 ? int.Parse(args[1]) : 10_000);

Database db = new();
DemoData.Fill(db, DateOnly.FromDateTime(DateTime.Now));
Clock clock = new();
Session session = new(new RentalService(db, new Pricing(), clock), new Reports(db, clock));

LineInterface.Clear();
LineInterface.Banner("Demo data, in memory only (no save)");
try
{
    new Menu("vrs | Main menu")
        .AddSubmenu("1", "Rental desk  (book, pick up, return)", new RentalScreen(session).Run)
        .AddSubmenu("2", "Fleet", new FleetScreen(session).Run)
        .AddSubmenu("3", "Customers", new CustomerScreen(session).Run)
        .AddSubmenu("4", "Reports & export", new ReportScreen(session).Run)
        .Run(backLabel: "Exit");
}
catch (EndOfInput)
{
    // Input closed.
}
return 0;
