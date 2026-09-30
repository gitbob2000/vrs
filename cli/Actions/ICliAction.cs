namespace cli.Actions;

/// <summary>
/// A custom action, like "Help (Ctrl+H)". Implement this and register it in Program.BuildContext()
/// and it becomes available everywhere at once:
///   - typed in the interactive shell:      help
///   - through its keyboard shortcut:       Ctrl+H
///   - from the real command line:          cli help   or   cli -a help
///   - listed in the help menu automatically.
///
/// Only Name, Description and Execute are required; the rest have sensible defaults.
/// </summary>
public interface ICliAction
{
    /// <summary>Display name, e.g. "Help". Shown in the help menu and status bar.</summary>
    string Name { get; }

    /// <summary>One line describing what the action does.</summary>
    string Description { get; }

    /// <summary>What you type to run it. Defaults to the lower-cased name.</summary>
    IReadOnlyList<string> Commands => new[] { Name.ToLowerInvariant() };

    /// <summary>Keyboard shortcuts that run it in the interactive shell. Defaults to none.</summary>
    IReadOnlyList<KeyGesture> Shortcuts => Array.Empty<KeyGesture>();

    /// <summary>Arguments shown in help, e.g. "&lt;text&gt;". Defaults to none.</summary>
    string? ArgumentHint => null;

    /// <summary>Show "Name (Shortcut)" in the top-right corner of the interactive shell.</summary>
    bool ShowInStatusBar => false;

    /// <summary>Run the action. <paramref name="args"/> are the words typed after the command.</summary>
    void Execute(CliContext context, IReadOnlyList<string> args);
}