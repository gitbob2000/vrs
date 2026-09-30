using cli.Actions;
using cli.Parsing;
using cli.TUI;

namespace cli;

/// <summary>
/// Everything an action may need: registered actions/options, output, and shell state.
/// </summary>
public sealed class CliContext
{
    private readonly Dictionary<OptionSpec, CliOption> _optionsBySpec;

    public CliContext(string appName, string version, ActionRegistry actions, IReadOnlyList<CliOption> options)
    {
        AppName = appName;
        Version = version;
        Actions = actions;
        Options = options;
        Parser = new ArgumentParser(options.Select(o => o.Spec));
        _optionsBySpec = options.ToDictionary(o => o.Spec);
    }

    public string AppName { get; }
    public string Version { get; }
    public ActionRegistry Actions { get; }
    public IReadOnlyList<CliOption> Options { get; }
    public ArgumentParser Parser { get; }

    /// <summary>
    /// True while the interactive shell is running.
    /// </summary>
    public bool IsInteractive { get; internal set; }
    public bool ExitRequested { get; private set; }

    /// <summary>
    /// Ask the interactive shell to close after the current action.
    /// </summary>
    public void RequestExit() => ExitRequested = true;

    public static TextWriter Out => Console.Out;

    public static void WriteError(string msg) => ConsoleStyle.WriteLine(Console.Error, msg, ConsoleColor.Red);

    internal CliOption FindOption(OptionSpec spec) => _optionsBySpec[spec];
}