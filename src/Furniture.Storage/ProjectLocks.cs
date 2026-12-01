using System.Security.Cryptography;
using System.Text;

namespace Furniture.Storage;

/// <summary>The folder of the program: library, recovery files and locks.</summary>
public static class DataFolder
{
    /// <summary>FURNITURE_DATA_DIR replaces the folder, so that tests do not touch the real one.</summary>
    public static string Path =>
        Environment.GetEnvironmentVariable("FURNITURE_DATA_DIR")
            ?? System.IO.Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Furniture");

    public static string Library => System.IO.Path.Combine(Path, "library.db");

    public static string Recovery => System.IO.Path.Combine(Path, "Recovery");

    public static string Locks => System.IO.Path.Combine(Path, "Locks");
}

/// <summary>
/// Tells the programs of this user which project files are in use. Windows releases a lock when its program ends in
/// any way. A program on another PC is not noticed.
/// </summary>
public sealed class ProjectLocks(string directory)
{
    /// <summary>Reserves a project file until disposed. Returns null if another program uses it.</summary>
    /// <exception cref="IOException">The folder of the locks cannot be used.</exception>
    /// <exception cref="UnauthorizedAccessException">The folder of the locks cannot be used.</exception>
    public IDisposable? TryLock(string path)
    {
        Directory.CreateDirectory(directory);
        var name = Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(Path.GetFullPath(path).ToUpperInvariant())))[..32];
        try
        {
            return new FileStream(Path.Combine(directory, name + ".lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite,
                FileShare.None, bufferSize: 1, FileOptions.DeleteOnClose);
        }
        catch (IOException e) when (e.HResult is SharingViolation or LockViolation)
        {
            return null;
        }
        catch (UnauthorizedAccessException) when (File.Exists(Path.Combine(directory, name + ".lock")))
        {
            return null; // Being deleted by the program that has just released it.
        }
    }

    private const int SharingViolation = unchecked((int)0x80070020);
    private const int LockViolation = unchecked((int)0x80070021);
}

/// <summary>Identifies the content of a file, to notice a change by another program.</summary>
public static class FileStamp
{
    /// <summary>Returns null if the file does not exist or cannot be read.</summary>
    public static string? Of(string path)
    {
        try
        {
            return Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
