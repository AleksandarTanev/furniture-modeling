using System.Security.Cryptography;
using System.Text;
using Furniture.Core.Cabinets;
using Furniture.Core.Parts;
using Furniture.Core.Sections;

namespace Furniture.Core.Joints;

/// <summary>A panel that ends at the large face of another board.</summary>
/// <param name="Panel">The panel that ends here.</param>
/// <param name="End">Which end of its length.</param>
/// <param name="Board">The board whose face it touches.</param>
/// <param name="BoardFace">Which face.</param>
/// <param name="From">Start of the contact along the depth of the cabinet.</param>
/// <param name="To">End of the contact along the depth of the cabinet.</param>
/// <param name="Type">What is used. Can differ from the standard if that is not possible here.</param>
/// <param name="HasOpposite">Another panel is on the other side of the board, at the same place.</param>
public sealed record Connection(
    Part Panel, PartFace End, Part Board, PartFace BoardFace, decimal From, decimal To, JointType Type, bool HasOpposite);

public enum JointWarningKind
{
    /// <summary>The screw cannot be reached, because a panel is on the other side. Dowels are used instead.</summary>
    DowelsInsteadOfScrews,

    /// <summary>These screws must be driven in before the panel on the other side is put on.</summary>
    ScrewFirst,
}

public sealed record JointWarning(JointWarningKind Kind, Connection Connection);

/// <summary>Finds where panels meet, and drills matching holes into both.</summary>
public static class JointBuilder
{
    /// <summary>Adds the holes of all joints to the parts.</summary>
    /// <exception cref="CabinetCommandException">A joint does not fit.</exception>
    public static IReadOnlyList<Part> Attach(
        IReadOnlyList<Part> parts, IReadOnlySet<PartId> looseShelves, JointStandards s)
    {
        if (s is { TopBottom: JointType.None, Shelf: JointType.None, Divider: JointType.None }) return parts;

        var holes = parts.ToDictionary(p => p.Id, _ => new List<(Hole Hole, int Joint)>());
        var joint = 0;
        foreach (var connection in FindConnections(parts, looseShelves, s))
            Drill(connection, s, holes, ref joint);

        foreach (var part in parts) Check(part, holes[part.Id]);
        return parts.Select(p => holes[p.Id].Count == 0
            ? p : p with { JointHoles = new(holes[p.Id].Select(h => h.Hole)) }).ToList();
    }

    public static IReadOnlyList<JointWarning> FindWarnings(
        IReadOnlyList<Part> parts, IReadOnlySet<PartId> looseShelves, JointStandards s)
    {
        var connections = FindConnections(parts, looseShelves, s);
        return connections
            .Where(c => c.HasOpposite && TypeFor(c.Panel, s) == JointType.Confirmat)
            .Select(c => new JointWarning(
                c.Type == JointType.Confirmat ? JointWarningKind.ScrewFirst : JointWarningKind.DowelsInsteadOfScrews, c))
            .ToList();
    }

    public static IReadOnlyList<Connection> FindConnections(
        IReadOnlyList<Part> parts, IReadOnlySet<PartId> looseShelves, JointStandards s)
    {
        var candidates = parts.Where(p => !looseShelves.Contains(p.Id)
            && p.Kind is PartKind.Side or PartKind.TopBottom or PartKind.Shelf or PartKind.Divider).ToList();
        var found = new List<(Part Panel, PartFace End, Part Board, PartFace Face, Box Contact)>();
        foreach (var panel in candidates.Where(p => p.Kind != PartKind.Side))
        {
            var axis = panel.Placement.LengthAxis;
            foreach (var end in new[] { PartFace.Start, PartFace.End })
            {
                var plane = OperationGeometry.At(end == PartFace.Start ? panel.Bounds.Min : panel.Bounds.Max, axis);
                foreach (var board in candidates)
                {
                    var frame = OperationGeometry.FrameOf(board, PartFace.Low);
                    if (board.Id == panel.Id || frame.Normal != axis) continue;

                    var face = end == PartFace.Start ? PartFace.High : PartFace.Low;
                    var surface = OperationGeometry.At(face == PartFace.High ? board.Bounds.Max : board.Bounds.Min, axis);
                    if (surface != plane || Contact(panel.Bounds, board.Bounds, axis) is not { } contact) continue;

                    found.Add((panel, end, board, face, contact));
                }
            }
        }

        return found.Select(c =>
        {
            var type = TypeFor(c.Panel, s);
            var opposite = found.Any(o => o.Board.Id == c.Board.Id && o.Face != c.Face && TypeFor(o.Panel, s) != JointType.None
                && Contact(c.Contact, o.Contact, c.Panel.Placement.LengthAxis) is not null);

            // Only one of two opposite panels can be screwed through the board. The other gets dowels.
            var used = type == JointType.Confirmat && opposite && c.Face == PartFace.Low ? JointType.Dowel : type;
            return new Connection(c.Panel, c.End, c.Board, c.Face,
                OperationGeometry.At(c.Contact.Min, Axis.Y), OperationGeometry.At(c.Contact.Max, Axis.Y), used, opposite);
        }).Where(c => c.Type != JointType.None).ToList();
    }

    /// <summary>Where joints are along a contact, measured in the cabinet.</summary>
    public static IReadOnlyList<decimal> Positions(Connection c, JointStandards s)
    {
        var positions = Spread(c, s);
        if (!c.HasOpposite || c.BoardFace != PartFace.Low) return positions;

        // Two panels on both sides of a board would drill into each other, so every joint of one of them is moved: the
        // last one to the front and the others to the back, so that all of them stay on the board.
        return positions.Select((y, i) =>
            i > 0 && i == positions.Count - 1 ? y - s.OppositeShift : y + s.OppositeShift).ToList();
    }

    private static List<decimal> Spread(Connection c, JointStandards s)
    {
        var (first, last) = (c.From + s.Front, c.To - s.Back);
        if (first > last) return [Math.Round((c.From + c.To) / 2, 1)];
        if (first == last) return [first];

        var count = (int)Math.Ceiling((last - first) / s.MaxSpacing);
        return Enumerable.Range(0, count + 1).Select(i => i == count ? last : Math.Round(first + i * (last - first) / count, 1)).ToList();
    }

    private static JointType TypeFor(Part panel, JointStandards s) => panel.Kind switch
    {
        PartKind.TopBottom => s.TopBottom,
        PartKind.Shelf => s.Shelf,
        PartKind.Divider => s.Divider,
        _ => JointType.None,
    };

    private static void Drill(
        Connection c, JointStandards s, Dictionary<PartId, List<(Hole, int)>> holes, ref int joint)
    {
        var positions = Positions(c, s);
        for (var i = 0; i < positions.Count; i++)
        {
            var y = positions[i];
            joint++;
            switch (c.Type)
            {
                case JointType.Dowel:
                    Dowel(y, joint);
                    break;
                case JointType.Confirmat:
                    Face(y, s.ConfirmatFaceDiameter, null, joint, HolePurpose.Screw);
                    Edge(y, s.ConfirmatEdgeDiameter, s.ConfirmatEdgeDepth, joint, HolePurpose.Screw);
                    break;
                default:
                    Face(y, s.CamBoltDiameter, s.CamBoltDepth, joint, HolePurpose.Cam);
                    Edge(y, s.CamEdgeDiameter, s.CamDistance, joint, HolePurpose.Cam);
                    Cam(y, joint);
                    break;
            }
        }

        if (c.Type != JointType.CamAndDowel) return;

        // Next to the first and the last cam, on the side towards the middle.
        Dowel(positions[0] + s.CamDowelOffset, ++joint);
        Dowel(positions[^1] - s.CamDowelOffset, ++joint);

        void Dowel(decimal y, int number)
        {
            Face(y, s.DowelDiameter, s.DowelFaceDepth, number, HolePurpose.Dowel);
            Edge(y, s.DowelDiameter, s.DowelEdgeDepth, number, HolePurpose.Dowel);
        }

        void Face(decimal y, decimal diameter, decimal? depth, int number, HolePurpose purpose) =>
            Add(c.Board, c.BoardFace, y, diameter, depth, number, PointAt(c, y), purpose);

        void Edge(decimal y, decimal diameter, decimal depth, int number, HolePurpose purpose) =>
            Add(c.Panel, c.End, y, diameter, depth, number, PointAt(c, y), purpose);

        void Cam(decimal y, int number) =>
            Add(c.Panel, CamFace(c.Panel), y, s.CamDiameter, s.CamDepth, number, CamPoint(c, y, s), HolePurpose.Cam);

        void Add(Part part, PartFace face, decimal y, decimal diameter, decimal? depth, int number, Point3 point, HolePurpose purpose)
        {
            var f = OperationGeometry.FrameOf(part, face);
            var id = new OperationId(new Guid(SHA256.HashData(Encoding.UTF8.GetBytes(
                $"{c.Panel.Id.Value}|{c.Board.Id.Value}|{c.End}|{part.Id.Value}|{face}|{y}|{diameter}")).AsSpan(0, 16)));
            holes[part.Id].Add((new Hole(id, face,
                new Measure(OperationGeometry.At(point, f.U) - OperationGeometry.At(part.Bounds.Min, f.U)),
                new Measure(OperationGeometry.At(point, f.V) - OperationGeometry.At(part.Bounds.Min, f.V)),
                diameter, depth) { Purpose = purpose }, number));
        }
    }

    /// <summary>The face that is seen least: below the bottom and shelves, above the top, right of a divider.</summary>
    internal static PartFace CamFace(Part panel) =>
        panel.Slot.Role is PartRole.Bottom or PartRole.Shelf ? PartFace.Low : PartFace.High;

    /// <summary>The center of the end of the panel. All holes of a joint are calculated from this point, so they line up.</summary>
    internal static Point3 PointAt(Connection c, decimal y)
    {
        var b = c.Panel.Bounds;
        var axis = c.Panel.Placement.LengthAxis;
        var middle = new Point3(Middle(b.Min.X, b.Max.X), y, Middle(b.Min.Z, b.Max.Z));
        return OperationGeometry.With(middle, axis, OperationGeometry.At(c.End == PartFace.Start ? b.Min : b.Max, axis));
    }

    /// <summary>The middle of the cam, in the middle of the thickness of the panel.</summary>
    internal static Point3 CamPoint(Connection c, decimal y, JointStandards s)
    {
        var axis = c.Panel.Placement.LengthAxis;
        var point = PointAt(c, y);
        return OperationGeometry.With(point, axis,
            OperationGeometry.At(point, axis) + (c.End == PartFace.Start ? s.CamDistance : -s.CamDistance));
    }

    private static void Check(Part part, List<(Hole Hole, int Joint)> holes)
    {
        foreach (var (hole, _) in holes)
            if (OperationGeometry.Check(part, hole) is not null)
                throw new CabinetCommandException(CabinetError.JointDoesNotFit);

        // Holes of different joints must not meet. Those of one joint may: the hole in the end reaches the cam.
        var index = new BoxIndex();
        foreach (var (hole, joint) in holes)
        {
            var box = OperationGeometry.BoundsOf(OperationGeometry.Place(part, hole));
            if (index.Overlaps(box, joint)) throw new CabinetCommandException(CabinetError.JointDoesNotFit);
            index.Add(box, joint);
        }
    }

    /// <summary>Half of a thickness with two decimals can have three. Both holes use the same rounded value.</summary>
    private static decimal Middle(decimal min, decimal max) => Math.Round((min + max) / 2, 2);

    /// <summary>The common part of two boxes across an axis, or null if they do not share an area.</summary>
    private static Box? Contact(Box a, Box b, Axis axis)
    {
        var (min, max) = (a.Min, a.Max);
        foreach (var other in new[] { Axis.X, Axis.Y, Axis.Z }.Where(x => x != axis))
        {
            var low = Math.Max(OperationGeometry.At(a.Min, other), OperationGeometry.At(b.Min, other));
            var high = Math.Min(OperationGeometry.At(a.Max, other), OperationGeometry.At(b.Max, other));
            if (low >= high) return null;
            (min, max) = (OperationGeometry.With(min, other, low), OperationGeometry.With(max, other, high));
        }

        return new Box(min, max);
    }
}
