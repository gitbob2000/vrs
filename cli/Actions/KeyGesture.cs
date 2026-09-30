namespace cli.Actions;

/// <summary>
/// A key plus modifiers, e.g. Ctrl+H or F1. Handles the differences between Windows consoles
/// and Unix terminals so the same shortcut works on both.
/// </summary>
public readonly record struct KeyGesture(ConsoleKey Key, ConsoleModifiers Modifiers = 0)
{
    public static KeyGesture Ctrl(ConsoleKey key) => new(key, ConsoleModifiers.Control);
    public static KeyGesture Alt(ConsoleKey key) => new(key, ConsoleModifiers.Alt);

    /// <summary>True for gestures that can't be ordinary typing (Ctrl/Alt combos and F-keys).</summary>
    public bool IsCommandGesture =>
        (Modifiers & (ConsoleModifiers.Control | ConsoleModifiers.Alt)) != 0
        || Key is >= ConsoleKey.F1 and <= ConsoleKey.F24;

    /// <summary>Turns a raw key press into a gesture, normalizing terminal quirks.</summary>
    public static KeyGesture FromKeyInfo(ConsoleKeyInfo info)
    {
        // Unix terminals send Ctrl+H as the byte 0x08, which .NET reports as Backspace.
        // The real Backspace key sends 0x7F there, so a '\b' char really means Ctrl+H.
        if (!OperatingSystem.IsWindows() && info.Key == ConsoleKey.Backspace && info.KeyChar == '\b')
            return new KeyGesture(ConsoleKey.H, info.Modifiers | ConsoleModifiers.Control);

        // Some terminals report control characters without a key: map 0x01..0x1A to Ctrl+A..Ctrl+Z.
        if (info.Key == 0 && info.KeyChar is >= '\u0001' and <= '\u001a')
            return Ctrl((ConsoleKey)((int)ConsoleKey.A + info.KeyChar - 1));

        return new KeyGesture(info.Key, info.Modifiers);
    }

    public override string ToString()
    {
        var parts = new List<string>(4);
        if (Modifiers.HasFlag(ConsoleModifiers.Control)) parts.Add("Ctrl");
        if (Modifiers.HasFlag(ConsoleModifiers.Alt)) parts.Add("Alt");
        if (Modifiers.HasFlag(ConsoleModifiers.Shift)) parts.Add("Shift");
        parts.Add(Key is >= ConsoleKey.D0 and <= ConsoleKey.D9 ? ((char)('0' + (Key - ConsoleKey.D0))).ToString() : Key.ToString());
        return string.Join('+', parts);
    }
}
