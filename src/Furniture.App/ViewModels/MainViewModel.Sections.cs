using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Furniture.App.Resources;
using Furniture.Core.Editing;
using Furniture.Core.Parts;
using Furniture.Core.Sections;

namespace Furniture.App.ViewModels;

/// <summary>A rectangle of the front view, in millimeters from the top left corner.</summary>
public sealed record FrontItem(
    string Name, double Left, double Top, double Width, double Height,
    bool IsSpace, bool IsSelected, IRelayCommand Select);

/// <summary>Dividing the inside of the cabinet. One section, or one shelf or divider, is selected.</summary>
public sealed partial class MainViewModel
{
    private SectionId _selectedSection;
    private SectionLayout _layout = null!;

    [ObservableProperty]
    private IReadOnlyList<FrontItem> _frontItems = [];

    [ObservableProperty]
    private double _frontWidth;

    [ObservableProperty]
    private double _frontHeight;

    [ObservableProperty]
    private string _selectionText = "";

    [ObservableProperty]
    private string _sectionSizeLabel = "";

    [ObservableProperty]
    private bool _isSectionSelected;

    [ObservableProperty]
    private bool _canSetShelves;

    [ObservableProperty]
    private bool _canSetDividers;

    [ObservableProperty]
    private bool _canSetSize;

    [ObservableProperty]
    private bool _isShelfSelected;

    [ObservableProperty]
    private bool _canChangeFixed;

    private Section Interior => _document.Parameters.Interior;

    private Section SelectedSection => SectionTree.Find(Interior, _selectedSection)!;

    private Split? SelectedParent => SectionTree.FindParent(Interior, _selectedSection);

    private PlacedSeparator? SelectedSeparator =>
        _layout.Separators.FirstOrDefault(s => s.Separator.Id == SelectedPartId);

    /// <summary>The fixed setting of the selected shelf.</summary>
    public bool IsShelfFixed
    {
        get => SelectedSeparator?.IsFixed ?? false;
        set
        {
            if (SelectedPartId is { } id && CanChangeFixed) Do(new SetShelfFixed(id, value));
        }
    }

    private bool CanSelectParent => SelectedPartId is not null || SelectedParent is not null;

    private bool CanRemoveSeparator => SelectedSeparator is not null;

    public void SelectSection(SectionId id)
    {
        CommitEdits();
        _selectedSection = id;
        SelectedPartId = null;
        ShowSections();
        RestoreFields();
    }

    /// <summary>The section around the selection. The way to select a divided section.</summary>
    [RelayCommand(CanExecute = nameof(CanSelectParent))]
    private void SelectParent() =>
        SelectSection(SelectedPartId is not null ? _selectedSection : SelectedParent!.Id);

    [RelayCommand(CanExecute = nameof(CanRemoveSeparator))]
    private void RemoveSeparator() => Do(new RemoveSeparator(SelectedPartId!.Value));

    /// <summary>Executes a command that is not typed in a field, as an undo step of its own.</summary>
    private void Do(ICabinetCommand command)
    {
        CommitEdits();
        var error = Execute(command);
        CommitEdits();
        if (error is not null) ErrorMessage = error;
    }

    private int CountOf(SplitDirection direction) =>
        SelectedSection is Split split && split.Direction == direction ? split.Separators.Count : 0;

    private FieldViewModel CreateSectionSizeField() => new(
        () => _document,
        () => SelectedParent?.Children.First(c => c.Section.Id == _selectedSection).Size is { } size ? Format(size) : "",
        text => string.IsNullOrWhiteSpace(text) ? Execute(new SetSectionSize(_selectedSection, null))
            : TryParse(text, out var value) ? Execute(new SetSectionSize(_selectedSection, value))
            : Text.Get("ErrorNotANumber"),
        Refresh);

    /// <summary>Updates the front view and everything that depends on the selection.</summary>
    private void ShowSections()
    {
        _layout = SectionLayout.For(_document.Parameters, _document.Standards);

        // The selection may have disappeared, for example by undo.
        if (SelectedPart is null) SelectedPartId = null;
        if (SectionTree.Find(Interior, _selectedSection) is null) _selectedSection = Interior.Id;

        var section = SelectedSection;
        var separator = SelectedSeparator;
        IsSectionSelected = SelectedPartId is null;
        CanSetShelves = IsSectionSelected && section is not Split { Direction: SplitDirection.Columns };
        CanSetDividers = IsSectionSelected && section is not Split { Direction: SplitDirection.Rows };
        CanSetSize = IsSectionSelected && SelectedParent is not null;
        IsShelfSelected = separator is { Direction: SplitDirection.Rows };
        CanChangeFixed = separator is { Direction: SplitDirection.Rows, IsForcedFixed: false };
        SectionSizeLabel = Text.Get(
            SelectedParent is { Direction: SplitDirection.Rows } ? "SectionHeight" : "SectionWidth");
        OnPropertyChanged(nameof(IsShelfFixed));
        SelectParentCommand.NotifyCanExecuteChanged();
        RemoveSeparatorCommand.NotifyCanExecuteChanged();

        var area = _layout.Sections.Single(s => s.Section.Id == section.Id).Area;
        SelectionText = SelectedPart is { } part
            ? NameOf(part) + (separator is { IsForcedFixed: true } ? " " + Text.Get("ForcedShelf") : "")
            : string.Format(
                Text.Get(section.Id == Interior.Id ? "SelectedInside" : "SelectedSection"),
                Format(area.Width), Format(area.Height));
        ShowDoorChoices();
        ShowDrawerChoices();
        ShowPart();
        ShowPanel();
        ShowTree();
        ShowOperations();
        ShowFront();
    }

    private void ShowFront()
    {
        var p = _document.Parameters;
        var (width, height) = ((double)p.Width, (double)p.Height);
        FrontWidth = width;
        FrontHeight = height;

        // Boards are drawn at least this thick, so that they can be clicked in a large cabinet.
        var minimum = Math.Max(width, height) / 45;
        var selected = SelectedSection;
        var items = new List<FrontItem>();

        var frame = 0;
        foreach (var part in Parts.Where(x => x.Kind is PartKind.Side or PartKind.TopBottom))
        {
            var (min, max) = (part.Bounds.Min, part.Bounds.Max);
            items.Add(Item($"Frame {++frame}", new Area(min.X, min.Z, max.X - min.X, max.Z - min.Z), false,
                part.Id == SelectedPartId, () => SelectPart(part.Id)));
        }

        var spaces = _layout.Sections.Where(s => s.Section is Space).ToList();
        for (var i = 0; i < spaces.Count; i++)
        {
            var id = spaces[i].Section.Id;
            items.Add(Item($"Space {i + 1}", spaces[i].Area, true,
                SelectedPartId is null && SectionTree.Find(selected, id) is not null, () => SelectSection(id)));
        }

        for (var i = 0; i < _layout.Separators.Count; i++)
        {
            var separator = _layout.Separators[i];
            var id = separator.Separator.Id;
            items.Add(Item($"Board {i + 1}", separator.Area, false, id == SelectedPartId, () => SelectPart(id)));
        }

        FrontItems = items;

        FrontItem Item(string name, Area area, bool isSpace, bool isSelected, Action select)
        {
            var (w, h) = ((double)area.Width, (double)area.Height);
            var (extraW, extraH) = isSpace ? (0, 0) : (Math.Max(0, minimum - w), Math.Max(0, minimum - h));
            return new FrontItem(
                name, (double)area.X - extraW / 2, height - (double)area.Z - h - extraH / 2, w + extraW, h + extraH,
                isSpace, isSelected, new RelayCommand(select));
        }
    }
}
