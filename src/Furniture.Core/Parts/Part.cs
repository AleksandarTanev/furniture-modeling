namespace Furniture.Core.Parts;

public enum PartKind
{
    Side,
    TopBottom,
    Shelf,
    Divider,
    Door,
    Back,
}

/// <summary>Axis of the cabinet: X width, Y depth, Z height.</summary>
public enum Axis
{
    X,
    Y,
    Z,
}

public readonly record struct Point3(decimal X, decimal Y, decimal Z);

/// <summary>
/// Position of a panel. Origin is the corner with the smallest coordinates.
/// The thickness lies along the axis not used by length or width.
/// </summary>
public readonly record struct Placement(Point3 Origin, Axis LengthAxis, Axis WidthAxis);

/// <summary>A panel. Size is the finished size, including edge banding.</summary>
public sealed record Part(
    PartId Id,
    PartSlot Slot,
    int Number,
    PartKind Kind,
    PanelSize Size,
    Material Material,
    EdgeBanding Banding,
    GrainDirection Grain,
    Placement Placement)
{
    /// <summary>The name the user gave, or null.</summary>
    public string? Name { get; init; }

    public CabinetSide SideOf(PartEdge edge)
    {
        var axis = edge is PartEdge.Start or PartEdge.End ? Placement.LengthAxis : Placement.WidthAxis;
        var atMinimum = edge is PartEdge.Start or PartEdge.Front;
        return axis switch
        {
            Axis.X => atMinimum ? CabinetSide.Left : CabinetSide.Right,
            Axis.Y => atMinimum ? CabinetSide.Front : CabinetSide.Back,
            _ => atMinimum ? CabinetSide.Bottom : CabinetSide.Top,
        };
    }

    public Box Bounds
    {
        get
        {
            decimal Along(Axis axis) =>
                axis == Placement.LengthAxis ? Size.Length
                : axis == Placement.WidthAxis ? Size.Width
                : Material.Thickness;

            var o = Placement.Origin;
            return new Box(o, new Point3(o.X + Along(Axis.X), o.Y + Along(Axis.Y), o.Z + Along(Axis.Z)));
        }
    }
}

/// <summary>Axis-aligned box.</summary>
public readonly record struct Box(Point3 Min, Point3 Max)
{
    /// <summary>True if the boxes share volume. Touching faces do not count.</summary>
    public bool Overlaps(Box other) =>
        Min.X < other.Max.X && other.Min.X < Max.X &&
        Min.Y < other.Max.Y && other.Min.Y < Max.Y &&
        Min.Z < other.Max.Z && other.Min.Z < Max.Z;
}
