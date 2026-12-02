using Furniture.Core.Sections;

namespace Furniture.Core.Rooms;

/// <summary>A point of the plan, in mm. X to the right along the first wall, Y into the room.</summary>
public readonly record struct Point2(decimal X, decimal Y);

/// <summary>Permanent ID of a wall, opening or obstacle, so that they can be referred to while others change.</summary>
public readonly record struct RoomItemId(Guid Value)
{
    public static RoomItemId New() => new(Guid.NewGuid());
}

/// <summary>
/// One wall. The walls go around the room counterclockwise, seen from above: the room is on the left of each wall.
/// Sizes are of the inner face, the face in the room.
/// </summary>
/// <param name="Length">As measured. For the last wall it is only compared with the calculated one, which closes the room.</param>
/// <param name="Angle">
/// The corner at the start of the wall, inside the room, in degrees: 90 for a square corner. For the first wall it is
/// calculated, because the room closes there.
/// </param>
/// <param name="Thickness">Only for drawing: the wall goes this far outward.</param>
public sealed record Wall(RoomItemId Id, decimal Length, decimal Angle, decimal Thickness);

public enum OpeningKind
{
    Door,
    Window,
}

/// <summary>A door or window in a wall.</summary>
/// <param name="Offset">From the start of the wall to the opening, on the inner face.</param>
/// <param name="Sill">From the floor to the bottom of the opening. 0 for a door.</param>
public sealed record Opening(
    RoomItemId Id, RoomItemId Wall, OpeningKind Kind, decimal Offset, decimal Width, decimal Height, decimal Sill);

public enum ObstacleKind
{
    Socket,
    Switch,
    Pipe,
    Radiator,
    Other,
}

/// <summary>Something on a wall that furniture must leave room for, drawn as a box.</summary>
/// <param name="Offset">From the start of the wall to the obstacle, on the inner face.</param>
/// <param name="Elevation">From the floor to the bottom of the obstacle.</param>
/// <param name="Depth">How far it comes out of the wall into the room.</param>
public sealed record Obstacle(
    RoomItemId Id, RoomItemId Wall, ObstacleKind Kind, decimal Offset, decimal Elevation, decimal Width, decimal Height,
    decimal Depth);

/// <summary>Where an instance of a design stands.</summary>
public abstract record InstancePlacement;

/// <summary>
/// With its back to a wall, its front to the room, along the wall. Follows the wall when the room is measured again.
/// </summary>
/// <param name="Along">From the start of the wall, on its inner face, to the side of the piece nearer to the start.</param>
/// <param name="Gap">From the inner face of the wall to the back of the piece.</param>
public sealed record WallPlacement(RoomItemId Wall, decimal Along, decimal Gap) : InstancePlacement;

/// <summary>Anywhere in the room.</summary>
/// <param name="X">Where the front left corner of the body is, on the plan.</param>
/// <param name="Y">Where the front left corner of the body is, on the plan.</param>
/// <param name="Angle">
/// Turned counterclockwise from the position in which the front looks to -Y, in degrees. 180 is the front looking to +Y,
/// as against the first wall.
/// </param>
public sealed record FreePlacement(decimal X, decimal Y, decimal Angle) : InstancePlacement;

/// <summary>A design placed in the room. Editing the design changes every instance of it.</summary>
/// <param name="Elevation">From the floor to the lowest point of the piece, its base included. 0 stands on the floor.</param>
public sealed record FurnitureInstance(RoomItemId Id, Cabinets.DesignId Design, InstancePlacement Placement, decimal Elevation);

/// <summary>Colors as #RRGGBB.</summary>
public sealed record RoomColors(string Walls, string Floor, string Ceiling)
{
    public static RoomColors Default { get; } = new("#F2EFE9", "#C8A97E", "#FFFFFF");
}

/// <summary>A measured room: walls, doors and windows, obstacles, and its colors.</summary>
/// <param name="Height">From the floor to the ceiling.</param>
public sealed record Room(ValueList<Wall> Walls, decimal Height)
{
    public ValueList<Opening> Openings { get; init; } = ValueList<Opening>.Empty;

    public ValueList<Obstacle> Obstacles { get; init; } = ValueList<Obstacle>.Empty;

    public RoomColors Colors { get; init; } = RoomColors.Default;

    /// <summary>Pieces of furniture in the room.</summary>
    public ValueList<FurnitureInstance> Instances { get; init; } = ValueList<FurnitureInstance>.Empty;

    /// <summary>A rectangular room of the given inner size.</summary>
    public static Room Rectangle(decimal width, decimal depth, decimal height, decimal thickness) => new(new(
    [
        new Wall(RoomItemId.New(), width, 90m, thickness),
        new Wall(RoomItemId.New(), depth, 90m, thickness),
        new Wall(RoomItemId.New(), width, 90m, thickness),
        new Wall(RoomItemId.New(), depth, 90m, thickness),
    ]), height);
}
