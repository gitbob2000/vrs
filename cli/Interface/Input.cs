using System.Text;
// ReSharper disable SuggestVarOrType_Elsewhere
// ReSharper disable InvocationIsCultureSensitive

namespace vrs.Interface;

/// <summary>The user pressed Enter on an empty required field, meaning "go back".</summary>
public class InputCancelled() : Exception("Cancelled.");

/// <summary>Standard input. The app saves and exits.</summary>
public class EndOfInput() : Exception("End of input.");

/// <summary>
/// Prompts that keep asking until the answer is valid.
/// </summary>
public static class Input
{
    /// <summary>Asks for text, repeating until the optional check passes.</summary>
    public static string Text(string label, string? defaultValue = null, Func<string, string?>? validate = null)
    {
        while (true)
        {
            string answer = Ask(label, defaultValue);
            string? error = validate?.Invoke(answer);
            if (error == null) return answer;
            LineInterface.Error(error);
        }
    }

    /// <summary>Asks for a whole number between min and max.</summary>
    public static int Int(string label, int min = int.MinValue, int max = int.MaxValue, int? defaultValue = null)
    {
        while (true)
        {
            string? error = Parser.Int(Ask(label, defaultValue?.ToString()), min, max, out int value);
            if (error == null) return value;
            LineInterface.Error(error);
        }
    }

    /// <summary>Asks for a decimal number between min and max.</summary>
    public static decimal Decimal(string label, decimal min, decimal max, decimal? defaultValue = null)
    {
        while (true)
        {
            string? error = Parser.Decimal(Ask(label, defaultValue?.ToString("0.00")), min, max, out decimal value);
            if (error == null) return value;
            LineInterface.Error(error);
        }
    }

    /// <summary>Asks for a date (YYYY-MM-DD, "today" or +N days) between min and max.</summary>
    public static DateOnly Date(string label, DateOnly today, DateOnly? defaultValue = null, DateOnly? min = null, DateOnly? max = null)
    {
        while (true)
        {
            string answer = Ask(label + " (YYYY-MM-DD / today / +N)", defaultValue?.ToString("yyyy-MM-dd"));
            string? error = Parser.Date(answer, today, out DateOnly value);
            if (error == null && value < min) error = $"The date cannot be before {min:yyyy-MM-dd}.";
            if (error == null && value > max) error = $"The date cannot be after {max:yyyy-MM-dd}.";
            if (error == null) return value;
            LineInterface.Error(error);
        }
    }

    /// <summary>Asks a yes/no question.</summary>
    public static bool Confirm(string label, bool defaultValue = false)
    {
        while (true)
        {
            string answer = Ask(label + (defaultValue ? " (Y/n)" : " (y/N)"), defaultValue ? "y" : "n", showDefault: false);
            string? error = Parser.YesNo(answer, out bool value);
            if (error == null) return value;
            LineInterface.Error(error);
        }
    }

    /// <summary>Lists the enum's values as "1) First  2) Second..." and asks for one.</summary>
    public static T Enum<T>(string label, T? defaultValue = null) where T : struct, Enum
    {
        T[] values = System.Enum.GetValues<T>();
        LineInterface.Muted("    " + string.Join("   ", values.Select((v, i) => $"{i + 1}) {Humanise(v.ToString())}")));
        while (true)
        {
            string? error = Parser.Enum(Ask(label, defaultValue?.ToString()), out T value);
            if (error == null) return value;
            LineInterface.Error(error);
        }
    }

    /// <summary>Asks for any number of options from a flags enum.</summary>
    public static T Flags<T>(string label, string? hint = null) where T : struct, Enum
    {
        List<T> options = Parser.FlagOptions<T>();
        LineInterface.Muted("    " + string.Join("   ", options.Select((v, i) => $"{i + 1}) {Humanise(v.ToString())}")));
        LineInterface.Muted("    " + (hint ?? "Several allowed, e.g. \"1,3\"; '-' for none."));
        while (true)
        {
            string? error = Parser.Flags(Ask(label, "-"), out T value);
            if (error == null) return value;
            LineInterface.Error(error);
        }
    }

    /// <summary>Shows a numbered list and lets the user pick one item.</summary>
    public static T Choose<T>(string label, List<T> items, Func<T, string> describe)
    {
        if (items.Count == 0) throw new InvalidOperationException("Nothing to choose from.");
        for (int i = 0; i < items.Count; i++)
        {
            LineInterface.Write($"    {i + 1,3}) ", LineInterface.Accent);
            Console.WriteLine(describe(items[i]));
        }
        return items[Int(label, 1, items.Count) - 1];
    }

    /// <summary>Reads a password without showing it.</summary>
    public static string Password(string label)
    {
        LineInterface.Write($"  {label}: ", ConsoleColor.White);
        if (Console.IsInputRedirected)
        {
            string? line = Console.ReadLine();
            Console.WriteLine();
            return line ?? throw new EndOfInput();
        }

        StringBuilder password = new();
        while (true)
        {
            ConsoleKeyInfo key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Enter) break;
            if (key.Key == ConsoleKey.Backspace)
            {
                if (password.Length <= 0) continue;
                password.Length--; Console.Write("\b \b");
            }
            else if (!char.IsControl(key.KeyChar))
            {
                password.Append(key.KeyChar);
                Console.Write('*');
            }
        }
        Console.WriteLine();
        return password.ToString();
    }

    /// <summary>"InMaintenance" to "In maintenance".</summary>
    public static string Humanise(string name)
    {
        StringBuilder result = new();
        for (int i = 0; i < name.Length; i++)
        {
            char c = name[i];
            if (i > 0 && char.IsUpper(c) && char.IsLower(name[i - 1])) result.Append(' ').Append(char.ToLowerInvariant(c));
            else result.Append(c);
        }
        return result.ToString();
    }

    /// <summary>
    /// Shows the prompt and reads one line.
    /// Empty input gives the default, or cancels when there is no default.
    /// Closed input throws EndOfInput.
    /// </summary>
    private static string Ask(string label, string? defaultValue, bool showDefault = true)
    {
        LineInterface.Write($"  {label}", ConsoleColor.White);
        if (defaultValue != null && showDefault) LineInterface.Write($" [{defaultValue}]", LineInterface.MutedColor);
        LineInterface.Write(": ", ConsoleColor.White);

        string? line = Console.ReadLine();
        if (line == null)
        {
            Console.WriteLine();
            throw new EndOfInput();
        }
        if (Console.IsInputRedirected) Console.WriteLine(line);

        line = line.Trim();
        if (line.Length > 0) return line;
        return defaultValue ?? throw new InputCancelled();
    }
}
