using System.Text.RegularExpressions;
using Furniture.Core.Cabinets;
using Furniture.Core.Editing;
using Furniture.Core.Sections;

namespace Furniture.Core.Rooms;

/// <summary>Whether a room can be built, without a cabinet.</summary>
public static partial class RoomValidator
{
    public const int MinWalls = 3;
    public const int MaxWalls = 50;
    public const int MaxOpenings = 200;
    public const int MaxObstacles = 500;
    public const decimal MaxLength = 100_000m;
    public const decimal MinHeight = 1000m;
    public const decimal MaxHeight = 20_000m;
    public const decimal MaxThickness = 2000m;
    public const decimal MaxDepth = 2000m;

    /// <summary>A calculated last wall must be at least this long.</summary>
    public const decimal MinLastWall = 1m;

    public static CabinetError? Validate(Room room)
    {
        var walls = room.Walls;
        if (walls.Count is < MinWalls or > MaxWalls || room.Openings.Count > MaxOpenings || room.Obstacles.Count > MaxObstacles)
            return CabinetError.RoomInvalid;
        if (!IsSize(room.Height) || room.Height is < MinHeight or > MaxHeight) return CabinetError.RoomInvalid;
        if (walls.Any(w => !IsSize(w.Length) || w.Length > MaxLength || !IsSize(w.Thickness) || w.Thickness > MaxThickness
                || !IsTwoDecimals(w.Angle) || w.Angle is <= 0m or >= 360m))
            return CabinetError.RoomInvalid;
        var ids = walls.Select(w => w.Id).Concat(room.Openings.Select(o => o.Id)).Concat(room.Obstacles.Select(o => o.Id)).ToList();
        if (ids.Distinct().Count() != ids.Count) return CabinetError.RoomInvalid;
        if (!IsColor(room.Colors.Walls) || !IsColor(room.Colors.Floor) || !IsColor(room.Colors.Ceiling)) return CabinetError.RoomInvalid;

        var geometry = RoomGeometry.Of(room);
        if (geometry.Walls[^1].Length < MinLastWall || geometry.SignedArea2 <= 0m || !geometry.IsSimple)
            return CabinetError.RoomDoesNotClose;

        var lengths = geometry.Walls.ToDictionary(w => w.Wall.Id, w => w.Length);
        foreach (var o in room.Openings)
        {
            if (!lengths.TryGetValue(o.Wall, out var length) || !Enum.IsDefined(o.Kind)) return CabinetError.RoomInvalid;
            if (!IsSize(o.Width) || !IsSize(o.Height) || !IsDistance(o.Offset) || !IsDistance(o.Sill)) return CabinetError.RoomInvalid;
            if (o.Offset + o.Width > length || o.Sill + o.Height > room.Height) return CabinetError.OpeningDoesNotFit;
        }

        // Two openings in one wall may touch, not overlap.
        foreach (var wall in room.Openings.GroupBy(o => o.Wall))
        {
            var sorted = wall.OrderBy(o => o.Offset).ToList();
            for (var i = 1; i < sorted.Count; i++)
                if (sorted[i].Offset < sorted[i - 1].Offset + sorted[i - 1].Width) return CabinetError.OpeningDoesNotFit;
        }

        foreach (var o in room.Obstacles)
        {
            if (!lengths.TryGetValue(o.Wall, out var length) || !Enum.IsDefined(o.Kind)) return CabinetError.RoomInvalid;
            if (!IsSize(o.Width) || !IsSize(o.Height) || !IsSize(o.Depth) || o.Depth > MaxDepth
                || !IsDistance(o.Offset) || !IsDistance(o.Elevation))
                return CabinetError.RoomInvalid;
            if (o.Offset + o.Width > length || o.Elevation + o.Height > room.Height) return CabinetError.OpeningDoesNotFit;
        }

        return null;
    }

    private static bool IsSize(decimal v) => v > 0m && v <= MaxLength && IsTwoDecimals(v);

    private static bool IsDistance(decimal v) => v >= 0m && v <= MaxLength && IsTwoDecimals(v);

    private static bool IsTwoDecimals(decimal v) => v * 100m % 1m == 0m;

    public static bool IsColor(string color) => ColorPattern().IsMatch(color);

    [GeneratedRegex("^#[0-9A-Fa-f]{6}$")]
    private static partial Regex ColorPattern();
}

/// <summary>Commands of the room. Each one checks the whole room, so a room is never left half valid.</summary>
public abstract record RoomCommand : ICabinetCommand
{
    public CabinetParameters Apply(CabinetParameters current, WorkshopStandards standards)
    {
        var room = Change(current.Room);
        if (room is not null && RoomValidator.Validate(room) is { } error) throw new CabinetCommandException(error);
        return current with { Room = room };
    }

    protected abstract Room? Change(Room? room);

    protected static Room Existing(Room? room) => room ?? throw new CabinetCommandException(CabinetError.NoRoom);

    protected static int IndexOf(Room room, RoomItemId wall)
    {
        var index = room.Walls.ToList().FindIndex(w => w.Id == wall);
        return index >= 0 ? index : throw new CabinetCommandException(CabinetError.RoomItemNotFound);
    }

    protected static ValueList<T> Replace<T>(ValueList<T> list, Func<T, bool> match, T item)
    {
        var index = list.ToList().FindIndex(x => match(x));
        if (index < 0) throw new CabinetCommandException(CabinetError.RoomItemNotFound);
        var items = list.ToList();
        items[index] = item;
        return new(items);
    }

    protected static ValueList<T> Without<T>(ValueList<T> list, Func<T, bool> match) =>
        list.Any(match) ? new(list.Where(x => !match(x))) : throw new CabinetCommandException(CabinetError.RoomItemNotFound);
}

/// <summary>Replaces the room with a rectangular one of the given inner size.</summary>
public sealed record CreateRoom(decimal Width, decimal Depth, decimal Height, decimal Thickness) : RoomCommand
{
    protected override Room? Change(Room? room) => Room.Rectangle(Width, Depth, Height, Thickness);
}

public sealed record RemoveRoom : RoomCommand
{
    protected override Room? Change(Room? room)
    {
        Existing(room);
        return null;
    }
}

public sealed record SetRoomHeight(decimal Height) : RoomCommand
{
    protected override Room? Change(Room? room) => Existing(room) with { Height = Height };
}

public sealed record SetRoomColors(RoomColors Colors) : RoomCommand
{
    protected override Room? Change(Room? room) => Existing(room) with { Colors = Colors };
}

/// <summary>Changes the measurements of a wall. The room closes again at the last wall.</summary>
public sealed record SetWall(RoomItemId Wall, decimal Length, decimal Angle, decimal Thickness) : RoomCommand
{
    protected override Room? Change(Room? room)
    {
        var r = Existing(room);
        return r with { Walls = Replace(r.Walls, w => w.Id == Wall, new Wall(Wall, Length, Angle, Thickness)) };
    }
}

/// <summary>
/// Splits a wall in two equal walls in a straight line, so the room keeps its shape. Doors, windows and obstacles in
/// the second half move to the new wall; one across the middle makes the split impossible.
/// </summary>
public sealed record InsertWall(RoomItemId After, RoomItemId NewWall) : RoomCommand
{
    protected override Room? Change(Room? room)
    {
        var r = Existing(room);
        var index = IndexOf(r, After);
        var placed = RoomGeometry.Of(r).Walls[index];

        // The last wall gets the corner it has now, because it will no longer be calculated.
        var half = RoomGeometry.Round(placed.Length / 2m);
        var first = r.Walls[index] with { Length = half, Angle = placed.Angle };
        var second = new Wall(NewWall, placed.Length - half, 180m, first.Thickness);
        if (r.Openings.Any(o => o.Wall == After && o.Offset < half && o.Offset + o.Width > half)
            || r.Obstacles.Any(o => o.Wall == After && o.Offset < half && o.Offset + o.Width > half))
            throw new CabinetCommandException(CabinetError.OpeningDoesNotFit);

        var walls = r.Walls.ToList();
        walls[index] = first;
        walls.Insert(index + 1, second);
        return r with
        {
            Walls = new(walls),
            Openings = new(r.Openings.Select(o => o.Wall == After && o.Offset >= half ? o with { Wall = NewWall, Offset = o.Offset - half } : o)),
            Obstacles = new(r.Obstacles.Select(o => o.Wall == After && o.Offset >= half ? o with { Wall = NewWall, Offset = o.Offset - half } : o)),
        };
    }
}

/// <summary>Removes a wall with its doors, windows and obstacles. The room closes again at the last wall.</summary>
public sealed record RemoveWall(RoomItemId Wall) : RoomCommand
{
    protected override Room? Change(Room? room)
    {
        var r = Existing(room);
        IndexOf(r, Wall);
        if (r.Walls.Count <= RoomValidator.MinWalls) throw new CabinetCommandException(CabinetError.RoomDoesNotClose);
        return r with
        {
            Walls = new(r.Walls.Where(w => w.Id != Wall)),
            Openings = new(r.Openings.Where(o => o.Wall != Wall)),
            Obstacles = new(r.Obstacles.Where(o => o.Wall != Wall)),
        };
    }
}

public sealed record AddOpening(Opening Opening) : RoomCommand
{
    protected override Room? Change(Room? room)
    {
        var r = Existing(room);
        IndexOf(r, Opening.Wall);
        return r with { Openings = new(r.Openings.Append(Opening)) };
    }
}

/// <summary>Changes a door or window, found by its ID. It may move to another wall.</summary>
public sealed record SetOpening(Opening Opening) : RoomCommand
{
    protected override Room? Change(Room? room)
    {
        var r = Existing(room);
        IndexOf(r, Opening.Wall);
        return r with { Openings = Replace(r.Openings, o => o.Id == Opening.Id, Opening) };
    }
}

public sealed record RemoveOpening(RoomItemId Opening) : RoomCommand
{
    protected override Room? Change(Room? room)
    {
        var r = Existing(room);
        return r with { Openings = Without(r.Openings, o => o.Id == Opening) };
    }
}

public sealed record AddObstacle(Obstacle Obstacle) : RoomCommand
{
    protected override Room? Change(Room? room)
    {
        var r = Existing(room);
        IndexOf(r, Obstacle.Wall);
        return r with { Obstacles = new(r.Obstacles.Append(Obstacle)) };
    }
}

/// <summary>Changes an obstacle, found by its ID. It may move to another wall.</summary>
public sealed record SetObstacle(Obstacle Obstacle) : RoomCommand
{
    protected override Room? Change(Room? room)
    {
        var r = Existing(room);
        IndexOf(r, Obstacle.Wall);
        return r with { Obstacles = Replace(r.Obstacles, o => o.Id == Obstacle.Id, Obstacle) };
    }
}

public sealed record RemoveObstacle(RoomItemId Obstacle) : RoomCommand
{
    protected override Room? Change(Room? room)
    {
        var r = Existing(room);
        return r with { Obstacles = Without(r.Obstacles, o => o.Id == Obstacle) };
    }
}
