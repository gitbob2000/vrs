using vrs.Interface;
using vrs.Logic;
using vrs.Storage;
// ReSharper disable InvocationIsCultureSensitive

namespace vrs.Screens;

/// <summary>Master password and data-file checks.</summary>
public class SettingsScreen(Session session)
{
    /// <summary>Shows the settings menu.</summary>
    public void Run()
    {
        new Menu("vrs | Settings & security")
            .Add("1", "Data file information", Info)
            .Add("2", "Verify data file integrity", Verify)
            .Add("3", "Change master password", ChangePassword)
            .Run();
    }

    /// <summary>Shows where the data file is, its size, backup and encryption.</summary>
    private void Info()
    {
        FileInfo info = new(session.File.FilePath);
        LineInterface.KeyValue("Location", info.FullName);
        LineInterface.KeyValue("Size", $"{info.Length:N0} bytes");
        LineInterface.KeyValue("Last saved", info.LastWriteTime.ToString("yyyy-MM-dd HH:mm:ss"));
        LineInterface.KeyValue("Backup", File.Exists(session.File.BackupPath) ? session.File.BackupPath : "none yet");
        LineInterface.KeyValue("Encryption", "AES-256-GCM (authenticated)");
        LineInterface.KeyValue("Key derivation", $"PBKDF2-HMAC-SHA256, {session.File.Iterations:N0} iterations");
        LineInterface.KeyValue("Records", $"{session.Db.Vehicles.Count} vehicles - {session.Db.Customers.Count} customers - {session.Db.Rentals.Count} rentals");
    }

    /// <summary>Re-reads the file from disk to check it still decrypts.</summary>
    private void Verify()
    {
        using SaveFile probe = new(session.File.FilePath);
        Database onDisk = probe.Open(session.Password);
        LineInterface.Success("Integrity check passed: the file authenticates with your key and has not been modified.");
        if (onDisk.Rentals.Count != session.Db.Rentals.Count || onDisk.Vehicles.Count != session.Db.Vehicles.Count)
            LineInterface.Warning("The file on disk differs from memory; it will be updated on the next change.");
    }

    /// <summary>Changes the master password and re-encrypts the file.</summary>
    private void ChangePassword()
    {
        string current = Input.Password("Current master password");
        string next = App.AskNewPassword();
        session.File.ChangePassword(current, next, session.Db);
        session.Password = next;
        LineInterface.Success("Master password changed. The file was re-encrypted with a new key.");
    }
}
