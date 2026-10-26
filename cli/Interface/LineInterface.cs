namespace vrs.Interface;

/// <summary>
/// Every piece of console output goes through here
/// </summary>
public static class LineInterface
{
    /// <summary>Colour is off when output is redirected to a file or pipe.</summary>
    private static readonly bool UseColor = !Console.IsOutputRedirected;

    /// <summary>The main highlight colour.</summary>
    public const ConsoleColor Accent = ConsoleColor.Cyan;
    /// <summary>The colour for less important text.</summary>
    public const ConsoleColor MutedColor = ConsoleColor.DarkGray;

    /// <summary>Sets the console to UTF-8 so symbols print correctly.</summary>
    public static void Init()
    {
        try { Console.OutputEncoding = System.Text.Encoding.UTF8; } catch (IOException) { }
    }

    /// <summary>Clears the screen, if the console allows it.</summary>
    public static void Clear()
    {
        try { Console.Clear(); } catch (IOException) { }
    }

    /// <summary>Prints the app banner with a subtitle under it.</summary>
    public static void Banner(string subtitle)
    {
        const string brand = " vrs ", tagline = "  vehicle rental system   ";
        string rule = new('-', brand.Length + tagline.Length + 2);
        Write($"  {rule}\n", Accent);
        Write("   ", Accent); Write(brand, ConsoleColor.Black, ConsoleColor.Cyan);
        Write(tagline, ConsoleColor.White); Write("\n", Accent);
        Write($"  {rule}\n", Accent);
        Muted("  " + subtitle);
        Console.WriteLine();
    }

    /// <summary>Prints a section title with a rule under it.</summary>
    public static void Header(string title)
    {
        Console.WriteLine();
        Write("  | ", Accent);
        Write(title.ToUpperInvariant() + "\n", ConsoleColor.White);
        Write("  " + new string('-', Math.Max(title.Length + 2, 40)) + "\n", MutedColor);
    }

    /// <summary>Prints a green success line.</summary>
    public static void Success(string message) => Line("[OK]", message, ConsoleColor.Green);
    /// <summary>Prints a red error line.</summary>
    public static void Error(string message) => Line("[ERR]", message, ConsoleColor.Red);
    /// <summary>Prints a yellow warning line.</summary>
    public static void Warning(string message) => Line("[WRN]", message, ConsoleColor.Yellow);
    /// <summary>Prints a grey information line.</summary>
    public static void Info(string message) => Line("[INF]", message, ConsoleColor.Gray);
    /// <summary>Prints a line in the muted colour.</summary>
    public static void Muted(string message) => Write(message + "\n", MutedColor);

    /// <summary>"Label ...... value" rows for detail views.</summary>
    public static void KeyValue(string key, string value, ConsoleColor? valueColor = null)
    {
        Write($"    {key,-22}", MutedColor);
        Write(value + "\n", valueColor ?? ConsoleColor.White);
    }

    /// <summary>Waits for a key press; skipped when input is redirected.</summary>
    public static void Pause()
    {
        if (Console.IsInputRedirected) return;
        Write("\n  Press any key to continue...", MutedColor);
        Console.ReadKey(intercept: true);
        Console.WriteLine();
    }

    /// <summary>Writes text in a colour, then restores the console's colours.</summary>
    public static void Write(string text, ConsoleColor color, ConsoleColor? background = null)
    {
        if (!UseColor) { Console.Write(text); return; }
        (ConsoleColor fg, ConsoleColor bg) = (Console.ForegroundColor, Console.BackgroundColor);
        Console.ForegroundColor = color;
        if (background is { } b) Console.BackgroundColor = b;
        Console.Write(text);
        Console.ForegroundColor = fg;
        Console.BackgroundColor = bg;
    }

    /// <summary>Prints a symbol and a message in the given colour.</summary>
    private static void Line(string symbol, string message, ConsoleColor color)
    {
        Write($"  {symbol} ", color);
        Write(message + "\n", color == ConsoleColor.Gray ? ConsoleColor.Gray : ConsoleColor.White);
    }
}
