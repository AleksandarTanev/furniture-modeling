using Furniture.Core.Cabinets;
using Furniture.Core.Doors;
using Furniture.Core.Fittings;
using Furniture.Core.Parts;
using Furniture.Core.Sections;

namespace Furniture.Core.Drawings;

/// <summary>Where the viewer of a drawing of the whole cabinet stands.</summary>
public enum ViewFrom
{
    /// <summary>In front: x is the width, y the height.</summary>
    Front,

    /// <summary>At the right: x is the depth with the front at the left, y the height.</summary>
    Right,

    /// <summary>Above: x is the width, y the depth with the front at the bottom.</summary>
    Top,
}

/// <summary>A part or a fitting as a rectangle of a view. x runs to the right on the page and y up.</summary>
/// <param name="Part">The part, or null for a fitting.</param>
/// <param name="Fitting">What the fitting is, or null for a part.</param>
/// <param name="Near">How near it is to the viewer: of two items, the nearer one hides the other.</param>
/// <param name="Door">How a door opens, or null.</param>
public sealed record ViewItem(
    PartId? Part, HardwareKind? Fitting, decimal X1, decimal Y1, decimal X2, decimal Y2, decimal Near, DoorInfo? Door = null)
{
    public bool Contains(decimal x, decimal y) => x > X1 && x < X2 && y > Y1 && y < Y2;
}

/// <summary>The cabinet seen from one side, without perspective. Coordinates are those of the cabinet, in mm.</summary>
/// <param name="Items">From the farthest to the nearest, so that drawing them in this order hides what is behind.</param>
public sealed record CabinetView(ViewFrom From, decimal X1, decimal Y1, decimal X2, decimal Y2, ValueList<ViewItem> Items)
{
    public decimal Width => X2 - X1;

    public decimal Height => Y2 - Y1;

    /// <summary>
    /// A point of the item that no nearer item hides, as near to its center as possible, or null if it cannot be seen.
    /// Points are tried on a grid of 9 × 9 inside the item.
    /// </summary>
    public (decimal X, decimal Y)? VisiblePoint(ViewItem item)
    {
        var nearer = Items.Where(i => i.Near > item.Near).ToList();
        var points =
            from a in Enumerable.Range(1, 9)
            from b in Enumerable.Range(1, 9)
            let x = item.X1 + (item.X2 - item.X1) * a / 10
            let y = item.Y1 + (item.Y2 - item.Y1) * b / 10
            orderby Math.Abs(a - 5) + Math.Abs(b - 5), Math.Abs(b - 5), a, b
            select (x, y);
        foreach (var (x, y) in points)
            if (!nearer.Any(n => n.Contains(x, y))) return (x, y);
        return null;
    }
}

/// <summary>The clear heights between the horizontal boards of one column of the front.</summary>
/// <param name="X1">Left side of the column: the inner face of a side or divider.</param>
/// <param name="X2">Right side of the column.</param>
/// <param name="Levels">From the bottom: the lower and upper face of each horizontal board that spans the column.</param>
public sealed record Column(decimal X1, decimal X2, ValueList<(decimal Low, decimal High)> Levels)
{
    /// <summary>The free heights between the boards, from the bottom.</summary>
    public IEnumerable<decimal> ClearHeights => Levels.Zip(Levels.Skip(1), (a, b) => b.Low - a.High);
}

public static class CabinetViews
{
    /// <summary>The cabinet seen from one side, with the parts for which include is true, and the legs.</summary>
    public static CabinetView Of(
        IReadOnlyList<Part> parts, IEnumerable<FittingShape> fittings, ViewFrom from, Func<Part, bool>? include = null)
    {
        var items = parts.Where(include ?? (_ => true))
            .Select(p => Item(p.Bounds, from, p.Id, null, p.Door))
            .Concat(fittings.Where(f => f.Kind == HardwareKind.Leg).SelectMany(f => f.Cylinders)
                .Select(c => Item(BoundsOf(c), from, null, HardwareKind.Leg, null)))
            .OrderBy(i => i.Near).ThenBy(i => i.Part?.Value)
            .ToList();
        if (items.Count == 0) return new CabinetView(from, 0m, 0m, 0m, 0m, ValueList<ViewItem>.Empty);
        return new CabinetView(from, items.Min(i => i.X1), items.Min(i => i.Y1), items.Max(i => i.X2), items.Max(i => i.Y2),
            new ValueList<ViewItem>(items));
    }

    /// <summary>
    /// The columns between the sides and dividers, seen from the front, with the tops, bottoms and shelves that span them.
    /// </summary>
    public static IReadOnlyList<Column> Columns(IReadOnlyList<Part> parts)
    {
        var faces = parts.Where(p => p.Kind is PartKind.Side or PartKind.Divider)
            .Select(p => p.Bounds).OrderBy(b => b.Min.X).ToList();
        var boards = parts.Where(p => p.Kind is PartKind.TopBottom or PartKind.Shelf).Select(p => p.Bounds).ToList();
        var columns = new List<Column>();
        for (var i = 0; i + 1 < faces.Count; i++)
        {
            var (x1, x2) = (faces[i].Max.X, faces[i + 1].Min.X);
            if (x2 <= x1) continue;
            var middle = (x1 + x2) / 2;
            var levels = boards.Where(b => b.Min.X < middle && b.Max.X > middle)
                .Select(b => (b.Min.Z, b.Max.Z)).Distinct().OrderBy(l => l.Item1).ToList();
            columns.Add(new Column(x1, x2, new ValueList<(decimal, decimal)>(levels)));
        }

        return columns;
    }

    private static ViewItem Item(Box b, ViewFrom from, PartId? part, HardwareKind? fitting, DoorInfo? door) => from switch
    {
        ViewFrom.Front => new(part, fitting, b.Min.X, b.Min.Z, b.Max.X, b.Max.Z, -b.Min.Y, door),
        ViewFrom.Right => new(part, fitting, b.Min.Y, b.Min.Z, b.Max.Y, b.Max.Z, b.Max.X, door),
        _ => new(part, fitting, b.Min.X, b.Min.Y, b.Max.X, b.Max.Y, b.Max.Z, door),
    };

    private static Box BoundsOf(Cylinder c)
    {
        var r = c.Diameter / 2;
        Point3 Corner(int sign, decimal along) => new(
            c.Axis == Axis.X ? along : c.From.X + sign * r,
            c.Axis == Axis.Y ? along : c.From.Y + sign * r,
            c.Axis == Axis.Z ? along : c.From.Z + sign * r);
        var start = OperationGeometry.At(c.From, c.Axis);
        return new Box(Corner(-1, start), Corner(1, start + c.Length));
    }
}
