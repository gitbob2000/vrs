using vrs.Schema;

namespace vrs.Logic;

/// <summary>
/// All data, held in memory. Vehicles, customers and rentals are kept in dictionaries for quick
/// lookup by key.
/// </summary>
public class Database
{
    /// <summary>
    /// Limit audit entries.
    /// </summary>
    private const int MaxAuditEntries = 1000;
    /// <summary>
    /// Vehicles keyed by registration.
    /// </summary>
    public Dictionary<string, Vehicle> Vehicles { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Customers keyed by their id.
    /// </summary>
    public Dictionary<int, Customer> Customers { get; } = new();

    /// <summary>
    /// Rentals keyed by their id.
    /// </summary>
    public Dictionary<int, Rental> Rentals { get; } = new();

    /// <summary>
    /// The audit log, in the order entries were added.
    /// </summary>
    public List<AuditEntry> Audit { get; } = new();

    /// <summary>
    /// The id to give the next new customer.
    /// </summary>
    public int NextCustomerId { get; set; } = 1;

    /// <summary>
    /// The id to give the next new rental.
    /// </summary>
    public int NextRentalId { get; set; } = 1;
    
    /// <summary>
    /// Open rentals by vehicle, for quick clash checks. Kept in sync with AddRental.
    /// </summary>
    public AvailabilityIndex Availability { get; } = new();
    /// <summary>
    /// Index of rentals by customer id, kept in sync with AddRental.
    /// </summary>
    private readonly Dictionary<int, List<Rental>> _rentalsByCustomer = new();

    /// <summary>
    /// Finds a vehicle by registration (trimmed, case-insensitive).
    /// </summary>
    public Vehicle GetVehicle(string registration)
    {
        return Vehicles.TryGetValue(registration.Trim(), out Vehicle? vehicle)
            ? vehicle
            : throw new Error($"Vehicle '{registration}' was not found.");
    }

    /// <summary>
    /// Finds a customer by id.
    /// </summary>
    public Customer GetCustomer(int id)
    {
        return Customers.TryGetValue(id, out Customer? customer)
            ? customer
            : throw new Error($"Customer '{id}' was not found.");
    }

    /// <summary>
    /// Finds a rental by id.
    /// </summary>
    public Rental GetRental(int id)
    {
        return Rentals.TryGetValue(id, out Rental? rental)
            ? rental
            : throw new Error($"Rental '{id}' was not found.");
    }

    /// <summary>
    /// Gets every rental made by a customer.
    /// </summary>
    public List<Rental> RentalsOf(int customerId) =>
        _rentalsByCustomer.TryGetValue(customerId, out var list) ? list : [];

    /// <summary>
    /// Adds a vehicle.
    /// </summary>
    public void AddVehicle(Vehicle vehicle)
    {
        if (!Vehicles.TryAdd(vehicle.Registration, vehicle))
            throw new Error($"Vehicle '{vehicle.Registration}' already exists.");
    }

    /// <summary>
    /// Adds a customer.
    /// </summary>
    public void AddCustomer(Customer customer)
    {
        if (!Customers.TryAdd(customer.Id, customer))
            throw new Error($"Customer '{customer.Id}' already exists.");
    }

    /// <summary>
    /// Adds a rental and records it against its customer.
    /// </summary>
    public void AddRental(Rental rental)
    {
        if (!Rentals.TryAdd(rental.Id, rental))
            throw new Error($"Rental '{rental.Id}' already exists.");

        if (!_rentalsByCustomer.TryGetValue(rental.CustomerId, out var list))
        {
            list = [];
            _rentalsByCustomer[rental.CustomerId] = list;
        }
        list.Add(rental);
        
        if (Rules.IsOpen(rental))
            Availability.Add(rental);
    }

    /// <summary>
    /// Appends an entry to the audit log.
    /// </summary>
    public void Log(DateTimeOffset at, string action, string details)
    {
        Audit.Add(new AuditEntry(at, action, details));
        if (Audit.Count > MaxAuditEntries)
            Audit.RemoveRange(0, Audit.Count - MaxAuditEntries);
    }

    /// <summary>
    /// Builds a database from loaded records. The next ids are raised, if needed, to be
    /// above every id already in use.
    /// </summary>
    public static Database Build(
        List<Vehicle> vehicles,
        List<Customer> customers,
        List<Rental> rentals,
        List<AuditEntry> audit,
        int nextCustomerId,
        int nextRentalId)
    {
        Database db = new();
        foreach (Vehicle v in vehicles) db.AddVehicle(v);
        foreach (Customer c in customers) db.AddCustomer(c);
        foreach (Rental r in rentals)
        {
            if (!db.Vehicles.ContainsKey(r.VehicleRegistration) || !db.Customers.ContainsKey(r.CustomerId))
                throw new InvalidDataException($"Rental #{r.Id} points to a vehicle or customer that does not exist.");
            db.AddRental(r);
        }
        db.Audit.AddRange(audit);

        db.NextCustomerId = nextCustomerId;
        db.NextRentalId = nextRentalId;
        foreach (Customer c in customers) db.NextCustomerId = Math.Max(db.NextCustomerId, c.Id + 1);
        foreach (Rental r in rentals) db.NextRentalId = Math.Max(db.NextRentalId, r.Id + 1);
        return db;
    }
}
