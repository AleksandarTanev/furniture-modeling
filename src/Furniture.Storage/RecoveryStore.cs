namespace Furniture.Storage;

/// <summary>
/// Recovery files of unsaved work, one per running program. Each program holds a lock file while it runs.
/// Windows releases the lock when the program ends in any way, so a recovery file without a lock was left by a crash.
/// </summary>
public sealed class RecoveryStore(string directory) : IDisposable
{
    private const string FileSuffix = ".recovery.furn";
    private const string LockSuffix = ".lock";

    private readonly string _id = Guid.NewGuid().ToString("N");
    private FileStream? _lock;

    private string OwnFile => Path.Combine(directory, _id + FileSuffix);

    /// <exception cref="IOException">The file cannot be written.</exception>
    /// <exception cref="UnauthorizedAccessException">The file cannot be written.</exception>
    public void Save(Project project, string? originalPath)
    {
        Directory.CreateDirectory(directory);
        _lock ??= OpenLock(_id);
        ProjectStore.Save(OwnFile, project, new RecoveryInfo(originalPath, DateTimeOffset.Now));
    }

    /// <summary>Removes the recovery file of this program, because there is no unsaved work.</summary>
    public void Clear() => TryDelete(OwnFile);

    /// <summary>
    /// Work left by crashed programs, newest first. Each result is reserved for this program until disposed.
    /// Files that cannot be read are skipped and kept.
    /// </summary>
    public IReadOnlyList<AbandonedProject> FindAbandoned()
    {
        if (!Directory.Exists(directory)) return [];

        var found = new List<AbandonedProject>();
        foreach (var file in Directory.GetFiles(directory, "*" + FileSuffix))
        {
            var id = Path.GetFileName(file)[..^FileSuffix.Length];
            if (id == _id) continue;

            FileStream? reserved = null;
            try
            {
                reserved = OpenLock(id);
                var (project, info) = ProjectStore.LoadRecovery(file);
                found.Add(new AbandonedProject(file, project, info, reserved));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ProjectFileException)
            {
                // In use by a running program, or unreadable.
                reserved?.Dispose();
            }
        }

        return found.OrderByDescending(a => a.Info.SavedAt).ToList();
    }

    public void Dispose() => _lock?.Dispose();

    private FileStream OpenLock(string id) => new(
        Path.Combine(directory, id + LockSuffix), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None,
        bufferSize: 1, FileOptions.DeleteOnClose);

    internal static void TryDelete(string file)
    {
        try
        {
            File.Delete(file);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // At worst, old work is offered again at the next start.
        }
    }
}

public sealed class AbandonedProject : IDisposable
{
    private readonly string _file;
    private readonly FileStream _lock;

    internal AbandonedProject(string file, Project project, RecoveryInfo info, FileStream reserved)
    {
        (_file, Project, Info, _lock) = (file, project, info, reserved);
    }

    public Project Project { get; }

    public RecoveryInfo Info { get; }

    public void Delete() => RecoveryStore.TryDelete(_file);

    public void Dispose() => _lock.Dispose();
}
