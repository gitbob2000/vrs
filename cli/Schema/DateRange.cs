namespace vrs.Schema;

/// <summary>
/// A range of days from Start up to, but not including, End. 
/// </summary>
public readonly record struct DateRange
{
    /// <summary>First day of the range (included).</summary>
    public DateOnly Start { get; }
    /// <summary>Day after the last day (not included).</summary>
    public DateOnly End { get; }

    /// <summary>
    /// Creates a range. End must be after Start.
    /// </summary>
    public DateRange(DateOnly start, DateOnly end)
    {
        if (end <= start)
            throw new Error($"End date ({end:yyyy-MM-dd}) must be after start date ({start:yyyy-MM-dd}).");
        Start = start;
        End = end;
    }

    /// <summary>
    /// Creates a range that starts on start and lasts the given number of days.
    /// </summary>
    public static DateRange FromDays(DateOnly start, int days) => new DateRange(start, start.AddDays(days));

    /// <summary>
    /// Number of days in the range.
    /// </summary>
    public int Days => End.DayNumber - Start.DayNumber;

    /// <summary>
    /// True if the two ranges share at least one day.
    /// </summary>
    public bool Overlaps(DateRange other) => Start < other.End && other.Start < End;

    /// <summary>
    /// True if the day falls inside the range.
    /// </summary>
    public bool Contains(DateOnly day) => day >= Start && day < End;

    /// <summary>
    /// e.g. "2026-01-01 to 2026-01-04 (3 days)".
    /// </summary>
    public override string ToString() => $"{Start:yyyy-MM-dd} to {End:yyyy-MM-dd} ({Days} day{(Days == 1 ? "" : "s")})";
}
