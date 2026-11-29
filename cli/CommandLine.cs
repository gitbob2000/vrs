// ReSharper disable MergeIntoPattern
namespace vrs;

/// <summary>The commands vrs can run.</summary>
public enum CliCommand { Run, Report, Export, Verify, Benchmark, Help, Version }

/// <summary>The parsed command-line arguments.</summary>
public class CliOptions
{
    /// <summary>The command to run.</summary>
    public CliCommand Command = CliCommand.Run;
    /// <summary>The data file to use.</summary>
    public string DataPath = CommandLine.DefaultDataPath;
    /// <summary>Fill a new data file with sample data.</summary>
    public bool SeedDemoData;
    /// <summary>Environment variable holding the password, if any.</summary>
    public string? PasswordEnvVar;
    /// <summary>The CSV file for export.</summary>
    public string? ExportPath;
    /// <summary>Number of rentals for the benchmark.</summary>
    public int BenchmarkSize = 10_000;
}

/// <summary>Bad command-line arguments.</summary>
public class CliUsageError(string message) : Exception(message);

/// <summary>A small argument parser for the <c>vrs</c> command.</summary>
public static class CommandLine
{
    /// <summary>Where the data file goes when no path is given.</summary>
    public static string DefaultDataPath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.Create),
        "vrs", "rentals.vrsdb");

    /// <summary>The help text.</summary>
    public const string Usage = """
        vrs - vehicle rental system

        USAGE
          vrs [command] [options]

        COMMANDS
          run                 Start the interactive application (default)
          report              Print a fleet and revenue summary, then exit
          export <file.csv>   Export all rentals to a CSV file
          verify              Check that the data file is intact and the password is correct
          benchmark           Compare indexed vs. naive availability search
          help                Show this help
          version             Show the version

        OPTIONS
          -d, --data <path>          Data file to use (default: per-user app data folder)
              --demo                 Fill a newly created data file with sample data
              --password-env <VAR>   Read the master password from environment variable VAR
                                     (for scripts/CI; otherwise you are prompted)
          -n, --size <N>             Number of rentals for 'benchmark' (default 10000)

        EXAMPLES
          vrs --demo
          vrs report --data ./shop.vrsdb
          VRS_PASSWORD=secret123 vrs export rentals.csv --password-env VRS_PASSWORD

        EXIT CODES
          0 success - 1 runtime error - 2 bad arguments - 3 wrong password / tampered file
        """;

    /// <summary>Turns the arguments into options; throws CliUsageError if they are wrong.</summary>
    public static CliOptions Parse(string[] args)
    {
        CliOptions options = new();
        bool commandSeen = false;
        bool sizeGiven = false;

        for (int i = 0; i < args.Length; i++)
        {
            string arg = args[i];
            switch (arg)
            {
                case "-h":
                case "--help":
                case "-?":
                    options.Command = CliCommand.Help;
                    return options;
                case "-v":
                case "--version":
                    options.Command = CliCommand.Version;
                    return options;
                case "-d":
                case "--data":
                    options.DataPath = NextValue(args, ref i);
                    break;
                case "--demo":
                    options.SeedDemoData = true;
                    break;
                case "--password-env":
                    options.PasswordEnvVar = NextValue(args, ref i);
                    break;
                case "-n":
                case "--size":
                {
                    string raw = NextValue(args, ref i);
                    if (!int.TryParse(raw, out int size) || size < 1 || size > 5_000_000)
                        throw new CliUsageError($"--size must be a whole number between 1 and 5,000,000 (got '{raw}').");
                    options.BenchmarkSize = size;
                    sizeGiven = true;
                    break;
                }
                default:
                {
                    if (arg.StartsWith('-'))
                    {
                        throw new CliUsageError($"Unknown option '{arg}'.");
                    }
                    if (!commandSeen)
                    {
                        options.Command = ParseCommand(arg);
                        commandSeen = true;
                    }
                    else if (options.Command == CliCommand.Export && options.ExportPath == null)
                    {
                        options.ExportPath = arg;
                    }
                    else
                    {
                        throw new CliUsageError($"Unexpected argument '{arg}'.");
                    }

                    break;
                }
            }
        }

        if (options.Command == CliCommand.Export && string.IsNullOrWhiteSpace(options.ExportPath))
            throw new CliUsageError("'export' needs a target file, e.g. 'vrs export rentals.csv'.");
        if (sizeGiven && options.Command != CliCommand.Benchmark)
            throw new CliUsageError("--size only applies to 'benchmark'.");
        if (options.SeedDemoData && options.Command != CliCommand.Run)
            throw new CliUsageError("--demo only applies when 'run' creates a new data file.");
        return options;
    }

    /// <summary>Turns a command word into a CliCommand.</summary>
    private static CliCommand ParseCommand(string word)
    {
        return word.ToLowerInvariant() switch
        {
            "run" => CliCommand.Run,
            "report" => CliCommand.Report,
            "export" => CliCommand.Export,
            "verify" => CliCommand.Verify,
            "benchmark" or "bench" => CliCommand.Benchmark,
            "help" => CliCommand.Help,
            "version" => CliCommand.Version,
            _ => throw new CliUsageError($"Unknown command '{word}'. Run 'vrs help' for the list.")
        };
    }

    /// <summary>The value after an option such as --data.</summary>
    private static string NextValue(string[] args, ref int i)
    {
        string option = args[i];
        if (i + 1 >= args.Length || args[i + 1].StartsWith("--"))
            throw new CliUsageError($"Option '{option}' needs a value.");
        i++;
        return args[i];
    }
}
