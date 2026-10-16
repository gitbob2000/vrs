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
}
