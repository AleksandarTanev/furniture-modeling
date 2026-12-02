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
    private readonly ProjectLocks? _locks;
    private string? _path;

    /// <summary>Keeps other programs from changing the open file.</summary>
    private IDisposable? _lock;

    /// <summary>The content of the file when it was last read or written.</summary>
    private string? _stamp;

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
                        Restore(item);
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

    private void Restore(AbandonedProject item)
    {
        var (path, reserved) = (item.Info.OriginalPath, (IDisposable?)null);

        // If the file is in use, the work becomes a project without a file, so that nothing is overwritten.
        if (path is not null && !TryReserve(path, out reserved)) path = null;
        Show(item.Project.ToDocument(), path, saved: false, reserved);
    }

    /// <summary>Lets other programs change the file again. Called when the window closes.</summary>
    public void ReleaseProject() => _lock?.Dispose();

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
        if (!ConfirmReplace() || (_isLibraryUsable && !ReloadLibrary())) return;
        Show(CreateDocument(), null, saved: true, null);
    }

    [RelayCommand]
    private void Open()
    {
        if (!ConfirmReplace() || _dialogs.PickOpen() is not { } path) return;

        IDisposable? reserved = null;
        try
        {
            if (IsOpen(path))
            {
                Show(ProjectStore.Load(path).ToDocument(), path, saved: true, _lock);
            }
            else if (TryReserve(path, out reserved))
            {
                Show(ProjectStore.Load(path).ToDocument(), path, saved: true, reserved);
                reserved = null;
            }
            else
            {
                _dialogs.ShowError(string.Format(Text.Get("FileInUse"), path));
            }
        }
        catch (ProjectFileException e)
        {
            _dialogs.ShowError(string.Format(Text.Get("File" + e.Error), path));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _dialogs.ShowError(string.Format(Text.Get("FileCannotOpen"), path, e.Message));
        }
        finally
        {
            reserved?.Dispose();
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
        var isOpen = IsOpen(path);

        // A file that was deleted or moved away is simply written again.
        if (isOpen && _stamp is not null && FileStamp.Of(path) is { } now && now != _stamp
            && !_dialogs.AskOverwrite(ProjectName))
            return false;

        IDisposable? reserved = null;
        if (!isOpen && !TryReserve(path, out reserved))
        {
            _dialogs.ShowError(string.Format(Text.Get("FileInUse"), path));
            return false;
        }

        try
        {
            ProjectStore.Save(path, Project.From(_document));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ProjectFileException)
        {
            reserved?.Dispose();
            _dialogs.ShowError(string.Format(Text.Get("FileCannotSave"), path, e.Message));
            return false;
        }

        if (!isOpen) UseLock(reserved);
        _path = path;
        _stamp = FileStamp.Of(path);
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

    private bool IsOpen(string path) => _path is not null
        && string.Equals(Path.GetFullPath(path), Path.GetFullPath(_path), StringComparison.OrdinalIgnoreCase);

    /// <summary>Returns false if another program uses the file. Works without a lock if locks are not possible.</summary>
    private bool TryReserve(string path, out IDisposable? reserved)
    {
        reserved = null;
        if (_locks is null) return true;

        try
        {
            reserved = _locks.TryLock(path);
            return reserved is not null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return true;
        }
    }

    private void UseLock(IDisposable? reserved)
    {
        if (!ReferenceEquals(_lock, reserved)) _lock?.Dispose();
        _lock = reserved;
    }

    private void Show(CabinetDocument document, string? path, bool saved, IDisposable? reserved)
    {
        var grouping = _document.IsGrouping;
        _document.Changed -= OnDocumentChanged;
        _document = document;
        _document.Changed += OnDocumentChanged;
        SelectedPartId = null;
        _hidden.Clear();
        if (grouping) _document.BeginGroup();

        Notice = "";
        UseLock(reserved);
        _path = path;
        _stamp = saved && path is not null ? FileStamp.Of(path) : null;
        _savedState = saved ? document.CurrentState : null;
        ClearRecovery();
        ShowCabinet();
        RestoreFields();
        EndIsolation();
    }

    private void ClearRecovery()
    {
        _recovery.Clear();
        _autosavedState = null;
    }

    /// <summary>With several designs, the current one is named too.</summary>
    private void UpdateTitle() =>
        Title = $"{(IsModified ? "*" : "")}{ProjectName}{(_document.Designs.Count > 1 ? $" ({_document.Design.Name})" : "")} - {Text.Get("AppTitle")}";

    private static string NameOf(string? path) =>
        path is null ? Text.Get("Untitled") : Path.GetFileNameWithoutExtension(path);
}
