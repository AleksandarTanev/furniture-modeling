using Furniture.Core.Cabinets;
using Furniture.Core.Fittings;
using Furniture.Core.Parts;
using Furniture.Core.Sections;

namespace Furniture.Core.Doors;

/// <summary>One hinge, between a door and the board it hangs on.</summary>
/// <param name="Door">The door.</param>
/// <param name="Board">The side or divider, or null if there is none to hang the door on.</param>
/// <param name="Face">The face of the board that the plate is on.</param>
/// <param name="Z">The height of its center. Cup and plate are both calculated from it, so they always line up.</param>
/// <param name="Kind">Which hinge is needed.</param>
public sealed record PlacedHinge(Part Door, Part? Board, PartFace Face, decimal Z, HardwareKind Kind)
{
    /// <summary>How far it was moved up, away from a shelf pin. Negative: down.</summary>
    public decimal Moved { get; init; }

    /// <summary>The surface that the plate is on.</summary>
    public decimal Plane => Face == PartFace.High ? Board!.Bounds.Max.X : Board!.Bounds.Min.X;
}

/// <summary>Finds where hinges are, and drills doors and boards.</summary>
public static class HingeBuilder
{
    /// <exception cref="CabinetCommandException">A hinge does not fit.</exception>
    public static IReadOnlyList<Part> Attach(IReadOnlyList<Part> parts, CabinetParameters p, WorkshopStandards s)
    {
        if (s.Hinges.Type == HingeType.None) return parts;

        var added = parts.ToDictionary(p => p.Id, _ => new List<Operation>());
        var index = parts.ToDictionary(p => p.Id, p =>
        {
            var boxes = new BoxIndex();
            foreach (var hole in p.JointHoles) boxes.Add(OperationGeometry.BoundsOf(OperationGeometry.Place(p, hole)), 0);
            return boxes;
        });
        var number = 0;
        foreach (var hinge in Find(parts, p, s).Where(h => h.Board is not null))
        {
            foreach (var (part, hole) in HolesOf(hinge, s.Hinges))
            {
                if (OperationGeometry.Check(part, hole) is not null) throw new CabinetCommandException(CabinetError.HingesDoNotFit);

                var box = OperationGeometry.BoundsOf(OperationGeometry.Place(part, hole));
                if (index[part.Id].Overlaps(box, ++number)) throw new CabinetCommandException(CabinetError.HingesDoNotFit);

                index[part.Id].Add(box, number);
                added[part.Id].Add(hole);
            }
        }

        return parts.Select(p => added[p.Id].Count == 0 ? p : p with { Calculated = new(p.Calculated.Concat(added[p.Id])) }).ToList();
    }

    public static IReadOnlyList<PlacedHinge> Find(IReadOnlyList<Part> parts, CabinetParameters p, WorkshopStandards s)
    {
        if (s.Hinges.Type == HingeType.None) return [];

        var result = new List<PlacedHinge>();
        foreach (var door in parts.Where(p => p.Door is not null))
            foreach (var z in Heights(door, s.Hinges)) result.Add(Place(door, z, parts, s));

        // Two plates on both sides of a divider would meet, so one of them is moved, like joints: the uppermost down and
        // the others up.
        for (var i = 0; i < result.Count; i++)
        {
            var hinge = result[i];
            if (hinge is not { Board: { } board, Face: PartFace.Low } || !result.Any(o =>
                o.Board?.Id == board.Id && o.Face == PartFace.High && Math.Abs(o.Z - hinge.Z) < s.Hinges.PlateSpacing + s.Hinges.PlateDiameter
                && PlateHoles(o, s.Hinges).Any(a => PlateHoles(hinge, s.Hinges).Any(b => Meet(a, b, s.Hinges)))))
                continue;

            var isLast = i == result.Count - 1 || result[i + 1].Door.Id != hinge.Door.Id;
            result[i] = hinge with { Z = hinge.Z + (isLast ? -s.Joints.OppositeShift : s.Joints.OppositeShift) };
        }

        // A shelf rests on its pins, so a plate may not take the place of one: the hinge moves instead.
        var pins = FittingBuilder.RestingPins(parts, p, s);
        for (var i = 0; i < result.Count; i++)
            if (result[i].Board is not null && Away(result[i], pins, s) is { } moved) result[i] = moved;

        return result;

        static bool Meet((decimal Y, decimal Z) a, (decimal Y, decimal Z) b, HingeStandards h) =>
            Math.Abs(a.Y - b.Y) < h.PlateDiameter && Math.Abs(a.Z - b.Z) < h.PlateDiameter;
    }

    /// <summary>The nearest place, up to the clearance of a hinge, where the plate does not meet a resting pin.</summary>
    private static PlacedHinge? Away(PlacedHinge hinge, IReadOnlyList<(PartId Board, PartFace Face, decimal Y, decimal Z)> pins, WorkshopStandards s)
    {
        var h = s.Hinges;
        var mine = pins.Where(x => x.Board == hinge.Board!.Id && x.Face == hinge.Face).ToList();
        bool Free(decimal z) => !PlateHoles(hinge with { Z = z }, h).Any(a => mine.Any(b =>
            Math.Abs(a.Y - b.Y) < (h.PlateDiameter + s.Fittings.PinDiameter) / 2
            && Math.Abs(a.Z - b.Z) < (h.PlateDiameter + s.Fittings.PinDiameter) / 2));
        if (mine.Count == 0 || Free(hinge.Z)) return null;

        var door = hinge.Door.Bounds;
        for (var step = 1m; step <= h.Clearance; step++)
            foreach (var z in new[] { hinge.Z + step, hinge.Z - step })
                if (Free(z) && z - Half(h.ScrewSpacing) - Half(h.CupDiameter) >= door.Min.Z - door.Min.Z + door.Min.Z
                    && z > door.Min.Z && z < door.Max.Z)
                    return hinge with { Z = z, Moved = z - hinge.Z };
        return null;
    }

    /// <summary>Everything that the hinge needs in its door and in its board.</summary>
    public static IEnumerable<(Part Part, Hole Hole)> HolesOf(PlacedHinge hinge, HingeStandards h)
    {
        var door = hinge.Door;
        var (x, into) = CupCenter(hinge, h);
        yield return InDoor(x, hinge.Z, h.CupDiameter, h.CupDepth);
        foreach (var z in new[] { hinge.Z - Half(h.ScrewSpacing), hinge.Z + Half(h.ScrewSpacing) })
            yield return InDoor(x + into * h.ScrewOffset, z, h.ScrewDiameter, h.ScrewDepth);

        var board = hinge.Board!;
        foreach (var (y, z) in PlateHoles(hinge, h))
            yield return (board, new Hole(FittingBuilder.IdOf(board, $"plate|{hinge.Face}|{y}|{z}"), hinge.Face,
                new Measure(z - board.Bounds.Min.Z), new Measure(y - board.Bounds.Min.Y), h.PlateDiameter, h.PlateDepth)
            {
                Purpose = HolePurpose.Hinge,
            });

        (Part, Hole) InDoor(decimal holeX, decimal z, decimal diameter, decimal depth) =>
            (door, new Hole(FittingBuilder.IdOf(door, $"hinge|{holeX}|{z}"), PartFace.High,
                new Measure(z - door.Bounds.Min.Z), new Measure(holeX - door.Bounds.Min.X), diameter, depth)
            {
                Purpose = HolePurpose.Hinge,
            });
    }

    /// <summary>Doors without a board to hang on, and shelves in the way of a hinge.</summary>
    public static IEnumerable<FittingNotice> FindNotices(IReadOnlyList<Part> parts, CabinetParameters p, WorkshopStandards s)
    {
        var found = Find(parts, p, s);
        foreach (var door in found.Where(h => h.Board is null).Select(h => h.Door).DistinctBy(d => d.Id))
            yield return new FittingNotice(FittingNoticeKind.HingeWithoutBoard, door);

        foreach (var hinge in found.Where(h => h.Moved != 0m))
            yield return new FittingNotice(FittingNoticeKind.HingeMoved, hinge.Door, hinge.Moved);

        var reported = new HashSet<(PartId, PartId)>();
        foreach (var hinge in found.Where(h => h.Board is not null))
            foreach (var shelf in parts.Where(p => p.Kind is PartKind.Shelf or PartKind.DrawerSide))
            {
                var b = shelf.Bounds;
                var beside = hinge.Face == PartFace.High ? b.Min.X - hinge.Plane : hinge.Plane - b.Max.X;
                var room = shelf.Kind == PartKind.Shelf ? s.ShelfWidthClearance : s.Drawers.SlideWidth + s.SizeStep;
                if (beside >= 0m && beside <= room
                    && b.Min.Z < hinge.Z + s.Hinges.Clearance && b.Max.Z > hinge.Z - s.Hinges.Clearance
                    && reported.Add((hinge.Door.Id, shelf.Id)))
                    yield return new FittingNotice(FittingNoticeKind.HingeMeetsShelf, hinge.Door) { Other = shelf };
            }
    }

    /// <summary>Half of a size with two decimals can have three. Positions have two.</summary>
    private static decimal Half(decimal size) => Math.Round(size / 2, 2);

    private static (decimal X, int Into) CupCenter(PlacedHinge hinge, HingeStandards h)
    {
        var distance = h.CupDistance + Half(h.CupDiameter);
        return hinge.Door.Door!.Hinges == DoorSide.Left
            ? (hinge.Door.Bounds.Min.X + distance, 1) : (hinge.Door.Bounds.Max.X - distance, -1);
    }

    private static IEnumerable<(decimal Y, decimal Z)> PlateHoles(PlacedHinge hinge, HingeStandards h)
    {
        var y = h.PlateFront + (hinge.Door.Door!.Mount == DoorMount.Inset ? hinge.Door.Material.Thickness : 0m);
        return [(y, hinge.Z - Half(h.PlateSpacing)), (y, hinge.Z + Half(h.PlateSpacing))];
    }

    private static PlacedHinge Place(Part door, decimal z, IReadOnlyList<Part> parts, WorkshopStandards s)
    {
        var (info, h) = (door.Door!, s.Hinges);
        var left = info.Hinges == DoorSide.Left;
        var face = left ? PartFace.High : PartFace.Low;
        foreach (var board in parts.Where(p => p.Kind is PartKind.Side or PartKind.Divider))
        {
            // Both holes of the plate must be on the board.
            var b = board.Bounds;
            if (z - h.PlateSpacing / 2 < b.Min.Z || z + h.PlateSpacing / 2 > b.Max.Z) continue;

            // How far the door reaches over the board. Negative: how far it is beside it.
            var over = left ? b.Max.X - door.Bounds.Min.X : door.Bounds.Max.X - b.Min.X;
            var fits = info.Mount == DoorMount.Overlay
                ? over > 0m && over <= board.Material.Thickness
                : over <= 0m && -over <= h.InsetGap + s.SizeStep;
            if (fits)
                return new PlacedHinge(door, board, face, z, info.Mount == DoorMount.Inset ? HardwareKind.HingeInset
                    : board.Kind == PartKind.Side ? HardwareKind.HingeFull : HardwareKind.HingeHalf);
        }

        return new PlacedHinge(door, null, face, z, HardwareKind.HingeFull);
    }

    /// <summary>At least two hinges. In a short door they are at a quarter of its height from the ends.</summary>
    private static IEnumerable<decimal> Heights(Part door, HingeStandards h)
    {
        var length = door.Size.Length;
        var end = length - 2 * h.End >= h.End ? h.End : Math.Round(length / 4, 1);
        var span = length - 2 * end;
        var spaces = Math.Max(1, (int)Math.Ceiling(span / h.MaxSpacing));
        return Enumerable.Range(0, spaces + 1)
            .Select(i => door.Bounds.Min.Z + (i == spaces ? length - end : end + Math.Round(i * span / spaces, 1)));
    }
}
