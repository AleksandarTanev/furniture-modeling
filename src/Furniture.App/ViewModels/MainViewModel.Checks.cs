using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Furniture.App.Resources;
using Furniture.Core.Checks;
using Furniture.Core.Parts;
using Furniture.Core.Sections;
using Furniture.Core.Templates;

namespace Furniture.App.ViewModels;

/// <summary>A warning. Clicking it selects the part, and the hole or groove if it is about one.</summary>
public sealed record WarningItem(PartId Part, OperationId? Operation, string Text);

public sealed record TemplateItem(string Id, string Name);

/// <summary>Warnings and templates.</summary>
public sealed partial class MainViewModel
{
    [ObservableProperty]
    private IReadOnlyList<WarningItem> _warnings = [];

    public IReadOnlyList<TemplateItem> Templates { get; } =
        CabinetTemplate.All.Select(t => new TemplateItem(t.Id, Text.Get("Template" + t.Id))).ToList();

    public WarningItem? SelectedWarning
    {
        get => null;
        set
        {
            if (value is null) return;
            if (value.Operation is { } operation) SelectOperation(value.Part, operation);
            else SelectPart(value.Part);
            OnPropertyChanged();
        }
    }

    /// <summary>A new project from a template, with the standards of the library.</summary>
    [RelayCommand]
    private void NewFromTemplate(string id)
    {
        if (!ConfirmReplace() || (_isLibraryUsable && !ReloadLibrary())) return;

        try
        {
            var standards = _library.Standards;
            Show(new Furniture.Core.Editing.CabinetDocument(CabinetTemplate.All.Single(t => t.Id == id).Create(standards), standards),
                null, saved: true, null);
        }
        catch (CabinetCommandException e)
        {
            _dialogs.ShowError(string.Format(Text.Get("TemplateNotPossible"), Describe(e.Error)));
        }
    }

    private void ShowWarnings()
    {
        var s = _document.Standards;
        var items = CabinetChecks.Find(Parts, s).Select(w => new WarningItem(w.Part.Id, w.Operation, w.Kind switch
        {
            WarningKind.PartsOverlap => string.Format(Text.Get("WarningPartsOverlap"), NameOf(w.Part), NameOf(w.Other!)),
            WarningKind.LargerThanSheet => string.Format(Text.Get("WarningLargerThanSheet"), NameOf(w.Part), Format(s.SheetLength), Format(s.SheetWidth), Format(s.SheetTrim)),
            _ => string.Format(Text.Get("WarningOperationsMeet"), NameOf(w.Part)),
        })).ToList();
        if (!items.SequenceEqual(Warnings)) Warnings = items;
    }
}
