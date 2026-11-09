using vrs.Tools;

namespace vrs.tests;

internal static class TestData
{
    public static readonly DateOnly Today = new(2026, 6, 1);

    public static Car Car(string reg = "TEST 001", decimal rate = 40m, bool premium = false, FuelType fuel = FuelType.Petrol) =>
        new Car(reg, "Ford", "Focus", 2022, fuel, rate, seats: 5, isPremium: premium, odometer: 10_000);

    public static Motorbike Bike(string reg = "BIKE 01") =>
        new Motorbike(reg, "Honda", "CB500", 2022, FuelType.Petrol, 30m, engineCc: 500);

    public static Van Van(string reg = "VAN 01", decimal volume = 6m) =>
        new Van(reg, "Ford", "Transit", 2021, FuelType.Diesel, 55m, cargoVolumeM3: volume);

    public static Customer Customer(int age = 40, LicenceClass licences = LicenceClass.B, int points = 0) =>
        new Customer(1, "Test Person", "test@example.com", Today.AddYears(-age).AddDays(-10), licences, points);
    
    public static Database DemoDatabase()
    {
        var db = new Database();
        DemoData.Fill(db, Today);
        return db;
    }
    
    // <summary>A service over an empty database, with a clock the test controls.</summary>
    public class World
    {
        public Database Db { get; } = new();
        public Clock Clock { get; } = new(Today);
        public RentalService Service { get; }
        public Reports Reports { get; }

        public World(Pricing? pricing = null)
        {
            Service = new RentalService(Db, pricing ?? new Pricing(), Clock);
            Reports = new Reports(Db, Clock);
        }

        public Customer AddCustomer(string name = "Joe Doe", int age = 40, LicenceClass licences = LicenceClass.A | LicenceClass.B | LicenceClass.C1) =>
            Service.RegisterCustomer(name, $"{name.Replace(' ', '.').ToLowerInvariant()}@example.com", Today.AddYears(-age).AddDays(-10), licences);

        public Vehicle AddCar(string reg = "TEST 001", decimal rate = 40m) => Service.AddVehicle(Car(reg, rate));

        public static DateRange Days(int startOffset, int days) => DateRange.FromDays(Today.AddDays(startOffset), days);
    }
}
