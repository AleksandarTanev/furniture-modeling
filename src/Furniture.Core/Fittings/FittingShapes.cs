using Furniture.Core.Cabinets;
using Furniture.Core.Doors;
using Furniture.Core.Drawers;
using Furniture.Core.Joints;
using Furniture.Core.Parts;
using Furniture.Core.Sections;

namespace Furniture.Core.Fittings;

/// <summary>A cylinder along an axis of the cabinet.</summary>
/// <param name="From">The center of the end with the smaller coordinate.</param>
public readonly record struct Cylinder(Point3 From, Axis Axis, decimal Length, decimal Diameter)
{
    public Point3 To => OperationGeometry.With(From, Axis, OperationGeometry.At(From, Axis) + Length);
}

/// <summary>A simple shape of one fitting, for display, and where the model of a manufacturer goes.</summary>
/// <param name="Kind">What it is.</param>
/// <param name="Parts">The parts it is in.</param>
/// <param name="Cylinders">What it consists of.</param>
/// <param name="Frames">Where a model of the fitting is drawn: one for most fittings, two for a pair of slides.</param>
public sealed record FittingShape(HardwareKind Kind, ValueList<PartId> Parts, ValueList<Cylinder> Cylinders, ValueList<FittingFrame> Frames);

public static partial class FittingBuilder
{
    /// <summary>Where the fittings are. Their sizes are those of their holes.</summary>
    public static IReadOnlyList<FittingShape> Shapes(IReadOnlyList<Part> parts, CabinetParameters p, WorkshopStandards s)
    {
        var shapes = new List<FittingShape>();
        foreach (var c in JointBuilder.FindConnections(parts, CabinetBuilder.LooseShelves(p, s), s.Joints))
            AddJoints(shapes, c, s.Joints);
        if (s.Fittings.Pins != PinMode.None) AddPinShapes(shapes, parts, p, s);

        // A hinge is shown by what is in its holes.
        foreach (var hinge in HingeBuilder.Find(parts, p, s).Where(h => h.Board is not null))
        {
            var holes = HingeBuilder.HolesOf(hinge, s.Hinges).ToList();

            // The cup: from the inner face of the door into it, with X towards the board that the plate is on.
            var cup = OperationGeometry.Place(holes[0].Part, holes[0].Hole);
            var board = hinge.Board!.Bounds;
            var toBoard = new Direction(Axis.X, (board.Min.X + board.Max.X) / 2 > cup.Start.X);
            shapes.Add(new(hinge.Kind, new([hinge.Door.Id, hinge.Board!.Id]),
                new(holes.Select(x => Filling(x.Part, x.Hole))),
                new([FittingFrame.Turned(cup.Start, toBoard, new Direction(cup.Axis, cup.IsPositive))])));
        }

        if (s.Drawers.Type != SlideType.None || s.Drawers.Corners != BoxCorners.None)
        {
            var bySlot = parts.ToDictionary(x => x.Slot);
            foreach (var drawer in DrawerLayout.For(p, s))
            {
                if (s.Drawers.Type != SlideType.None) AddDrawer(shapes, drawer, parts, bySlot, s);
                if (s.Drawers.Corners == BoxCorners.None) continue;

                // Into the side and into the end, along the width of the cabinet.
                var j = s.Joints;
                foreach (var (at, side, _, end, endFace) in DrawerBuilder.Corners(drawer, bySlot, s))
                {
                    var inward = endFace == PartFace.Start;
                    var low = at.X - (inward ? j.DowelFaceDepth : j.DowelEdgeDepth);
                    shapes.Add(new(HardwareKind.Dowel, new([side.Id, end.Id]),
                        new([new Cylinder(at with { X = low }, Axis.X, j.DowelFaceDepth + j.DowelEdgeDepth, j.DowelDiameter)]),
                        new([FittingFrame.Along(at with { X = low }, Direction.PlusX)])));
                }
            }
        }

        var bottom = parts.First(x => x.Slot.Role == PartRole.Bottom);
        foreach (var (x, y) in Legs(p, s))
            shapes.Add(new(HardwareKind.Leg, new([bottom.Id]),
                new([new Cylinder(new(x, y, -s.Fittings.BaseHeight), Axis.Z, s.Fittings.BaseHeight, s.Fittings.LegDiameter)]),
                new([new FittingFrame(new(x, y, -s.Fittings.BaseHeight), Direction.PlusX, Direction.PlusY, Direction.PlusZ)])));
        return shapes;
    }

    /// <summary>A pair of slides is drawn as two bars between box and boards.</summary>
    private static void AddDrawer(List<FittingShape> shapes, PlacedDrawer drawer, IReadOnlyList<Part> parts,
        Dictionary<PartSlot, Part> bySlot, WorkshopStandards s)
    {
        var (d, box) = (s.Drawers, drawer.Outside);
        var z = DrawerBuilder.SlideZ(drawer, s);
        var y = box.Min.Y + d.SlideFront;
        PartId Of(PartRole role) => bySlot[drawer.Slot(role)].Id;

        // Without room for slides there is nothing to draw.
        if (d.SlideWidth > 0m)
            shapes.Add(new(HardwareKind.Slides, new([Of(PartRole.DrawerLeft), Of(PartRole.DrawerRight)]), new(
            [
                new Cylinder(new(box.Min.X - d.SlideWidth / 2, y, z), Axis.Y, drawer.SlideLength, d.SlideWidth),
                new Cylinder(new(box.Max.X + d.SlideWidth / 2, y, z), Axis.Y, drawer.SlideLength, d.SlideWidth),
            ]), new(
            [
                // The front end, in the middle of the slide. X away from the box, so the right one is mirrored.
                new FittingFrame(new(box.Min.X - d.SlideWidth / 2, y, z), new(Axis.X, false), Direction.PlusZ, Direction.PlusY),
                new FittingFrame(new(box.Max.X + d.SlideWidth / 2, y, z), Direction.PlusX, Direction.PlusZ, Direction.PlusY),
            ])));

        foreach (var at in DrawerBuilder.FrontScrews(drawer, s))
            shapes.Add(new(HardwareKind.FrontScrew, new([Of(PartRole.DrawerFront), Of(PartRole.DrawerBoxFront)]), new(
            [
                new Cylinder(at, Axis.Y, s.DrawerBoard.Thickness, d.FrontScrewDiameter),
                new Cylinder(at with { Y = at.Y - d.FrontPilotDepth }, Axis.Y, d.FrontPilotDepth, d.FrontPilotDiameter),
            ]),

            // The head is on the inner face of the box front; the screw goes to the front.
            new([FittingFrame.Along(at with { Y = at.Y + s.DrawerBoard.Thickness }, new(Axis.Y, false))])));
    }

    private static Cylinder Filling(Part part, Hole hole)
    {
        var placed = OperationGeometry.Place(part, hole);
        var low = OperationGeometry.At(placed.Start, placed.Axis) - (placed.IsPositive ? 0m : placed.Depth);
        return new Cylinder(OperationGeometry.With(placed.Start, placed.Axis, low), placed.Axis, placed.Depth, placed.Diameter);
    }

    private static void AddJoints(List<FittingShape> shapes, Connection c, JointStandards s)
    {
        // The direction into the panel.
        var axis = c.Panel.Placement.LengthAxis;
        var into = new Direction(axis, c.End == PartFace.Start);
        var positions = JointBuilder.Positions(c, s);
        foreach (var y in positions)
        {
            switch (c.Type)
            {
                case JointType.Dowel:
                    Dowel(y);
                    break;
                case JointType.Confirmat:
                    // The head is on the outer face of the board.
                    Add(HardwareKind.Confirmat, FittingFrame.Along(At(y, -c.Board.Material.Thickness), into),
                        Along(y, -c.Board.Material.Thickness, 0m, s.ConfirmatFaceDiameter),
                        Along(y, 0m, s.ConfirmatEdgeDepth, s.ConfirmatEdgeDiameter));
                    break;
                default:
                    var center = JointBuilder.CamPoint(c, y, s);
                    var frame = OperationGeometry.FrameOf(c.Panel, PartFace.Low);
                    var start = JointBuilder.CamFace(c.Panel) == PartFace.Low
                        ? OperationGeometry.At(c.Panel.Bounds.Min, frame.Normal)
                        : OperationGeometry.At(c.Panel.Bounds.Max, frame.Normal) - s.CamDepth;
                    // The center of the cam on the face of the panel, Z into the panel, X towards the board.
                    var low = JointBuilder.CamFace(c.Panel) == PartFace.Low;
                    var surface = low ? OperationGeometry.At(c.Panel.Bounds.Min, frame.Normal) : OperationGeometry.At(c.Panel.Bounds.Max, frame.Normal);
                    Add(HardwareKind.Cam,
                        FittingFrame.Turned(OperationGeometry.With(center, frame.Normal, surface), into.Reverse(), new Direction(frame.Normal, low)),
                        Along(y, -s.CamBoltDepth, s.CamDistance, s.CamBoltDiameter),
                        new Cylinder(OperationGeometry.With(center, frame.Normal, start), frame.Normal, s.CamDepth, s.CamDiameter));
                    break;
            }
        }

        if (c.Type != JointType.CamAndDowel) return;

        Dowel(positions[0] + s.CamDowelOffset);
        Dowel(positions[^1] - s.CamDowelOffset);

        // From the end in the board, into the panel.
        void Dowel(decimal y) =>
            Add(HardwareKind.Dowel, FittingFrame.Along(At(y, -s.DowelFaceDepth), into),
                Along(y, -s.DowelFaceDepth, s.DowelEdgeDepth, s.DowelDiameter));

        void Add(HardwareKind kind, FittingFrame frame, params Cylinder[] cylinders) =>
            shapes.Add(new(kind, new([c.Panel.Id, c.Board.Id]), new(cylinders), new([frame])));

        // A distance from the end of the panel, negative in the other board.
        Point3 At(decimal y, decimal distance)
        {
            var point = JointBuilder.PointAt(c, y);
            return OperationGeometry.With(point, axis, OperationGeometry.At(point, axis) + (into.Positive ? distance : -distance));
        }

        // From and to: distance from the end of the panel, negative in the other board.
        Cylinder Along(decimal y, decimal from, decimal to, decimal diameter)
        {
            var point = JointBuilder.PointAt(c, y);
            var low = OperationGeometry.At(point, axis) + (into.Positive ? from : -to);
            return new Cylinder(OperationGeometry.With(point, axis, low), axis, to - from, diameter);
        }
    }

    /// <summary>The four pins that a shelf rests on. They stick out as far as they are in the board.</summary>
    private static void AddPinShapes(
        List<FittingShape> shapes, IReadOnlyList<Part> parts, CabinetParameters p, WorkshopStandards s)
    {
        var f = s.Fittings;
        foreach (var place in LooseShelves(parts, p, s))
        {
            if (RestHeight(place, s) is not { } z) continue;

            foreach (var (board, face) in Boards(parts, place, z))
            {
                var (front, back) = PinRows(board, face, p, s);
                var surface = face == PartFace.High ? board.Bounds.Max.X : board.Bounds.Min.X;
                // The center on the face of the board, Z into the board.
                foreach (var y in new[] { front, back })
                    shapes.Add(new(HardwareKind.ShelfPin, new([board.Id, place.Shelf.Id]),
                        new([new Cylinder(new(surface - f.PinDepth, y, z), Axis.X, 2 * f.PinDepth, f.PinDiameter)]),
                        new([FittingFrame.Along(new(surface, y, z), new Direction(Axis.X, face != PartFace.High))])));
            }
        }
    }
}
