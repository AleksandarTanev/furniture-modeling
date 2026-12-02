using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Furniture.App.Resources;
using Furniture.Core.Cabinets;

namespace Furniture.App.ViewModels;

public sealed record DesignChoice(string Name, DesignId Id);

/// <summary>
/// The designs of the project. The main window edits the current one; choosing another is not a change of the project.
/// </summary>
public sealed partial class MainViewModel
{
    private DesignId? _shownDesign;

    [ObservableProperty]
    private IReadOnlyList<DesignChoice> _designChoices = [];

    public DesignChoice? SelectedDesign
    {
        get => DesignChoices.FirstOrDefault(d => d.Id == _document.Design.Id);
        set
        {
            if (value is not null) SelectDesign(value.Id);
        }
    }

    public FieldViewModel DesignName { get; private set; } = null!;

    private void CreateDesignFields() => DesignName = new FieldViewModel(
        () => _document,
        () => _document.Design.Name,
        text => _document.RenameDesign(_document.Design.Id, text) is { } error ? Describe(error) : null,
        Refresh);

    /// <summary>Shows another design in the main window, for example the design of a piece in the room.</summary>
    public void SelectDesign(DesignId design)
    {
        CommitEdits();
        if (_document.Select(design) is { } error) ErrorMessage = Describe(error);
    }

    /// <summary>A new cabinet of 800 × 720 × 560 with the standards of the project.</summary>
    [RelayCommand]
    private void NewDesign()
    {
        CommitEdits();
        var error = _document.AddDesign(new Design(DesignId.New(), FreeName(Text.Get("DesignNewName")), new CabinetParameters(800m, 720m, 560m)));
        if (error is { } e) ErrorMessage = Describe(e);
    }

    /// <summary>A copy of the current design, with new part IDs.</summary>
    [RelayCommand]
    private void CopyDesign()
    {
        CommitEdits();
        var escaped = _document.Design.Name.Replace("{", "{{", StringComparison.Ordinal).Replace("}", "}}", StringComparison.Ordinal);
        var name = FreeName(string.Format(CultureInfo.CurrentCulture, Text.Get("DesignCopyName"), escaped, "{0}"));
        var error = _document.CopyDesign(_document.Design.Id, DesignId.New(), name);
        if (error is { } e) ErrorMessage = Describe(e);
    }

    [RelayCommand(CanExecute = nameof(CanRemoveDesign))]
    private void RemoveDesign()
    {
        CommitEdits();
        if (_document.RemoveDesign(_document.Design.Id) is { } error) ErrorMessage = Describe(error);
    }

    private bool CanRemoveDesign => _document.Designs.Count > 1;

    /// <summary>The pattern with the first number, from 1, that no design has as its name.</summary>
    private string FreeName(string pattern)
    {
        var names = _document.Designs.Select(d => d.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        for (var i = 1; ; i++)
        {
            var name = string.Format(CultureInfo.CurrentCulture, pattern, i);
            if (!names.Contains(name) && Design.IsName(name)) return name;
        }
    }

    /// <summary>The list of designs; when another design became the current one, what was selected in the old one goes.</summary>
    private void ShowDesigns()
    {
        DesignChoices = _document.Designs.Select(d => new DesignChoice(d.Name, d.Id)).ToList();
        OnPropertyChanged(nameof(SelectedDesign));
        RemoveDesignCommand.NotifyCanExecuteChanged();
        UpdateTitle();
        if (_shownDesign == _document.Design.Id) return;

        var first = _shownDesign is null;
        _shownDesign = _document.Design.Id;
        if (first) return;
        SelectedPartId = null;
        _selectedSection = Interior.Id;
        _hidden.Clear();
        EndIsolation();
        foreach (var field in _fields.Where(f => f.Error is null)) field.Restore();
    }
}
