using System.Diagnostics;
using vrs.Interface;
using vrs.Logic;
using vrs.Schema;
// ReSharper disable LoopCanBeConvertedToQuery
// ReSharper disable SuggestVarOrType_Elsewhere
// ReSharper disable InvocationIsCultureSensitive
// ReSharper disable ForeachCanBeConvertedToQueryUsingAnotherGetEnumerator

namespace vrs.Tools;

/// <summary>
/// builds a large made-up dataset and times "which vehicles are free for these dates?"
/// with the index and with a plain scan of every rental. 
/// </summary>
public static class Benchmark
{
    public static int Run(int rentalCount)
    {
        LineInterface.Header($"Availability search benchmark ({rentalCount:N0} rentals)");
        DateOnly today = new(2026, 1, 1);
        Random random = new(876235);  // fixed seed, so every run is the same
        Database db = new();
        RentalService service = new(db, new Pricing(), new Clock(today));

        int vehicleCount = Math.Max(10, rentalCount / 40);
        Stopwatch timer = Stopwatch.StartNew();
        for (int i = 0; i < vehicleCount; i++)
            db.AddVehicle(new Car($"BEN{i:D6}", "Make", "Model", 2022, FuelType.Petrol, 30 + i % 50, seats: 5));
        Customer customer = service.RegisterCustomer("Bench Mark", "bench@example.com", new DateOnly(1980, 1, 1), LicenceClass.B);

        // Place rentals one after another per vehicle, with random gaps, so they never overlap.
        int[] nextFreeDay = new int[vehicleCount];
        PriceQuote emptyQuote = new(0, [], 0, 0, 0);
        int created = 0;
        while (created < rentalCount)
        {
            int v = random.Next(vehicleCount);
            int start = nextFreeDay[v] + random.Next(0, 4);
            int days = random.Next(1, 8);
            if (start + days > Rules.MaxDaysInAdvance) continue;
            nextFreeDay[v] = start + days;

            DateRange period = DateRange.FromDays(today.AddDays(start), days);
            db.AddRental(new Rental(db.NextRentalId, $"BEN{v:D6}", customer.Id, period, RentalExtras.None, emptyQuote, DateTimeOffset.UnixEpoch));
            db.NextRentalId++;
            created++;
        }
        LineInterface.Info($"Generated {vehicleCount:N0} vehicles and {created:N0} rentals in {timer.ElapsedMilliseconds:N0} ms.");

        const int queries = 200;
        var ranges = new DateRange[queries];
        for (int i = 0; i < queries; i++)
            ranges[i] = DateRange.FromDays(today.AddDays(random.Next(0, 300)), random.Next(1, 10));
        List<Vehicle> vehicles = db.Vehicles.Values.ToList();
        List<Rental> allRentals = db.Rentals.Values.ToList();

        // Plain scan; for each vehicle, look at every rental in the system.
        timer.Restart();
        long scanFree = 0;
        foreach (DateRange range in ranges)
            foreach (Vehicle vehicle in vehicles)
            {
                bool clash = false;
                foreach (Rental r in allRentals)
                    if (Rules.IsOpen(r) && r.VehicleRegistration == vehicle.Registration && r.Period.Overlaps(range)) { clash = true; break; }
                if (!clash) scanFree++;
            }
        double scanMs = timer.Elapsed.TotalMilliseconds;

        // Index; per-vehicle sorted list + binary search.
        timer.Restart();
        long indexFree = 0;
        foreach (DateRange range in ranges)
            foreach (Vehicle vehicle in vehicles)
                if (db.Availability.FindConflict(vehicle.Registration, range, today) == null)
                    indexFree++;
        double indexMs = timer.Elapsed.TotalMilliseconds;

        new Table()
            .Column("Strategy")
            .Column("Complexity")
            .Column("Time (ms)", rightAlign: true)
            .Column("Free results", rightAlign: true)
            .Row("Plain scan", "O(V * R)", scanMs.ToString("N1"), scanFree.ToString("N0"))
            .Row(ConsoleColor.Green, "Availability index", "O(V * log k)", indexMs.ToString("N1"), indexFree.ToString("N0"))
            .Print();

        if (scanFree != indexFree)
        {
            LineInterface.Error("Results differ - the index is wrong!");
            return 1;
        }
        LineInterface.Success($"Same answers, {scanMs / Math.Max(indexMs, 0.001):N0}* faster with the index ({queries} queries * {vehicleCount:N0} vehicles).");
        return 0;
    }
}
