using vrs.Schema;

namespace vrs.Logic;

/// <summary>
/// Facts worked out from the data with constraints applied.
/// </summary>
public static class Rules
{
    /// <summary>Youngest age allowed to rent.</summary>
    public const int MinimumAge = 21;
    /// <summary>Drivers under this age count as young drivers.</summary>
    public const int YoungDriverAge = 25;
    /// <summary>Loyalty points needed for Silver.</summary>
    private const int SilverPoints = 500;
    /// <summary>Loyalty points needed for Gold.</summary>
    private const int GoldPoints = 1500;
    /// <summary>Longest single booking, in days.</summary>
    public const int MaxRentalDays = 90;
    /// <summary>How many days ahead a booking may start.</summary>
    public const int MaxDaysInAdvance = 365;
    /// <summary>Vans with more cargo space than this (m^3) also need a C1 licence.</summary>
    public const decimal LargeVanM3 = 15m;

    // vehicles //

    /// <summary>"Car", "Motorbike" or "Van".</summary>
    public static string Category(Vehicle v) => v.GetType().Name;

    /// <summary>e.g. "2020 Toyota Corolla".</summary>
    public static string DisplayName(Vehicle v) => $"{v.Year} {v.Make} {v.Model}";

    /// <summary>Licences needed to drive the vehicle: A for motorbikes, B for cars and vans, plus C1 for large vans.</summary>
    public static LicenceClass RequiredLicence(Vehicle v)
    {
        return v switch
        {
            Motorbike => LicenceClass.A,
            Van { CargoVolumeM3: > LargeVanM3 } => LicenceClass.B | LicenceClass.C1,
            _ => LicenceClass.B
        };
    }

    /// <summary>Basic insurance charged per day.</summary>
    public static decimal InsurancePerDay(Vehicle v)
    {
        return v switch
        {
            Car car => car.IsPremium ? 22m : 12m,
            Motorbike bike => bike.EngineCc > 600 ? 14m : 8m,
            Van van => van.CargoVolumeM3 > LargeVanM3 ? 25m : 16m,
            _ => throw new NotSupportedException(v.GetType().Name)
        };
    }

    /// <summary>Premium cars cost 35% more per day.</summary>
    public static decimal RateMultiplier(Vehicle v) => v is Car { IsPremium: true } ? 1.35m : 1.0m;

    /// <summary>The daily rate the customer actually sees (before discounts and tax).</summary>
    public static decimal DailyPrice(Vehicle v) => v.DailyRate * RateMultiplier(v);

    /// <summary>Type-specific details, e.g. "5 seats, premium", "650 cc" or "12 m^3 cargo".</summary>
    public static string Details(Vehicle v)
    {
        if (v is Car car) return car.IsPremium ? $"{car.Seats} seats, premium" : $"{car.Seats} seats";
        if (v is Motorbike bike) return $"{bike.EngineCc} cc";
        if (v is Van van) return $"{van.CargoVolumeM3:0.#} m^3 cargo";
        return "";
    }

    // customers //

    /// <summary>Loyalty tier based on the customer points.</summary>
    public static LoyaltyTier Tier(Customer c)
    {
        return c.LoyaltyPoints switch
        {
            >= GoldPoints => LoyaltyTier.Gold,
            >= SilverPoints => LoyaltyTier.Silver,
            _ => LoyaltyTier.Standard
        };
    }

    /// <summary>Age in whole years on the given day.</summary>
    public static int Age(DateOnly dateOfBirth, DateOnly day)
    {
        int age = day.Year - dateOfBirth.Year;
        if (dateOfBirth.AddYears(Math.Max(0, age)) > day) age--; // birthday not reached yet this year
        return age;
    }

    /// <summary>Customer age in whole years on the given day.</summary>
    public static int Age(Customer c, DateOnly day) => Age(c.DateOfBirth, day);

    /// <summary>True when the customer holds every licence the vehicle needs.</summary>
    public static bool IsLicensedFor(Customer c, Vehicle v)
    {
        LicenceClass needed = RequiredLicence(v);
        return (c.Licences & needed) == needed;
    }

    // rentals //

    /// <summary>Booked or Active rentals still hold the vehicle.</summary>
    public static bool IsOpen(Rental r) => r.State is RentalState.Booked or RentalState.Active;

    /// <summary>Picked up and not back by the planned return date.</summary>
    public static bool IsOverdue(Rental r, DateOnly today) => r.State == RentalState.Active && today > r.Period.End;
}
