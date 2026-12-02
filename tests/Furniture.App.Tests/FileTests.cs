using System.IO;
using Furniture.App.ViewModels;
using Furniture.Core.Cabinets;
using Furniture.Core.Parts;
using Furniture.Storage;
using Xunit;

namespace Furniture.App.Tests;

public sealed class FakeDialogs : IDialogs
{
    public SaveChoice SaveAnswer { get; set; } = SaveChoice.Cancel;

    public RecoverChoice RecoverAnswer { get; set; } = RecoverChoice.Later;

    public string? Path { get; set; }

    public int SaveQuestions { get; private set; }

    public int RecoverQuestions { get; private set; }

    public List<string> Errors { get; } = [];

    public SaveChoice AskSave(string projectName)
    {
        SaveQuestions++;
        return SaveAnswer;
    }

    public RecoverChoice AskRecover(string projectName, DateTimeOffset savedAt)
    {
        RecoverQuestions++;
        return RecoverAnswer;
    }

    public string? PickOpen() => Path;

    public IReadOnlyList<string> OpenMany { get; set; } = [];

    public IReadOnlyList<string> PickOpenMany() => OpenMany;

    public string? ExportPath { get; set; }

    public string? PickExport(string suggestedName, string extension) => ExportPath;

    public DrawingsViewModel? Drawings { get; private set; }

    public void ShowDrawings(DrawingsViewModel drawings) => Drawings = drawings;

    public LabelsViewModel? Labels { get; private set; }

    public void ShowLabels(LabelsViewModel labels) => Labels = labels;

    public CuttingViewModel? Cutting { get; private set; }

    public void ShowCutting(CuttingViewModel cutting) => Cutting = cutting;

    public FittingModelsViewModel? Models { get; private set; }

    public void ShowModels(FittingModelsViewModel models) => Models = models;

    public int RoomWindows { get; private set; }

    public void ShowRoom(MainViewModel viewModel) => RoomWindows++;

    public string? PickSave(string suggestedName) => Path;

    public bool Overwrite { get; set; }

    public int OverwriteQuestions { get; private set; }

    public bool AskOverwrite(string projectName)
    {
        OverwriteQuestions++;
        return Overwrite;
    }

    public Func<WorkshopStandards, WorkshopStandards>? EditedLibrary { get; set; }

    public WorkshopStandards? EditLibrary(WorkshopStandards library) => EditedLibrary?.Invoke(library);

    public void ShowError(string message) => Errors.Add(message);
}

public sealed class FileTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("furniture-test-").FullName;
    private readonly FakeDialogs _dialogs = new();
    private readonly List<RecoveryStore> _stores = [];
    private readonly MainViewModel _vm;

    public FileTests() => _vm = Start();

    private string FilePath => Path.Combine(_folder, "cabinet.furn");

    private string RecoveryFolder => Path.Combine(_folder, "recovery");

    private int RecoveryFiles => Directory.Exists(RecoveryFolder)
        ? Directory.GetFiles(RecoveryFolder, "*.recovery.furn").Length : 0;

    private MainViewModel Start()
    {
        _stores.Add(new RecoveryStore(RecoveryFolder));
        return new MainViewModel(_dialogs, _stores[^1]);
    }

    private void Crash() => _stores[^1].Dispose();

    public void Dispose()
    {
        foreach (var store in _stores) store.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    private static void Edit(FieldViewModel field, string text)
    {
        field.BeginEdit();
        field.Text = text;
        field.EndEdit();
    }

    private void SaveToFile()
    {
        _dialogs.Path = FilePath;
        _vm.SaveCommand.Execute(null);
    }

    [Fact]
    public void A_new_project_is_unmodified() =>
        Assert.Equal((false, "Untitled - Furniture"), (_vm.IsModified, _vm.Title));

    [Fact]
    public void The_title_shows_the_name_and_unsaved_changes()
    {
        Edit(_vm.Width, "900");
        Assert.Equal("*Untitled - Furniture", _vm.Title);
        SaveToFile();
        Assert.Equal("cabinet - Furniture", _vm.Title);
        Edit(_vm.Width, "1000");
        Assert.Equal("*cabinet - Furniture", _vm.Title);
    }

    [Fact]
    public void Undoing_to_the_saved_state_is_unmodified_again()
    {
        SaveToFile();
        Edit(_vm.Width, "900");
        _vm.UndoCommand.Execute(null);
        Assert.False(_vm.IsModified);
        _vm.RedoCommand.Execute(null);
        Assert.True(_vm.IsModified);
    }

    [Fact]
    public void Undoing_past_the_saved_state_is_modified()
    {
        Edit(_vm.Width, "900");
        SaveToFile();
        _vm.UndoCommand.Execute(null);
        Assert.True(_vm.IsModified);
    }

    [Fact]
    public void Retyping_the_same_value_is_unmodified()
    {
        _vm.Width.BeginEdit();
        foreach (var text in new[] { "", "8", "80", "800" }) _vm.Width.Text = text;
        _vm.Width.EndEdit();
        Assert.False(_vm.IsModified);
    }

    [Fact]
    public void A_saved_project_opens_identically_in_another_program()
    {
        Edit(_vm.Width, "900");
        Edit(_vm.Shelves, "3");
        SaveToFile();

        var other = Start();
        other.OpenCommand.Execute(null);
        Assert.Equal(_vm.Parts, other.Parts);
        Assert.Equal(_vm.Rows, other.Rows);
        Assert.Equal(("900", "3"), (other.Width.Text, other.Shelves.Text));
        Assert.False(other.IsModified);
        Assert.False(other.UndoCommand.CanExecute(null));
    }

    [Fact]
    public void Save_uses_the_same_file_again()
    {
        SaveToFile();
        Edit(_vm.Width, "900");
        _dialogs.Path = null; // the dialog would be cancelled
        _vm.SaveCommand.Execute(null);
        Assert.Equal(900m, ProjectStore.Load(FilePath).Cabinet.Width);
    }

    [Fact]
    public void Save_as_continues_with_the_new_file()
    {
        SaveToFile();
        Edit(_vm.Width, "900");
        _dialogs.Path = Path.Combine(_folder, "second.furn");
        _vm.SaveAsCommand.Execute(null);
        Assert.Equal("second - Furniture", _vm.Title);
        Assert.Equal(800m, ProjectStore.Load(FilePath).Cabinet.Width);
    }

    [Fact]
    public void Cancelling_the_save_dialog_keeps_the_changes_unsaved()
    {
        Edit(_vm.Width, "900");
        _vm.SaveCommand.Execute(null);
        Assert.True(_vm.IsModified);
    }

    [Fact]
    public void Saving_while_typing_saves_the_typed_value()
    {
        _vm.Width.BeginEdit();
        _vm.Width.Text = "900";
        SaveToFile();
        Assert.Equal(900m, ProjectStore.Load(FilePath).Cabinet.Width);
        Assert.False(_vm.IsModified);
        _vm.Width.Text = "1000";
        Assert.True(_vm.IsModified);
        _vm.UndoCommand.Execute(null);
        Assert.Equal("900", _vm.Width.Text);
        Assert.False(_vm.IsModified);
    }

    [Fact]
    public void Saving_with_invalid_text_never_saves_a_half_typed_value()
    {
        _vm.Doors.BeginEdit();
        foreach (var text in new[] { "2", "21", "214", "2147" }) _vm.Doors.Text = text;
        SaveToFile();
        Assert.Equal(2, ProjectStore.Load(FilePath).Cabinet.DoorCount);
        Assert.Equal("2", _vm.Doors.Text);
    }

    [Fact]
    public void A_failed_save_is_reported_and_stays_unsaved()
    {
        Edit(_vm.Width, "900");
        _dialogs.Path = Path.Combine(_folder, "missing-folder", "a.furn");
        _vm.SaveCommand.Execute(null);
        Assert.Single(_dialogs.Errors);
        Assert.True(_vm.IsModified);
        Assert.Equal("*Untitled - Furniture", _vm.Title);
    }

    [Theory]
    [InlineData("damaged")]
    [InlineData("missing")]
    public void A_file_that_cannot_be_opened_is_reported_and_the_project_stays(string kind)
    {
        _dialogs.Path = FilePath;
        if (kind == "damaged") File.WriteAllText(FilePath, "not a project");
        var parts = _vm.Parts;
        _vm.OpenCommand.Execute(null);
        Assert.Contains(FilePath, Assert.Single(_dialogs.Errors));
        Assert.Same(parts, _vm.Parts);
        Assert.Equal("Untitled - Furniture", _vm.Title);
    }

    [Fact]
    public void Nothing_is_asked_when_there_are_no_changes()
    {
        _vm.NewCommand.Execute(null);
        Assert.True(_vm.TryClose());
        Assert.Equal(0, _dialogs.SaveQuestions);
    }

    [Theory]
    [InlineData(SaveChoice.Cancel, false, "900")]
    [InlineData(SaveChoice.Discard, true, "800")]
    public void New_asks_about_changes(SaveChoice answer, bool replaced, string width)
    {
        Edit(_vm.Width, "900");
        _dialogs.SaveAnswer = answer;
        _vm.NewCommand.Execute(null);
        Assert.Equal(width, _vm.Width.Text);
        Assert.Equal(replaced, !_vm.IsModified);
        Assert.Equal(1, _dialogs.SaveQuestions);
    }

    [Theory]
    [InlineData(SaveChoice.Cancel, false)]
    [InlineData(SaveChoice.Discard, true)]
    public void Closing_asks_about_changes(SaveChoice answer, bool closes)
    {
        Edit(_vm.Width, "900");
        _dialogs.SaveAnswer = answer;
        Assert.Equal(closes, _vm.TryClose());
        Assert.Equal(closes ? 0 : 1, RecoveryFiles);
    }

    [Fact]
    public void Closing_with_save_writes_the_file()
    {
        Edit(_vm.Width, "900");
        _dialogs.SaveAnswer = SaveChoice.Save;
        _dialogs.Path = FilePath;
        Assert.True(_vm.TryClose());
        Assert.Equal(900m, ProjectStore.Load(FilePath).Cabinet.Width);
        Assert.Equal(0, RecoveryFiles);
    }

    [Fact]
    public void Closing_stays_open_if_the_save_fails_or_is_cancelled()
    {
        Edit(_vm.Width, "900");
        _dialogs.SaveAnswer = SaveChoice.Save;
        Assert.False(_vm.TryClose());
        _dialogs.Path = Path.Combine(_folder, "missing-folder", "a.furn");
        Assert.False(_vm.TryClose());
    }

    [Fact]
    public void Closing_while_typing_notices_the_change()
    {
        _vm.Width.BeginEdit();
        _vm.Width.Text = "900";
        Assert.False(_vm.TryClose());
        Assert.Equal(1, _dialogs.SaveQuestions);
    }

    [Fact]
    public void New_clears_undo_and_keeps_typing_as_one_step()
    {
        _vm.Width.BeginEdit();
        _vm.Width.Text = "900";
        _dialogs.SaveAnswer = SaveChoice.Discard;
        _vm.NewCommand.Execute(null);
        Assert.False(_vm.UndoCommand.CanExecute(null));
        foreach (var text in new[] { "100", "1000" }) _vm.Width.Text = text;
        _vm.Width.EndEdit();
        _vm.UndoCommand.Execute(null);
        Assert.Equal("800", _vm.Width.Text);
        Assert.False(_vm.IsModified);
    }

    [Fact]
    public void Work_survives_a_crash()
    {
        SaveToFile();
        Edit(_vm.Width, "900");
        Edit(_vm.Shelves, "3");
        Assert.True(_vm.Autosave());
        var parts = _vm.Parts;
        Crash();

        _dialogs.RecoverAnswer = RecoverChoice.Restore;
        var next = Start();
        next.RecoverAtStart();
        Assert.Equal(parts, next.Parts);
        Assert.True(next.IsModified);
        Assert.Equal("*cabinet - Furniture", next.Title);
        Assert.Equal(800m, ProjectStore.Load(FilePath).Cabinet.Width); // the saved file is untouched
        Assert.Equal(1, RecoveryFiles);

        // A second crash straight after recovery must not lose it either.
        Crash();
        var third = Start();
        third.RecoverAtStart();
        Assert.Equal(parts, third.Parts);

        third.SaveCommand.Execute(null);
        Assert.Equal(900m, ProjectStore.Load(FilePath).Cabinet.Width);
        Assert.Equal(0, RecoveryFiles);
    }

    [Theory]
    [InlineData(RecoverChoice.Delete, 0)]
    [InlineData(RecoverChoice.Later, 1)]
    public void Recovery_can_be_refused(RecoverChoice answer, int filesLeft)
    {
        Edit(_vm.Width, "900");
        _vm.Autosave();
        Crash();
        _dialogs.RecoverAnswer = answer;
        var next = Start();
        next.RecoverAtStart();
        Assert.Equal("800", next.Width.Text);
        Assert.False(next.IsModified);
        Assert.Equal(filesLeft, RecoveryFiles);
    }

    [Fact]
    public void Only_one_project_is_restored_and_the_others_wait()
    {
        Edit(_vm.Width, "900");
        _vm.Autosave();
        Crash();
        var second = Start();
        Edit(second.Width, "1000");
        second.Autosave();
        Crash();

        _dialogs.RecoverAnswer = RecoverChoice.Restore;
        var third = Start();
        third.RecoverAtStart();
        Assert.Equal("1000", third.Width.Text);
        Assert.Equal(1, _dialogs.RecoverQuestions);
        Assert.Equal(2, RecoveryFiles);
    }

    [Fact]
    public void Autosave_writes_nothing_without_changes()
    {
        Assert.True(_vm.Autosave());
        Assert.Equal(0, RecoveryFiles);
    }

    [Fact]
    public void Undoing_to_the_saved_state_removes_the_recovery()
    {
        Edit(_vm.Width, "900");
        _vm.Autosave();
        _vm.UndoCommand.Execute(null);
        _vm.Autosave();
        Assert.Equal(0, RecoveryFiles);
        _vm.RedoCommand.Execute(null);
        _vm.Autosave();
        Assert.Equal(1, RecoveryFiles);
    }

    [Fact]
    public void Discarding_for_a_new_project_removes_the_recovery()
    {
        Edit(_vm.Width, "900");
        _vm.Autosave();
        _dialogs.SaveAnswer = SaveChoice.Discard;
        _vm.NewCommand.Execute(null);
        Assert.Equal(0, RecoveryFiles);
    }

    [Fact]
    public void Discarding_and_then_cancelling_the_open_dialog_keeps_the_work()
    {
        Edit(_vm.Width, "900");
        _dialogs.SaveAnswer = SaveChoice.Discard;
        _vm.OpenCommand.Execute(null);
        Assert.Equal("900", _vm.Width.Text);
        Assert.True(_vm.IsModified);
        Assert.Equal(1, RecoveryFiles);
    }

    [Fact]
    public void A_failed_autosave_shows_a_warning_until_it_works()
    {
        File.WriteAllText(RecoveryFolder, "a file where the folder should be");
        Edit(_vm.Width, "900");
        Assert.False(_vm.Autosave());
        Assert.NotEqual("", _vm.AutosaveWarning);
        File.Delete(RecoveryFolder);
        Assert.True(_vm.Autosave());
        Assert.Equal("", _vm.AutosaveWarning);
    }

    [Fact]
    public void Opening_the_same_file_again_shows_every_part()
    {
        SaveToFile();
        _vm.SelectPart(_vm.Parts[0].Id);
        _vm.HidePartCommand.Execute(null);
        _vm.OpenCommand.Execute(null);
        Assert.Empty(_vm.HiddenParts);
    }

    [Fact]
    public void An_opened_project_keeps_its_part_ids_when_edited()
    {
        SaveToFile();
        var ids = _vm.Parts.Select(p => p.Id).ToList();
        _vm.OpenCommand.Execute(null);
        Edit(_vm.Width, "900");
        Assert.Equal(ids, _vm.Parts.Select(p => p.Id));
        Assert.Contains(_vm.Parts, p => p.Kind == PartKind.Back);
    }
}
