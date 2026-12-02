using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Furniture.App.Resources;
using Furniture.Core.Cabinets;
using Furniture.Core.Parts;
using Furniture.Core.Rooms;

namespace Furniture.App.ViewModels;

/// <summary>An instance as the room window draws it: where it stands, the parts of its design, and its name.</summary>
public sealed record RoomPiece(PlacedInstance Placed, IReadOnlyList<Part> Parts, string Name);

/// <summary>The pieces of furniture in the room: instances of the designs of the project.</summary>
public sealed partial class MainViewModel
{
    /// <summary>The choice of a wall for an instance that stands free.</summary>
    private static readonly RoomItemId Free = new(Guid.Empty);

    private RoomItemId? _selectedInstance;

    [ObservableProperty]
    private IReadOnlyList<RoomChoice> _roomInstances = [];

    [ObservableProperty]
    private IReadOnlyList<RoomPiece> _roomPieces = [];

    [ObservableProperty]
    private IReadOnlyList<RoomChoice> _instanceWalls = [];

    public FieldViewModel InstanceAlong { get; private set; } = null!;

    public FieldViewModel InstanceGap { get; private set; } = null!;

    public FieldViewModel InstanceX { get; private set; } = null!;

    public FieldViewModel InstanceY { get; private set; } = null!;

    public FieldViewModel InstanceAngle { get; private set; } = null!;

    public FieldViewModel InstanceElevation { get; private set; } = null!;

    private IEnumerable<FieldViewModel> InstanceFields => [InstanceAlong, InstanceGap, InstanceX, InstanceY, InstanceAngle, InstanceElevation];

    private void CreateInstanceFields()
    {
        InstanceAlong = RoomField(() => (Instance?.Placement as WallPlacement)?.Along, v => WithWall(w => w with { Along = v }));
        InstanceGap = RoomField(() => (Instance?.Placement as WallPlacement)?.Gap, v => WithWall(w => w with { Gap = v }));
        InstanceX = RoomField(() => (Instance?.Placement as FreePlacement)?.X, v => WithFree(f => f with { X = v }));
        InstanceY = RoomField(() => (Instance?.Placement as FreePlacement)?.Y, v => WithFree(f => f with { Y = v }));
        InstanceAngle = RoomField(() => (Instance?.Placement as FreePlacement)?.Angle, v => WithFree(f => f with { Angle = v }));
        InstanceElevation = RoomField(() => Instance?.Elevation, v => Instance is { } i ? new SetInstance(i with { Elevation = v }) : null);
    }

    private SetInstance? WithWall(Func<WallPlacement, WallPlacement> change) =>
        Instance is { Placement: WallPlacement w } i ? new SetInstance(i with { Placement = change(w) }) : null;

    private SetInstance? WithFree(Func<FreePlacement, FreePlacement> change) =>
        Instance is { Placement: FreePlacement f } i ? new SetInstance(i with { Placement = change(f) }) : null;

    private FurnitureInstance? Instance => Room?.Instances.FirstOrDefault(i => i.Id == _selectedInstance);

    public bool HasInstance => Instance is not null;

    public bool IsInstanceOnWall => Instance?.Placement is WallPlacement;

    public bool IsInstanceFree => Instance?.Placement is FreePlacement;

    public RoomChoice? SelectedInstance
    {
        get => RoomInstances.FirstOrDefault(i => i.Id == _selectedInstance);
        set => SelectInstance(value?.Id);
    }

    /// <summary>Selects a piece, for example one clicked in the plan.</summary>
    public void SelectInstance(RoomItemId? instance)
    {
        var changed = instance != _selectedInstance;
        _selectedInstance = instance;
        ShowInstance(changed);
    }

    /// <summary>The design of the selected piece. Choosing another one lets the piece show that design.</summary>
    public DesignChoice? InstanceDesign
    {
        get => Instance is { } i ? DesignChoices.FirstOrDefault(d => d.Id == i.Design) : null;
        set
        {
            if (value is null || Instance is not { } i || i.Design == value.Id) return;
            Do(new SetInstance(i with { Design = value.Id }));
        }
    }

    /// <summary>The wall the piece stands against, or "free". A new wall starts at its start; free keeps where it is.</summary>
    public RoomChoice? InstanceWall
    {
        get => Instance is { } i ? InstanceWalls.FirstOrDefault(w => w.Id == ((i.Placement as WallPlacement)?.Wall ?? Free)) : null;
        set
        {
            if (value is null || Instance is not { } i || InstanceWall?.Id == value.Id) return;
            if (value.Id == Free)
            {
                var placed = RoomPieces.First(p => p.Placed.Instance.Id == i.Id).Placed;
                Do(new SetInstance(i with { Placement = new FreePlacement(placed.Origin.X, placed.Origin.Y, placed.Angle) }));
            }
            else Do(new SetInstance(i with { Placement = new WallPlacement(value.Id, 0m, 0m) }));
            ShowInstance(changed: true);
        }
    }

    /// <summary>The pieces in the room. Called after every change.</summary>
    private void ShowInstances()
    {
        if (Room is not { } room)
        {
            RoomInstances = InstanceWalls = [];
            RoomPieces = [];
            SelectInstance(null);
            return;
        }

        var g = RoomGeometry.Of(room);
        var names = _document.Designs.ToDictionary(d => d.Id, d => d.Name);
        var walls = g.Walls.ToDictionary(w => w.Wall.Id, w => w.Number);
        RoomPieces = room.Instances.Select(i => new RoomPiece(
            InstanceGeometry.Place(i, g, _document.ExtentsOf(i.Design)), _document.PartsOf(i.Design), names[i.Design])).ToList();
        RoomInstances = room.Instances.Select((i, n) => new RoomChoice(i.Placement is WallPlacement w
            ? string.Format(CultureInfo.CurrentCulture, Text.Get("RoomInstanceOnWall"), n + 1, names[i.Design], walls[w.Wall], Format(w.Along))
            : string.Format(CultureInfo.CurrentCulture, Text.Get("RoomInstanceFree"), n + 1, names[i.Design]), i.Id)).ToList();
        InstanceWalls = [new RoomChoice(Text.Get("RoomInstanceFreeChoice"), Free), .. RoomWalls];

        var keep = room.Instances.Any(i => i.Id == _selectedInstance);
        if (!keep) _selectedInstance = room.Instances.FirstOrDefault()?.Id;
        ShowInstance(changed: !keep);
    }

    private void ShowInstance(bool changed)
    {
        foreach (var name in new[]
        {
            nameof(SelectedInstance), nameof(HasInstance), nameof(IsInstanceOnWall), nameof(IsInstanceFree), nameof(InstanceDesign),
            nameof(InstanceWall),
        })
            OnPropertyChanged(name);

        if (changed)
            foreach (var field in InstanceFields.Where(f => f.Error is null)) field.Restore();
    }

    /// <summary>
    /// Places the current design against the selected wall, after the last piece on that wall, or at its start.
    /// </summary>
    [RelayCommand]
    private void PlaceDesign()
    {
        if (PlacedWall is not { } wall) return;
        var after = RoomPieces.Where(p => p.Placed.Instance.Placement is WallPlacement w && w.Wall == wall.Wall.Id)
            .Select(p => ((WallPlacement)p.Placed.Instance.Placement).Along + WidthOf(p.Placed.Instance.Design))
            .DefaultIfEmpty(0m).Max();
        var instance = new FurnitureInstance(RoomItemId.New(), _document.Design.Id, new WallPlacement(wall.Wall.Id, after, 0m), 0m);
        Do(new AddInstance(instance));
        SelectInstance(instance.Id);
    }

    private decimal WidthOf(DesignId design)
    {
        var e = _document.ExtentsOf(design);
        return e.Max.X - e.Min.X;
    }

    [RelayCommand]
    private void RemoveInstance()
    {
        if (Instance is { } i) Do(new RemoveInstance(i.Id));
    }

    /// <summary>Shows the design of the selected piece in the main window, to edit it there.</summary>
    [RelayCommand]
    private void EditInstanceDesign()
    {
        if (Instance is { } i) SelectDesign(i.Design);
    }

    /// <summary>The selected piece gets a copy of its design, which the main window shows.</summary>
    [RelayCommand]
    private void MakeUnique()
    {
        if (Instance is not { } i) return;
        CommitEdits();
        var original = _document.Designs.First(d => d.Id == i.Design).Name
            .Replace("{", "{{", StringComparison.Ordinal).Replace("}", "}}", StringComparison.Ordinal);
        var name = FreeName(string.Format(CultureInfo.CurrentCulture, Text.Get("DesignCopyName"), original, "{0}"));
        if (_document.CopyDesign(i.Design, DesignId.New(), name, i.Id) is { } error) ErrorMessage = Describe(error);
    }
}
