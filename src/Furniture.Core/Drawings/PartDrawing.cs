using System.Globalization;
using Furniture.Core.Cabinets;
using Furniture.Core.Parts;
using Furniture.Core.Sections;

namespace Furniture.Core.Drawings;

/// <summary>An edge of a view on the page.</summary>
public enum ViewEdge
{
    Left,
    Right,
    Bottom,
    Top,
}

/// <summary>Which side of the cabinet each edge of a view is at.</summary>
public readonly record struct ViewSides(CabinetSide Left, CabinetSide Right, CabinetSide Bottom, CabinetSide Top)
{
    public CabinetSide this[ViewEdge edge] => edge switch
    {
        ViewEdge.Left => Left,
        ViewEdge.Right => Right,
        ViewEdge.Bottom => Bottom,
        _ => Top,
    };
}

/// <summary>The bands on the edges of a view.</summary>
public sealed record ViewBands(EdgeBand? Left, EdgeBand? Right, EdgeBand? Bottom, EdgeBand? Top)
{
    public EdgeBand? this[ViewEdge edge] => edge switch
    {
        ViewEdge.Left => Left,
        ViewEdge.Right => Right,
        ViewEdge.Bottom => Bottom,
        _ => Top,
    };
}

/// <summary>Direction of the grain on the page.</summary>
public enum ViewGrain
{
    None,
    Horizontal,
    Vertical,
}

/// <summary>A hole drilled into the shown face.</summary>
/// <param name="X">Center, from the left edge of the view.</param>
/// <param name="Y">Center, from the bottom edge of the view.</param>
/// <param name="Depth">Null for a hole through the part.</param>
public sealed record DrawnHole(decimal X, decimal Y, decimal Diameter, decimal? Depth, HolePurpose Purpose);

/// <summary>A hole drilled into an edge. On the shown face it is hidden.</summary>
/// <param name="Edge">The edge of the view it is drilled into.</param>
/// <param name="Along">
/// Center along the edge: from the left edge of the view for the bottom and top edge, from the bottom for the others.
/// </param>
/// <param name="FromFace">Center, from the shown face.</param>
/// <param name="Depth">How deep it goes into the part. Null for a hole through the part.</param>
public sealed record DrawnEdgeHole(
    ViewEdge Edge, decimal Along, decimal FromFace, decimal Diameter, decimal? Depth, HolePurpose Purpose);

/// <summary>A groove or rebate in the shown face, as a rectangle of the view.</summary>
/// <param name="X">Left side, from the left edge of the view.</param>
/// <param name="Y">Lower side, from the bottom edge of the view.</param>
/// <param name="Width">Size along the page.</param>
/// <param name="Height">Size up the page.</param>
/// <param name="Horizontal">Runs across the page, else up the page.</param>
public sealed record DrawnGroove(
    decimal X, decimal Y, decimal Width, decimal Height, decimal Depth, bool Horizontal, bool IsRebate);

/// <summary>
/// A large face of a part, seen from outside the part. Up on the page is up in the cabinet; a face that looks up or down
/// has the back of the cabinet at the top of the page. Positions are measured from the left and bottom edge of the view.
/// </summary>
/// <param name="Face">The face that is shown.</param>
/// <param name="SeenFrom">Where the viewer stands.</param>
/// <param name="Width">Size along the page.</param>
/// <param name="Height">Size up the page.</param>
/// <param name="EdgeHoles">Holes in the edges. The first view of a drawing has them, the second does not.</param>
public sealed record FaceView(
    PartFace Face, CabinetSide SeenFrom, decimal Width, decimal Height, ViewSides Sides, ViewBands Bands, ViewGrain Grain,
    ValueList<DrawnHole> Holes, ValueList<DrawnGroove> Grooves, ValueList<DrawnEdgeHole> EdgeHoles);

/// <summary>
/// The drawing of parts that are cut and drilled alike. A row of the cut list has more than one drawing if its parts are
/// drilled differently, such as the left and right side.
/// </summary>
/// <param name="Row">The number of the row in the cut list.</param>
/// <param name="Variant">0 if the row has one drawing, else 1, 2, ... for its drawings.</param>
/// <param name="Parts">The permanent IDs of the parts, in the order of the cabinet.</param>
/// <param name="Views">One for each large face that is drilled or grooved, and at least one.</param>
public sealed record PartDrawing(
    int Row, int Variant, ValueList<PartId> Parts, PartKind Kind, string? Name, PanelSize Finished, PanelSize Cut,
    Material Material, EdgeBanding Banding, GrainDirection Grain, ValueList<FaceView> Views)
{
    public int Quantity => Parts.Count;

    /// <summary>Such as 3, or 3a and 3b.</summary>
    public string Label
    {
        get
        {
            var row = Row.ToString(CultureInfo.InvariantCulture);
            if (Variant == 0) return row;
            var letters = "";
            for (var v = Variant; v > 0; v = (v - 1) / 26) letters = (char)('a' + (v - 1) % 26) + letters;
            return row + letters;
        }
    }
}

/// <summary>Calculates the drawings of the parts. Everything is measured on the finished part, with its bands.</summary>
public static class PartDrawings
{
    public static IReadOnlyList<PartDrawing> From(IEnumerable<Part> parts, WorkshopStandards standards)
    {
        var drawings = new List<PartDrawing>();
        foreach (var (row, number) in PartList.Groups(parts).Select((g, i) => (g, i + 1)))
        {
            var cut = CutSizeCalculator.Calculate(row.Key.Size, row.Key.Banding, standards.PreMilling);
            var variants = row.GroupBy(ViewsOf).ToList();
            drawings.AddRange(variants.Select((v, i) => new PartDrawing(
                number, variants.Count == 1 ? 0 : i + 1, new ValueList<PartId>(v.Select(p => p.Id)),
                row.Key.Kind, row.Key.Name, row.Key.Size, cut, row.Key.Material, row.Key.Banding, row.Key.Grain, v.Key)));
        }

        return drawings;
    }

    /// <summary>
    /// The views of one part: the large faces that are drilled or grooved, the one with the larger coordinate first.
    /// A part without them shows that face alone.
    /// </summary>
    public static ValueList<FaceView> ViewsOf(Part part)
    {
        var drilled = part.AllOperations.Where(o => OperationGeometry.IsLarge(o.Face)).Select(o => o.Face).ToHashSet();
        var faces = new[] { PartFace.High, PartFace.Low }.Where(drilled.Contains).ToList();
        if (faces.Count == 0) faces.Add(PartFace.High);
        return new ValueList<FaceView>(faces.Select((f, i) => ViewOf(part, f, withEdges: i == 0)));
    }

    public static FaceView ViewOf(Part part, PartFace face, bool withEdges = true)
    {
        if (!OperationGeometry.IsLarge(face)) throw new ArgumentException("Only a large face can be shown.", nameof(face));
        var frame = OperationGeometry.FrameOf(part, face);

        // Seen from outside: right on the page is "up" × the outward normal.
        var (across, acrossUp, up) = frame.Normal switch
        {
            Axis.Z => (Axis.X, frame.IsHigh, Axis.Y),
            Axis.X => (Axis.Y, frame.IsHigh, Axis.Z),
            _ => (Axis.X, !frame.IsHigh, Axis.Z),
        };
        var bounds = part.Bounds;
        decimal X(Point3 p) => acrossUp ? At(p, across) - At(bounds.Min, across) : At(bounds.Max, across) - At(p, across);
        decimal Y(Point3 p) => At(p, up) - At(bounds.Min, up);
        decimal Size(Axis axis) => At(bounds.Max, axis) - At(bounds.Min, axis);

        var sides = new ViewSides(SideOf(across, !acrossUp), SideOf(across, acrossUp), SideOf(up, false), SideOf(up, true));
        EdgeBand? BandAt(CabinetSide side) =>
            Enum.GetValues<PartEdge>().Where(e => part.SideOf(e) == side).Select(e => part.Banding[e]).FirstOrDefault();
        var bands = new ViewBands(BandAt(sides.Left), BandAt(sides.Right), BandAt(sides.Bottom), BandAt(sides.Top));

        Axis? grainAxis = part.Grain switch
        {
            GrainDirection.AlongLength => part.Placement.LengthAxis,
            GrainDirection.AlongWidth => part.Placement.WidthAxis,
            _ => null,
        };
        var grain = grainAxis is null ? ViewGrain.None : grainAxis == across ? ViewGrain.Horizontal : ViewGrain.Vertical;

        var holes = part.AllOperations.OfType<Hole>().Where(h => h.Face == face)
            .Select(h => (Hole: h, Placed: OperationGeometry.Place(part, h)))
            .Select(h => new DrawnHole(X(h.Placed.Start), Y(h.Placed.Start), h.Hole.Diameter, h.Hole.Depth, h.Hole.Purpose))
            .OrderBy(h => h.Y).ThenBy(h => h.X).ThenBy(h => h.Diameter).ThenBy(h => h.Depth).ThenBy(h => h.Purpose);

        var grooves = part.AllOperations.OfType<Groove>().Where(g => g.Face == face).Select(g =>
        {
            var box = OperationGeometry.Place(part, g);
            var (x1, x2, y1, y2) = (X(box.Min), X(box.Max), Y(box.Min), Y(box.Max));
            var runs = g.AlongU ? frame.U : frame.V;
            return new DrawnGroove(Math.Min(x1, x2), Math.Min(y1, y2), Math.Abs(x2 - x1), Math.Abs(y2 - y1), g.Depth,
                runs == across, OperationGeometry.IsRebate(part, g));
        }).OrderBy(g => g.Y).ThenBy(g => g.X).ThenBy(g => g.Width).ThenBy(g => g.Height).ThenBy(g => g.Depth);

        var surface = frame.IsHigh ? At(bounds.Max, frame.Normal) : At(bounds.Min, frame.Normal);
        var edgeHoles = !withEdges ? [] : part.AllOperations.OfType<Hole>().Where(h => !OperationGeometry.IsLarge(h.Face))
            .Select(h =>
            {
                var placed = OperationGeometry.Place(part, h);
                var edge = Enum.GetValues<ViewEdge>().First(e => sides[e] == part.SideOf(h.Face));
                var along = edge is ViewEdge.Bottom or ViewEdge.Top ? X(placed.Start) : Y(placed.Start);
                return new DrawnEdgeHole(edge, along, Math.Abs(At(placed.Start, frame.Normal) - surface), h.Diameter,
                    h.Depth, h.Purpose);
            })
            .OrderBy(h => h.Edge).ThenBy(h => h.Along).ThenBy(h => h.FromFace).ThenBy(h => h.Diameter)
            .ThenBy(h => h.Depth).ThenBy(h => h.Purpose)
            .ToList();

        return new FaceView(face, part.SideOf(face), Size(across), Size(up), sides, bands, grain,
            new ValueList<DrawnHole>(holes), new ValueList<DrawnGroove>(grooves), new ValueList<DrawnEdgeHole>(edgeHoles));
    }

    private static decimal At(Point3 p, Axis axis) => OperationGeometry.At(p, axis);

    private static CabinetSide SideOf(Axis axis, bool high) => axis switch
    {
        Axis.X => high ? CabinetSide.Right : CabinetSide.Left,
        Axis.Y => high ? CabinetSide.Back : CabinetSide.Front,
        _ => high ? CabinetSide.Top : CabinetSide.Bottom,
    };
}
