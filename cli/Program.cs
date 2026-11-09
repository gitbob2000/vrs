using vrs.Interface;
using vrs.Logic;
using vrs.Screens;
using vrs.Tools;

// Temporary entry point
LineInterface.Init();

Database db = new();
DemoData.Fill(db, DateOnly.FromDateTime(DateTime.Now));
Clock clock = new();
var session = new Session(new RentalService(db, new Pricing(), clock), new Reports(db, clock));

LineInterface.Clear();
LineInterface.Banner("Demo data, in memory only (no save)");
try
{
    new Menu("Main menu")
        .AddSubmenu("1", "Fleet", new FleetScreen(session).Run)
        .Run(backLabel: "Exit");
}
catch (EndOfInput)
{
    // Input closed.
}
return 0;
