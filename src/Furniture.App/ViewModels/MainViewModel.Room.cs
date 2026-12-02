using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Furniture.App.Resources;
using Furniture.Core.Editing;
using Furniture.Core.Rooms;

namespace Furniture.App.ViewModels;

/// <summary>A wall, opening or obstacle to choose.</summary>
public sealed record RoomChoice(string Name, RoomItemId Id);

public sealed record ColorChoice(string Name, string Value);

public sealed record KindChoice<T>(string Name, T Value);

/// <summary>
/// The measured room. Every change is a command of the document, so it is undone and saved with the project. The room
/// does not change the cabinet.
/// </summary>
public sealed partial class MainViewModel
{
    /// <summary>A new room: 4000 × 3000 inside, 2600 high, walls of 100. The user then enters the measured walls.</summary>
    private static readonly CreateRoom NewRoom = new(4000m, 3000m, 2600m, 100m);

    private RoomItemId? _selectedWall;
    private RoomItemId? _selectedOpening;
    private RoomItemId? _selectedObstacle;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRoom), nameof(HasNoRoom))]
    private Room? _room;

    public bool HasRoom => Room is not null;

    public bool HasNoRoom => Room is null;

    [ObservableProperty]
    private IReadOnlyList<RoomChoice> _roomWalls = [];

    [ObservableProperty]
    private IReadOnlyList<RoomChoice> _wallOpenings = [];

    [ObservableProperty]
    private IReadOnlyList<RoomChoice> _wallObstacles = [];

    /// <summary>Such as "Floor 12.40 m². Last wall: calculated 3100, measured 3110 (-10)".</summary>
    [ObservableProperty]
    private string _roomSummary = "";

    /// <summary>What is calculated about the selected wall.</summary>
    [ObservableProperty]
    private string _wallNote = "";

    [ObservableProperty]
    private bool _isWallAngleEditable;

    public FieldViewModel RoomHeight { get; private set; } = null!;

    public FieldViewModel WallLength { get; private set; } = null!;

    public FieldViewModel WallAngle { get; private set; } = null!;

    public FieldViewModel WallThickness { get; private set; } = null!;

    public FieldViewModel OpeningOffset { get; private set; } = null!;

    public FieldViewModel OpeningWidth { get; private set; } = null!;

    public FieldViewModel OpeningHeight { get; private set; } = null!;

    public FieldViewModel OpeningSill { get; private set; } = null!;

    public FieldViewModel ObstacleOffset { get; private set; } = null!;

    public FieldViewModel ObstacleElevation { get; private set; } = null!;

    public FieldViewModel ObstacleWidth { get; private set; } = null!;

    public FieldViewModel ObstacleHeight { get; private set; } = null!;

    public FieldViewModel ObstacleDepth { get; private set; } = null!;

    private IEnumerable<FieldViewModel> RoomFields =>
    [
        RoomHeight, WallLength, WallAngle, WallThickness, OpeningOffset, OpeningWidth, OpeningHeight, OpeningSill,
        ObstacleOffset, ObstacleElevation, ObstacleWidth, ObstacleHeight, ObstacleDepth, .. InstanceFields,
    ];

    public IReadOnlyList<KindChoice<OpeningKind>> OpeningKinds { get; } =
        Enum.GetValues<OpeningKind>().Select(k => new KindChoice<OpeningKind>(Text.Get("Opening" + k), k)).ToList();

    public IReadOnlyList<KindChoice<ObstacleKind>> ObstacleKinds { get; } =
        Enum.GetValues<ObstacleKind>().Select(k => new KindChoice<ObstacleKind>(Text.Get("Obstacle" + k), k)).ToList();

    private static IReadOnlyList<ColorChoice> Colors(params (string Key, string Value)[] colors) =>
        colors.Select(c => new ColorChoice(Text.Get("Color" + c.Key), c.Value)).ToList();

    private static readonly IReadOnlyList<ColorChoice> WallColorPresets = Colors(
        ("White", "#FFFFFF"), ("WarmWhite", "#F2EFE9"), ("LightGray", "#D9D9D9"), ("Beige", "#E8DCC8"),
        ("LightBlue", "#DCE6F0"), ("LightGreen", "#E1EAD8"));

    private static readonly IReadOnlyList<ColorChoice> FloorColorPresets = Colors(
        ("LightOak", "#C8A97E"), ("DarkOak", "#8B6A47"), ("GrayTiles", "#A9A9A9"), ("WhiteTiles", "#E6E6E6"),
        ("Concrete", "#9E9E9A"));

    private static readonly IReadOnlyList<ColorChoice> CeilingColorPresets = Colors(("White", "#FFFFFF"), ("WarmWhite", "#F2EFE9"));

    [ObservableProperty]
    private IReadOnlyList<ColorChoice> _wallColors = WallColorPresets;

    [ObservableProperty]
    private IReadOnlyList<ColorChoice> _floorColors = FloorColorPresets;

    [ObservableProperty]
    private IReadOnlyList<ColorChoice> _ceilingColors = CeilingColorPresets;

    private void CreateRoomFields()
    {
        RoomHeight = RoomField(() => Room?.Height, v => new SetRoomHeight(v));
        WallLength = RoomField(() => Wall?.Length, v => Wall is { } w ? new SetWall(w.Id, v, w.Angle, w.Thickness) : null);
        WallAngle = RoomField(() => PlacedWall?.Angle, v => Wall is { } w ? new SetWall(w.Id, w.Length, v, w.Thickness) : null);
        WallThickness = RoomField(() => Wall?.Thickness, v => Wall is { } w ? new SetWall(w.Id, w.Length, w.Angle, v) : null);
        OpeningOffset = RoomField(() => Opening?.Offset, v => Opening is { } o ? new SetOpening(o with { Offset = v }) : null);
        OpeningWidth = RoomField(() => Opening?.Width, v => Opening is { } o ? new SetOpening(o with { Width = v }) : null);
        OpeningHeight = RoomField(() => Opening?.Height, v => Opening is { } o ? new SetOpening(o with { Height = v }) : null);
        OpeningSill = RoomField(() => Opening?.Sill, v => Opening is { } o ? new SetOpening(o with { Sill = v }) : null);
        ObstacleOffset = RoomField(() => Obstacle?.Offset, v => Obstacle is { } o ? new SetObstacle(o with { Offset = v }) : null);
        ObstacleElevation = RoomField(() => Obstacle?.Elevation, v => Obstacle is { } o ? new SetObstacle(o with { Elevation = v }) : null);
        ObstacleWidth = RoomField(() => Obstacle?.Width, v => Obstacle is { } o ? new SetObstacle(o with { Width = v }) : null);
        ObstacleHeight = RoomField(() => Obstacle?.Height, v => Obstacle is { } o ? new SetObstacle(o with { Height = v }) : null);
        ObstacleDepth = RoomField(() => Obstacle?.Depth, v => Obstacle is { } o ? new SetObstacle(o with { Depth = v }) : null);
        CreateInstanceFields();
    }

    private FieldViewModel RoomField(Func<decimal?> read, Func<decimal, IRoomCommand?> command) =>
        new(() => _document, () => read() is { } value ? Format(value) : "",
            text => !TryParse(text, out var value) ? Text.Get("ErrorNotANumber")
                : command(value) is { } c ? Execute(c) : Text.Get("ErrorNoRoom"),
            Refresh);

    private Wall? Wall => Room?.Walls.FirstOrDefault(w => w.Id == _selectedWall);

    private PlacedWall? PlacedWall => Room is { } room && Wall is { } wall
        ? RoomGeometry.Of(room).Walls.First(w => w.Wall.Id == wall.Id) : null;

    private Opening? Opening => Room?.Openings.FirstOrDefault(o => o.Id == _selectedOpening);

    private Obstacle? Obstacle => Room?.Obstacles.FirstOrDefault(o => o.Id == _selectedObstacle);

    public RoomChoice? SelectedWall
    {
        get => RoomWalls.FirstOrDefault(w => w.Id == _selectedWall);
        set => SelectRoomItems(value?.Id, _selectedOpening, _selectedObstacle);
    }

    public RoomChoice? SelectedOpening
    {
        get => WallOpenings.FirstOrDefault(o => o.Id == _selectedOpening);
        set => SelectRoomItems(_selectedWall, value?.Id, _selectedObstacle);
    }

    public RoomChoice? SelectedObstacle
    {
        get => WallObstacles.FirstOrDefault(o => o.Id == _selectedObstacle);
        set => SelectRoomItems(_selectedWall, _selectedOpening, value?.Id);
    }

    /// <summary>Selects a wall, for example one clicked in the plan.</summary>
    public void SelectWall(RoomItemId wall) => SelectRoomItems(wall, _selectedOpening, _selectedObstacle);

    public bool HasWall => Wall is not null;

    public bool HasOpening => Opening is not null;

    public bool HasObstacle => Obstacle is not null;

    public KindChoice<OpeningKind>? SelectedOpeningKind
    {
        get => Opening is { } o ? OpeningKinds.First(k => k.Value == o.Kind) : null;
        set
        {
            if (value is null || Opening is not { } o || o.Kind == value.Value) return;
            Do(new SetOpening(o with { Kind = value.Value }));
        }
    }

    public KindChoice<ObstacleKind>? SelectedObstacleKind
    {
        get => Obstacle is { } o ? ObstacleKinds.First(k => k.Value == o.Kind) : null;
        set
        {
            if (value is null || Obstacle is not { } o || o.Kind == value.Value) return;
            Do(new SetObstacle(o with { Kind = value.Value }));
        }
    }

    public ColorChoice? WallColor
    {
        get => WallColors.FirstOrDefault(c => c.Value == Room?.Colors.Walls);
        set => SetColors(value, (c, v) => c with { Walls = v });
    }

    public ColorChoice? FloorColor
    {
        get => FloorColors.FirstOrDefault(c => c.Value == Room?.Colors.Floor);
        set => SetColors(value, (c, v) => c with { Floor = v });
    }

    public ColorChoice? CeilingColor
    {
        get => CeilingColors.FirstOrDefault(c => c.Value == Room?.Colors.Ceiling);
        set => SetColors(value, (c, v) => c with { Ceiling = v });
    }

    private void SetColors(ColorChoice? choice, Func<RoomColors, string, RoomColors> change)
    {
        if (choice is null || Room is not { } room) return;
        var colors = change(room.Colors, choice.Value);
        if (colors != room.Colors) Do(new SetRoomColors(colors));
    }

    /// <summary>A color that is not a preset, such as one set by the tool, is offered as it is.</summary>
    private static IReadOnlyList<ColorChoice> WithCurrent(IReadOnlyList<ColorChoice> presets, string? current) =>
        current is null || presets.Any(c => c.Value.Equals(current, StringComparison.OrdinalIgnoreCase)) ? presets
            : [.. presets, new ColorChoice(current, current)];

    /// <summary>Shows the room of the document. Called after every change.</summary>
    private void ShowRoom()
    {
        Room = _document.Room;
        if (Room is not { } room)
        {
            RoomWalls = WallOpenings = WallObstacles = [];
            RoomSummary = WallNote = "";
            SelectRoomItems(null, null, null);
            ShowInstances();
            return;
        }

        var g = RoomGeometry.Of(room);
        RoomWalls = g.Walls.Select(w => new RoomChoice(
            string.Format(CultureInfo.CurrentCulture, Text.Get("RoomWallChoice"), w.Number, Format(w.Length)), w.Wall.Id)).ToList();
        var difference = g.LastWallDifference;
        RoomSummary = string.Format(CultureInfo.CurrentCulture, Text.Get("RoomSummary"),
            Format(Math.Round(g.Area / 1_000_000m, 2)), g.Walls.Count, Format(g.Walls[^1].Length), Format(g.MeasuredLastLength),
            (difference > 0 ? "+" : "") + Format(difference));
        WallColors = WithCurrent(WallColorPresets, room.Colors.Walls);
        FloorColors = WithCurrent(FloorColorPresets, room.Colors.Floor);
        CeilingColors = WithCurrent(CeilingColorPresets, room.Colors.Ceiling);

        // Keep what is selected if it still exists.
        var wall = room.Walls.Any(w => w.Id == _selectedWall) ? _selectedWall : room.Walls[0].Id;
        SelectRoomItems(wall, _selectedOpening, _selectedObstacle, keep: true);
        ShowInstances();
    }

    /// <summary>
    /// Selects a wall and an opening and obstacle on it. Fields are refilled only when the selection really changes, so
    /// that typing in a field is not disturbed by the change it makes.
    /// </summary>
    private void SelectRoomItems(RoomItemId? wall, RoomItemId? opening, RoomItemId? obstacle, bool keep = false)
    {
        var room = Room;
        var openings = room?.Openings.Where(o => o.Wall == wall).ToList() ?? [];
        var obstacles = room?.Obstacles.Where(o => o.Wall == wall).ToList() ?? [];
        if (!openings.Any(o => o.Id == opening)) opening = openings.FirstOrDefault()?.Id;
        if (!obstacles.Any(o => o.Id == obstacle)) obstacle = obstacles.FirstOrDefault()?.Id;
        var changed = wall != _selectedWall || opening != _selectedOpening || obstacle != _selectedObstacle;
        (_selectedWall, _selectedOpening, _selectedObstacle) = (wall, opening, obstacle);

        WallOpenings = openings.Select(o => new RoomChoice(string.Format(CultureInfo.CurrentCulture, Text.Get("RoomOpeningChoice"),
            Text.Get("Opening" + o.Kind), Format(o.Offset), Format(o.Width)), o.Id)).ToList();
        WallObstacles = obstacles.Select(o => new RoomChoice(string.Format(CultureInfo.CurrentCulture, Text.Get("RoomOpeningChoice"),
            Text.Get("Obstacle" + o.Kind), Format(o.Offset), Format(o.Width)), o.Id)).ToList();

        var placed = PlacedWall;
        var last = placed is not null && placed.Number == room!.Walls.Count;
        IsWallAngleEditable = placed is not null && placed.Number != 1 && !last;
        WallNote = placed is null ? "" : Text.Get(placed.Number == 1 ? "RoomFirstWallNote" : last ? "RoomLastWallNote" : "RoomWallNote");

        foreach (var name in new[]
        {
            nameof(SelectedWall), nameof(SelectedOpening), nameof(SelectedObstacle), nameof(HasWall), nameof(HasOpening),
            nameof(HasObstacle), nameof(SelectedOpeningKind), nameof(SelectedObstacleKind), nameof(WallColor), nameof(FloorColor), nameof(CeilingColor),
        })
            OnPropertyChanged(name);

        if (changed || !keep)
            foreach (var field in RoomFields.Except(InstanceFields).Where(f => f.Error is null)) field.Restore();
        else
        {
            // The calculated corner of the first and last wall follows the other walls.
            if (!IsWallAngleEditable) WallAngle.Restore();
            RoomHeight.Restore();
        }
    }

    [RelayCommand]
    private void CreateRoom() => Do(NewRoom);

    [RelayCommand]
    private void RemoveRoom() => Do(new RemoveRoom());

    [RelayCommand]
    private void SplitWall()
    {
        if (Wall is { } wall) Do(new InsertWall(wall.Id, RoomItemId.New()));
    }

    [RelayCommand]
    private void RemoveWall()
    {
        if (Wall is { } wall) Do(new RemoveWall(wall.Id));
    }

    /// <summary>A door of 900 × 2000, at the first free place of the wall from 100.</summary>
    [RelayCommand]
    private void AddDoor() => AddOpening(Core.Rooms.OpeningKind.Door, 900m, 2000m, 0m);

    /// <summary>A window of 1200 × 1200, 900 above the floor.</summary>
    [RelayCommand]
    private void AddWindow() => AddOpening(Core.Rooms.OpeningKind.Window, 1200m, 1200m, 900m);

    private void AddOpening(OpeningKind kind, decimal width, decimal height, decimal sill)
    {
        if (PlacedWall is not { } wall) return;
        var taken = Room!.Openings.Where(o => o.Wall == wall.Wall.Id).Select(o => (o.Offset, End: o.Offset + o.Width)).ToList();
        var offset = new[] { 100m }.Concat(taken.Select(t => t.End + 100m))
            .FirstOrDefault(t => t + width <= wall.Length && !taken.Any(x => t < x.End && x.Offset < t + width), -1m);
        if (offset < 0m)
        {
            ErrorMessage = Describe(Core.Cabinets.CabinetError.OpeningDoesNotFit);
            return;
        }

        var opening = new Opening(RoomItemId.New(), wall.Wall.Id, kind, offset, width, height, sill);
        Do(new AddOpening(opening));
        SelectRoomItems(_selectedWall, opening.Id, _selectedObstacle);
    }

    [RelayCommand]
    private void RemoveOpening()
    {
        if (Opening is { } o) Do(new RemoveOpening(o.Id));
    }

    /// <summary>A socket of 80 × 80, 300 above the floor and 100 from the start of the wall.</summary>
    [RelayCommand]
    private void AddObstacle()
    {
        if (PlacedWall is not { } wall) return;
        var obstacle = new Obstacle(RoomItemId.New(), wall.Wall.Id, Core.Rooms.ObstacleKind.Socket, Math.Min(100m, wall.Length - 80m),
            300m, 80m, 80m, 40m);
        Do(new AddObstacle(obstacle));
        SelectRoomItems(_selectedWall, _selectedOpening, obstacle.Id);
    }

    [RelayCommand]
    private void RemoveObstacle()
    {
        if (Obstacle is { } o) Do(new RemoveObstacle(o.Id));
    }

    private string? Execute(IRoomCommand command) =>
        _document.Execute(command) is { } error ? Describe(error) : null;

    private void Do(IRoomCommand command)
    {
        CommitEdits();
        var error = Execute(command);
        CommitEdits();
        if (error is not null) ErrorMessage = error;
    }

    /// <summary>Opens the window of the room.</summary>
    [RelayCommand]
    private void ShowRoomWindow()
    {
        CommitEdits();
        _dialogs.ShowRoom(this);
    }
}
