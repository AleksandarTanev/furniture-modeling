using System.Security.Cryptography;
using System.Text;
using Furniture.Core.Cabinets;
using Furniture.Core.Doors;
using Furniture.Core.Drawers;
using Furniture.Core.Joints;
using Furniture.Core.Parts;
using Furniture.Core.Sections;

namespace Furniture.Core.Fittings;

public enum FittingNoticeKind
{
    /// <summary>With full rows, the shelf sits higher or lower than it is drawn.</summary>
    ShelfMoves,

    /// <summary>There is no hole that the shelf could rest on.</summary>
    NoPinHole,

    /// <summary>There is no side or divider behind the edge of the door where its hinges should be.</summary>
    HingeWithoutBoard,

    /// <summary>A shelf is so close to a hinge of the door that it may be in the way.</summary>
    HingeMeetsShelf,

    /// <summary>A hinge was moved, so that its plate is not where a shelf rests on its pin.</summary>
    HingeMoved,
}

/// <param name="Kind">What to tell the user.</param>
/// <param name="Part">The shelf.</param>
/// <param name="Difference">How much higher it sits than it is drawn. Negative: lower.</param>
public sealed record FittingNotice(FittingNoticeKind Kind, Part Part, decimal Difference = 0m)
{
    /// <summary>The shelf that is in the way.</summary>
    public Part? Other { get; init; }
}

/// <summary>Something to buy. Not a part that is cut.</summary>
public sealed record HardwareItem(HardwareKind Kind, int Quantity, decimal? Length = null);

public enum HardwareKind
{
    Dowel,
    Confirmat,
    Cam,
    ShelfPin,
    Leg,

    /// <summary>For a door that covers a side.</summary>
    HingeFull,

    /// <summary>For a door that covers half of a divider.</summary>
    HingeHalf,

    /// <summary>For an inset door.</summary>
    HingeInset,

    /// <summary>A pair of slides, with a length.</summary>
    Slides,

    /// <summary>Holds the front of a drawer.</summary>
    FrontScrew,
}

/// <summary>Grooves for the back and holes for shelf pins, and the list of hardware.</summary>
public static partial class FittingBuilder
{
    /// <summary>One row of holes in the face of a board.</summary>
    private sealed record Pin(Part Board, PartFace Face, decimal Y, decimal Z, bool IsMain);

    /// <exception cref="CabinetCommandException">The fittings do not fit.</exception>
    public static IReadOnlyList<Part> Attach(IReadOnlyList<Part> parts, CabinetParameters p, WorkshopStandards s)
    {
        var f = s.Fittings;
        if (f is { Back: BackType.Overlay, Pins: PinMode.None }) return parts;

        var added = parts.ToDictionary(x => x.Id, _ => new List<Operation>());
        if (f.Back != BackType.Overlay) AddGrooves(parts, s, added);
        if (f.Pins != PinMode.None) AddPins(parts, p, s, added);
        return parts.Select(x => added[x.Id].Count == 0 ? x : x with { Calculated = new(x.Calculated.Concat(added[x.Id])) }).ToList();
    }

    public static IReadOnlyList<FittingNotice> FindNotices(IReadOnlyList<Part> parts, CabinetParameters p, WorkshopStandards s)
    {
        var notices = HingeBuilder.FindNotices(parts, p, s).ToList();
        if (s.Fittings.Pins != PinMode.Row) return notices;

        foreach (var place in LooseShelves(parts, p, s))
        {
            if (RestHeight(place, s) is not { } rests)
            {
                notices.Add(new FittingNotice(FittingNoticeKind.NoPinHole, place.Shelf));
                continue;
            }

            var wanted = place.Shelf.Bounds.Min.Z - s.Fittings.PinOffset;
            var difference = rests - wanted;
            if (difference != 0m) notices.Add(new FittingNotice(FittingNoticeKind.ShelfMoves, place.Shelf, difference));
        }

        return notices;
    }

    public static IReadOnlyList<HardwareItem> Hardware(IReadOnlyList<Part> parts, CabinetParameters p, WorkshopStandards s)
    {
        var loose = CabinetBuilder.LooseShelves(p, s);
        var count = Enum.GetValues<HardwareKind>().ToDictionary(k => k, _ => 0);
        foreach (var connection in JointBuilder.FindConnections(parts, loose, s.Joints))
        {
            var joints = JointBuilder.Positions(connection, s.Joints).Count;
            count[connection.Type switch
            {
                JointType.Dowel => HardwareKind.Dowel,
                JointType.Confirmat => HardwareKind.Confirmat,
                _ => HardwareKind.Cam,
            }] += joints;
            if (connection.Type == JointType.CamAndDowel) count[HardwareKind.Dowel] += 2;
        }

        if (s.Fittings.Pins != PinMode.None) count[HardwareKind.ShelfPin] = 4 * loose.Count;
        foreach (var hinge in HingeBuilder.Find(parts, p, s).Where(h => h.Board is not null)) count[hinge.Kind]++;
        count[HardwareKind.Leg] = Legs(p, s).Count;
        var all = DrawerLayout.For(p, s);
        if (s.Drawers.Corners == BoxCorners.Dowels)
            count[HardwareKind.Dowel] += all.Sum(d => 4 * DrawerBuilder.CornerHeights(d, s.Drawers).Count);
        var drawers = s.Drawers.Type == SlideType.None ? [] : all;
        count[HardwareKind.FrontScrew] = drawers.Sum(d => DrawerBuilder.FrontScrews(d, s).Count());
        return count.Where(c => c.Value > 0).Select(c => new HardwareItem(c.Key, c.Value))
            .Concat(drawers.GroupBy(d => d.SlideLength).OrderBy(g => g.Key)
                .Select(g => new HardwareItem(HardwareKind.Slides, g.Count(), g.Key))).ToList();
    }

    /// <summary>The centers of the legs, seen from above: distance from the left and from the front of the body.</summary>
    public static IReadOnlyList<(decimal X, decimal Y)> Legs(CabinetParameters p, WorkshopStandards s)
    {
        var f = s.Fittings;
        if (f.Base is not (BaseType.Legs or BaseType.LegsAndPlinth)) return [];

        // The plinth is in front of the legs.
        var front = f.Base == BaseType.LegsAndPlinth
            ? Math.Max(f.LegInset, f.PlinthSetback + s.Board.Thickness + f.LegDiameter / 2) : f.LegInset;
        var depths = Line(p.Depth, front, f).ToList();
        return Line(p.Width, f.LegInset, f).SelectMany(x => depths.Select(y => (x, y))).ToList();

        static IEnumerable<decimal> Line(decimal size, decimal start, FittingStandards f)
        {
            var span = size - start - f.LegInset;
            if (span <= 0m) return [start > f.LegInset ? Math.Max(Math.Round(size / 2, 1), start) : Math.Round(size / 2, 1)];

            var spaces = (int)Math.Ceiling(span / f.LegMaxSpacing);
            return Enumerable.Range(0, spaces + 1).Select(i => Math.Round(start + i * span / spaces, 1));
        }
    }

    private static void AddGrooves(IReadOnlyList<Part> parts, WorkshopStandards s, Dictionary<PartId, List<Operation>> added)
    {
        var f = s.Fittings;
        var (distance, width) = f.Back == BackType.Rebate ? (0m, s.BackPanel.Thickness) : (f.BackGrooveDistance, f.BackGrooveWidth);
        foreach (var part in parts.Where(x => x.Kind is PartKind.Side or PartKind.TopBottom))
        {
            var face = part.Slot.Role is PartRole.LeftSide or PartRole.Bottom ? PartFace.High : PartFace.Low;
            var floor = part.Kind == PartKind.Side && f.Base == BaseType.SidesToFloor ? f.BaseHeight : 0m;
            var groove = new Groove(IdOf(part, "back"), face, true, new Measure(distance, true), width, f.BackDepth, floor);
            if (OperationGeometry.Check(part, groove) is not null) throw new CabinetCommandException(CabinetError.BackDoesNotFit);

            var box = OperationGeometry.Place(part, groove);
            if (part.JointHoles.Concat(part.Calculated.OfType<Hole>()).Any(h => OperationGeometry.BoundsOf(OperationGeometry.Place(part, h)).Overlaps(box)))
                throw new CabinetCommandException(CabinetError.BackDoesNotFit);
            added[part.Id].Add(groove);
        }
    }

    /// <summary>A loose shelf, the boards at its left and right, and the opening it can be moved in.</summary>
    private sealed record Place(Part Shelf, Area Area, decimal Low, decimal High);

    private static IEnumerable<Place> LooseShelves(IReadOnlyList<Part> parts, CabinetParameters p, WorkshopStandards s)
    {
        var layout = SectionLayout.For(p, s);
        foreach (var section in layout.Sections)
        {
            if (section.Section is not Split { Direction: SplitDirection.Rows } split) continue;

            var boards = split.Separators.Select(x => layout.Separators.First(y => y.Separator.Id == x.Id)).ToList();
            for (var i = 0; i < boards.Count; i++)
            {
                if (boards[i].IsFixed) continue;

                // The shelf can be moved up and down until the next fixed board.
                var below = boards.Take(i).LastOrDefault(b => b.IsFixed);
                var above = boards.Skip(i + 1).FirstOrDefault(b => b.IsFixed);
                yield return new Place(
                    parts.First(x => x.Id == boards[i].Separator.Id), section.Area,
                    below is null ? section.Area.Z : below.Area.Z + below.Area.Height,
                    above is null ? section.Area.Z + section.Area.Height : above.Area.Z);
            }
        }
    }

    private static IEnumerable<decimal> GridHeights(Place place, WorkshopStandards s)
    {
        var f = s.Fittings;
        var first = f.PinRowStart + Math.Ceiling((place.Low + f.PinEndDistance - f.PinRowStart) / f.PinSpacing) * f.PinSpacing;
        for (var z = first; z <= place.High - f.PinEndDistance; z += f.PinSpacing) yield return z;
    }

    /// <summary>The height of the pins that a shelf rests on, or null if there is no hole for them.</summary>
    private static decimal? RestHeight(Place place, WorkshopStandards s)
    {
        var wanted = place.Shelf.Bounds.Min.Z - s.Fittings.PinOffset;
        if (s.Fittings.Pins != PinMode.Row) return wanted;

        var heights = GridHeights(place, s).ToList();
        return heights.Count == 0 ? null : heights.MinBy(z => Math.Abs(z - wanted));
    }

    private static void AddPins(
        IReadOnlyList<Part> parts, CabinetParameters p, WorkshopStandards s, Dictionary<PartId, List<Operation>> added)
    {
        var f = s.Fittings;
        var pins = new List<Pin>();
        foreach (var place in LooseShelves(parts, p, s))
        {
            var wanted = place.Shelf.Bounds.Min.Z - f.PinOffset;
            var rests = RestHeight(place, s);
            var heights = f.Pins == PinMode.Row
                ? GridHeights(place, s).Select(z => (Z: z, IsMain: z == rests))
                : Enumerable.Range(-(int)f.PinExtra, 2 * (int)f.PinExtra + 1)
                    .Select(i => (Z: wanted + i * f.PinSpacing, IsMain: i == 0))
                    .Where(h => h.IsMain || (h.Z >= place.Low + f.PinEndDistance && h.Z <= place.High - f.PinEndDistance));
            foreach (var (z, isMain) in heights.ToList())
            {
                foreach (var (board, face) in Boards(parts, place, z))
                {
                    var (front, back) = PinRows(board, face, p, s);
                    if (front >= back) throw new CabinetCommandException(CabinetError.PinsDoNotFit);

                    pins.Add(new Pin(board, face, front, z, isMain));
                    pins.Add(new Pin(board, face, back, z, isMain));
                }
            }
        }

        // The holes that shelves rest on come first. An additional hole that would meet something else is left out.
        var taken = parts.ToDictionary(x => x.Id, x =>
        {
            var index = new BoxIndex();
            foreach (var operation in x.JointHoles.Cast<Operation>().Concat(x.Calculated).Concat(added[x.Id])) index.Add(BoundsOf(x, operation), 0);
            return index;
        });
        var number = 0;
        foreach (var pin in pins.OrderByDescending(x => x.IsMain).DistinctBy(x => (x.Board.Id, x.Face, x.Y, x.Z)))
        {
            var hole = new Hole(IdOf(pin.Board, PinName(pin.Face, pin.Y, pin.Z)), pin.Face,
                new Measure(pin.Z - pin.Board.Bounds.Min.Z), new Measure(pin.Y - pin.Board.Bounds.Min.Y), f.PinDiameter, f.PinDepth)
            {
                Purpose = HolePurpose.ShelfPin,
            };
            var fits = OperationGeometry.Check(pin.Board, hole) is null;
            var box = BoundsOf(pin.Board, hole);
            number++;
            if (fits && !taken[pin.Board.Id].Overlaps(box, number))
            {
                taken[pin.Board.Id].Add(box, number);
                added[pin.Board.Id].Add(hole);
            }
            else if (pin.IsMain || !fits)
            {
                throw new CabinetCommandException(CabinetError.PinsDoNotFit);
            }
        }
    }

    private static IEnumerable<(Part Board, PartFace Face)> Boards(IReadOnlyList<Part> parts, Place place, decimal z)
    {
        foreach (var board in parts.Where(x => x.Kind is PartKind.Side or PartKind.Divider))
        {
            var b = board.Bounds;
            if (b.Min.Z > z || b.Max.Z < z) continue;
            if (b.Max.X == place.Area.X) yield return (board, PartFace.High);
            if (b.Min.X == place.Area.X + place.Area.Width) yield return (board, PartFace.Low);
        }
    }

    /// <summary>The holes that shelves rest on, before anything else is drilled.</summary>
    public static IReadOnlyList<(PartId Board, PartFace Face, decimal Y, decimal Z)> RestingPins(
        IReadOnlyList<Part> parts, CabinetParameters p, WorkshopStandards s)
    {
        if (s.Fittings.Pins == PinMode.None) return [];

        var result = new List<(PartId, PartFace, decimal, decimal)>();
        foreach (var place in LooseShelves(parts, p, s))
        {
            if (RestHeight(place, s) is not { } z) continue;
            foreach (var (board, face) in Boards(parts, place, z))
            {
                var (front, back) = PinRows(board, face, p, s);
                result.Add((board.Id, face, front, z));
                result.Add((board.Id, face, back, z));
            }
        }

        return result;
    }

    /// <summary>Both faces of a divider can have pins at the same place, so one face is moved like its joints.</summary>
    private static (decimal Front, decimal Back) PinRows(Part board, PartFace face, CabinetParameters p, WorkshopStandards s)
    {
        var shift = board.Kind == PartKind.Divider && face == PartFace.Low ? s.Joints.OppositeShift : 0m;
        return (s.Fittings.PinFront + shift, CabinetLayout.InnerDepth(p, s) - s.Fittings.PinBack - shift);
    }

    private static string PinName(PartFace face, decimal y, decimal z) => $"pin|{face}|{y}|{z}";

    internal static Box BoundsOf(Part part, Operation operation) => operation switch
    {
        Hole h => OperationGeometry.BoundsOf(OperationGeometry.Place(part, h)),
        Groove g => OperationGeometry.Place(part, g),
        _ => throw new ArgumentOutOfRangeException(nameof(operation)),
    };

    internal static OperationId IdOf(Part part, string what) => new(new Guid(
        SHA256.HashData(Encoding.UTF8.GetBytes($"{part.Id.Value}|{what}")).AsSpan(0, 16)));
}
