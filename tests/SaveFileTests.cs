using System.Text;
using vrs.Storage;

namespace vrs.tests;

/// <summary>
/// Persistence and security; round-trips, wrong passwords, and tampering anywhere in the file.
/// </summary>
public class SaveFileTests : IDisposable
{
    private const string Password = "fast-horse-5000";
    private const int FastIterations = 1_000;
    private readonly string _dir = Directory.CreateTempSubdirectory("vrs-tests-").FullName;
    private string DataFile => Path.Combine(_dir, "data.vrsdb");

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private SaveFile CreateFile(Database? db = null)
    {
        SaveFile file = new(DataFile, FastIterations);
        file.Create(Password, db ?? TestData.DemoDatabase());
        return file;
    }

    private Database Reopen(string password = Password)
    {
        using SaveFile file = new(DataFile, FastIterations);
        return file.Open(password);
    }

    [Fact]
    public void Round_trip_preserves_every_record_and_subtype()
    {
        Database original = TestData.DemoDatabase();
        using (CreateFile(original)) { }

        Database db = Reopen();

        Assert.Equal(original.Vehicles.Count, db.Vehicles.Count);
        Assert.Equal(original.Customers.Count, db.Customers.Count);
        Assert.Equal(original.Rentals.Count, db.Rentals.Count);
        Assert.Equal(original.Vehicles.Values.Select(v => v.GetType()), db.Vehicles.Values.Select(v => v.GetType()));
        Assert.Equal(original.Rentals.Values.Select(r => (r.Id, r.State, r.AmountCharged, r.Period)),
                     db.Rentals.Values.Select(r => (r.Id, r.State, r.AmountCharged, r.Period)));
        Assert.Equal(original.Customers.Values.Select(c => c.LoyaltyPoints), db.Customers.Values.Select(c => c.LoyaltyPoints));
        Assert.Equal(original.NextRentalId, db.NextRentalId);

        Reports reports = new(db, new Clock(TestData.Today));
        Assert.Equal(1, reports.Summary().Overdue);
    }

    [Fact]
    public void Wrong_password_is_rejected()
    {
        using (CreateFile()) { }
        SaveFileError ex = Assert.Throws<SaveFileError>(() => Reopen("wrong-password-1"));
        Assert.Equal(SaveFileErrorKind.WrongPasswordOrTampered, ex.Kind);
    }

    [Fact]
    public void File_contains_no_readable_plaintext()
    {
        using (CreateFile()) { }
        string raw = Encoding.UTF8.GetString(File.ReadAllBytes(DataFile));
        Assert.StartsWith("VRSDB", raw);
        Assert.DoesNotContain("Alice", raw);
        Assert.DoesNotContain("example.com", raw);
        Assert.DoesNotContain("Tesla", raw);
    }

    /// <summary>Flip one bit at every position in the file: each change must be detected.</summary>
    [Fact]
    public void Any_single_bit_flip_anywhere_is_detected()
    {
        Database db = new();
        db.AddVehicle(TestData.Car());
        using (CreateFile(db)) { }
        byte[] pristine = File.ReadAllBytes(DataFile);

        for (int i = 0; i < pristine.Length; i++)
        {
            byte[] tampered = (byte[])pristine.Clone();
            tampered[i] ^= 0x01;
            File.WriteAllBytes(DataFile, tampered);
            Assert.Throws<SaveFileError>(() => Reopen());
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(10)]
    [InlineData(60)]
    public void Truncated_files_are_rejected(int keepBytes)
    {
        using (CreateFile()) { }
        byte[] bytes = File.ReadAllBytes(DataFile);
        File.WriteAllBytes(DataFile, bytes[..Math.Min(keepBytes, bytes.Length - 1)]);
        Assert.Equal(SaveFileErrorKind.InvalidFormat, Assert.Throws<SaveFileError>(() => Reopen()).Kind);
    }

    [Fact]
    public void Appended_bytes_are_rejected()
    {
        using (CreateFile()) { }
        File.AppendAllText(DataFile, "extra");
        Assert.Throws<SaveFileError>(() => Reopen());
    }

    [Fact]
    public void Random_file_is_not_accepted()
    {
        File.WriteAllBytes(DataFile, Random.Shared.GetItems(Enumerable.Range(0, 256).Select(i => (byte)i).ToArray(), 500));
        Assert.Equal(SaveFileErrorKind.InvalidFormat, Assert.Throws<SaveFileError>(() => Reopen()).Kind);
    }

    [Fact]
    public void Missing_file_reports_not_found() =>
        Assert.Equal(SaveFileErrorKind.NotFound, Assert.Throws<SaveFileError>(() => Reopen()).Kind);

    [Fact]
    public void Swapping_ciphertext_between_two_files_is_detected()
    {
        using (CreateFile()) { }
        byte[] a = File.ReadAllBytes(DataFile);
        File.Delete(DataFile);
        using (CreateFile()) { }
        byte[] b = File.ReadAllBytes(DataFile);

        const int headerSize = 5 + 2 + 4 + 16 + 12;
        byte[] spliced = [.. a[..headerSize], .. b[headerSize..]];
        File.WriteAllBytes(DataFile, spliced);
        Assert.Throws<SaveFileError>(() => Reopen());
    }

    [Fact]
    public void Every_save_uses_a_fresh_nonce()
    {
        using SaveFile file = CreateFile();
        byte[] first = File.ReadAllBytes(DataFile);
        file.Save(TestData.DemoDatabase());
        byte[] second = File.ReadAllBytes(DataFile);
        Assert.NotEqual(first, second);
        Assert.Equal(first[..27], second[..27]); // same magic/version/iterations/salt
    }

    [Fact]
    public void Save_keeps_previous_version_as_backup_and_leaves_no_temp_file()
    {
        using SaveFile file = CreateFile();
        Assert.False(File.Exists(file.BackupPath));
        file.Save(new Database());
        Assert.True(File.Exists(file.BackupPath));
        Assert.False(File.Exists(DataFile + ".tmp"));

        using SaveFile backup = new(file.BackupPath, FastIterations);
        Assert.NotEmpty(backup.Open(Password).Vehicles);
        Assert.Empty(Reopen().Vehicles);
    }

    [Fact]
    public void Files_are_readable_by_owner_only()
    {
        if (OperatingSystem.IsWindows()) return;
        using (CreateFile()) { }
        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(DataFile));
    }

    [Fact]
    public void Change_password_re_keys_the_file()
    {
        using (SaveFile file = CreateFile())
        {
            Assert.Throws<SaveFileError>(() => file.ChangePassword("not-the-password1", "new-pass-123", new Database()));
            file.ChangePassword(Password, "new-pass-123", TestData.DemoDatabase());
        }

        Assert.Throws<SaveFileError>(() => Reopen(Password));
        Assert.NotEmpty(Reopen("new-pass-123").Vehicles);
    }

    [Fact]
    public void Change_password_also_re_keys_the_backup()
    {
        using (SaveFile file = CreateFile())
            file.ChangePassword(Password, "new-pass-123", TestData.DemoDatabase());

        using SaveFile backup = new(DataFile + ".bak", FastIterations);
        Assert.Throws<SaveFileError>(() => backup.Open(Password));
        Assert.NotEmpty(backup.Open("new-pass-123").Vehicles);
    }

    [Fact]
    public void Saving_while_locked_is_refused()
    {
        using var file = new SaveFile(DataFile, FastIterations);
        Assert.Equal(SaveFileErrorKind.Locked, Assert.Throws<SaveFileError>(() => file.Save(new Database())).Kind);
    }

    [Theory]
    [InlineData("short1")]
    [InlineData("onlyletters")]
    [InlineData("12345678")]
    public void Weak_passwords_are_refused(string password)
    {
        using var file = new SaveFile(DataFile, FastIterations);
        Assert.Equal(SaveFileErrorKind.WeakPassword, Assert.Throws<SaveFileError>(() => file.Create(password, new Database())).Kind);
        Assert.False(File.Exists(DataFile));
    }
}
