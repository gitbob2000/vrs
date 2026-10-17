namespace vrs.Logic;

/// <summary>
/// Where "now" comes from. Normally the real time; tests and demo data pin it to a fixed day
/// so results never depend on when they run.
/// </summary>
public class Clock
{
    /// <summary>The pinned time, or null when the clock follows the real system time.</summary>
    private DateTimeOffset? _fixedNow;

    /// <summary>The real system clock.</summary>
    public Clock() { }

    /// <summary>A clock stopped at 09:00 UTC on the given day.</summary>
    public Clock(DateOnly today) => SetToday(today);

    /// <summary>The current moment: the pinned time if set, otherwise the system's local time.</summary>
    public DateTimeOffset Now => _fixedNow ?? DateTimeOffset.Now;

    /// <summary>The current date, taken from the pinned time if set, otherwise from the system's local date.</summary>
    public DateOnly Today => _fixedNow is { } fixedNow
        ? DateOnly.FromDateTime(fixedNow.DateTime)
        : DateOnly.FromDateTime(DateTime.Now);

    /// <summary>Pins the clock to 09:00 UTC on the given day.</summary>
    /// <param name="day">The day to pin the clock to.</param>
    public void SetToday(DateOnly day) =>
        _fixedNow = new DateTimeOffset(day.ToDateTime(new TimeOnly(9, 0)), TimeSpan.Zero);

    /// <summary>
    /// Moves the clock forward (or back, if negative) by the given number of days.
    /// On a real clock this pins it at the current time plus <paramref name="days"/>, so it stops following system time.
    /// </summary>
    /// <param name="days">Number of days to move; may be negative.</param>
    public void AdvanceDays(int days) => _fixedNow = Now.AddDays(days);
}
