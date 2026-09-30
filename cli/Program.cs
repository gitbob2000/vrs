using System.Reflection;
using cli.Actions;
using cli.TUI;

namespace cli;

/// <summary>
/// Program entry point; this is where actions and options are registered.
///
///   cli               -> starts the interactive shell
///   cli -a help       -> runs options once and exits (short form)
///   cli --action=help -> runs options once and exits (long form)
/// </summary>
public static class Program
{
    public static int Main(string[] args)
    {
        CliContext context = BuildContext();

        try
        {
            return args.Length == 0
                ? new InteractiveShell(context).Run()
                : CommandDispatcher.Execute(context, args);
        }
        catch (Exception ex)
        {
            CliContext.WriteError(ex.Message);
            return ExitCodes.Error;
        }
    }

    private static CliContext BuildContext()
    {
        // Actions: things you can run by name ("help"), by shortcut (Ctrl+H) or via -a <name>.
        var actions = new ActionRegistry()
            .Register(new HelpAction())
            .Register(new ClearAction())
            .Register(new ExitAction());

        // Options: the -s / --long-name switches understood by the parser.
        var options = new List<CliOption>
        {
            new('h', "help", "Show the help menu", null,
                (ctx, _) => CommandDispatcher.RunAction(ctx, "help", [])),

            new('v', "version", "Show the version number", null,
                (ctx, _) => { CliContext.Out.WriteLine($"{ctx.AppName} {ctx.Version}"); return ExitCodes.Success; }),
        };

        string version = Assembly.GetEntryAssembly()?.GetName().Version?.ToString() ?? "Unknown Version";
        return new CliContext("cli", version, actions, options);
    }
}

public static class ExitCodes
{
    public const int Success = 0;
    public const int Error = 1;
    public const int Usage = 2;
}
