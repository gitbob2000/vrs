using System.Text.RegularExpressions;

namespace vrs.Schema;

/// <summary>
/// Data shared by every vehicle.
/// </summary>
public abstract class Vehicle(
    string registration,
    string make,
    string model,
    int year,
    FuelType fuel,
    decimal dailyRate,
    int odometer)
{
    /// <summary>Earliest model year accepted.</summary>
    public const int OldestYear = 1990;
    /// <summary>Lowest allowed daily rate.</summary>
    private const decimal MinRate = 1m;
    /// <summary>Highest allowed daily rate.</summary>
    private const decimal MaxRate = 10_000m;

    /// <summary>Unique key, stored in upper case.</summary>
    public string Registration { get; } = CleanRegistration(registration);
    /// <summary>Manufacturer</summary>
    public string Make { get; } = Check.Text(make, "Make", 48);
    /// <summary>Model name</summary>
    public string Model { get; } = Check.Text(model, "Model", 48);
    /// <summary>Model year.</summary>
    public int Year { get; } = Check.Range(year, OldestYear, DateTime.UtcNow.Year + 1, "Year");
    /// <summary>Fuel the vehicle takes.</summary>
    public FuelType Fuel { get; } = fuel;
    /// <summary>Price charged per day of rental.</summary>
    public decimal DailyRate { get; set; } = CheckRate(dailyRate);
    /// <summary>Current mileage reading.</summary>
    public int Odometer { get; set; } = Check.Range(odometer, 0, 5_000_000, "Odometer");
    /// <summary>Whether the vehicle is in service, in maintenance or retired.</summary>
    public VehicleState State { get; set; } = VehicleState.InService;

    /// <summary>
    /// Short one-line description.
    /// </summary>
    public override string ToString() => $"{Registration} {Year} {Make} {Model} ({GetType().Name})";

    /// <summary>
    /// Checks a daily rate is between MinRate and MaxRate.
    /// </summary>
    public static decimal CheckRate(decimal rate) => Check.Range(rate, MinRate, MaxRate, "Daily rate");

    /// <summary>
    /// " ab12 cde " -> "AB12 CDE". Letters, digits, spaces and hyphens, 2-12 characters.
    /// </summary>
    public static string CleanRegistration(string? value)
    {
        string reg = Check.Text(value, "Registration", 12).ToUpperInvariant();
#pragma warning disable SYSLIB1045
        return !Regex.IsMatch(reg, @"^[A-Z0-9][A-Z0-9 \-]{0,10}[A-Z0-9]$") 
#pragma warning restore SYSLIB1045
            ? throw new Error("Registration may contain only letters, digits, spaces and hyphens (2-12 characters).") 
            : reg;
    }
}

/// <summary>
/// A car. Needs a category B licence.
/// </summary>
public class Car(
    string registration,
    string make,
    string model,
    int year,
    FuelType fuel,
    decimal dailyRate,
    int seats,
    bool isPremium = false,
    int odometer = 0) 
    : Vehicle(registration, make, model, year, fuel, dailyRate, odometer)
{
    /// <summary>Number of seats (2-9).</summary>
    public int Seats { get; } = Check.Range(seats, 2, 9, "Seats");
    /// <summary>True for premium models.</summary>
    public bool IsPremium { get; } = isPremium;
}

/// <summary>
/// A motorbike. Needs a category A licence.
/// </summary>
public class Motorbike(
    string registration,
    string make,
    string model,
    int year,
    FuelType fuel,
    decimal dailyRate,
    int engineCc,
    int odometer = 0)
    : Vehicle(registration, make, model, year, fuel, dailyRate, odometer)
{
    /// <summary>Engine size in cc (50-2500).</summary>
    public int EngineCc { get; } = Check.Range(engineCc, 50, 2500, "Engine size (cc)");
}

/// <summary>
/// A van. Needs a category B licence, plus C1 for large vans.
/// </summary>
public class Van(
    string registration,
    string make,
    string model,
    int year,
    FuelType fuel,
    decimal dailyRate,
    decimal cargoVolumeM3,
    int odometer = 0)
    : Vehicle(registration, make, model, year, fuel, dailyRate, odometer)
{
    /// <summary>Cargo space in cubic metres (1-40).</summary>
    public decimal CargoVolumeM3 { get; } = Check.Range(cargoVolumeM3, 1m, 40m, "Cargo volume (m^3)");
}
