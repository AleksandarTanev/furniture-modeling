using System.IO;
using Furniture.App.ViewModels;
using Furniture.Core.Cabinets;
using Furniture.Core.Editing;
using Furniture.Storage;
using Xunit;

namespace Furniture.App.Tests;

/// <summary>The app and another program (a second window, or the command-line tool) with the same file.</summary>
public sealed class ProjectLockTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("furniture-test-").FullName;
    private readonly FakeDialogs _dialogs = new();
    private readonly ProjectLocks _locks;
    private readonly List<RecoveryStore> _stores = [];
    private readonly MainViewModel _vm;

    public ProjectLockTests()
    {
        _locks = new ProjectLocks(Path.Combine(_folder, "locks"));
        _vm = Start();
        _dialogs.Path = FilePath;
    }

    private string FilePath => Path.Combine(_folder, "a.furn");

    private bool IsLocked(string? path = null)
    {
        using var reserved = _locks.TryLock(path ?? FilePath);
        return reserved is null;
    }

    private MainViewModel Start()
    {
        _stores.Add(new RecoveryStore(Path.Combine(_folder, "recovery")));
        return new MainViewModel(_dialogs, _stores[^1], null, _locks);
    }

    public void Dispose()
    {
        _vm.ReleaseProject();
        foreach (var store in _stores) store.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    private static void Edit(FieldViewModel field, string text)
    {
        field.BeginEdit();
        field.Text = text;
        field.EndEdit();
    }

    private void ChangeOutside(decimal width) => ProjectStore.Save(
        FilePath, Project.From(new CabinetDocument(new(width, 720m, 560m), WorkshopStandards.Default)));

    private decimal SavedWidth => ProjectStore.Load(FilePath).Cabinet.Width;

    [Fact]
    public void A_file_is_locked_while_it_is_open()
    {
        Assert.False(IsLocked());
        _vm.SaveCommand.Execute(null);
        Assert.True(IsLocked());
        _vm.NewCommand.Execute(null);
        Assert.False(IsLocked());
        _vm.OpenCommand.Execute(null);
        Assert.True(IsLocked());
        _vm.ReleaseProject();
        Assert.False(IsLocked());
    }

    [Fact]
    public void Save_as_moves_the_lock()
    {
        _vm.SaveCommand.Execute(null);
        var second = Path.Combine(_folder, "b.furn");
        _dialogs.Path = second;
        _vm.SaveAsCommand.Execute(null);
        Assert.Equal((false, true), (IsLocked(), IsLocked(second)));
    }

    [Fact]
    public void Other_spellings_of_the_path_are_the_same_file()
    {
        _vm.SaveCommand.Execute(null);
        Assert.True(IsLocked(FilePath.ToUpperInvariant()));
        Assert.True(IsLocked(Path.Combine(_folder, "x", "..", "a.furn")));
    }

    [Fact]
    public void Opening_the_open_file_again_works_and_keeps_the_lock()
    {
        _vm.SaveCommand.Execute(null);
        _vm.OpenCommand.Execute(null);
        Assert.Empty(_dialogs.Errors);
        Assert.True(IsLocked());
    }

    [Fact]
    public void A_file_in_use_is_not_opened()
    {
        ChangeOutside(900m);
        using var other = _locks.TryLock(FilePath);
        _vm.OpenCommand.Execute(null);
        Assert.Single(_dialogs.Errors);
        Assert.Equal(("800", "Untitled - Furniture"), (_vm.Width.Text, _vm.Title));
    }

    [Fact]
    public void A_file_in_use_is_not_replaced()
    {
        ChangeOutside(900m);
        using var other = _locks.TryLock(FilePath);
        _vm.SaveCommand.Execute(null);
        Assert.Single(_dialogs.Errors);
        Assert.Equal(900m, SavedWidth);
    }

    [Fact]
    public void A_damaged_file_does_not_stay_locked()
    {
        File.WriteAllText(FilePath, "x");
        _vm.OpenCommand.Execute(null);
        Assert.Single(_dialogs.Errors);
        Assert.False(IsLocked());
    }

    [Fact]
    public void A_failed_open_keeps_the_lock_of_the_open_project()
    {
        _vm.SaveCommand.Execute(null);
        _dialogs.Path = Path.Combine(_folder, "bad.furn");
        File.WriteAllText(_dialogs.Path, "x");
        _vm.OpenCommand.Execute(null);
        Assert.True(IsLocked());
    }

    [Theory]
    [InlineData(false, 900, true)]
    [InlineData(true, 1000, false)]
    public void Saving_over_an_outside_change_asks_first(bool overwrite, int width, bool modified)
    {
        _vm.SaveCommand.Execute(null);
        ChangeOutside(900m);
        Edit(_vm.Width, "1000");
        _dialogs.Overwrite = overwrite;
        _vm.SaveCommand.Execute(null);
        Assert.Equal((1, (decimal)width, modified), (_dialogs.OverwriteQuestions, SavedWidth, _vm.IsModified));
    }

    [Fact]
    public void Saving_without_an_outside_change_does_not_ask()
    {
        _vm.SaveCommand.Execute(null);
        Edit(_vm.Width, "900");
        _vm.SaveCommand.Execute(null);
        _vm.OpenCommand.Execute(null);
        Edit(_vm.Width, "1000");
        _vm.SaveCommand.Execute(null);
        Assert.Equal((0, 1000m), (_dialogs.OverwriteQuestions, SavedWidth));
    }

    [Fact]
    public void A_file_that_was_deleted_is_written_again()
    {
        _vm.SaveCommand.Execute(null);
        File.Delete(FilePath);
        Edit(_vm.Width, "900");
        _vm.SaveCommand.Execute(null);
        Assert.Equal((0, 900m), (_dialogs.OverwriteQuestions, SavedWidth));
    }

    [Fact]
    public void Refusing_to_overwrite_keeps_the_window_open()
    {
        _vm.SaveCommand.Execute(null);
        ChangeOutside(900m);
        Edit(_vm.Width, "1000");
        _dialogs.SaveAnswer = SaveChoice.Save;
        Assert.False(_vm.TryClose());
    }

    [Theory]
    [InlineData(false, "*a - Furniture")]
    [InlineData(true, "*Untitled - Furniture")]
    public void Recovered_work_never_takes_a_file_that_is_in_use(bool inUse, string title)
    {
        _vm.SaveCommand.Execute(null);
        Edit(_vm.Width, "900");
        _vm.Autosave();
        _stores[0].Dispose(); // the crash
        _vm.ReleaseProject();

        using var other = inUse ? _locks.TryLock(FilePath) : null;
        _dialogs.RecoverAnswer = RecoverChoice.Restore;
        var next = Start();
        next.RecoverAtStart();
        Assert.Equal((title, "900"), (next.Title, next.Width.Text));
        next.ReleaseProject();
    }
}
