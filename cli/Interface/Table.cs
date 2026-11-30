// ReSharper disable SuggestVarOrType_Elsewhere
namespace vrs.Interface;

/// <summary>
/// Renders rows as an aligned text table. Column widths adapt to the content and long cells are
/// truncated with "..." so the table never wraps. Numeric columns can be right-aligned.
/// </summary>
public sealed class Table
{
    /// <summary>The columns, in order.</summary>
    private readonly List<(string Title, bool RightAlign, int MaxWidth)> _columns = [];
    /// <summary>The rows, each with an optional colour.</summary>
    private readonly List<(string[] Cells, ConsoleColor? Color)> _rows = [];

    /// <summary>Adds a column.</summary>
    public Table Column(string title, bool rightAlign = false, int maxWidth = 32)
    {
        _columns.Add((title, rightAlign, maxWidth));
        return this;
    }

    /// <summary>Adds a row in the default colour.</summary>
    public Table Row(params string[] cells) => Row(null, cells);

    /// <summary>Adds a row in a colour; there must be one cell per column.</summary>
    public Table Row(ConsoleColor? color, params string[] cells)
    {
        if (cells.Length != _columns.Count)
            throw new ArgumentException($"Expected {_columns.Count} cells but got {cells.Length}.", nameof(cells));
        _rows.Add((cells, color));
        return this;
    }

    /// <summary>The number of rows added.</summary>
    public int RowCount => _rows.Count;

    /// <summary>Formats the table as lines of text Print and by tests.</summary>
#pragma warning disable CA1859
    public IReadOnlyList<string> Render()
#pragma warning restore CA1859
    {
        int[] widths = new int[_columns.Count];
        for (int c = 0; c < _columns.Count; c++)
        {
            int w = _columns[c].Title.Length;
            foreach ((string[] cells, _) in _rows)
                w = Math.Max(w, cells[c].Length);
            widths[c] = Math.Min(w, _columns[c].MaxWidth);
        }

        var lines = new List<string>(_rows.Count + 2)
        {
            FormatRow([.. _columns.Select(c => c.Title)], widths),
            "  " + string.Join("-+-", widths.Select(w => new string('-', w))),
        };
        foreach ((string[] cells, _) in _rows)
            lines.Add(FormatRow(cells, widths));
        return lines;
    }

    /// <summary>Prints the table in colour, or a message if there are no rows.</summary>
    public void Print(string emptyMessage = "Nothing to show.", bool showCount = true)
    {
        if (_rows.Count == 0)
        {
            LineInterface.Info(emptyMessage);
            return;
        }

        IReadOnlyList<string> lines = Render();
        LineInterface.Write(lines[0] + "\n", LineInterface.Accent);
        LineInterface.Write(lines[1] + "\n", LineInterface.MutedColor);
        for (int i = 0; i < _rows.Count; i++)
            LineInterface.Write(lines[i + 2] + "\n", _rows[i].Color ?? ConsoleColor.Gray);
        if (showCount) LineInterface.Muted($"  {_rows.Count} row(s)");
    }

    /// <summary>Pads or truncates each cell to its column width and joins them.</summary>
    private string FormatRow(string[] cells, int[] widths)
    {
        string[] parts = new string[cells.Length];
        for (int c = 0; c < cells.Length; c++)
        {
            string text = Fit(cells[c], widths[c]);
            parts[c] = _columns[c].RightAlign ? text.PadLeft(widths[c]) : text.PadRight(widths[c]);
        }
        return "  " + string.Join(" | ", parts);
    }

    /// <summary>Shortens text to the width, ending in "..." if cut.</summary>
    private static string Fit(string text, int width) =>
        text.Length <= width ? text : string.Concat(text.AsSpan(0, Math.Max(0, width - 3)), "...");
}
