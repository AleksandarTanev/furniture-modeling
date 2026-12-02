using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Furniture.App.Resources;
using Furniture.Core.Cabinets;
using Furniture.Core.Editing;
using Furniture.Core.Panels;
using Furniture.Core.Parts;
using Furniture.Core.Sections;

namespace Furniture.App.ViewModels;

/// <summary>A line of the object tree: a part, or a section.</summary>
public sealed partial class TreeItem(
    string name, PartId? part, SectionId? section, IReadOnlyList<TreeItem> children, Action<TreeItem> select)
    : ObservableObject
{
    private bool _isSelected;

    [ObservableProperty]
    private bool _isHidden;

    public string Name { get; } = name;

    public PartId? Part { get; } = part;

    public SectionId? Section { get; } = section;

    public IReadOnlyList<TreeItem> Children { get; } = children;

    /// <summary>Set by the tree when the user selects the line.</summary>
    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (SetProperty(ref _isSelected, value) && value) select(this);
        }
    }

    /// <summary>Shows a selection that was made elsewhere.</summary>
    public void Show(bool isSelected) => SetProperty(ref _isSelected, isSelected, nameof(IsSelected));

    public bool HasSameContent(TreeItem other) =>
        (Name, Part, Section, Children.Count) == (other.Name, other.Part, other.Section, other.Children.Count)
        && Children.Zip(other.Children).All(pair => pair.First.HasSameContent(pair.Second));
}

public sealed record GrainOption(string Name, GrainDirection Value);

public sealed record BandOption(string Name, EdgeBand? Band);

/// <summary>The band of one edge of the selected part.</summary>
public sealed class EdgeViewModel(
    string label, IReadOnlyList<BandOption> options, EdgeBand? current, Action<EdgeBand?> change)
{
    public string Label { get; } = label;

    public IReadOnlyList<BandOption> Options { get; } = options;

    public BandOption? Selected
    {
        get => Options.First(o => o.Band == current);
        set
        {
            // A list sets null while it is being updated.
            if (value is not null && value.Band != current) change(value.Band);
        }
    }
}

/// <summary>The object tree and the properties of the selected part.</summary>
public sealed partial class MainViewModel
{
    private static readonly PartEdge[] Edges = [PartEdge.Start, PartEdge.End, PartEdge.Front, PartEdge.Back];

    [ObservableProperty]
    private IReadOnlyList<TreeItem> _tree = [];

    /// <summary>The selected part, or null if a section is selected.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsPartSelected))]
    [NotifyCanExecuteChangedFor(nameof(HidePartCommand))]
    [NotifyCanExecuteChangedFor(nameof(IsolatePartCommand))]
    private PartId? _selectedPartId;

    [ObservableProperty]
    private string _partIdText = "";

    [ObservableProperty]
    private string _partFinished = "";

    [ObservableProperty]
    private string _partCut = "";

    [ObservableProperty]
    private IReadOnlyList<Material> _materialOptions = [];

    [ObservableProperty]
    private IReadOnlyList<EdgeViewModel> _partEdges = [];

    [ObservableProperty]
    private bool _canSetGrain;

    private bool _showingTree;
    private (PartId, Material, EdgeBanding, EdgeBanding)? _shownEdges;

    public FieldViewModel PartName { get; private set; } = null!;

    public IReadOnlyList<GrainOption> GrainOptions { get; } =
    [
        new(Text.Get("GrainAlongLength"), GrainDirection.AlongLength),
        new(Text.Get("GrainAlongWidth"), GrainDirection.AlongWidth),
        new(Text.Get("GrainNone"), GrainDirection.None),
    ];

    public bool IsPartSelected => SelectedPartId is not null;

    private Part? SelectedPart => Parts.FirstOrDefault(p => p.Id == SelectedPartId);

    public Material? PartMaterial
    {
        get => SelectedPart?.Material;
        set
        {
            if (value is null || SelectedPart is not { } part || value == part.Material) return;
            if (SelectedPanel is { } panel) Do(new SetFreePanel(panel with { Material = value }));
            else Do(new SetPartMaterial(part.Id, value == _document.DefaultOf(part.Id).Material ? null : value));
        }
    }

    public GrainOption? PartGrain
    {
        get => GrainOptions.FirstOrDefault(g => g.Value == SelectedPart?.Grain);
        set
        {
            if (value is null || SelectedPart is not { } part || value.Value == part.Grain) return;
            Do(new SetPartGrain(part.Id, value.Value == GrainDirection.AlongLength ? null : value.Value));
        }
    }

    private bool CanResetPart =>
        SelectedPartId is { } id && _document.Parameters.Overrides[id] != PartOverride.None;

    /// <summary>Selects a part, or the whole inside if it is null.</summary>
    public void SelectPart(PartId? id)
    {
        CommitEdits();
        _selectedOperation = null;
        SelectedPartId = id;
        _selectedSection = id is { } part && SectionTree.FindOwner(Interior, part) is { } owner ? owner.Id : Interior.Id;
        ShowSections();
        RestoreFields();
    }

    [RelayCommand(CanExecute = nameof(CanResetPart))]
    private void ResetPart() => Do(new ResetPart(SelectedPartId!.Value));

    private FieldViewModel CreatePartNameField() => new(
        () => _document,
        () => SelectedPart?.Name ?? "",
        text => SelectedPartId is { } id ? Execute(new SetPartName(id, text)) : null,
        Refresh);

    private void ShowPart()
    {
        var part = SelectedPart;
        ResetPartCommand.NotifyCanExecuteChanged();
        if (part is null)
        {
            (PartIdText, PartFinished, PartCut, PartEdges, _shownEdges) = ("", "", "", [], null);
        }
        else
        {
            var standard = _document.DefaultOf(part.Id);
            PartIdText = part.Id.Value.ToString();
            PartFinished = Format(part.Size);
            PartCut = Format(CutSizeCalculator.Calculate(part.Size, part.Banding, _document.Standards.PreMilling));
            CanSetGrain = part.Material.HasGrain;

            var materials = _document.Standards.Materials.Concat(_library.Standards.Materials)
                .Where(m => SelectedPanel is not null || m.Thickness == standard.Material.Thickness)
                .Prepend(standard.Material).Append(part.Material).Distinct().ToList();
            if (!materials.SequenceEqual(MaterialOptions)) MaterialOptions = materials;

            // Kept while nothing about them changes, so that an open list is not replaced.
            var edges = (part.Id, part.Material, part.Banding, standard.Banding);
            if (_shownEdges != edges)
            {
                PartEdges = Edges.Select(e => CreateEdge(part, standard, e)).ToList();
                _shownEdges = edges;
            }
        }

        OnPropertyChanged(nameof(PartMaterial));
        OnPropertyChanged(nameof(PartGrain));
    }

    private EdgeViewModel CreateEdge(Part part, Part standard, PartEdge edge)
    {
        var (current, normal) = (part.Banding[edge], standard.Banding[edge]);
        var options = _document.Standards.Bands.Concat(_library.Standards.Bands)
            .Prepend(_document.Standards.Band).Concat(new[] { current, normal }.OfType<EdgeBand>()).Distinct()
            .Select(b => new BandOption(b.Name, b))
            .Prepend(new BandOption(Text.Get("BandNone"), null)).ToList();
        return new EdgeViewModel(Text.Get("Edge" + part.SideOf(edge)), options, current,
            band => Do(new SetPartBand(part.Id, edge, band == normal ? null : new BandChoice(band))));
    }

    private void ShowTree()
    {
        var spaces = 0;
        var root = Inside(Interior);
        var parts = Parts.Where(p => p.Kind is not (PartKind.Shelf or PartKind.Divider or PartKind.Panel) && p.Drawer is null)
            .Select(p => Item(NameOf(p), p.Id, null, []));
        var panels = Parts.Where(p => p.Kind == PartKind.Panel).Select(p => Item(NameOf(p), p.Id, null, [])).ToList();
        IReadOnlyList<TreeItem> tree = [.. parts, root, .. panels];
        // WPF selects the first line by itself when the lines are replaced. That is not a selection by the user.
        _showingTree = true;
        if (tree.Count != Tree.Count || !tree.Zip(Tree).All(pair => pair.First.HasSameContent(pair.Second))) Tree = tree;

        foreach (var item in Tree) Mark(item);
        _showingTree = false;

        TreeItem Inside(Section section)
        {
            if (section is not Split split)
            {
                var drawers = Parts.Where(p => p.Drawer is not null && p.Slot.Section == section.Id)
                    .Select(p => Item(NameOf(p), p.Id, null, [])).ToList();
                return section.Id == Interior.Id
                    ? Item(Text.Get("TreeInside"), null, section.Id, drawers)
                    : Item($"{Text.Get("TreeSpace")} {++spaces}", null, section.Id, drawers);
            }

            var children = new List<TreeItem>();
            for (var i = 0; i < split.Children.Count; i++)
            {
                children.Add(Inside(split.Children[i].Section));
                if (i < split.Separators.Count)
                {
                    var part = Parts.First(p => p.Id == split.Separators[i].Id);
                    children.Add(Item(NameOf(part), part.Id, null, []));
                }
            }

            var name = section.Id == Interior.Id ? "TreeInside"
                : split.Direction == SplitDirection.Columns ? "TreeColumns" : "TreeRows";
            return Item(Text.Get(name), null, section.Id, children);
        }

        TreeItem Item(string name, PartId? part, SectionId? section, IReadOnlyList<TreeItem> children) =>
            new(name, part, section, children, OnTreeSelected);

        void Mark(TreeItem item)
        {
            item.Show(SelectedPartId is null ? item.Section == _selectedSection : item.Part == SelectedPartId);
            foreach (var child in item.Children) Mark(child);
        }
    }

    private void OnTreeSelected(TreeItem item)
    {
        if (_showingTree) return;

        if (item.Part is { } part) SelectPart(part);
        else SelectSection(item.Section!.Value);
    }

    /// <summary>The name the user gave, or the role with a number where there can be several.</summary>
    private static string NameOf(Part part) => part.Name ?? (part.Drawer is { } drawer
        ? string.Format(Text.Get("DrawerPart"), drawer.Number, Text.Get("Role" + part.Slot.Role)) : part.Kind is PartKind.Shelf or PartKind.Divider or PartKind.Door or PartKind.Panel
        ? $"{Text.Get("Role" + part.Slot.Role)} {part.Door?.Number ?? part.Slot.Index + 1}"
        : Text.Get("Role" + part.Slot.Role));
}
