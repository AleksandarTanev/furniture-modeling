using Furniture.Core.Cabinets;
using Furniture.Core.Fittings;
using Furniture.Core.Parts;
using Furniture.Core.Sections;

namespace Furniture.Core.Drawers;

/// <summary>One panel of a drawer, before it becomes a part.</summary>
public sealed record DrawerPanel(
    PartRole Role, PartKind Kind, PanelSize Size, Material Material, EdgeBanding Banding, Placement Placement);

/// <summary>The panels of drawers, their grooves and holes, and their slides.</summary>
public static class DrawerBuilder
{
    /// <summary>The front is between nothing, and the box front and box back are between the sides of the box.</summary>
    public static IEnumerable<DrawerPanel> Panels(PlacedDrawer drawer, WorkshopStandards s)
    {
        var (d, t, b) = (s.Drawers, s.DrawerBoard.Thickness, drawer.Outside);
        if (drawer.Front is { } f)
            yield return new(PartRole.DrawerFront, PartKind.DrawerFront, new(f.Max.Z - f.Min.Z, f.Max.X - f.Min.X), s.Board,
                EdgeBanding.All(s.Band), new(f.Min, Axis.Z, Axis.X));

        var top = new EdgeBanding(Back: s.Band);
        var (width, length, height) = (b.Max.X - b.Min.X, b.Max.Y - b.Min.Y, b.Max.Z - b.Min.Z);
        foreach (var (role, x) in new[] { (PartRole.DrawerLeft, b.Min.X), (PartRole.DrawerRight, b.Max.X - t) })
            yield return new(role, PartKind.DrawerSide, new(length, height), s.DrawerBoard, top,
                new(b.Min with { X = x }, Axis.Y, Axis.Z));
        foreach (var (role, y) in new[] { (PartRole.DrawerBoxFront, b.Min.Y), (PartRole.DrawerBoxBack, b.Max.Y - t) })
            yield return new(role, PartKind.DrawerEnd, new(width - 2 * t, height), s.DrawerBoard, top,
                new(new(b.Min.X + t, y, b.Min.Z), Axis.X, Axis.Z));

        // In grooves on all four sides.
        var edge = t - d.GrooveDepth + d.BottomClearance;
        yield return new(PartRole.DrawerBottom, PartKind.DrawerBottom, new(width - 2 * edge, length - 2 * edge), s.DrawerBottom,
            EdgeBanding.None, new(new(b.Min.X + edge, b.Min.Y + edge, b.Min.Z + d.GrooveDistance), Axis.X, Axis.Y));
    }

    /// <exception cref="CabinetCommandException">A groove or hole does not fit.</exception>
    public static IReadOnlyList<Part> Attach(IReadOnlyList<Part> parts, CabinetParameters p, WorkshopStandards s)
    {
        var drawers = DrawerLayout.For(p, s);
        if (drawers.Count == 0) return parts;

        var added = parts.ToDictionary(x => x.Id, _ => new List<Operation>());
        var bySlot = parts.ToDictionary(x => x.Slot);
        foreach (var drawer in drawers)
        {
            foreach (var (role, face) in new[]
            {
                (PartRole.DrawerLeft, PartFace.High), (PartRole.DrawerRight, PartFace.Low),
                (PartRole.DrawerBoxFront, PartFace.High), (PartRole.DrawerBoxBack, PartFace.Low),
            })
            {
                var part = bySlot[drawer.Slot(role)];
                added[part.Id].Add(new Groove(FittingBuilder.IdOf(part, "bottom"), face, true, new Measure(s.Drawers.GrooveDistance),
                    s.DrawerBottom.Thickness + s.Drawers.GrooveExtra, s.Drawers.GrooveDepth));
            }

            if (s.Drawers.Corners == BoxCorners.Dowels)
                foreach (var (part, hole) in CornerHoles(drawer, bySlot, s)) added[part.Id].Add(hole);

            if (s.Drawers.Type == SlideType.None) continue;
            foreach (var (part, hole) in SlideHoles(drawer, parts, bySlot, s).Concat(FrontHoles(drawer, bySlot, s)))
                added[part.Id].Add(hole);
        }

        foreach (var part in parts.Where(x => added[x.Id].Count > 0)) Check(part, added[part.Id]);
        return parts.Select(x => added[x.Id].Count == 0 ? x : x with { Calculated = new(x.Calculated.Concat(added[x.Id])) }).ToList();
    }

    /// <summary>Both sides of the slide, in the boards and in the box. All have the same height.</summary>
    private static IEnumerable<(Part Part, Hole Hole)> SlideHoles(
        PlacedDrawer drawer, IReadOnlyList<Part> parts, Dictionary<PartSlot, Part> bySlot, WorkshopStandards s)
    {
        var (d, box) = (s.Drawers, drawer.Outside);
        var z = SlideZ(drawer, s);
        var start = box.Min.Y + d.SlideFront;
        foreach (var left in new[] { true, false })
        {
            var side = bySlot[drawer.Slot(left ? PartRole.DrawerLeft : PartRole.DrawerRight)];
            foreach (var y in Line(d.SlideBoxFirstHole))
                yield return (side, HoleAt(side, left ? PartFace.Low : PartFace.High, new(0m, y, z)));

            var board = BoardOf(drawer, left, parts) ?? throw new CabinetCommandException(CabinetError.DrawersDoNotFit);
            foreach (var y in Line(d.SlideFirstHole))
                yield return (board, HoleAt(board, left ? PartFace.High : PartFace.Low, new(0m, y, z)));
        }

        IEnumerable<decimal> Line(decimal first)
        {
            for (var y = first; y + d.SlideHoleDiameter / 2 <= drawer.SlideLength; y += d.SlideHoleSpacing) yield return start + y;
        }

        Hole HoleAt(Part part, PartFace face, Point3 at) =>
            Drill(part, face, at, d.SlideHoleDiameter, d.SlideHoleDepth, HolePurpose.Slide);
    }

    /// <summary>The heights of the dowels of a corner: spread evenly, at most the largest distance apart.</summary>
    public static IReadOnlyList<decimal> CornerHeights(PlacedDrawer drawer, DrawerStandards d)
    {
        var (low, high) = (drawer.Outside.Min.Z + d.CornerDowelEnd, drawer.Outside.Max.Z - d.CornerDowelEnd);
        if (low >= high) return [Math.Round((drawer.Outside.Min.Z + drawer.Outside.Max.Z) / 2, 2)];

        var spaces = (int)Math.Ceiling((high - low) / d.CornerDowelMaxSpacing);
        return Enumerable.Range(0, spaces + 1).Select(i => i == spaces ? high : Math.Round(low + i * (high - low) / spaces, 2)).ToList();
    }

    /// <summary>Each corner: the center of the dowel at the joint, the side, its inner face, the end and its face.</summary>
    public static IEnumerable<(Point3 At, Part Side, PartFace SideFace, Part End, PartFace EndFace)> Corners(
        PlacedDrawer drawer, Dictionary<PartSlot, Part> bySlot, WorkshopStandards s)
    {
        var t = s.DrawerBoard.Thickness;
        foreach (var (role, y) in new[] { (PartRole.DrawerBoxFront, drawer.Outside.Min.Y + t / 2), (PartRole.DrawerBoxBack, drawer.Outside.Max.Y - t / 2) })
        {
            var end = bySlot[drawer.Slot(role)];
            foreach (var z in CornerHeights(drawer, s.Drawers))
            {
                yield return (new(drawer.Outside.Min.X + t, Math.Round(y, 2), z), bySlot[drawer.Slot(PartRole.DrawerLeft)], PartFace.High, end, PartFace.Start);
                yield return (new(drawer.Outside.Max.X - t, Math.Round(y, 2), z), bySlot[drawer.Slot(PartRole.DrawerRight)], PartFace.Low, end, PartFace.End);
            }
        }
    }

    private static IEnumerable<(Part Part, Hole Hole)> CornerHoles(
        PlacedDrawer drawer, Dictionary<PartSlot, Part> bySlot, WorkshopStandards s)
    {
        var j = s.Joints;
        foreach (var (at, side, sideFace, end, endFace) in Corners(drawer, bySlot, s))
        {
            yield return (side, Drill(side, sideFace, at, j.DowelDiameter, j.DowelFaceDepth, HolePurpose.Dowel));
            yield return (end, Drill(end, endFace, at, j.DowelDiameter, j.DowelEdgeDepth, HolePurpose.Dowel));
        }
    }

    /// <summary>Two screws through the box front into the front.</summary>
    private static IEnumerable<(Part Part, Hole Hole)> FrontHoles(
        PlacedDrawer drawer, Dictionary<PartSlot, Part> bySlot, WorkshopStandards s)
    {
        if (drawer.Front is null) yield break;

        var d = s.Drawers;
        var (front, inside) = (bySlot[drawer.Slot(PartRole.DrawerFront)], bySlot[drawer.Slot(PartRole.DrawerBoxFront)]);
        foreach (var at in FrontScrews(drawer, s))
        {
            yield return (inside, Drill(inside, PartFace.Low, at, d.FrontScrewDiameter, null, HolePurpose.Screw));
            yield return (front, Drill(front, PartFace.High, at, d.FrontPilotDiameter, d.FrontPilotDepth, HolePurpose.Screw));
        }
    }

    /// <summary>Where the screws go from the box front into the front.</summary>
    public static IEnumerable<Point3> FrontScrews(PlacedDrawer drawer, WorkshopStandards s)
    {
        var (box, t) = (drawer.Outside, s.DrawerBoard.Thickness);
        var z = Math.Round((box.Min.Z + box.Max.Z) / 2, 2);
        return drawer.Front is null ? []
            : [new(box.Min.X + t + s.Drawers.FrontScrewDistance, box.Min.Y, z), new(box.Max.X - t - s.Drawers.FrontScrewDistance, box.Min.Y, z)];
    }

    /// <summary>The height of the middle of the slides.</summary>
    public static decimal SlideZ(PlacedDrawer drawer, WorkshopStandards s) => drawer.Outside.Min.Z + s.Drawers.SlideHeight;

    /// <summary>The side or divider that a slide is on.</summary>
    public static Part? BoardOf(PlacedDrawer drawer, bool left, IReadOnlyList<Part> parts)
    {
        var plane = left ? drawer.Opening.X : drawer.Opening.X + drawer.Opening.Width;
        return parts.FirstOrDefault(x => x.Kind is PartKind.Side or PartKind.Divider
            && (left ? x.Bounds.Max.X : x.Bounds.Min.X) == plane
            && x.Bounds.Min.Z <= drawer.Opening.Z && x.Bounds.Max.Z >= drawer.Opening.Z + drawer.Opening.Height);
    }

    private static Hole Drill(Part part, PartFace face, Point3 at, decimal diameter, decimal? depth, HolePurpose purpose)
    {
        var f = OperationGeometry.FrameOf(part, face);
        var (u, v) = (OperationGeometry.At(at, f.U) - OperationGeometry.At(part.Bounds.Min, f.U),
            OperationGeometry.At(at, f.V) - OperationGeometry.At(part.Bounds.Min, f.V));
        return new Hole(FittingBuilder.IdOf(part, $"{purpose}|{face}|{u}|{v}"), face, new Measure(u), new Measure(v), diameter, depth)
        {
            Purpose = purpose,
        };
    }

    private static void Check(Part part, List<Operation> added)
    {
        // What was there before may touch itself: the hole of a cam joint reaches the cam.
        var index = new BoxIndex();
        foreach (var operation in part.JointHoles.Cast<Operation>().Concat(part.Calculated))
            index.Add(FittingBuilder.BoundsOf(part, operation), 0);

        var number = 0;
        foreach (var operation in added)
        {
            if (OperationGeometry.Check(part, operation) is not null) throw new CabinetCommandException(CabinetError.DrawersDoNotFit);

            var box = FittingBuilder.BoundsOf(part, operation);
            if (index.Overlaps(box, ++number)) throw new CabinetCommandException(CabinetError.DrawersDoNotFit);
            index.Add(box, number);
        }
    }
}
