using vrs.Schema;
// ReSharper disable LoopCanBeConvertedToQuery
// ReSharper disable ForeachCanBeConvertedToQueryUsingAnotherGetEnumerator

namespace vrs.Logic;

/// <summary>
/// Every money rule in one place; the tariff numbers, and the method that turns them into quotes.
/// </summary>
public class Pricing
{
    /// <summary>Tax added on top of the subtotal.</summary>
    public decimal TaxRate = 0.20m;
    /// <summary>Extra charge for drivers under Rules.YoungDriverAge.</summary>
    private const decimal YoungDriverSurcharge = 0.15m;
    /// <summary>Discount for rentals of 7 days or more.</summary>
    private const decimal WeeklyDiscount = 0.10m;
    /// <summary>Discount for rentals of 28 days or more (replaces the weekly discount).</summary>
    private const decimal MonthlyDiscount = 0.25m;
    /// <summary>Discount for electric vehicles.</summary>
    private const decimal EcoDiscount = 0.05m;
    /// <summary>Discount for Silver loyalty members.</summary>
    private const decimal SilverDiscount = 0.05m;
    /// <summary>Discount for Gold loyalty members.</summary>
    private const decimal GoldDiscount = 0.10m;

    /// <summary>Daily price of the GPS extra.</summary>
    private const decimal GpsPerDay = 5m;
    /// <summary>Daily price of the child seat extra.</summary>
    private const decimal ChildSeatPerDay = 4m;
    /// <summary>Daily price of the additional driver extra.</summary>
    private const decimal AdditionalDriverPerDay = 9m;
    /// <summary>Daily price of the full insurance extra.</summary>
    private const decimal FullInsurancePerDay = 15m;

    /// <summary>Each late day costs this times the daily price (1.5 = 150%).</summary>
    private const decimal LateFeeMultiplier = 1.5m;
    /// <summary>Kilometres included free for each rental day.</summary>
    private const int FreeKmPerDay = 250;
    /// <summary>Charge for each kilometre over the free allowance.</summary>
    private const decimal ExcessPerKm = 0.25m;
    /// <summary>Cancelling at least this many days before the start is free.</summary>
    private const int FreeCancellationDays = 2;

    /// <summary>
    /// Builds an itemised quote: rental, insurance and extras, then surcharges and discounts, then tax.
    /// </summary>
    public PriceQuote Quote(Vehicle vehicle, Customer customer, DateRange period, RentalExtras extras)
    {
        int days = period.Days;
        var lines = new List<PriceLine>();

        decimal dailyPrice = Rules.DailyPrice(vehicle);
        decimal rental = Money(dailyPrice * days);
        decimal insurance = Rules.InsurancePerDay(vehicle);
        lines.Add(new PriceLine($"Rental {days} day(s) * {dailyPrice:N2}", rental));
        lines.Add(new PriceLine($"Basic insurance {days} day(s) * {insurance:N2}", Money(insurance * days)));

        foreach (RentalExtras extra in new[] { RentalExtras.Gps, RentalExtras.ChildSeat, RentalExtras.AdditionalDriver, RentalExtras.FullInsurance })
        {
            if ((extras & extra) != 0)
                lines.Add(new PriceLine($"{Describe(extra)} {days} day(s) * {ExtraPerDay(extra):N2}", Money(ExtraPerDay(extra) * days)));
        }

        // Surcharges and discounts apply to the rental charge only, not to insurance or extras.
        if (Rules.Age(customer, period.Start) < Rules.YoungDriverAge)
            lines.Add(new PriceLine($"Young driver surcharge ({Percent(YoungDriverSurcharge)})", Money(rental * YoungDriverSurcharge)));

        decimal durationDiscount = days >= 28 ? MonthlyDiscount : days >= 7 ? WeeklyDiscount : 0m;
        if (durationDiscount > 0)
            lines.Add(new PriceLine($"Long rental discount ({Percent(durationDiscount)})", -Money(rental * durationDiscount)));

        if (vehicle.Fuel == FuelType.Electric)
            lines.Add(new PriceLine($"Eco discount ({Percent(EcoDiscount)})", -Money(rental * EcoDiscount)));

        LoyaltyTier tier = Rules.Tier(customer);
        decimal loyalty = tier switch
        {
            LoyaltyTier.Gold => GoldDiscount,
            LoyaltyTier.Silver => SilverDiscount,
            _ => 0m
        };
        if (loyalty > 0)
            lines.Add(new PriceLine($"{tier} member discount ({Percent(loyalty)})", -Money(rental * loyalty)));

        decimal subtotal = 0;
        foreach (PriceLine line in lines) subtotal += line.Amount;
        decimal tax = Money(subtotal * TaxRate);
        return new PriceQuote(days, lines, subtotal, tax, subtotal + tax);
    }

    /// <summary>Fee for returning late; LateFeeMultiplier times the daily price per late day, plus tax.</summary>
    public decimal LateFee(Vehicle vehicle, int lateDays)
    {
        return lateDays <= 0 
            ? 0m 
            : Money(Rules.DailyPrice(vehicle) * LateFeeMultiplier * lateDays * (1 + TaxRate));
    }

    /// <summary>Kilometres over the free allowance (FreeKmPerDay per day), and what they cost with tax.</summary>
    public (int ExcessKm, decimal Fee) MileageFee(int days, int distanceKm)
    {
        int excess = Math.Max(0, distanceKm - FreeKmPerDay * Math.Max(1, days));
        return (excess, Money(excess * ExcessPerKm * (1 + TaxRate)));
    }

    /// <summary>Free if cancelled FreeCancellationDays or more before the start; otherwise one day's share of the total.</summary>
    public static decimal CancellationFee(Rental rental, DateOnly today)
    {
        int daysUntilStart = rental.Period.Start.DayNumber - today.DayNumber;
        return daysUntilStart >= FreeCancellationDays 
            ? 0m 
            : Money(rental.Quote.Total / Math.Max(1, rental.Quote.Days));
    }

    /// <summary>Daily price of one extra, or 0 if unknown.</summary>
    private static decimal ExtraPerDay(RentalExtras extra)
    {
        return extra switch
        {
            RentalExtras.Gps => GpsPerDay,
            RentalExtras.ChildSeat => ChildSeatPerDay,
            RentalExtras.AdditionalDriver => AdditionalDriverPerDay,
            RentalExtras.FullInsurance => FullInsurancePerDay,
            _ => 0m
        };
    }

    /// <summary>Readable name of one extra, e.g. "Child seat".</summary>
    private static string Describe(RentalExtras extra)
    {
        return extra switch
        {
            RentalExtras.Gps => "GPS navigation",
            RentalExtras.ChildSeat => "Child seat",
            RentalExtras.AdditionalDriver => "Additional driver",
            RentalExtras.FullInsurance => "Full insurance (zero excess)",
            _ => extra.ToString()
        };
    }

    /// <summary>0.15 -> "15%".</summary>
    private static string Percent(decimal fraction) => $"{fraction * 100:0.#}%";

    /// <summary>Rounds to pennies, halves away from zero.</summary>
    private static decimal Money(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
}
