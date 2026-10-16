namespace vrs.tests;

public class PricingTests
{
    private readonly Pricing _engine = new();

    private static decimal Cents(double value) => Math.Round((decimal)value, 2);

    private PriceQuote Quote(Vehicle vehicle, Customer customer, int days, RentalExtras extras = RentalExtras.None) =>
        _engine.Quote(vehicle, customer, DateRange.FromDays(TestData.Today, days), extras);

    [Fact]
    public void Basic_three_day_rental()
    {
        PriceQuote q = Quote(TestData.Car(), TestData.Customer(), 3);
        Assert.Equal(3, q.Days);
        Assert.Equal(156m, q.Subtotal);
        Assert.Equal(31.20m, q.Tax);
        Assert.Equal(187.20m, q.Total);
        Assert.Equal(q.Subtotal, q.Lines.Sum(l => l.Amount));
    }

    [Theory]
    [InlineData(24, 208.80)]
    [InlineData(25, 187.20)]
    public void Young_driver_surcharge_applies_under_25(int age, double expected) =>
        Assert.Equal(Cents(expected), Quote(TestData.Car(), TestData.Customer(age), 3).Total);

    [Theory]
    [InlineData(6, 374.40)]
    [InlineData(7, 403.20)]
    [InlineData(27, 1555.20)]
    [InlineData(28, 1411.20)]
    public void Long_rentals_get_tiered_discounts(int days, double expected) =>
        Assert.Equal(Cents(expected), Quote(TestData.Car(), TestData.Customer(), days).Total);

    [Fact]
    public void Electric_vehicles_get_eco_discount() =>
        Assert.Equal(180m, Quote(TestData.Car(fuel: FuelType.Electric), TestData.Customer(), 3).Total);

    [Fact]
    public void Premium_cars_use_multiplier_and_higher_insurance() =>
        Assert.Equal(273.60m, Quote(TestData.Car(premium: true), TestData.Customer(), 3).Total);

    [Theory]
    [InlineData(500, 180.00)]
    [InlineData(1500, 172.80)]
    public void Loyalty_tiers_get_discounts(int points, double expected) =>
        Assert.Equal(Cents(expected), Quote(TestData.Car(), TestData.Customer(points: points), 3).Total);

    [Fact]
    public void Extras_are_charged_per_day()
    {
        PriceQuote q = Quote(TestData.Car(), TestData.Customer(), 3, RentalExtras.Gps | RentalExtras.ChildSeat);
        Assert.Equal(219.60m, q.Total);
        Assert.Contains(q.Lines, l => l.Description.StartsWith("GPS"));
        Assert.Contains(q.Lines, l => l.Description.StartsWith("Child seat"));
        Assert.DoesNotContain(q.Lines, l => l.Description.StartsWith("Additional"));
    }

    [Fact]
    public void Discounts_stack_and_appear_as_negative_lines()
    {
        PriceQuote q = Quote(TestData.Car(fuel: FuelType.Electric), TestData.Customer(points: 2000), 7);
        Assert.Equal(3, q.Lines.Count(l => l.Amount < 0)); // weekly + eco + gold
    }

    [Fact]
    public void Tax_rate_is_configurable()
    {
        Pricing engine = new() { TaxRate = 0m };
        PriceQuote q = engine.Quote(TestData.Car(), TestData.Customer(), DateRange.FromDays(TestData.Today, 3), RentalExtras.None);
        Assert.Equal(0m, q.Tax);
        Assert.Equal(156m, q.Total);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(-1, 0)]
    [InlineData(1, 72)]
    [InlineData(2, 144)]
    public void Late_fee_is_150_percent_of_rate_plus_tax(int lateDays, double expected) =>
        Assert.Equal(Cents(expected), _engine.LateFee(TestData.Car(), lateDays));

    [Theory]
    [InlineData(3, 750, 0, 0)]
    [InlineData(3, 1000, 250, 75)]
    [InlineData(1, 300, 50, 15)]
    public void Mileage_over_allowance_is_charged(int days, int km, int excess, double fee)
    {
        (int excessKm, decimal charged) = _engine.MileageFee(days, km);
        Assert.Equal(excess, excessKm);
        Assert.Equal(Cents(fee), charged);
    }

    [Theory]
    [InlineData(5, 0)]
    [InlineData(2, 0)]
    [InlineData(1, 62.40)]
    [InlineData(0, 62.40)]
    public void Cancellation_fee_applies_close_to_start(int daysAhead, double expected)
    {
        DateOnly start = TestData.Today.AddDays(daysAhead);
        Rental rental = new(1, "X", 1, DateRange.FromDays(start, 3), RentalExtras.None, 
            Quote(TestData.Car(), TestData.Customer(), 3), default);
        Assert.Equal(Cents(expected), _engine.CancellationFee(rental, TestData.Today));
    }
}
