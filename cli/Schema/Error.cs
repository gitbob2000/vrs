namespace vrs.Schema;

/// <summary>
/// Thrown when the user asks for something the rules forbid, or gives a value that breaks a constraint.
/// </summary>
public class Error(string message) : Exception(message);

/// <summary>
/// Small validation helpers. Each one returns the cleaned value or throws an Error.
/// </summary>
public static class Check
{
    /// <summary>
    /// Trims the text and checks it is not empty and not longer than maxLength.
    /// </summary>
    public static string Text(string? value, string name, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new Error($"{name} must not be empty.");
        value = value.Trim();
        return value.Length > maxLength ? throw new Error($"{name} must be at most {maxLength} characters.") : value;
    }

    /// <summary>
    /// Checks a whole number is between min and max (inclusive).
    /// </summary>
    public static int Range(int value, int min, int max, string name)
    {
        if (value < min || value > max)
            throw new Error($"{name} must be between {min} and {max}.");
        return value;
    }

    /// <summary>
    /// Checks a decimal is between min and max (inclusive).
    /// </summary>
    public static decimal Range(decimal value, decimal min, decimal max, string name)
    {
        if (value < min || value > max)
            throw new Error($"{name} must be between {min} and {max}.");
        return value;
    }
}