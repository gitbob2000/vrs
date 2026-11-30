using System.Globalization;
// ReSharper disable MergeIntoLogicalPattern
// ReSharper disable SuggestVarOrType_Elsewhere

namespace vrs.Interface;

/// <summary>
/// Turns typed text into values.
/// </summary>
public static class Parser
{
    /// <summary>Parses a whole number between min and max; commas and underscores are ignored. Returns an error message, or null if valid.</summary>
    public static string? Int(string text, int min, int max, out int value)
    {
        string cleaned = text.Replace(",", "").Replace("_", "");
        if (!int.TryParse(cleaned, NumberStyles.Integer, CultureInfo.InvariantCulture, out value))
            return $"'{text}' is not a whole number.";
        if (value < min || value > max)
            return $"Enter a number from {min:N0} to {max:N0}.";
        return null;
    }

    /// <summary>Accepts an optional currency symbol: "£42.50".</summary>
    public static string? Decimal(string text, decimal min, decimal max, out decimal value)
    {
        if (!decimal.TryParse(text.TrimStart('£', '$', '€'), NumberStyles.Number, CultureInfo.InvariantCulture, out value))
            return $"'{text}' is not a number.";
        if (value < min || value > max)
            return $"Enter a value from {min:N2} to {max:N2}.";
        return null;
    }

    /// <summary>Accepts 2026-03-14, 14/03/2026, "today", "tomorrow", and "+3" / "-1" (days from today).</summary>
    public static string? Date(string text, DateOnly today, out DateOnly value)
    {
        string t = text.Trim().ToLowerInvariant();
        value = today;
        switch (t)
        {
            case "today":
            case "t": return null;
            case "tomorrow": value = today.AddDays(1); return null;
        }

        if (t.StartsWith('+') || t.StartsWith('-'))
        {
            if (!int.TryParse(t, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int offset) ||
                Math.Abs(offset) > 36_500) return "Relative dates look like +3 or -1.";
            value = today.AddDays(offset);
            return null;
        }

        string[] formats = ["yyyy-MM-dd", "yyyy-M-d", "dd/MM/yyyy", "d/M/yyyy"];
        return DateOnly.TryParseExact(t, formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out value) 
            ? null 
            : $"'{text}' is not a date. Use YYYY-MM-DD, DD/MM/YYYY, 'today' or +N.";
    }

    /// <summary>Parses y, yes, n or no. Returns an error message, or null if valid.</summary>
    public static string? YesNo(string text, out bool value)
    {
        string t = text.Trim().ToLowerInvariant();
        value = t == "y" || t == "yes";
        if (value || t == "n" || t == "no") return null;
        return "Please answer y or n.";
    }

    /// <summary>Picks an enum value by its name or by its number in the list (1 = first).</summary>
    public static string? Enum<T>(string text, out T value) where T : struct, Enum
    {
        T[] values = System.Enum.GetValues<T>();
        value = default;

        if (int.TryParse(text, out int n))
        {
            if (n < 1 || n > values.Length) return $"Choose 1-{values.Length}.";
            value = values[n - 1];
            return null;
        }
        foreach (T v in values)
        {
            if (!v.ToString().Equals(text.Trim(), StringComparison.OrdinalIgnoreCase)) continue;
            value = v;
            return null;
        }
        return $"Choose one of: {string.Join(", ", values)}.";
    }

    /// <summary>
    /// Parses a list of flag options, by name or number: "1,3" or "gps childseat".
    /// "-" or "none" means no options.
    /// </summary>
    public static string? Flags<T>(string text, out T value) where T : struct, Enum
    {
        List<T> options = FlagOptions<T>();
        int bits = 0;
        value = default;

        string t = text.Trim();
        if (t == "-" || t.Equals("none", StringComparison.OrdinalIgnoreCase))
            return null;

        foreach (string part in t.Split([',', ' ', '+', '|'], StringSplitOptions.RemoveEmptyEntries))
        {
            int index = -1;
            if (int.TryParse(part, out int n))
            {
                if (n < 1 || n > options.Count) return $"Choose numbers from 1 to {options.Count}.";
                index = n - 1;
            }
            else
            {
                for (int i = 0; i < options.Count; i++)
                    if (options[i].ToString().Equals(part, StringComparison.OrdinalIgnoreCase))
                        index = i;
                if (index < 0) return $"Unknown option '{part}'. Choose from: {string.Join(", ", options)}.";
            }
            bits |= Convert.ToInt32(options[index]);
        }
        value = (T)System.Enum.ToObject(typeof(T), bits);
        return null;
    }

    /// <summary>The choosable options of a flags enum: every value except None (0).</summary>
    public static List<T> FlagOptions<T>() where T : struct, Enum =>
        [.. System.Enum.GetValues<T>().Where(v => Convert.ToInt32(v) != 0)];
}
