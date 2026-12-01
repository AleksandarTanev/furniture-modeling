using Furniture.Core.Cabinets;
using Furniture.Core.Editing;
using Furniture.Storage;
using Xunit;

namespace Furniture.Storage.Tests;

public sealed class RecoveryStoreTests : IDisposable
{
    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    private static Project Create(decimal width = 800m) =>
        Project.From(new CabinetDocument(new(width, 720m, 560m), WorkshopStandards.Default));

    /// <summary>Releasing the lock without clearing is what Windows does when a program crashes.</summary>
    private void Crash(decimal width, string? path = null)
    {
        using var store = new RecoveryStore(_folder.Path);
        store.Save(Create(width), path);
    }

    private int CountAbandoned()
    {
        using var store = new RecoveryStore(_folder.Path);
        var found = store.FindAbandoned();
        foreach (var project in found) project.Dispose();
        return found.Count;
    }

    [Fact]
    public void Nothing_is_found_at_first_start()
    {
        using var store = new RecoveryStore(_folder.File("does-not-exist"));
        Assert.Empty(store.FindAbandoned());
    }

    [Fact]
    public void Work_survives_a_crash()
    {
        Crash(900m, @"C:\x\a.furn");
        using var store = new RecoveryStore(_folder.Path);
        using var found = Assert.Single(store.FindAbandoned());
        Assert.Equal(900m, found.Project.Cabinet.Width);
        Assert.Equal(@"C:\x\a.furn", found.Info.OriginalPath);
    }

    [Fact]
    public void A_running_program_is_not_offered()
    {
        using var running = new RecoveryStore(_folder.Path);
        running.Save(Create(), null);
        Assert.Equal(0, CountAbandoned());
    }

    [Fact]
    public void Two_programs_are_never_offered_the_same_work()
    {
        Crash(900m);
        using var first = new RecoveryStore(_folder.Path);
        using var found = Assert.Single(first.FindAbandoned());
        Assert.Equal(0, CountAbandoned());
    }

    [Fact]
    public void Work_that_is_not_deleted_is_offered_again()
    {
        Crash(900m);
        Assert.Equal(1, CountAbandoned());
        Assert.Equal(1, CountAbandoned());
    }

    [Fact]
    public void Deleted_work_is_not_offered_again()
    {
        Crash(900m);
        using (var store = new RecoveryStore(_folder.Path))
        using (var found = Assert.Single(store.FindAbandoned()))
            found.Delete();
        Assert.Equal(0, CountAbandoned());
        Assert.Empty(Directory.GetFiles(_folder.Path));
    }

    [Fact]
    public void Cleared_work_is_not_offered()
    {
        using (var store = new RecoveryStore(_folder.Path))
        {
            store.Save(Create(), null);
            store.Clear();
        }

        Assert.Equal(0, CountAbandoned());
        Assert.Empty(Directory.GetFiles(_folder.Path));
    }

    [Fact]
    public void Saving_again_replaces_the_earlier_recovery()
    {
        using (var store = new RecoveryStore(_folder.Path))
        {
            store.Save(Create(900m), null);
            store.Save(Create(1000m), null);
        }

        using var next = new RecoveryStore(_folder.Path);
        using var found = Assert.Single(next.FindAbandoned());
        Assert.Equal(1000m, found.Project.Cabinet.Width);
    }

    [Fact]
    public void The_newest_work_comes_first()
    {
        Crash(900m);
        Thread.Sleep(20);
        Crash(1000m);
        using var store = new RecoveryStore(_folder.Path);
        var found = store.FindAbandoned();
        Assert.Equal([1000m, 900m], found.Select(f => f.Project.Cabinet.Width));
        foreach (var project in found) project.Dispose();
    }

    [Fact]
    public void A_damaged_recovery_file_is_skipped_and_kept()
    {
        Crash(900m);
        var damaged = _folder.File("bad.recovery.furn");
        File.WriteAllText(damaged, "not a project");
        Assert.Equal(1, CountAbandoned());
        Assert.True(File.Exists(damaged));
    }
}
