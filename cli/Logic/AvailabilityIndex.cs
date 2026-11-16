using vrs.Schema;

namespace vrs.Logic;

/// <summary>
/// Keeps each vehicle's open rentals sorted by start date, so checking for a clash is a quick
/// binary search instead of a scan of every rental.
/// </summary>
public class AvailabilityIndex
{
    /// <summary>Open rentals keyed by vehicle registration, each list sorted by start date.</summary>
    private readonly Dictionary<string, List<Rental>> _openByVehicle = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Adds an open rental, keeping its vehicle's list sorted by start date.</summary>
    public void Add(Rental rental)
    {
        if (!_openByVehicle.TryGetValue(rental.VehicleRegistration, out var list))
        {
            list = [];
            _openByVehicle[rental.VehicleRegistration] = list;
        }

        // Insert at the right place to keep the list sorted by start date.
        int i = 0;
        while (i < list.Count && list[i].Period.Start <= rental.Period.Start) i++;
        list.Insert(i, rental);
    }

    /// <summary>Call when a rental is completed or cancelled, so it stops blocking dates.</summary>
    public void Remove(Rental rental)
    {
        if (_openByVehicle.TryGetValue(rental.VehicleRegistration, out var list))
            list.Remove(rental);
    }

    /// <summary>Open rentals of the vehicle, earliest first.</summary>
    public List<Rental> OpenRentals(string registration) =>
        _openByVehicle.TryGetValue(registration, out var list) ? list : new List<Rental>();

    /// <summary>
    /// Returns the open rental that clashes with the period, or null if the vehicle is free.
    /// An overdue rental blocks everything from today, because we don't know when it will come back.
    /// </summary>
    public Rental? FindConflict(string registration, DateRange period, DateOnly today)
    {
        if (!_openByVehicle.TryGetValue(registration, out var list) || list.Count == 0)
            return null;

        // Only rentals that have already started can be overdue, and they are at the front.
        if (period.Start <= today)
        {
            for (int i = 0; i < list.Count && list[i].Period.Start <= today; i++)
                if (Rules.IsOverdue(list[i], today))
                    return list[i];
        }

        // Binary search for the last rental that starts before the period ends.
        int lo = 0, hi = list.Count - 1, found = -1;
        while (lo <= hi)
        {
            int mid = (lo + hi) / 2;
            if (list[mid].Period.Start < period.End) { found = mid; lo = mid + 1; }
            else hi = mid - 1;
        }

        if (found >= 0 && list[found].Period.End > period.Start)
            return list[found];
        return null;
    }
}
