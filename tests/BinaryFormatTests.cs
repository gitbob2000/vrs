using vrs.Storage;

namespace vrs.tests;

public class BinaryFormatTests
{
    [Fact]
    public void Read_then_write_gives_identical_bytes()
    {
        // If any field were dropped or read in the wrong order, the second write would differ.
        byte[] first = BinaryFormat.Write(TestData.DemoDatabase());
        byte[] second = BinaryFormat.Write(BinaryFormat.Read(first));
        Assert.Equal(first, second);
    }

    [Fact]
    public void Every_field_survives_a_round_trip()
    {
        Database original = TestData.DemoDatabase();
        Database loaded = BinaryFormat.Read(BinaryFormat.Write(original));

        Van van = Assert.IsType<Van>(loaded.Vehicles["VN22 LUT"]);
        Assert.Equal(19.5m, van.CargoVolumeM3);
        Assert.Equal(VehicleState.InMaintenance, loaded.Vehicles["VW22 GLF"].State);
        Assert.True(Assert.IsType<Car>(loaded.Vehicles["EV23 TSL"]).IsPremium);

        foreach (Rental a in original.Rentals.Values)
        {
            Rental b = loaded.Rentals[a.Id];
            Assert.Equal((a.VehicleRegistration, a.CustomerId, a.Period, a.Extras, a.State), (b.VehicleRegistration, b.CustomerId, b.Period, b.Extras, b.State));
            Assert.Equal((a.PickedUpOn, a.ReturnedOn, a.StartOdometer, a.EndOdometer, a.AmountCharged), (b.PickedUpOn, b.ReturnedOn, b.StartOdometer, b.EndOdometer, b.AmountCharged));
            Assert.Equal(a.BookedAt, b.BookedAt);
            Assert.Equal(a.Quote.Lines, b.Quote.Lines);
            Assert.Equal((a.Quote.Subtotal, a.Quote.Tax, a.Quote.Total), (b.Quote.Subtotal, b.Quote.Tax, b.Quote.Total));
        }
        Assert.Equal(original.Customers.Values.Select(c => (c.Id, c.FullName, c.Email, c.DateOfBirth, c.Licences, c.LoyaltyPoints, c.IsBlocked)),
                     loaded.Customers.Values.Select(c => (c.Id, c.FullName, c.Email, c.DateOfBirth, c.Licences, c.LoyaltyPoints, c.IsBlocked)));
        Assert.Equal(original.Audit, loaded.Audit);
        Assert.Equal(original.RentalsOf(1).Count, loaded.RentalsOf(1).Count);  // indexes rebuilt
    }

    [Fact]
    public void Empty_database_round_trips()
    {
        Database loaded = BinaryFormat.Read(BinaryFormat.Write(new Database()));
        Assert.Empty(loaded.Vehicles);
        Assert.Equal(1, loaded.NextRentalId);
    }

    [Fact]
    public void Truncated_or_padded_data_is_rejected()
    {
        byte[] bytes = BinaryFormat.Write(TestData.DemoDatabase());
        Assert.Throws<InvalidDataException>(() => BinaryFormat.Read(bytes[..^1]));
        Assert.Throws<InvalidDataException>(() => BinaryFormat.Read([.. bytes, 0]));
    }

    [Fact]
    public void Unknown_vehicle_type_is_rejected()
    {
        Database db = new();
        db.AddVehicle(TestData.Car());
        byte[] bytes = BinaryFormat.Write(db);
        bytes[4] = 99; // the type byte, right after the vehicle count
        Assert.Throws<InvalidDataException>(() => BinaryFormat.Read(bytes));
    }

    [Fact]
    public void Constraints_are_checked_on_load()
    {
        // A negative daily rate cannot be created in code, so patch one into the bytes.
        Database db = new();
        db.AddVehicle(TestData.Car(rate: 40m));
        byte[] bytes = BinaryFormat.Write(db);
        int at = IndexOf(bytes, decimal.GetBits(40m).SelectMany(BitConverter.GetBytes).ToArray());
        bytes[at + 15] = 0x80; // the decimal's sign bit
        Assert.Throws<Error>(() => BinaryFormat.Read(bytes));
    }

    [Fact]
    public void Rental_pointing_at_missing_vehicle_is_rejected()
    {
        Database db = TestData.DemoDatabase();
        db.Vehicles.Remove("AB21 CDE");
        Assert.Throws<InvalidDataException>(() => BinaryFormat.Read(BinaryFormat.Write(db)));
    }

    [Fact]
    public void Id_counters_never_reuse_existing_ids()
    {
        Database db = TestData.DemoDatabase();
        db.NextRentalId = 1;
        db.NextCustomerId = 1;
        Database loaded = BinaryFormat.Read(BinaryFormat.Write(db));
        Assert.True(loaded.NextRentalId > db.Rentals.Keys.Max());
        Assert.True(loaded.NextCustomerId > db.Customers.Keys.Max());
    }

    private static int IndexOf(byte[] haystack, byte[] needle)
    {
        for (int i = 0; i <= haystack.Length - needle.Length; i++)
            if (haystack.AsSpan(i, needle.Length).SequenceEqual(needle)) return i;
        throw new InvalidOperationException("Pattern not found.");
    }
}
