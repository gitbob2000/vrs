using System.Text;
using vrs.Logic;
using vrs.Schema;
// ReSharper disable SuggestVarOrType_Elsewhere

namespace vrs.Storage;

/// <summary>
/// Turns the database into bytes and back; vehicles, customers, rentals and audit entries,
/// each lists after its count, then the next ids.
/// Reading uses the constructors, so every rule is checked again.
/// </summary>
public static class BinaryFormat
{
    /// <summary>The type byte written before each vehicle.</summary>
    private const byte CarTag = 1, MotorbikeTag = 2, VanTag = 3;

    // write //

    /// <summary>Writes the whole database to bytes.</summary>
    public static byte[] Write(Database db)
    {
        MemoryStream stream = new();
        using (BinaryWriter w = new(stream, Encoding.UTF8, leaveOpen: true))
        {
            w.Write(db.Vehicles.Count);
            foreach (Vehicle v in db.Vehicles.Values) WriteVehicle(w, v);

            w.Write(db.Customers.Count);
            foreach (Customer c in db.Customers.Values) WriteCustomer(w, c);

            List<Rental> rentals = db.Rentals.Values.OrderBy(r => r.Id).ToList();
            w.Write(rentals.Count);
            foreach (Rental r in rentals) WriteRental(w, r);

            w.Write(db.Audit.Count);
            foreach (AuditEntry a in db.Audit)
            {
                w.Write(a.At.UtcTicks);
                w.Write(a.Action);
                w.Write(a.Details);
            }

            w.Write(db.NextCustomerId);
            w.Write(db.NextRentalId);
        }
        return stream.ToArray();
    }

    /// <summary>Writes a vehicle: its type byte, shared fields, then its own fields.</summary>
    private static void WriteVehicle(BinaryWriter w, Vehicle v)
    {
        switch (v)
        {
            case Car:
                w.Write(CarTag);
                break;
            case Motorbike:
                w.Write(MotorbikeTag);
                break;
            case Van:
                w.Write(VanTag);
                break;
            default:
                throw new NotSupportedException($"Cannot save vehicle type {v.GetType().Name}.");
        }

        w.Write(v.Registration);
        w.Write(v.Make);
        w.Write(v.Model);
        w.Write(v.Year);
        w.Write((byte)v.Fuel);
        w.Write(v.DailyRate);
        w.Write(v.Odometer);
        w.Write((byte)v.State);

        switch (v)
        {
            case Car car:
                w.Write(car.Seats); w.Write(car.IsPremium);
                break;
            case Motorbike bike:
                w.Write(bike.EngineCc);
                break;
            case Van van:
                w.Write(van.CargoVolumeM3);
                break;
        }
    }

    /// <summary>Writes a customer.</summary>
    private static void WriteCustomer(BinaryWriter w, Customer c)
    {
        w.Write(c.Id);
        w.Write(c.FullName);
        w.Write(c.Email);
        w.Write(c.DateOfBirth.DayNumber);
        w.Write((byte)c.Licences);
        w.Write(c.LoyaltyPoints);
        w.Write(c.IsBlocked);
    }

    /// <summary>Writes a rental with its price quote.</summary>
    private static void WriteRental(BinaryWriter w, Rental r)
    {
        w.Write(r.Id);
        w.Write(r.VehicleRegistration);
        w.Write(r.CustomerId);
        w.Write(r.Period.Start.DayNumber);
        w.Write(r.Period.End.DayNumber);
        w.Write((byte)r.Extras);
        w.Write(r.BookedAt.UtcTicks);

        w.Write(r.Quote.Days);
        w.Write(r.Quote.Lines.Count);
        foreach (PriceLine line in r.Quote.Lines)
        {
            w.Write(line.Description);
            w.Write(line.Amount);
        }
        w.Write(r.Quote.Subtotal);
        w.Write(r.Quote.Tax);
        w.Write(r.Quote.Total);

        w.Write((byte)r.State);
        WriteOptionalInt(w, r.PickedUpOn?.DayNumber);
        WriteOptionalInt(w, r.ReturnedOn?.DayNumber);
        WriteOptionalInt(w, r.StartOdometer);
        WriteOptionalInt(w, r.EndOdometer);
        w.Write(r.AmountCharged);
    }

    /// <summary>Writes a bool for whether there is a value, then the value.</summary>
    private static void WriteOptionalInt(BinaryWriter w, int? value)
    {
        w.Write(value.HasValue);
        if (value.HasValue) w.Write(value.Value);
    }

    // read //

    /// <summary>Reads a database from bytes; throws if the bytes are corrupt or a record breaks a rule.</summary>
    public static Database Read(byte[] data)
    {
        BinaryReader r = new(new MemoryStream(data), Encoding.UTF8);
        try
        {
            var vehicles = new List<Vehicle>();
            int count = ReadCount(r);
            for (int i = 0; i < count; i++) vehicles.Add(ReadVehicle(r));

            var customers = new List<Customer>();
            count = ReadCount(r);
            for (int i = 0; i < count; i++) customers.Add(ReadCustomer(r));

            var rentals = new List<Rental>();
            count = ReadCount(r);
            for (int i = 0; i < count; i++) rentals.Add(ReadRental(r));

            var audit = new List<AuditEntry>();
            count = ReadCount(r);
            for (int i = 0; i < count; i++)
            {
                DateTimeOffset at = ReadTimestamp(r);
                audit.Add(new AuditEntry(at, r.ReadString(), r.ReadString()));
            }

            int nextCustomerId = r.ReadInt32();
            int nextRentalId = r.ReadInt32();
            return r.BaseStream.Position != r.BaseStream.Length 
                ? throw new InvalidDataException("Unexpected bytes after the end of the data.") 
                : Database.Build(vehicles, customers, rentals, audit, nextCustomerId, nextRentalId);
        }
        catch (EndOfStreamException ex)
        {
            throw new InvalidDataException("The data ends too early.", ex);
        }
    }

    /// <summary>Reads a vehicle and builds the right type from its type byte.</summary>
    private static Vehicle ReadVehicle(BinaryReader r)
    {
        byte tag = r.ReadByte();
        string registration = r.ReadString();
        string make = r.ReadString();
        string model = r.ReadString();
        int year = r.ReadInt32();
        FuelType fuel = (FuelType)ReadEnum(r, typeof(FuelType));
        decimal rate = r.ReadDecimal();
        int odometer = r.ReadInt32();
        VehicleState state = (VehicleState)ReadEnum(r, typeof(VehicleState));

        Vehicle vehicle;
        switch (tag)
        {
            case CarTag:
            {
                int seats = r.ReadInt32();
                bool premium = r.ReadBoolean();
                vehicle = new Car(registration, make, model, year, fuel, rate, seats, premium, odometer);
                break;
            }
            case MotorbikeTag:
                vehicle = new Motorbike(registration, make, model, year, fuel, rate, r.ReadInt32(), odometer);
                break;
            case VanTag:
                vehicle = new Van(registration, make, model, year, fuel, rate, r.ReadDecimal(), odometer);
                break;
            default:
                throw new InvalidDataException($"Unknown vehicle type {tag}.");
        }
        vehicle.State = state;
        return vehicle;
    }

    /// <summary>Reads a customer.</summary>
    private static Customer ReadCustomer(BinaryReader r)
    {
        int id = r.ReadInt32();
        string name = r.ReadString();
        string email = r.ReadString();
        DateOnly dateOfBirth = ReadDate(r);
        LicenceClass licences = (LicenceClass)ReadFlags(r, typeof(LicenceClass));
        int points = r.ReadInt32();
        bool blocked = r.ReadBoolean();
        return new Customer(id, name, email, dateOfBirth, licences, points, blocked);
    }

    /// <summary>Reads a rental with its price quote.</summary>
    private static Rental ReadRental(BinaryReader r)
    {
        int id = r.ReadInt32();
        string registration = r.ReadString();
        int customerId = r.ReadInt32();
        DateOnly start = ReadDate(r);
        DateOnly end = ReadDate(r);
        RentalExtras extras = (RentalExtras)ReadFlags(r, typeof(RentalExtras));
        DateTimeOffset bookedAt = ReadTimestamp(r);

        int days = r.ReadInt32();
        var lines = new List<PriceLine>();
        int lineCount = ReadCount(r);
        for (int i = 0; i < lineCount; i++)
        {
            string description = r.ReadString();
            lines.Add(new PriceLine(description, r.ReadDecimal()));
        }
        decimal subtotal = r.ReadDecimal();
        decimal tax = r.ReadDecimal();
        decimal total = r.ReadDecimal();
        PriceQuote quote = new(days, lines, subtotal, tax, total);

        Rental rental = new(id, registration, customerId, new DateRange(start, end), extras, quote, bookedAt)
            {
                State = (RentalState)ReadEnum(r, typeof(RentalState)),
                PickedUpOn = ReadOptionalDate(r),
                ReturnedOn = ReadOptionalDate(r),
                StartOdometer = ReadOptionalInt(r),
                EndOdometer = ReadOptionalInt(r),
                AmountCharged = r.ReadDecimal()
            };
        return rental;
    }

    /// <summary>Reads a list length; throws if it is negative or more than the bytes left.</summary>
    private static int ReadCount(BinaryReader r)
    {
        int count = r.ReadInt32();
        if (count < 0 || count > r.BaseStream.Length - r.BaseStream.Position)
            throw new InvalidDataException($"Invalid record count {count}.");
        return count;
    }

    /// <summary>Reads a date stored as a day number.</summary>
    private static DateOnly ReadDate(BinaryReader r)
    {
        int day = r.ReadInt32();
        if (day < DateOnly.MinValue.DayNumber || day > DateOnly.MaxValue.DayNumber)
            throw new InvalidDataException($"Invalid date {day}.");
        return DateOnly.FromDayNumber(day);
    }

    /// <summary>Reads a date if one was written.</summary>
    private static DateOnly? ReadOptionalDate(BinaryReader r) => r.ReadBoolean() ? ReadDate(r) : null;

    /// <summary>Reads a number if one was written.</summary>
    private static int? ReadOptionalInt(BinaryReader r) => r.ReadBoolean() ? r.ReadInt32() : null;

    /// <summary>Reads a UTC timestamp stored as ticks.</summary>
    private static DateTimeOffset ReadTimestamp(BinaryReader r)
    {
        long ticks = r.ReadInt64();
        if (ticks < DateTime.MinValue.Ticks || ticks > DateTime.MaxValue.Ticks)
            throw new InvalidDataException($"Invalid timestamp {ticks}.");
        return new DateTimeOffset(ticks, TimeSpan.Zero);
    }

    /// <summary>Reads an enum byte; throws if the enum does not define it.</summary>
    private static int ReadEnum(BinaryReader r, Type enumType)
    {
        byte value = r.ReadByte();
        return !Enum.IsDefined(enumType, (int)value) 
            ? throw new InvalidDataException($"Invalid {enumType.Name} value {value}.") 
            : value;
    }

    /// <summary>Reads a flags byte; throws if it uses bits the enum does not define.</summary>
    private static int ReadFlags(BinaryReader r, Type enumType)
    {
        byte value = r.ReadByte();
        int allowed = 0;
        // ReSharper disable once LoopCanBeConvertedToQuery
        foreach (int bit in Enum.GetValues(enumType)) allowed |= bit;
        return (value & ~allowed) != 0 
            ? throw new InvalidDataException($"Invalid {enumType.Name} value {value}.") 
            : value;
    }
}
