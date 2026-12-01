using Furniture.Core.Cabinets;

namespace Furniture.Core.Parts;

public readonly record struct OperationId(Guid Value)
{
    public static OperationId New() => new(Guid.NewGuid());
}

/// <summary>
/// A surface of a part. Low and High are the large faces, with the smaller and larger coordinate in the cabinet.
/// The others are the edges.
/// </summary>
public enum PartFace
{
    Low,
    High,
    Start,
    End,
    Front,
    Back,
}

/// <summary>A distance from one end of a direction. It stays the same when the part is resized.</summary>
/// <param name="Offset">Distance in millimeters.</param>
/// <param name="FromEnd">Measured from the end with the larger coordinate.</param>
public readonly record struct Measure(decimal Offset, bool FromEnd = false)
{
    public decimal In(decimal size) => FromEnd ? size - Offset : Offset;
}

/// <summary>Something drilled or milled into a part. Measured on the finished part, with edge bands.</summary>
public abstract record Operation(OperationId Id, PartFace Face);

/// <summary>What a hole is for.</summary>
public enum HolePurpose
{
    /// <summary>Drilled by the user, for something the program does not know.</summary>
    Own,
    Dowel,
    Screw,
    Cam,
    ShelfPin,
    Hinge,
    Slide,
}

/// <param name="Id">The permanent ID.</param>
/// <param name="Face">The surface it is drilled into.</param>
/// <param name="U">Position of the center along the first direction of the face.</param>
/// <param name="V">Position of the center along the second direction of the face.</param>
/// <param name="Diameter">Diameter.</param>
/// <param name="Depth">Depth, or null for a hole through the part.</param>
public sealed record Hole(OperationId Id, PartFace Face, Measure U, Measure V, decimal Diameter, decimal? Depth)
    : Operation(Id, Face)
{
    /// <summary>Not stored: only calculated holes have another purpose than their own.</summary>
    public HolePurpose Purpose { get; init; }
}

/// <summary>A groove, or a rebate if it touches an edge of the face. Only in the large faces.</summary>
/// <param name="Id">The permanent ID.</param>
/// <param name="Face">The large face it is milled into.</param>
/// <param name="AlongU">Runs along the first direction of the face (the length of the part), or else along its width.</param>
/// <param name="Distance">From an edge of the face to the near side of the groove.</param>
/// <param name="Width">Width.</param>
/// <param name="Depth">Depth.</param>
/// <param name="StopLow">Stops this far from the lower end. Zero runs out of the part.</param>
/// <param name="StopHigh">Stops this far from the higher end. Zero runs out of the part.</param>
public sealed record Groove(
    OperationId Id, PartFace Face, bool AlongU, Measure Distance, decimal Width, decimal Depth,
    decimal StopLow = 0m, decimal StopHigh = 0m)
    : Operation(Id, Face);

/// <summary>The two directions of a face: their axes in the cabinet, and how long they are.</summary>
public readonly record struct FaceFrame(Axis U, decimal USize, Axis V, decimal VSize, Axis Normal, decimal Depth, bool IsHigh);

/// <summary>A hole in the coordinates of the cabinet.</summary>
/// <param name="Start">The center at the surface.</param>
/// <param name="Axis">The axis it is drilled along.</param>
/// <param name="IsPositive">Whether it goes towards larger coordinates.</param>
/// <param name="Depth">How far it goes.</param>
/// <param name="Diameter">Diameter.</param>
/// <param name="IsThrough">Whether it comes out on the other side.</param>
public readonly record struct PlacedHole(
    Point3 Start, Axis Axis, bool IsPositive, decimal Depth, decimal Diameter, bool IsThrough);

/// <summary>Where operations are, and whether they are possible.</summary>
public static class OperationGeometry
{
    public const int MaxPerPart = 500;
    public const decimal MaxValue = 10_000m;

    public static bool IsLarge(PartFace face) => face is PartFace.Low or PartFace.High;

    public static FaceFrame FrameOf(Part part, PartFace face)
    {
        var (length, width) = (part.Placement.LengthAxis, part.Placement.WidthAxis);
        var across = 3 - (int)length - (int)width;
        var thickness = (Axis)across;
        var t = part.Material.Thickness;
        return face switch
        {
            PartFace.Low or PartFace.High =>
                new(length, part.Size.Length, width, part.Size.Width, thickness, t, face == PartFace.High),
            PartFace.Start or PartFace.End =>
                new(width, part.Size.Width, thickness, t, length, part.Size.Length, face == PartFace.End),
            _ => new(length, part.Size.Length, thickness, t, width, part.Size.Width, face == PartFace.Back),
        };
    }

    public static PlacedHole Place(Part part, Hole hole)
    {
        var f = FrameOf(part, hole.Face);
        var min = part.Bounds.Min;
        var start = With(min, f.U, At(min, f.U) + hole.U.In(f.USize));
        start = With(start, f.V, At(min, f.V) + hole.V.In(f.VSize));
        start = With(start, f.Normal, At(min, f.Normal) + (f.IsHigh ? f.Depth : 0m));
        return new PlacedHole(start, f.Normal, !f.IsHigh, hole.Depth ?? f.Depth, hole.Diameter, hole.Depth is null);
    }

    public static Box Place(Part part, Groove groove)
    {
        var f = FrameOf(part, groove.Face);
        var (along, alongSize, across, acrossSize) =
            groove.AlongU ? (f.U, f.USize, f.V, f.VSize) : (f.V, f.VSize, f.U, f.USize);
        var near = groove.Distance.FromEnd ? acrossSize - groove.Distance.Offset - groove.Width : groove.Distance.Offset;
        var bottom = f.IsHigh ? f.Depth - groove.Depth : 0m;

        var origin = part.Bounds.Min;
        var min = With(With(With(origin, along, At(origin, along) + groove.StopLow),
            across, At(origin, across) + near), f.Normal, At(origin, f.Normal) + bottom);
        var max = With(With(With(origin, along, At(origin, along) + alongSize - groove.StopHigh),
            across, At(origin, across) + near + groove.Width), f.Normal, At(origin, f.Normal) + bottom + groove.Depth);
        return new Box(min, max);
    }

    public static bool IsRebate(Part part, Groove groove)
    {
        var f = FrameOf(part, groove.Face);
        return groove.Distance.Offset == 0m
            || groove.Distance.Offset + groove.Width == (groove.AlongU ? f.VSize : f.USize);
    }

    /// <summary>Returns why the operation is not possible in this part, or null.</summary>
    public static CabinetError? Check(Part part, Operation operation)
    {
        var f = FrameOf(part, operation.Face);
        switch (operation)
        {
            case Hole hole:
                if (!IsSize(hole.Diameter) || (hole.Depth is { } d && !IsSize(d))
                    || !IsDistance(hole.U.Offset) || !IsDistance(hole.V.Offset))
                    return CabinetError.OperationInvalid;

                var (u, v, r) = (hole.U.In(f.USize), hole.V.In(f.VSize), hole.Diameter / 2);
                return u - r >= 0m && u + r <= f.USize && v - r >= 0m && v + r <= f.VSize && (hole.Depth ?? 0m) <= f.Depth
                    ? null : CabinetError.OperationDoesNotFit;

            case Groove groove:
                if (!IsLarge(groove.Face) || !IsSize(groove.Width) || !IsSize(groove.Depth)
                    || !IsDistance(groove.Distance.Offset) || !IsDistance(groove.StopLow) || !IsDistance(groove.StopHigh))
                    return CabinetError.OperationInvalid;

                // A groove as deep as the part would cut it in two.
                var (along, across) = groove.AlongU ? (f.USize, f.VSize) : (f.VSize, f.USize);
                return groove.Distance.Offset + groove.Width <= across && groove.Width < across
                    && groove.StopLow + groove.StopHigh < along && groove.Depth < f.Depth
                    ? null : CabinetError.OperationDoesNotFit;

            default:
                return CabinetError.OperationInvalid;
        }
    }

    public static decimal At(Point3 p, Axis axis) => axis switch { Axis.X => p.X, Axis.Y => p.Y, _ => p.Z };

    /// <summary>The hole or groove at a point of the surface of a part, or null. Holes come before grooves.</summary>
    /// <param name="tolerance">How far the point can be beside it.</param>
    public static Operation? FindAt(Part part, Point3 point, decimal tolerance, Func<Operation, bool> isShown)
    {
        foreach (var hole in part.AllOperations.OfType<Hole>().Where(h => isShown(h)))
        {
            var placed = Place(part, hole);
            var along = (At(point, placed.Axis) - At(placed.Start, placed.Axis)) * (placed.IsPositive ? 1 : -1);
            var isMouth = Math.Abs(along) <= tolerance || (placed.IsThrough && Math.Abs(along - placed.Depth) <= tolerance);
            var square = new[] { Axis.X, Axis.Y, Axis.Z }.Where(a => a != placed.Axis)
                .Sum(a => (At(point, a) - At(placed.Start, a)) * (At(point, a) - At(placed.Start, a)));
            var radius = placed.Diameter / 2 + tolerance;
            if (isMouth && square <= radius * radius) return hole;
        }

        return part.AllOperations.OfType<Groove>().Where(g => isShown(g)).FirstOrDefault(groove =>
        {
            var b = Place(part, groove);
            return new[] { Axis.X, Axis.Y, Axis.Z }.All(a =>
                At(point, a) >= At(b.Min, a) - tolerance && At(point, a) <= At(b.Max, a) + tolerance);
        });
    }

    /// <summary>The smallest box around a hole.</summary>
    public static Box BoundsOf(PlacedHole hole)
    {
        var r = hole.Diameter / 2;
        var end = At(hole.Start, hole.Axis) + (hole.IsPositive ? hole.Depth : -hole.Depth);
        var other = With(hole.Start, hole.Axis, end);
        Point3 Corner(int sign, Func<decimal, decimal, decimal> pick)
        {
            decimal On(Axis axis) => pick(At(hole.Start, axis), At(other, axis)) + (axis == hole.Axis ? 0m : sign * r);
            return new Point3(On(Axis.X), On(Axis.Y), On(Axis.Z));
        }

        return new Box(Corner(-1, Math.Min), Corner(1, Math.Max));
    }

    public static Point3 With(Point3 p, Axis axis, decimal value) => axis switch
    {
        Axis.X => p with { X = value },
        Axis.Y => p with { Y = value },
        _ => p with { Z = value },
    };

    private static bool IsSize(decimal value) => value > 0m && IsDistance(value);

    private static bool IsDistance(decimal value) => value is >= 0m and <= MaxValue && value * 100m % 1m == 0m;
}
