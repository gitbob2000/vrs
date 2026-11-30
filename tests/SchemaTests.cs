namespace vrs.tests;

public class DateRangeTests
{
    private static DateRange R(int start, int end) => new(TestData.Today.AddDays(start), TestData.Today.AddDays(end));

    [Theory]
    [InlineData(0, 3, 2, 5, true)]   // partial overlap
    [InlineData(0, 10, 2, 5, true)]  // containment
    [InlineData(2, 5, 0, 10, true)]  // contained
    [InlineData(0, 3, 0, 3, true)]   // identical
    [InlineData(0, 3, 3, 5, false)]  // back-to-back: return day = next pick-up day
    [InlineData(3, 5, 0, 3, false)]  // back-to-back, reversed
    [InlineData(0, 2, 5, 7, false)]  // disjoint
    public void Overlaps_follows_half_open_semantics(int s1, int e1, int s2, int e2, bool expected)
    {
        Assert.Equal(expected, R(s1, e1).Overlaps(R(s2, e2)));
        Assert.Equal(expected, R(s2, e2).Overlaps(R(s1, e1))); // symmetric
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(5, 2)]
    public void End_must_be_after_start(int start, int end) =>
        Assert.Throws<Error>(() => R(start, end));

    [Fact]
    public void Days_and_Contains()
    {
        DateRange range = R(0, 3);
        Assert.Equal(3, range.Days);
        Assert.True(range.Contains(TestData.Today));
        Assert.True(range.Contains(TestData.Today.AddDays(2)));
        Assert.False(range.Contains(TestData.Today.AddDays(3)));
    }
}

public class VehicleTests
{
    [Theory]
    [InlineData(" ab12 cde ", "AB12 CDE")]
    [InlineData("xy-123", "XY-123")]
    public void Registration_is_normalised(string input, string expected) =>
        Assert.Equal(expected, TestData.Car(input).Registration);

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("A")]
    [InlineData("AB@12")]
    [InlineData("-AB12")]
    [InlineData("THIS IS TOO LONG")]
    public void Invalid_registrations_are_rejected(string reg) =>
        Assert.Throws<Error>(() => TestData.Car(reg));

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(20_000)]
    public void Daily_rate_must_be_sensible(decimal rate) =>
        Assert.Throws<Error>(() => TestData.Car(rate: rate));


    [Fact]
    public void Year_outside_range_is_rejected() =>
        Assert.Throws<Error>(() => new Car("OLD 1", "A", "B", 1950, FuelType.Petrol, 10, seats: 4));

    [Fact]
    public void Rules_depend_on_vehicle_type()
    {
        Assert.Equal(LicenceClass.B, Rules.RequiredLicence(TestData.Car()));
        Assert.Equal(LicenceClass.A, Rules.RequiredLicence(TestData.Bike()));
        Assert.Equal(LicenceClass.B, Rules.RequiredLicence(TestData.Van(volume: 15m)));
        Assert.Equal(LicenceClass.B | LicenceClass.C1, Rules.RequiredLicence(TestData.Van(volume: 15.1m)));
        Assert.Equal(1.35m, Rules.RateMultiplier(TestData.Car(premium: true)));
        Assert.True(Rules.InsurancePerDay(TestData.Car(premium: true)) > Rules.InsurancePerDay(TestData.Car()));
    }

}

public class CustomerTests
{
    [Fact]
    public void Age_changes_exactly_on_the_birthday()
    {
        Customer c = new(1, "A", "a@b.co", new DateOnly(2000, 6, 15), LicenceClass.None);
        Assert.Equal(24, Rules.Age(c, new DateOnly(2025, 6, 14)));
        Assert.Equal(25, Rules.Age(c, new DateOnly(2025, 6, 15)));
    }

    [Theory]
    [InlineData(0, LoyaltyTier.Standard)]
    [InlineData(499, LoyaltyTier.Standard)]
    [InlineData(500, LoyaltyTier.Silver)]
    [InlineData(1499, LoyaltyTier.Silver)]
    [InlineData(1500, LoyaltyTier.Gold)]
    public void Tier_follows_points(int points, LoyaltyTier tier) =>
        Assert.Equal(tier, Rules.Tier(TestData.Customer(points: points)));

    [Theory]
    [InlineData("not-an-email")]
    [InlineData("a@b")]
    [InlineData("a b@c.com")]
    [InlineData("")]
    public void Invalid_email_is_rejected(string email) =>
        Assert.Throws<Error>(() => Customer.CleanEmail(email));

    [Fact]
    public void Loyalty_points_cannot_be_negative() =>
        Assert.Throws<Error>(() => TestData.Customer(points: -1));

    [Fact]
    public void Email_is_normalised_to_lower_case()
    {
        Customer c = new(1, "A", "  Mixed.Case@Example.COM ", TestData.Today.AddYears(-30), LicenceClass.B);
        Assert.Equal("mixed.case@example.com", c.Email);
    }

    [Fact]
    public void Licence_check_requires_every_needed_class()
    {
        Customer bOnly = TestData.Customer(licences: LicenceClass.B);
        Assert.True(Rules.IsLicensedFor(bOnly, TestData.Car()));
        Assert.False(Rules.IsLicensedFor(bOnly, TestData.Bike()));
        Assert.False(Rules.IsLicensedFor(bOnly, TestData.Van(volume: 20)));
        Assert.True(Rules.IsLicensedFor(TestData.Customer(licences: LicenceClass.B | LicenceClass.C1), TestData.Van(volume: 20)));
    }
}
