using vrs.Interface;
using vrs.Logic;
using vrs.Screens;
using vrs.Storage;
using vrs.Tools;

namespace vrs;

/// <summary>Opens the data file, runs the menus and turns any failure into an exit code.</summary>
public static class App
{
    /// <summary>Exit codes: success, error, and wrong password.</summary>
    public const int ExitOk = 0, ExitError = 1, ExitAuth = 3;
    /// <summary>Password tries allowed before giving up.</summary>
    private const int MaxPasswordAttempts = 3;

    /// <summary>Where the data file goes when no path is given.</summary>
    public static string DefaultDataPath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.Create),
        "vrs", "rentals.vrsdb");

    /// <summary>Opens the data file, runs the menus and returns an exit code.</summary>
    public static int Run(string[] args)
    {
        LineInterface.Init();

        if (args.Length > 0 && args[0] == "bench")
            return Benchmark.Run(args.Length > 1 ? int.Parse(args[1]) : 10_000);

        string path = args.Length > 0 ? args[0] : DefaultDataPath;
        using SaveFile file = new(path);
        try
        {
            (Database db, string password) = OpenOrCreate(file);
            Clock clock = new();
            Session session = new(new RentalService(db, new Pricing(), clock), new Reports(db, clock), file, password);
            return RunInteractive(session);
        }
        catch (SaveFileError ex)
        {
            LineInterface.Error(ex.Message);
            return ex.Kind == SaveFileErrorKind.WrongPasswordOrTampered ? ExitAuth : ExitError;
        }
        catch (InputCancelled)
        {
            LineInterface.Warning("Cancelled.");
            return ExitOk;
        }
        catch (EndOfInput)
        {
            return ExitOk;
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

        var rentals = new RentalScreen(s);
        var fleet = new FleetScreen(s);
        var customers = new CustomerScreen(s);
        var reports = new ReportScreen(s);
        var settings = new SettingsScreen(s);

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

    /// <summary>Opens the file with the password (3 tries), or creates it on first run.</summary>
    private static (Database Db, string Password) OpenOrCreate(SaveFile file)
    {
        if (!file.Exists)
            return CreateNew(file);

        for (int attempt = 1;; attempt++)
        {
            string password = Input.Password("Master password");
            try
            {
                return (file.Open(password), password);
            }
            catch (SaveFileError ex) when (ex.Kind is SaveFileErrorKind.WrongPasswordOrTampered 
                                               or SaveFileErrorKind.InvalidFormat 
                                               or SaveFileErrorKind.CorruptData)
            {
                Database? restored = TryRestoreBackup(file, password);
                if (restored != null)
                    return (restored, password);

                if (attempt >= MaxPasswordAttempts || ex.Kind != SaveFileErrorKind.WrongPasswordOrTampered) throw;
                LineInterface.Error($"{ex.Message} ({MaxPasswordAttempts - attempt} attempt(s) left)");
            }
        }
    }

    /// <summary>First run: asks for a password, optionally adds demo data, and creates the file.</summary>
    private static (Database, string) CreateNew(SaveFile file)
    {
        LineInterface.Clear();
        LineInterface.Banner("First run; setup your encrypted data file.");
        LineInterface.Info($"Location: {file.FilePath}");
        LineInterface.Muted($"  Choose a master password (at least {SaveFile.MinPasswordLength} characters, letters plus digits or symbols).");
        LineInterface.Muted("  It encrypts all data. There is no recovery if it is lost.");
        Console.WriteLine();

        string password = AskNewPassword();
        bool addDemoData = Input.Confirm("Load sample fleet, customers and history?", defaultValue: true);

        var db = new Database();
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
    
    /// <summary>
    /// If the main file fails its check but the backup opens with the same password, the main file
    /// was damaged or edited (not a typo). Offer to restore the backup, and keep the bad file aside.
    /// </summary>
    private static Database? TryRestoreBackup(SaveFile file, string password)
    {
        if (!File.Exists(file.BackupPath)) return null;

        Database backupDb;
        using (SaveFile backup = new(file.BackupPath))
        {
            try { backupDb = backup.Open(password); }
            catch (SaveFileError) { return null; }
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
}
