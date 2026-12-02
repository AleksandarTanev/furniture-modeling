using Furniture.Core.Cabinets;
using Furniture.Core.Parts;
using Furniture.Core.Sections;

namespace Furniture.Core.Panels;

/// <summary>How a free panel lies. The thickness is along the axis named.</summary>
public enum PanelOrientation
{
    /// <summary>Like a shelf: length across (X), width in depth (Y), thickness up (Z).</summary>
    Lying,

    /// <summary>Like a side or divider: length up (Z), width in depth (Y), thickness across (X).</summary>
    Upright,

    /// <summary>Like a back or door: length across (X), width up (Z), thickness in depth (Y).</summary>
    Facing,
}

/// <summary>A point along one axis: the side with the smaller coordinate, the middle, or the other side.</summary>
public enum AnchorPoint
{
    Low,
    Center,
    High,
}

/// <summary>
/// Where a free panel is along one axis: its point Own is Offset away from the point Target of another part, or of the
/// body if Part is null. When that part moves, the panel moves with it.
/// </summary>
/// <param name="Part">The part it is attached to, or null for the body (0 to width, depth or height).</param>
/// <param name="Target">The point of that part.</param>
/// <param name="Own">The point of the panel.</param>
/// <param name="Offset">From the point of the part to the point of the panel, along the axis.</param>
public sealed record AxisAnchor(PartId? Part, AnchorPoint Target, AnchorPoint Own, decimal Offset)
{
    public static AxisAnchor Body(decimal offset) => new(null, AnchorPoint.Low, AnchorPoint.Low, offset);
}

/// <summary>
/// A panel of any size that the user placed. It is a part like the others, in the part list, the drawings and the labels,
/// but its size and position are not calculated from the cabinet.
/// </summary>
/// <param name="Id">The permanent ID of the part.</param>
/// <param name="Length">The finished length.</param>
/// <param name="Width">The finished width.</param>
/// <param name="Material">Any material; its thickness is that of the panel.</param>
public sealed record FreePanel(
    PartId Id, decimal Length, decimal Width, PanelOrientation Orientation, Material Material,
    AxisAnchor X, AxisAnchor Y, AxisAnchor Z)
{
    public const int MaxCount = 200;

    public AxisAnchor this[Axis axis] => axis switch { Axis.X => X, Axis.Y => Y, _ => Z };

    public FreePanel With(Axis axis, AxisAnchor anchor) => axis switch
    {
        Axis.X => this with { X = anchor },
        Axis.Y => this with { Y = anchor },
        _ => this with { Z = anchor },
    };

    /// <summary>The axes of length and width.</summary>
    public (Axis Length, Axis Width) Axes => Orientation switch
    {
        PanelOrientation.Upright => (Axis.Z, Axis.Y),
        PanelOrientation.Facing => (Axis.X, Axis.Z),
        _ => (Axis.X, Axis.Y),
    };

    /// <summary>The size along an axis.</summary>
    public decimal SizeAlong(Axis axis) =>
        axis == Axes.Length ? Length : axis == Axes.Width ? Width : Material.Thickness;
}

/// <summary>Where free panels are, and how they snap.</summary>
public static class FreePanels
{
    /// <summary>The body of the cabinet: 0 to width, depth and height.</summary>
    public static Box Body(CabinetParameters p) => new(new Point3(0m, 0m, 0m), new Point3(p.Width, p.Depth, p.Height));

    /// <summary>The corner with the smallest coordinates.</summary>
    /// <param name="boundsOf">The box of a part, or null if there is no such part.</param>
    /// <exception cref="CabinetCommandException">A part the panel is attached to does not exist.</exception>
    public static Point3 Origin(FreePanel panel, Box body, Func<PartId, Box?> boundsOf)
    {
        decimal Along(Axis axis)
        {
            var anchor = panel[axis];
            var box = anchor.Part is { } id
                ? boundsOf(id) ?? throw new CabinetCommandException(CabinetError.PanelPartMissing)
                : body;
            var target = PointOf(OperationGeometry.At(box.Min, axis), OperationGeometry.At(box.Max, axis), anchor.Target);
            return target + anchor.Offset - Share(panel.SizeAlong(axis), anchor.Own);
        }

        return new Point3(Along(Axis.X), Along(Axis.Y), Along(Axis.Z));
    }

    /// <summary>
    /// Moves the panel so that its corner with the smallest coordinates is near origin, along the given axes. Along each
    /// axis, a side or the middle of the panel snaps to the nearest side or middle of a part within tolerance, and the
    /// panel is attached to that part. Without one, it stays attached to what it was, at a distance rounded to whole
    /// millimeters.
    /// </summary>
    /// <param name="parts">The parts it may snap to. The panel itself is left out.</param>
    public static FreePanel Snap(
        FreePanel panel, Point3 origin, IEnumerable<Axis> axes, decimal tolerance, IReadOnlyList<Part> parts, Box body)
    {
        var all = new[] { Axis.X, Axis.Y, Axis.Z };
        var max = new Point3(origin.X + panel.SizeAlong(Axis.X), origin.Y + panel.SizeAlong(Axis.Y), origin.Z + panel.SizeAlong(Axis.Z));

        // Of parts at the same distance, the one nearest to the panel wins: not a shelf in another column.
        decimal Gap(Part part) => all.Sum(a => Math.Max(0m, Math.Max(
            OperationGeometry.At(part.Bounds.Min, a) - OperationGeometry.At(max, a),
            OperationGeometry.At(origin, a) - OperationGeometry.At(part.Bounds.Max, a))));

        var others = parts.Where(p => p.Id != panel.Id).Select(p => (Part: p, Gap: Gap(p))).OrderBy(p => p.Gap).ToList();
        foreach (var axis in axes.Distinct())
        {
            var wanted = OperationGeometry.At(origin, axis);
            var size = panel.SizeAlong(axis);
            var current = panel[axis];
            var box = current.Part is { } id && parts.FirstOrDefault(p => p.Id == id) is { } attached ? attached.Bounds : body;
            var reference = PointOf(OperationGeometry.At(box.Min, axis), OperationGeometry.At(box.Max, axis), current.Target);
            var stay = current with { Offset = Math.Round(wanted + Share(size, current.Own) - reference) };
            var best = (Anchor: stay, Distance: decimal.MaxValue);
            foreach (var (part, _) in others)
            {
                var (low, high) = (OperationGeometry.At(part.Bounds.Min, axis), OperationGeometry.At(part.Bounds.Max, axis));
                foreach (var target in Enum.GetValues<AnchorPoint>())
                    foreach (var own in Enum.GetValues<AnchorPoint>())
                    {
                        var at = PointOf(low, high, target) - Share(size, own);
                        var distance = Math.Abs(at - wanted);
                        if (distance <= tolerance && distance < best.Distance)
                            best = (new AxisAnchor(part.Id, target, own, 0m), distance);
                    }
            }

            panel = panel.With(axis, best.Anchor);
        }

        return panel;
    }

    /// <summary>Returns why the panel is not possible, or null.</summary>
    public static CabinetError? Check(FreePanel panel, WorkshopStandards s)
    {
        if (panel.Length <= 0m || panel.Width <= 0m || panel.Material.Thickness <= 0m) return CabinetError.PanelInvalid;
        if (panel.Length > s.MaxDimension || panel.Width > s.MaxDimension) return CabinetError.TooLarge;
        if (panel.Length % s.SizeStep != 0 || panel.Width % s.SizeStep != 0) return CabinetError.TooPrecise;
        foreach (var axis in new[] { Axis.X, Axis.Y, Axis.Z })
        {
            var offset = panel[axis].Offset;
            if (Math.Abs(offset) > s.MaxDimension) return CabinetError.TooLarge;
            if (offset % s.SizeStep != 0) return CabinetError.TooPrecise;
        }

        return null;
    }

    private static decimal PointOf(decimal low, decimal high, AnchorPoint point) => point switch
    {
        AnchorPoint.Low => low,
        AnchorPoint.Center => (low + high) / 2,
        _ => high,
    };

    private static decimal Share(decimal size, AnchorPoint point) => point switch
    {
        AnchorPoint.Low => 0m,
        AnchorPoint.Center => size / 2,
        _ => size,
    };
}
