using vrs.Interface;
using vrs.Logic;
using vrs.Schema;
using vrs.Storage;
// ReSharper disable SuggestVarOrType_Elsewhere

namespace vrs.Screens;

/// <summary>Everything the screens share, plus the "pick a customer / vehicle / rental" prompts.</summary>
public class Session(RentalService rentals, Reports reports, SaveFile file, string password)
{
    /// <summary>Makes every change to the data.</summary>
    public RentalService Rentals { get; } = rentals;
    /// <summary>Works out the report figures.</summary>
    public Reports Reports { get; } = reports;
    /// <summary>The encrypted data file.</summary>
    public SaveFile File { get; } = file;
    /// <summary>The master password, used to re-open the file for checks.</summary>
    public string Password { get; set; } = password;

    /// <summary>The data, for reading.</summary>
    public Database Db => Rentals.Db;
    /// <summary>Today's date from the clock.</summary>
    public DateOnly Today => Rentals.Clock.Today;

    /// <summary>Asks for a customer by id, or by part of a name or email.</summary>
    public Customer PickCustomer(string label = "Customer (id, name or email)")
    {
        while (true)
        {
            string text = Input.Text(label);
            if (int.TryParse(text, out int id) && Db.Customers.TryGetValue(id, out Customer? byId))
                return byId;

            List<Customer> matches = Rentals.SearchCustomers(text);
            switch (matches.Count)
            {
                case 1:
                    LineInterface.Info($"Selected {matches[0]}");
                    return matches[0];
                case > 1:
                    return Input.Choose("Which one", matches, c => $"{c}  <{c.Email}>");
                default:
                    LineInterface.Error($"No customer matches '{text}'.");
                    break;
            }
        }
    }

    /// <summary>Asks for a vehicle by registration, or searches make and model.</summary>
    public Vehicle PickVehicle(string label = "Vehicle (registration or make/model)")
    {
        while (true)
        {
            string text = Input.Text(label);
            if (Db.Vehicles.TryGetValue(text.Trim(), out Vehicle? exact))
                return exact;

            List<Vehicle> matches = Rentals.SearchVehicles(new VehicleFilter { Text = text, IncludeRetired = true });
            switch (matches.Count)
            {
                case 1:
                    LineInterface.Info($"Selected {matches[0]}");
                    return matches[0];
                case > 1:
                    return Input.Choose("Which one", matches, v => $"{v.Registration,-10} {Rules.DisplayName(v)}");
                default:
                    LineInterface.Error($"No vehicle matches '{text}'.");
                    break;
            }
        }
    }

    /// <summary>Lists the rentals with the given state and lets the user pick one.</summary>
    public Rental PickRental(string label, RentalState state)
    {
        List<Rental> candidates = Rentals.ListRentals(state);
        return candidates.Count == 0 
            ? throw new Error($"There are no {state.ToString().ToLowerInvariant()} rentals.") 
            : Input.Choose(label, candidates, Describe);
    }

    /// <summary>One line for a rental: id, vehicle, customer, period and an overdue flag.</summary>
    private string Describe(Rental r)
    {
        string name = Db.GetCustomer(r.CustomerId).FullName;
        string overdue = Rules.IsOverdue(r, Today) ? "  OVERDUE" : "";
        return $"#{r.Id,-4} {r.VehicleRegistration,-10} {name,-18} {r.Period}{overdue}";
    }

    /// <summary>Row colour used by every rental list.</summary>
    public static ConsoleColor? RentalColor(Rental r, DateOnly today)
    {
        if (Rules.IsOverdue(r, today)) return ConsoleColor.Red;
        return r.State switch
        {
            RentalState.Active => ConsoleColor.Cyan,
            RentalState.Booked => ConsoleColor.White,
            RentalState.Cancelled => LineInterface.MutedColor,
            _ => null
        };
    }
}
