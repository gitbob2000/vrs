using vrs.Logic;
using vrs.Schema;

namespace vrs.Tools;

/// <summary>
/// Fills an empty database with a sample fleet.
/// </summary>
public static class DemoData
{
    public static List<Vehicle> Fleet() =>
    [
        new Car("AB21 CDE", "Toyota", "Corolla", 2021, FuelType.Hybrid, 42m, seats: 5, odometer: 31_200),
        new Car("EV23 TSL", "Tesla", "Model 3", 2023, FuelType.Electric, 79m, seats: 5, isPremium: true, odometer: 12_450),
        new Car("FD19 KAA", "Ford", "Fiesta", 2019, FuelType.Petrol, 29m, seats: 5, odometer: 58_900),
        new Car("VW22 GLF", "Volkswagen", "Golf", 2022, FuelType.Diesel, 39m, seats: 5, odometer: 24_300),
        new Car("BM24 X5M", "BMW", "X5", 2024, FuelType.Hybrid, 95m, seats: 7, isPremium: true, odometer: 4_100),
        new Car("KI20 NRO", "Kia", "Niro EV", 2020, FuelType.Electric, 45m, seats: 5, odometer: 41_700),
        new Motorbike("MC22 HND", "Honda", "CB500F", 2022, FuelType.Petrol, 35m, engineCc: 471, odometer: 8_800),
        new Motorbike("MC23 DUC", "Ducati", "Monster", 2023, FuelType.Petrol, 65m, engineCc: 937, odometer: 3_200),
        new Van("VN21 TRN", "Ford", "Transit Custom", 2021, FuelType.Diesel, 55m, cargoVolumeM3: 6m, odometer: 67_000),
        new Van("VN22 LUT", "Mercedes", "Sprinter Luton", 2022, FuelType.Diesel, 89m, cargoVolumeM3: 19.5m, odometer: 45_600)
    ];

    public static void Fill(Database db, DateOnly today)
    {
        Clock clock = new(today.AddDays(-60));
        RentalService service = new(db, new Pricing(), clock);

        foreach (Vehicle vehicle in Fleet())
            service.AddVehicle(vehicle);

        Customer alice = service.RegisterCustomer("Joe Doe", "joe.doe@example.com", new DateOnly(1988, 4, 12), LicenceClass.B);
        Customer ben = service.RegisterCustomer("Ben Smith", "ben.smith@example.com", new DateOnly(2002, 9, 30), LicenceClass.A | LicenceClass.B);
        Customer chloe = service.RegisterCustomer("Dave Long", "dave.long@example.com", new DateOnly(1975, 1, 5), LicenceClass.B | LicenceClass.C1);
        Customer dev = service.RegisterCustomer("David Short", "david.short@example.com", new DateOnly(1994, 7, 21), LicenceClass.B);
        Customer erin = service.RegisterCustomer("Eric Sherrif", "eric.sherrif@example.com", new DateOnly(1999, 11, 2), LicenceClass.A | LicenceClass.B);

        CompletedRental(service, clock, today, alice, "AB21 CDE", 0, 5, 620, 0, RentalExtras.Gps);
        CompletedRental(service, clock, today, chloe, "VN22 LUT", 2, 3, 410, 1, RentalExtras.FullInsurance);
        CompletedRental(service, clock, today, ben, "MC23 DUC", 4, 4, 1300, 0, RentalExtras.None);
        CompletedRental(service, clock, today, dev, "EV23 TSL", 10, 7, 1500, 0, RentalExtras.AdditionalDriver);
        CompletedRental(service, clock, today, alice, "BM24 X5M", 20, 10, 2100, 0, RentalExtras.ChildSeat | RentalExtras.FullInsurance);
        CompletedRental(service, clock, today, erin, "FD19 KAA", 25, 3, 300, 2, RentalExtras.None);
        CompletedRental(service, clock, today, chloe, "VN21 TRN", 33, 14, 2900, 0, RentalExtras.None);
        CompletedRental(service, clock, today, alice, "EV23 TSL", 40, 6, 900, 0, RentalExtras.Gps);
        CompletedRental(service, clock, today, dev, "VW22 GLF", 45, 4, 350, 0, RentalExtras.None);

        clock.SetToday(today.AddDays(-20));
        Rental cancelled = service.Book(ben.Id, "AB21 CDE", DateRange.FromDays(today.AddDays(-5), 3));
        service.Cancel(cancelled.Id);

        clock.SetToday(today.AddDays(-6));
        Rental overdue = service.Book(erin.Id, "MC22 HND", DateRange.FromDays(clock.Today, 4));
        service.PickUp(overdue.Id);

        clock.SetToday(today.AddDays(-2));
        Rental current = service.Book(dev.Id, "KI20 NRO", DateRange.FromDays(clock.Today, 5), RentalExtras.Gps);
        service.PickUp(current.Id);

        clock.SetToday(today);
        service.Book(alice.Id, "EV23 TSL", DateRange.FromDays(today.AddDays(3), 4), RentalExtras.FullInsurance);
        service.Book(chloe.Id, "VN22 LUT", DateRange.FromDays(today.AddDays(7), 2));
        service.SetVehicleState("VW22 GLF", VehicleState.InMaintenance);
    }

    /// <summary>Books, picks up and returns a rental, moving the clock along the way.</summary>
    private static void CompletedRental(
        RentalService service, 
        Clock clock, 
        DateOnly today, 
        Customer customer, 
        string registration,
        int startOffset, 
        int days, 
        int kmDriven, 
        int daysLate, 
        RentalExtras extras)
    {
        clock.SetToday(today.AddDays(-60 + startOffset));
        Rental rental = service.Book(customer.Id, registration, DateRange.FromDays(clock.Today, days), extras);
        service.PickUp(rental.Id);
        int startKm = rental.StartOdometer ?? 0;
        clock.AdvanceDays(days + daysLate);
        service.Return(rental.Id, startKm + kmDriven);
    }
}
