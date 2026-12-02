using Furniture.Core.Doors;
using Furniture.Core.Drawers;
using Furniture.Core.Sections;

namespace Furniture.Core.Parts;

public enum PartKind
{
    Side,
    TopBottom,
    Shelf,
    Divider,
    Door,
    Back,
    Plinth,
    DrawerFront,
    DrawerSide,

    /// <summary>The front or back of the box.</summary>
    DrawerEnd,
    DrawerBottom,

    /// <summary>A free panel that the user placed.</summary>
    Panel,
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
    /// <summary>Only doors have it.</summary>
    public DoorInfo? Door { get; init; }

    /// <summary>Only the parts of drawers have it.</summary>
    public DrawerInfo? Drawer { get; init; }

    /// <summary>The name the user gave, or null.</summary>
    public string? Name { get; init; }

    /// <summary>Holes, grooves and rebates.</summary>
    public ValueList<Operation> Operations { get; init; } = ValueList<Operation>.Empty;

    /// <summary>The holes of joints with other parts. Calculated, so they cannot be changed.</summary>
    public ValueList<Hole> JointHoles { get; init; } = ValueList<Hole>.Empty;

    /// <summary>Grooves for back and drawer bottoms, and holes for shelf pins, hinges and slides. Calculated, so they cannot be changed.</summary>
    public ValueList<Operation> Calculated { get; init; } = ValueList<Operation>.Empty;

    /// <summary>Everything that is drilled or milled into the part.</summary>
    public IEnumerable<Operation> AllOperations => Operations.Concat(JointHoles).Concat(Calculated);

    public CabinetSide SideOf(PartEdge edge) => SideOf(
        edge is PartEdge.Start or PartEdge.End ? Placement.LengthAxis : Placement.WidthAxis,
        edge is PartEdge.End or PartEdge.Back);

    public CabinetSide SideOf(PartFace face)
    {
        var frame = OperationGeometry.FrameOf(this, face);
        return SideOf(frame.Normal, frame.IsHigh);
    }

    public PartFace FaceAt(CabinetSide side) => Enum.GetValues<PartFace>().First(f => SideOf(f) == side);

    /// <summary>The four sides around a face: at the low and high end of its first and second direction.</summary>
    public (CabinetSide ULow, CabinetSide UHigh, CabinetSide VLow, CabinetSide VHigh) SidesAround(PartFace face)
    {
        var f = OperationGeometry.FrameOf(this, face);
        return (SideOf(f.U, false), SideOf(f.U, true), SideOf(f.V, false), SideOf(f.V, true));
    }

    private static CabinetSide SideOf(Axis axis, bool high) => axis switch
    {
        Axis.X => high ? CabinetSide.Right : CabinetSide.Left,
        Axis.Y => high ? CabinetSide.Back : CabinetSide.Front,
        _ => high ? CabinetSide.Top : CabinetSide.Bottom,
    };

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
