using System.IO.Compression;
using System.Security.Cryptography;

namespace Furniture.Storage;

/// <summary>Reads and writes project files: a ZIP with project.json and its checksum.</summary>
public static class ProjectStore
{
    public const string Extension = ".furn";

    private const string ProjectEntry = "project.json";
    private const string ChecksumEntry = "project.sha256";
    private const string RecoveryEntry = "recovery.json";
    private const int MaxBytes = 64 * 1024 * 1024;

    /// <summary>
    /// Writes a complete new file, reads it back, and only then replaces the old one.
    /// If anything fails, the old file is unchanged.
    /// </summary>
    public static void Save(string path, Project project) => Save(path, project, null);

    /// <exception cref="ProjectFileException">The file is damaged or from a newer version.</exception>
    /// <exception cref="IOException">The file cannot be accessed.</exception>
    public static Project Load(string path) => Parse(ReadFile(path)).Project;

    internal static void Save(string path, Project project, RecoveryInfo? recovery)
    {
        path = Path.GetFullPath(path);
        var temporary = Path.Combine(Path.GetDirectoryName(path)!, $"~{Guid.NewGuid():N}.tmp");
        try
        {
            var json = ProjectFormat.Serialize(project);
            using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
            {
                using (var zip = new ZipArchive(file, ZipArchiveMode.Create, leaveOpen: true))
                {
                    Write(zip, ProjectEntry, json);
                    Write(zip, ChecksumEntry, SHA256.HashData(json));
                    if (recovery is not null) Write(zip, RecoveryEntry, ProjectFormat.SerializeRecovery(recovery));
                }

                file.Flush(flushToDisk: true);
            }

            var written = Parse(File.ReadAllBytes(temporary)).Project;
            if (!ProjectFormat.Serialize(written).AsSpan().SequenceEqual(json))
                throw new IOException("The written file does not match the project.");

            File.Move(temporary, path, overwrite: true);
        }
        catch
        {
            try
            {
                File.Delete(temporary);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // The original error is the one to report.
            }

            throw;
        }
    }

    internal static (Project Project, RecoveryInfo Recovery) LoadRecovery(string path)
    {
        var (project, recovery) = Parse(ReadFile(path));
        return (project, recovery ?? throw new ProjectFileException(ProjectFileError.Damaged));
    }

    private static byte[] ReadFile(string path)
    {
        if (new FileInfo(path).Length > MaxBytes) throw new ProjectFileException(ProjectFileError.Damaged);
        return File.ReadAllBytes(path);
    }

    private static (Project Project, RecoveryInfo? Recovery) Parse(byte[] bytes)
    {
        try
        {
            using var zip = new ZipArchive(new MemoryStream(bytes), ZipArchiveMode.Read);
            var json = Read(zip, ProjectEntry) ?? throw new InvalidDataException("No project");

            // First, because a newer version may have changed everything else.
            if (ProjectFormat.ReadVersion(json) is var version && version > ProjectFormat.CurrentVersion)
                throw new ProjectFileException(ProjectFileError.NewerVersion);
            if (version < 1) throw new InvalidDataException("Version");

            var checksum = Read(zip, ChecksumEntry);
            if (checksum is null || !checksum.AsSpan().SequenceEqual(SHA256.HashData(json)))
                throw new InvalidDataException("Checksum");

            var recovery = Read(zip, RecoveryEntry);
            return (ProjectFormat.Deserialize(json),
                recovery is null ? null : ProjectFormat.DeserializeRecovery(recovery));
        }
        catch (Exception e) when (e is not ProjectFileException and not OutOfMemoryException)
        {
            // The file is already in memory, so every failure here is about its content.
            throw new ProjectFileException(ProjectFileError.Damaged, e);
        }
    }

    private static void Write(ZipArchive zip, string name, byte[] content)
    {
        using var stream = zip.CreateEntry(name).Open();
        stream.Write(content);
    }

    private static byte[]? Read(ZipArchive zip, string name)
    {
        if (zip.GetEntry(name) is not { } entry) return null;

        // The size in the header cannot be trusted, so the limit applies to what is actually read.
        using var stream = entry.Open();
        using var content = new MemoryStream();
        var buffer = new byte[81920];
        int count;
        while ((count = stream.Read(buffer)) > 0)
        {
            if (content.Length + count > MaxBytes) throw new InvalidDataException("Too large");
            content.Write(buffer, 0, count);
        }

        return content.ToArray();
    }
}
