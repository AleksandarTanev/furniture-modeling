using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Furniture.App.Resources;
using Furniture.Core.Cabinets;
using Furniture.Core.Editing;
using Furniture.Storage;

namespace Furniture.App.ViewModels;

/// <summary>New, open, save, autosave and recovery.</summary>
public sealed partial class MainViewModel
{
    private string? _path;

    /// <summary>The state that is in the file. Null if no file has it, as after recovery.</summary>
    private object? _savedState;

    private object? _autosavedState;

    [ObservableProperty]
    private string _title = "";

    [ObservableProperty]
    private string _autosaveWarning = "";

    public bool IsModified => !ReferenceEquals(_savedState, _document.CurrentState);

    private string ProjectName => NameOf(_path);

    /// <summary>Offers work that a crashed program left behind. Called once, after the window is shown.</summary>
    public void RecoverAtStart()
    {
        var abandoned = _recovery.FindAbandoned();
        var restored = false;
        foreach (var item in abandoned)
        {
            using (item)
            {
                if (restored) continue; // Stays for the next start.

                switch (_dialogs.AskRecover(NameOf(item.Info.OriginalPath), item.Info.SavedAt))
                {
                    case RecoverChoice.Restore:
                        Show(item.Project.ToDocument(), item.Info.OriginalPath, saved: false);
                        restored = true;
                        if (Autosave()) item.Delete();
                        break;
                    case RecoverChoice.Delete:
                        item.Delete();
                        break;
                }
            }
        }
    }

    /// <summary>Keeps unsaved work in a recovery file. Returns false if that failed.</summary>
    public bool Autosave()
    {
        if (!IsModified)
        {
            ClearRecovery();
            AutosaveWarning = "";
            return true;
        }

        var state = _document.CurrentState;
        if (ReferenceEquals(state, _autosavedState)) return true;

        try
        {
            _recovery.Save(Project.From(_document), _path);
            _autosavedState = state;
            AutosaveWarning = "";
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ProjectFileException)
        {
            AutosaveWarning = Text.Get("AutosaveFailed");
            return false;
        }
    }

    /// <summary>Called before the window closes. Returns false if it must stay open.</summary>
    public bool TryClose()
    {
        if (!ConfirmReplace()) return false;
        ClearRecovery();
        return true;
    }

    [RelayCommand]
    private void New()
    {
        if (ConfirmReplace()) Show(CreateDocument(), null, saved: true);
    }

    [RelayCommand]
    private void Open()
    {
        if (!ConfirmReplace() || _dialogs.PickOpen() is not { } path) return;

        try
        {
            Show(ProjectStore.Load(path).ToDocument(), path, saved: true);
        }
        catch (ProjectFileException e)
        {
            _dialogs.ShowError(string.Format(Text.Get("File" + e.Error), path));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _dialogs.ShowError(string.Format(Text.Get("FileCannotOpen"), path, e.Message));
        }
    }

    [RelayCommand]
    private void Save() => TrySave();

    [RelayCommand]
    private void SaveAs() => TrySaveAs();

    private bool TrySave()
    {
        CommitEdits();
        return _path is null ? TrySaveAs() : WriteTo(_path);
    }

    private bool TrySaveAs()
    {
        CommitEdits();
        return _dialogs.PickSave(ProjectName) is { } path && WriteTo(path);
    }

    private bool WriteTo(string path)
    {
        try
        {
            ProjectStore.Save(path, Project.From(_document));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ProjectFileException)
        {
            _dialogs.ShowError(string.Format(Text.Get("FileCannotSave"), path, e.Message));
            return false;
        }

        _path = path;
        _savedState = _document.CurrentState;
        ClearRecovery();
        UpdateTitle();
        return true;
    }

    /// <summary>Asks about unsaved changes. Returns false if the current project must stay.</summary>
    private bool ConfirmReplace()
    {
        CommitEdits();
        if (!IsModified) return true;

        Autosave(); // The question may stay open for long, or Windows may be shutting down.
        return _dialogs.AskSave(ProjectName) switch
        {
            SaveChoice.Save => TrySave(),
            SaveChoice.Discard => true,
            _ => false,
        };
    }

    /// <summary>
    /// Finishes typing. The menu and shortcuts do not take the focus from a text field, so it is not left by itself.
    /// </summary>
    private void CommitEdits()
    {
        var grouping = _document.IsGrouping;
        if (HasInvalidText) _document.RevertGroup();
        _document.EndGroup();
        if (grouping) _document.BeginGroup();
        RestoreFields();
    }

    private void Show(CabinetDocument document, string? path, bool saved)
    {
        var grouping = _document.IsGrouping;
        _document.Changed -= OnDocumentChanged;
        _document = document;
        _document.Changed += OnDocumentChanged;
        SelectedPartId = null;
        _hidden.Clear();
        if (grouping) _document.BeginGroup();

        _path = path;
        _savedState = saved ? document.CurrentState : null;
        ClearRecovery();
        ShowCabinet();
        RestoreFields();
    }

    private void ClearRecovery()
    {
        _recovery.Clear();
        _autosavedState = null;
    }

    private void UpdateTitle() =>
        Title = $"{(IsModified ? "*" : "")}{ProjectName} - {Text.Get("AppTitle")}";

    private static CabinetDocument CreateDocument() =>
        new(new CabinetParameters(800m, 720m, 560m), WorkshopStandards.Default);

    private static string NameOf(string? path) =>
        path is null ? Text.Get("Untitled") : Path.GetFileNameWithoutExtension(path);
}
