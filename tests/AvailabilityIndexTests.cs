// ReSharper disable SuggestVarOrType_Elsewhere
namespace vrs.tests;

public class AvailabilityIndexTests
{
    private static int _nextId = 1;

    private static Rental Booking(string reg, int startOffset, int days) =>
        new(_nextId++, reg, 1, DateRange.FromDays(TestData.Today.AddDays(startOffset), days),
                   RentalExtras.None, new PriceQuote(days, new List<PriceLine>(), 0, 0, 0), default);

    [Fact]
    public void Detects_overlap_and_allows_back_to_back()
    {
        AvailabilityIndex index = new();
        Rental existing = Booking("A", 5, 3); // days 5,6,7
        index.Add(existing);

        Assert.Same(existing, index.FindConflict("A", DateRange.FromDays(TestData.Today.AddDays(6), 1), TestData.Today));
        Assert.Same(existing, index.FindConflict("A", DateRange.FromDays(TestData.Today.AddDays(3), 10), TestData.Today));
        Assert.Null(index.FindConflict("A", DateRange.FromDays(TestData.Today.AddDays(2), 3), TestData.Today)); // ends on 5
        Assert.Null(index.FindConflict("A", DateRange.FromDays(TestData.Today.AddDays(8), 3), TestData.Today)); // starts on 8
        Assert.Null(index.FindConflict("B", existing.Period, TestData.Today)); // other vehicle
    }

    [Fact]
    public void Registration_lookup_is_case_insensitive()
    {
        AvailabilityIndex index = new();
        index.Add(Booking("AB12 CDE", 0, 2));
        Assert.NotNull(index.FindConflict("ab12 cde", DateRange.FromDays(TestData.Today, 1), TestData.Today));
    }

    [Fact]
    public void Removed_rentals_no_longer_block()
    {
        AvailabilityIndex index = new();
        Rental r = Booking("A", 0, 3);
        index.Add(r);
        index.Remove(r);
        Assert.Null(index.FindConflict("A", r.Period, TestData.Today));
    }

    [Fact]
    public void Open_rentals_are_kept_sorted_by_start()
    {
        AvailabilityIndex index = new();
        foreach (int start in new[] { 20, 0, 10, 5, 15 })
            index.Add(Booking("A", start, 2));
        List<DateOnly> starts = index.OpenRentals("A").Select(r => r.Period.Start).ToList();
        Assert.Equal(starts.Order(), starts);
    }
    
    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(42)]
    public void Matches_naive_scan_on_random_data(int seed)
    {
        Random random = new(seed);
        AvailabilityIndex index = new();
        var all = new List<Rental>();
        string[] vehicles = ["A", "B", "C", "D"];

        foreach (string v in vehicles)
        {
            int cursor = random.Next(0, 5);
            for (int i = 0; i < 60; i++)
            {
                Rental r = Booking(v, cursor, random.Next(1, 6));
                all.Add(r);
                index.Add(r);
                cursor = r.Period.End.DayNumber - TestData.Today.DayNumber + random.Next(0, 4);
            }
        }

        for (int q = 0; q < 2000; q++)
        {
            string v = vehicles[random.Next(vehicles.Length)];
            DateRange range = DateRange.FromDays(TestData.Today.AddDays(random.Next(0, 400)), random.Next(1, 10));
            bool naive = all.Any(r => r.VehicleRegistration == v && r.Period.Overlaps(range));
            bool indexed = index.FindConflict(v, range, TestData.Today) is not null;
            Assert.Equal(naive, indexed);
        }
    }
}
