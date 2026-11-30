using vrs.Interface;
using vrs.Logic;
using vrs.Schema;
// ReSharper disable SuggestVarOrType_Elsewhere
// ReSharper disable InvocationIsCultureSensitive

namespace vrs.Screens;

/// <summary>Customers; register, edit, block, and view rental history.</summary>
public class CustomerScreen(Session session)
{
    /// <summary>Help text shown when asking for licence classes.</summary>
    private const string LicenceHint = "A = motorbike, B = car, C1 = large van. e.g. \"2\" or \"1,2\".";

    /// <summary>Shows the customers menu.</summary>
    public void Run()
    {
        new Menu("vrs | Customers", () => $"{session.Db.Customers.Count} registered")
            .Add("1", "List customers", () => Print(session.Rentals.SearchCustomers(null)))
            .Add("2", "Search customers", () => Print(session.Rentals.SearchCustomers(Input.Text("Name, email or id"))))
            .Add("3", "Customer profile & history", Profile)
            .Add("4", "Register a customer", Register)
            .Add("5", "Edit customer", Edit)
            .Add("6", "Block / unblock customer", ToggleBlock)
            .Run();
    }

    /// <summary>Asks for a new customer's details and registers them.</summary>
    private void Register()
    {
        string name = Input.Text("Full name");
        string email = Input.Text("Email");
        DateOnly dateOfBirth = Input.Date("Date of birth", session.Today, max: session.Today);
        LicenceClass licences = Input.Flags<LicenceClass>("Licence classes held", LicenceHint);

        Customer customer = session.Rentals.RegisterCustomer(name, email, dateOfBirth, licences);
        int age = Rules.Age(customer, session.Today);
        LineInterface.Success($"Registered {customer} (age {age}).");
        if (age < Rules.YoungDriverAge)
            LineInterface.Warning($"Under {Rules.YoungDriverAge}: a young driver surcharge applies to rentals.");
        if (licences == LicenceClass.None)
            LineInterface.Warning("No licence recorded; this customer cannot rent anything until one is added.");
    }

    /// <summary>Shows one customer's details and rental history.</summary>
    private void Profile()
    {
        Customer c = session.PickCustomer();
        LoyaltyTier tier = Rules.Tier(c);
        ConsoleColor? tierColor = tier switch
        {
            LoyaltyTier.Gold => ConsoleColor.Yellow,
            LoyaltyTier.Silver => ConsoleColor.Gray,
            _ => null
        };

        Console.WriteLine();
        LineInterface.KeyValue("Customer", c.ToString(), LineInterface.Accent);
        LineInterface.KeyValue("Email", c.Email);
        LineInterface.KeyValue("Born", $"{c.DateOfBirth:yyyy-MM-dd} (age {Rules.Age(c, session.Today)})");
        LineInterface.KeyValue("Licences", c.Licences.ToString());
        LineInterface.KeyValue("Loyalty", $"{c.LoyaltyPoints:N0} pts - {tier}", tierColor);
        LineInterface.KeyValue("Account", c.IsBlocked ? "BLOCKED" : "Good standing", c.IsBlocked ? ConsoleColor.Red : ConsoleColor.Green);

        List<Rental> rentals = session.Db.RentalsOf(c.Id);
        LineInterface.KeyValue("Lifetime spend", rentals.Sum(r => r.AmountCharged).ToString("N2"));

        LineInterface.Header("Rental history");
        Table table = new Table()
            .Column("#", true)
            .Column("Vehicle")
            .Column("Period")
            .Column("State")
            .Column("Charged", true);
        foreach (Rental r in rentals.OrderByDescending(r => r.Period.Start))
            table.Row(Session.RentalColor(r, session.Today), r.Id.ToString(), r.VehicleRegistration, r.Period.ToString(), r.State.ToString(), r.AmountCharged.ToString("N2"));
        table.Print("No rentals yet.");
    }

    /// <summary>Changes a customer's name, email or licences.</summary>
    private void Edit()
    {
        Customer c = session.PickCustomer();
        LineInterface.Muted("  Press Enter to keep the current value.");
        string name = Input.Text("Full name", c.FullName);
        string email = Input.Text("Email", c.Email);
        LineInterface.Info($"Current licences: {c.Licences}");
        LicenceClass licences = c.Licences;
        if (Input.Confirm("Change licences?"))
            licences = Input.Flags<LicenceClass>("Licence classes held", LicenceHint);

        session.Rentals.UpdateCustomer(c.Id, name, email, licences);
        LineInterface.Success($"Updated {c}.");
    }

    /// <summary>Blocks or unblocks a customer from new bookings.</summary>
    private void ToggleBlock()
    {
        Customer c = session.PickCustomer();
        bool block = !c.IsBlocked;
        if (!Input.Confirm($"{(block ? "Block" : "Unblock")} {c.FullName}?"))
            throw new InputCancelled();
        session.Rentals.UpdateCustomer(c.Id, blocked: block);
        LineInterface.Success($"{c.FullName} is now {(block ? "blocked from new bookings" : "able to book again")}.");
    }

    /// <summary>Prints customers as a table; blocked ones in red.</summary>
    private void Print(List<Customer> customers)
    {
        Table table = new Table()
            .Column("#", true)
            .Column("Name")
            .Column("Email")
            .Column("Age", true)
            .Column("Licences")
            .Column("Tier")
            .Column("Rentals", true);
        foreach (Customer c in customers)
        {
            table.Row(c.IsBlocked ? ConsoleColor.Red : null,
                c.Id.ToString(), c.FullName, c.Email, Rules.Age(c, session.Today).ToString(), c.Licences.ToString(),
                c.IsBlocked ? "BLOCKED" : Rules.Tier(c).ToString(), session.Db.RentalsOf(c.Id).Count.ToString());
        }
        table.Print("No customers found.");
    }
}
