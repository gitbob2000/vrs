using System.Diagnostics;
using vrs.Interface;
using vrs.Logic;
using vrs.Screens;
using vrs.Storage;
using vrs.Tools;

namespace vrs;

/// <summary>Reads the arguments, opens the data file, runs the command and returns an exit code.</summary>
public static class App
{
    /// <summary>Exit codes: success, error, bad arguments, and wrong password.</summary>
    private const int ExitOk = 0, ExitError = 1;

    /// <summary>Exit codes: success, error, bad arguments, and wrong password.</summary>
    public const int ExitUsage = 2;

    /// <summary>Exit codes: success, error, bad arguments, and wrong password.</summary>
    private const int ExitAuth = 3;

    /// <summary>Password tries allowed before giving up.</summary>
    private const int MaxPasswordAttempts = 3;

    /// <summary>Reads the arguments, runs the command and returns an exit code.</summary>
    public static int Run(string[] args)
    {
        LineInterface.Init();

        CliOptions options;
        try
        {
            options = CommandLine.Parse(args);
        }
        catch (CliUsageError ex)
        {
            LineInterface.Error(ex.Message);
            LineInterface.Muted("  Run 'vrs help' for usage.");
            return ExitUsage;
        }

        switch (options.Command)
        {
            case CliCommand.Help:
                Console.WriteLine(CommandLine.Usage);
                return ExitOk;
            case CliCommand.Version:
                Console.WriteLine($"vrs {typeof(App).Assembly.GetName().Version?.ToString(3)} (.NET {Environment.Version})");
                return ExitOk;
            case CliCommand.Benchmark:
                return Benchmark.Run(options.BenchmarkSize);
            case CliCommand.Run:
            case CliCommand.Report:
            case CliCommand.Export:
            case CliCommand.Verify:
                return RunWithDataFile(options);
            default:
                throw new UnreachableException($"Command {options.Command} is not handled.");
        }
    }

    /// <summary>Opens the data file and runs a command that needs it.</summary>
    private static int RunWithDataFile(CliOptions options)
    {
        bool interactive = options.Command == CliCommand.Run;
        using SaveFile file = new(options.DataPath);
        try
        {
            (Database db, string password) = OpenOrCreate(file, options);
            Clock clock = new();
            Session session = new(new RentalService(db, new Pricing(), clock), new Reports(db, clock), file, password);

            // ReSharper disable once SwitchStatementHandlesSomeKnownEnumValuesWithDefault
            switch (options.Command)
            {
                case CliCommand.Run:
                    return RunInteractive(session);
                case CliCommand.Verify:
                    LineInterface.Success($"{file.FilePath} is intact: {db.Vehicles.Count} vehicles, {db.Customers.Count} customers, {db.Rentals.Count} rentals.");
                    return ExitOk;
                case CliCommand.Report:
                    LineInterface.Header("DriveWise summary");
                    new ReportScreen(session).Dashboard();
                    return ExitOk;
                case CliCommand.Export:
                    ReportScreen.ExportTo(session, options.ExportPath!);
                    return ExitOk;
                default:
                    throw new UnreachableException($"Command {options.Command} does not use the data file.");
            }
        }
        catch (SaveFileError ex)
        {
            LineInterface.Error(ex.Message);
            return ex.Kind == SaveFileErrorKind.WrongPasswordOrTampered ? ExitAuth : ExitError;
        }
        catch (InputCancelled)
        {
            // Quitting the shell is a normal exit; a cancelled one-shot command did not do its job.
            LineInterface.Warning("Cancelled.");
            return interactive ? ExitOk : ExitError;
        }
        catch (EndOfInput)
        {
            return interactive ? ExitOk : ExitError;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LineInterface.Error(ex.Message);
            return ExitError;
        }
    }

    // interactive shell //

    /// <summary>Runs the main menu, saving after every change and once more on exit.</summary>
    private static int RunInteractive(Session s)
    {
        bool unsaved = false;
        s.Rentals.OnChange = () => unsaved = !TrySave(s);

        RentalScreen rentals = new(s);
        FleetScreen fleet = new(s);
        CustomerScreen customers = new(s);
        ReportScreen reports = new(s);
        SettingsScreen settings = new(s);

        LineInterface.Clear();
        LineInterface.Banner($"Data file: {s.File.FilePath}");
        try
        {
            new Menu("vrs | Main menu", () => MainSubtitle(s))
                .AddSubmenu("1", "Rental desk  (book / pick up / return)", rentals.Run)
                .AddSubmenu("2", "Fleet", fleet.Run)
                .AddSubmenu("3", "Customers", customers.Run)
                .AddSubmenu("4", "Reports & export", reports.Run)
                .AddSubmenu("5", "Settings & security", settings.Run)
                .Run(backLabel: "Save & exit");
        }
        catch (EndOfInput)
        {
            // Input closed.
        }

        if (unsaved && !TrySave(s))
        {
            LineInterface.Error("Your latest changes could not be saved.");
            return ExitError;
        }
        LineInterface.Success("All changes saved!");
        return ExitOk;
    }

    /// <summary>Today's date and rental counts for the main menu.</summary>
    private static string MainSubtitle(Session s)
    {
        FleetSummary summary = s.Reports.Summary();
        string overdue = summary.Overdue > 0 ? $" - {summary.Overdue} OVERDUE" : "";
        return $"{s.Today:dddd d MMMM yyyy} - {summary.OnRent} on rent - {summary.OpenBookings} upcoming{overdue}";
    }

    /// <summary>Saves the data; on failure warns and returns false.</summary>
    private static bool TrySave(Session s)
    {
        try
        {
            s.File.Save(s.Db);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LineInterface.Warning($"Could not save ({ex.Message}). Changes are kept in memory and will be retried.");
            return false;
        }
    }

    // data file //

    /// <summary>Opens the file with the password, or creates it on first run.</summary>
    private static (Database Db, string Password) OpenOrCreate(SaveFile file, CliOptions options)
    {
        bool interactive = options.Command == CliCommand.Run;
        string? envPassword = PasswordFromEnvironment(options);

        if (!file.Exists)
        {
            return !interactive 
                ? throw new SaveFileError(SaveFileErrorKind.NotFound, $"No data file at {file.FilePath}. Run 'vrs' first to create one.") 
                : CreateNew(file, options, envPassword);
        }

        for (int attempt = 1;; attempt++)
        {
            string password = envPassword ?? Input.Password("Master password");
            try
            {
                return (file.Open(password), password);
            }
            catch (SaveFileError ex) when (ex.Kind is SaveFileErrorKind.WrongPasswordOrTampered 
                                               or SaveFileErrorKind.InvalidFormat 
                                               or SaveFileErrorKind.CorruptData)
            {
                Database? restored = TryRestoreBackup(file, password, interactive);
                if (restored != null)
                    return (restored, password);

                bool canRetry = envPassword == null && interactive && attempt < MaxPasswordAttempts
                                && ex.Kind == SaveFileErrorKind.WrongPasswordOrTampered;
                if (!canRetry) throw;
                LineInterface.Error($"{ex.Message} ({MaxPasswordAttempts - attempt} attempt(s) left)");
            }
        }
    }

    /// <summary>First run; sets a password, optionally adds demo data, and creates the file.</summary>
    private static (Database, string) CreateNew(SaveFile file, CliOptions options, string? envPassword)
    {
        LineInterface.Clear();
        LineInterface.Banner("First run; setup your encrypted data file.");
        LineInterface.Info($"Location: {file.FilePath}");
        LineInterface.Muted($"  Choose a master password (at least {SaveFile.MinPasswordLength} characters, letters plus digits or symbols).");
        LineInterface.Muted("  It encrypts all data. There is no recovery if it is lost.");
        Console.WriteLine();

        string password = envPassword ?? AskNewPassword();
        bool addDemoData = options.SeedDemoData 
                           || (envPassword == null && Input.Confirm("Load sample fleet, customers and history?", defaultValue: true));

        Database db = new();
        if (addDemoData)
            DemoData.Fill(db, DateOnly.FromDateTime(DateTime.Now));
        file.Create(password, db);
        LineInterface.Success("Encrypted data file created.");
        return (db, password);
    }

    /// <summary>Asks for a strong new password twice until both match.</summary>
    public static string AskNewPassword()
    {
        while (true)
        {
            string first = Input.Password("New master password");
            try
            {
                SaveFile.CheckPasswordStrength(first);
            }
            catch (SaveFileError ex)
            {
                LineInterface.Error(ex.Message);
                continue;
            }

            if (Input.Password("Repeat password") == first)
                return first;
            LineInterface.Error("The passwords do not match. Try again.");
        }
    }

    /// <summary>If the file is damaged but the backup opens, offers to restore the backup.</summary>
    private static Database? TryRestoreBackup(SaveFile file, string password, bool interactive)
    {
        if (!File.Exists(file.BackupPath)) return null;

        Database backupDb;
        using (SaveFile backup = new(file.BackupPath))
        {
            try { backupDb = backup.Open(password); }
            catch (SaveFileError) { return null; }
        }

        if (!interactive)
        {
            LineInterface.Muted("  An intact backup exists. Run 'vrs' to restore it.");
            return null;
        }

        LineInterface.Warning("The data file failed its integrity check (corrupted or modified outside the app),");
        LineInterface.Warning($"but the backup from {File.GetLastWriteTime(file.BackupPath):yyyy-MM-dd HH:mm} is intact.");
        LineInterface.Muted("  Restoring it loses only the most recent change made after that backup.");
        if (!Input.Confirm("Restore from the backup?", defaultValue: true))
            return null;

        string damagedCopy = $"{file.FilePath}.damaged-{DateTime.Now:yyyyMMddHHmmss}";
        File.Move(file.FilePath, damagedCopy);
        file.Create(password, backupDb);
        LineInterface.Success($"Restored. The damaged file was kept as {damagedCopy}.");
        return backupDb;
    }

    /// <summary>The password from the --password-env variable, or null if not used.</summary>
    private static string? PasswordFromEnvironment(CliOptions options)
    {
        if (options.PasswordEnvVar == null) return null;
        string? value = Environment.GetEnvironmentVariable(options.PasswordEnvVar);
        // ReSharper disable once ConvertIfStatementToReturnStatement
        if (string.IsNullOrEmpty(value))
            throw new SaveFileError(SaveFileErrorKind.Locked, $"Environment variable {options.PasswordEnvVar} is not set.");
        return value;
    }
}
