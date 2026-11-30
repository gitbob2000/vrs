using System.Security.Cryptography;
using System.Text;
using vrs.Logic;
using vrs.Schema;

namespace vrs.Storage;

/// <summary>What went wrong with the data file.</summary>
public enum SaveFileErrorKind
{
    NotFound,
    Locked,
    InvalidFormat,
    UnsupportedVersion,
    WrongPasswordOrTampered,
    CorruptData,
    WeakPassword,
}

/// <summary>A problem with the data file. Kind tells the app which message and exit code to use.</summary>
public class SaveFileError(SaveFileErrorKind kind, string message, Exception? inner = null)
    : Exception(message, inner)
{
    /// <summary>What went wrong.</summary>
    public SaveFileErrorKind Kind { get; } = kind;
}

/// <summary>
/// The encrypted data file: a header, then the data encrypted with AES-256-GCM using a key made
/// from the password. Any change to the file makes decryption fail. Saves are crash-safe and keep a .bak.
/// </summary>
public class SaveFile : IDisposable
{
    /// <summary>PBKDF2 rounds for new keys.</summary>
    public const int DefaultIterations = 600_000;
    /// <summary>The shortest allowed master password.</summary>
    public const int MinPasswordLength = 8;

    /// <summary>The file format version this build reads and writes.</summary>
    private const ushort FormatVersion = 2;
    /// <summary>Sizes in bytes of the salt, nonce, tag and key.</summary>
    private const int SaltSize = 16, NonceSize = 12, TagSize = 16, KeySize = 32;
    /// <summary>Bytes in the header: magic, version, rounds, salt and nonce.</summary>
    private const int HeaderSize = 5 + 2 + 4 + SaltSize + NonceSize;
    /// <summary>Larger files are refused.</summary>
    private const long MaxFileBytes = 256L * 1024 * 1024;
    /// <summary>The bytes every data file starts with.</summary>
    private static readonly byte[] Magic = [.. "VRSDB"u8];

    /// <summary>Rounds to use when making a new key.</summary>
    private readonly int _newKeyIterations;
    /// <summary>The key, set once the file is unlocked.</summary>
    private byte[]? _key;
    /// <summary>The salt of the current key.</summary>
    private byte[]? _salt;

    /// <summary>Points at a data file; nothing is read until Open or Create.</summary>
    public SaveFile(string path, int iterations = DefaultIterations)
    {
#pragma warning disable CA1512
        if (iterations < 1) throw new ArgumentOutOfRangeException(nameof(iterations));
#pragma warning restore CA1512
        FilePath = Path.GetFullPath(path);
        _newKeyIterations = iterations;
    }

    /// <summary>The full path of the data file.</summary>
    public string FilePath { get; }
    /// <summary>The previous version of the file.</summary>
    public string BackupPath => FilePath + ".bak";
    /// <summary>True if the data file exists.</summary>
    public bool Exists => File.Exists(FilePath);
    /// <summary>Rounds used by the current key.</summary>
    public int Iterations { get; private set; }

    /// <summary>Creates a new file protected by the password.</summary>
    public void Create(string password, Database db)
    {
        CheckPasswordStrength(password);
        SetKey(password, RandomNumberGenerator.GetBytes(SaltSize), _newKeyIterations);
        Save(db);
    }

    /// <summary>Decrypts the file. Keeps the key so later saves don't need the password again.</summary>
    public Database Open(string password)
    {
        byte[] file = ReadWholeFile();
        if (file.Length < HeaderSize + TagSize + 4)
            throw new SaveFileError(SaveFileErrorKind.InvalidFormat, "The data file is truncated or has been modified.");

        byte[] header = file[..HeaderSize];
        byte[] tag = file[HeaderSize..(HeaderSize + TagSize)];
        int length = BitConverter.ToInt32(file, HeaderSize + TagSize);
        byte[] ciphertext = file[(HeaderSize + TagSize + 4)..];
        if (length != ciphertext.Length)
            throw new SaveFileError(SaveFileErrorKind.InvalidFormat, "The data file is truncated or has been modified.");

        (int iterations, byte[] salt, byte[] nonce) = ReadHeader(header);
        byte[] key = DeriveKey(password, salt, iterations);
        byte[] plain = new byte[ciphertext.Length];
        try
        {
            using AesGcm aes = new(key, TagSize);
            aes.Decrypt(nonce, ciphertext, tag, plain, header);
        }
        catch (AuthenticationTagMismatchException ex)
        {
            CryptographicOperations.ZeroMemory(key);
            throw new SaveFileError(SaveFileErrorKind.WrongPasswordOrTampered, "Wrong password, or the data file has been tampered with.", ex);
        }

        Database db;
        try
        {
            db = BinaryFormat.Read(plain);
        }
        catch (Exception ex) when (ex is InvalidDataException or Error)
        {
            // It decrypted, so it was not tampered with; it was written by an incompatible version.
            throw new SaveFileError(SaveFileErrorKind.CorruptData, $"The data file could not be read: {ex.Message}", ex);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plain);
        }

        // The password is correct
        ClearKey();
        _key = key;
        _salt = salt;
        Iterations = iterations;
        return db;
    }

    /// <summary>Encrypts the data with a new nonce and writes it safely.</summary>
    public void Save(Database db)
    {
        if (_key == null || _salt == null)
            throw new SaveFileError(SaveFileErrorKind.Locked, "The data file is locked.");

        byte[] plain = BinaryFormat.Write(db);
        byte[] nonce = RandomNumberGenerator.GetBytes(NonceSize);
        byte[] header = BuildHeader(Iterations, _salt, nonce);
        byte[] ciphertext = new byte[plain.Length];
        byte[] tag = new byte[TagSize];
        using (AesGcm aes = new(_key, TagSize))
            aes.Encrypt(nonce, plain, ciphertext, tag, header);
        CryptographicOperations.ZeroMemory(plain);

        MemoryStream file = new();
        file.Write(header);
        file.Write(tag);
        file.Write(BitConverter.GetBytes(ciphertext.Length));
        file.Write(ciphertext);
        WriteSafely(file.ToArray());
    }

    /// <summary>Checks the current password, then re-encrypts everything with a new password and salt.</summary>
    public void ChangePassword(string currentPassword, string newPassword, Database db)
    {
        if (_key == null || _salt == null)
            throw new SaveFileError(SaveFileErrorKind.Locked, "The data file is locked.");

        byte[] check = DeriveKey(currentPassword, _salt, Iterations);
        bool correct = CryptographicOperations.FixedTimeEquals(check, _key);
        CryptographicOperations.ZeroMemory(check);
        if (!correct)
            throw new SaveFileError(SaveFileErrorKind.WrongPasswordOrTampered, "The current password is incorrect.");

        CheckPasswordStrength(newPassword);
        SetKey(newPassword, RandomNumberGenerator.GetBytes(SaltSize), _newKeyIterations);
        Save(db);
        // HACK: It is not pretty but gets the job done.
        // The first save moved the old-password file into .bak; save again so the backup uses the
        // new password too. Otherwise the old password could still open the backup and restore it.
        Save(db);
    }

    /// <summary>At least 8 characters, mixing letters with digits or symbols.</summary>
    public static void CheckPasswordStrength(string password)
    {
        if (password.Length < MinPasswordLength)
            throw new SaveFileError(SaveFileErrorKind.WeakPassword, $"The master password must be at least {MinPasswordLength} characters.");
        if (!password.Any(char.IsLetter) || password.All(char.IsLetter))
            throw new SaveFileError(SaveFileErrorKind.WeakPassword, "The master password must mix letters with digits or symbols.");
    }

    /// <summary>Wipes the key from memory.</summary>
    public void Dispose() => ClearKey();

    // internal //

    /// <summary>Makes a key from the password and keeps it.</summary>
    private void SetKey(string password, byte[] salt, int iterations)
    {
        ClearKey();
        _key = DeriveKey(password, salt, iterations);
        _salt = salt;
        Iterations = iterations;
    }

    /// <summary>Wipes and forgets the key.</summary>
    private void ClearKey()
    {
        if (_key != null) CryptographicOperations.ZeroMemory(_key);
        _key = null;
        _salt = null;
    }

    /// <summary>Makes a 256-bit key from the password with PBKDF2-SHA256.</summary>
    private static byte[] DeriveKey(string password, byte[] salt, int iterations) =>
        Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(password), salt, iterations, HashAlgorithmName.SHA256, KeySize);

    /// <summary>Builds the file header.</summary>
    private static byte[] BuildHeader(int iterations, byte[] salt, byte[] nonce)
    {
        MemoryStream header = new(HeaderSize);
        header.Write(Magic);
        header.Write(BitConverter.GetBytes(FormatVersion));
        header.Write(BitConverter.GetBytes(iterations));
        header.Write(salt);
        header.Write(nonce);
        return header.ToArray();
    }

    /// <summary>Checks the header and reads the rounds, salt and nonce.</summary>
    private static (int Iterations, byte[] Salt, byte[] Nonce) ReadHeader(byte[] header)
    {
        if (!header.AsSpan(0, Magic.Length).SequenceEqual(Magic))
            throw new SaveFileError(SaveFileErrorKind.InvalidFormat, "This is not a vrs data file.");

        ushort version = BitConverter.ToUInt16(header, 5);
        if (version != FormatVersion)
            throw new SaveFileError(SaveFileErrorKind.UnsupportedVersion, $"Data file version {version} is not supported by this build.");

        int iterations = BitConverter.ToInt32(header, 7);
        return iterations is < 1 or > 10_000_000 
            ? throw new SaveFileError(SaveFileErrorKind.InvalidFormat, "The data file header is invalid.") 
            : (iterations, header[11..(11 + SaltSize)], header[(11 + SaltSize)..]);
    }

    /// <summary>Reads the file; throws if it is missing or too large.</summary>
    private byte[] ReadWholeFile()
    {
        if (!File.Exists(FilePath))
            throw new SaveFileError(SaveFileErrorKind.NotFound, $"No data file at {FilePath}.");
        return new FileInfo(FilePath).Length > MaxFileBytes 
            ? throw new SaveFileError(SaveFileErrorKind.InvalidFormat, "The data file is unreasonably large.") 
            : File.ReadAllBytes(FilePath);
    }

    /// <summary>Writes to a temp file, keeps the old file as .bak, then renames the temp file into place.</summary>
    private void WriteSafely(byte[] bytes)
    {
        string? folder = Path.GetDirectoryName(FilePath);
        if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);

        string temp = FilePath + ".tmp";
        using (FileStream fs = new(temp, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            fs.Write(bytes);
            fs.Flush(flushToDisk: true);
        }
        OwnerOnly(temp);

        if (File.Exists(FilePath)) File.Copy(FilePath, BackupPath, overwrite: true);
        File.Move(temp, FilePath, overwrite: true);
        OwnerOnly(BackupPath);
    }

    /// <summary>On Linux/macOS, lets only the owner read and write the file.</summary>
    private static void OwnerOnly(string path)
    {
        if (!OperatingSystem.IsWindows() && File.Exists(path))
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite);
    }
}
