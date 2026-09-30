using cli.TUI;

namespace cli.Actions;

/// <summary>
/// Help (Ctrl+H / F1): shows commands, options and shortcuts.
/// </summary>
public sealed class HelpAction : ICliAction
{
    public string Name => "Help";
    public string Description => "Show commands, options and shortcuts";
    public IReadOnlyList<string> Commands { get; } = ["help", "?"];

    // F1 is a fallback for terminals that grab Ctrl+H for themselves.
    public IReadOnlyList<KeyGesture> Shortcuts { get; } = [KeyGesture.Ctrl(ConsoleKey.H), new(ConsoleKey.F1)];

    public bool ShowInStatusBar => true;

    public void Execute(CliContext context, IReadOnlyList<string> args) => new HelpMenu(context).Show();
}

/// <summary>
/// Clear (Ctrl+L): clears the screen.
/// </summary>
public sealed class ClearAction : ICliAction
{
    public string Name => "Clear";
    public string Description => "Clear the screen";
    public IReadOnlyList<string> Commands { get; } = ["clear", "cls"];
    public IReadOnlyList<KeyGesture> Shortcuts { get; } = [KeyGesture.Ctrl(ConsoleKey.L)];

    public void Execute(CliContext context, IReadOnlyList<string> args)
    {
        if (!Console.IsOutputRedirected) Console.Clear();
    }
}

/// <summary>
/// Exit (Ctrl+Q): leaves the interactive shell.
/// </summary>
public sealed class ExitAction : ICliAction
{
    public string Name => "Exit";
    public string Description => "Leave the interactive shell";
    public IReadOnlyList<string> Commands { get; } = ["exit", "quit"];
    public IReadOnlyList<KeyGesture> Shortcuts { get; } = [KeyGesture.Ctrl(ConsoleKey.Q)];

    public void Execute(CliContext context, IReadOnlyList<string> args) => context.RequestExit();
}

