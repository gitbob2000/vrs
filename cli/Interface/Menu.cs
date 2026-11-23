using vrs.Schema;
using vrs.Storage;

namespace vrs.Interface;

/// <summary>
/// A numbered menu that repeats until the user picks 0.
/// </summary>
public class Menu(string title, Func<string>? subtitle = null)
{
    /// <summary>One menu entry.</summary>
    private class Item
    {
        /// <summary>What the user types to choose it.</summary>
        public string Key = "";
        /// <summary>The text shown for it.</summary>
        public string Label = "";
        /// <summary>What it does.</summary>
        public Action Action = () => { };
        /// <summary>True if it opens another menu.</summary>
        public bool OpensSubmenu;
    }

    /// <summary>The entries, in the order shown.</summary>
    private readonly List<Item> _items = new();

    /// <summary>An action; it gets a heading, runs safely, then waits for a key press.</summary>
    public Menu Add(string key, string label, Action action)
    {
        _items.Add(new Item { Key = key, Label = label, Action = action });
        return this;
    }

    /// <summary>An entry that opens another menu (of which draws its own screen).</summary>
    public Menu AddSubmenu(string key, string label, Action open)
    {
        _items.Add(new Item { Key = key, Label = label + "  >", Action = open, OpensSubmenu = true });
        return this;
    }

    /// <summary>Shows the menu and runs choices until the user picks 0.</summary>
    public void Run(string backLabel = "Back")
    {
        while (true)
        {
            LineInterface.Clear();
            LineInterface.Header(title);
            string subtitle1 = subtitle?.Invoke() ?? "";
            if (subtitle1.Length > 0) LineInterface.Muted("  " + subtitle1);
            Console.WriteLine();
            foreach (Item item in _items)
            {
                LineInterface.Write($"    {item.Key,2}  ", LineInterface.Accent);
                Console.WriteLine(item.Label);
            }
            LineInterface.Write("     0  ", LineInterface.Accent);
            LineInterface.Muted(backLabel);
            Console.WriteLine();

            string choice;
            try { choice = Input.Text("Choose an option"); }
            catch (InputCancelled) { continue; }

            if (choice == "0") return;
            Item? chosen = _items.Find(i => i.Key.Equals(choice, StringComparison.OrdinalIgnoreCase));
            if (chosen == null)
            {
                LineInterface.Error($"'{choice}' is not an option.");
                LineInterface.Pause();
            }
            else if (chosen.OpensSubmenu)
            {
                RunSafely(chosen.Action);
            }
            else
            {
                LineInterface.Header(chosen.Label);
                RunSafely(chosen.Action);
                LineInterface.Pause();
            }
        }
    }

    /// <summary>Runs an action and reports any failure as a message.</summary>
    public static void RunSafely(Action action)
    {
        try
        {
            action();
        }
        catch (InputCancelled)
        {
            LineInterface.Warning("Cancelled; nothing was changed.");
        }
        catch (Error ex)
        {
            LineInterface.Error(ex.Message);
        }
        catch (SaveFileError ex)
        {
            LineInterface.Error($"Storage problem: {ex.Message}");
        }
        catch (IOException ex)
        {
            LineInterface.Error($"File error: {ex.Message}");
        }
        catch (UnauthorizedAccessException ex)
        {
            LineInterface.Error($"Permission denied: {ex.Message}");
        }
        catch (EndOfInput)
        {
            throw; // handled at the top: save and exit
        }
        catch (Exception ex)
        {
            LineInterface.Error($"Unexpected error: {ex.Message}");
            LineInterface.Muted("  The operation was aborted; your data is unchanged on disk since the last save.");
        }
    }
}
