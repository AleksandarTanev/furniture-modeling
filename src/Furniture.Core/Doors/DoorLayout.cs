using Furniture.Core.Cabinets;
using Furniture.Core.Parts;
using Furniture.Core.Sections;

namespace Furniture.Core.Doors;

/// <param name="Set">The doors it belongs to.</param>
/// <param name="Index">Its place in the set, from the left.</param>
/// <param name="Number">Its number in the cabinet, from 1.</param>
public sealed record PlacedDoor(DoorSet Set, int Index, int Number, Point3 Origin, PanelSize Size)
{
    public PartSlot Slot => new(PartRole.Door, Index, Set.Section);
}

/// <summary>What a door knows about itself, besides being a panel.</summary>
public sealed record DoorInfo(int Number, DoorMount Mount, DoorSide Hinges);

/// <summary>The sizes and positions of all doors.</summary>
public static class DoorLayout
{
    /// <summary>Sizes are not checked here: they can be negative.</summary>
    public static IReadOnlyList<PlacedDoor> For(CabinetParameters p, WorkshopStandards s)
    {
        if (p.Doors.Count == 0) return [];

        var sections = SectionLayout.For(p, s).Sections;
        var t = s.Board.Thickness;
        var result = new List<PlacedDoor>();

        // The whole front first, then the sections in the order of the tree.
        foreach (var (section, area) in sections.Select(x => ((SectionId?)x.Section.Id, x.Area))
            .Prepend((null, new Area(t, t, p.Width - 2 * t, p.Height - 2 * t))))
        {
            if (DoorSet.Find(p.Doors, section) is not { } set) continue;

            var (left, right) = Range(area.X, area.X + area.Width, p.Width, set.Mount, s);
            var (low, high) = Range(area.Z, area.Z + area.Height, p.Height, set.Mount, s);
            var width = RoundDown((right - left - (set.Count - 1) * s.DoorGap) / set.Count, s);

            // The height of the whole front is as exact as the cabinet.
            var height = set is { Section: null, Mount: DoorMount.Overlay } ? high - low : RoundDown(high - low, s);
            for (var i = 0; i < set.Count; i++)
                result.Add(new PlacedDoor(set, i, result.Count + 1,
                    new(left + i * (width + s.DoorGap), set.Mount == DoorMount.Overlay ? -t : 0m, low), new(height, width)));
        }

        return result;
    }

    /// <summary>Where the hinges are. Doors in the middle of three or more open to the right of their left edge.</summary>
    public static DoorSide HingesOf(PlacedDoor door) =>
        door.Set.Count == 1 ? door.Set.Hinges
        : door.Index == door.Set.Count - 1 ? DoorSide.Right : DoorSide.Left;

    /// <summary>From where to where the doors of an opening go, in one direction.</summary>
    internal static (decimal Low, decimal High) Range(decimal low, decimal high, decimal body, DoorMount mount, WorkshopStandards s)
    {
        if (mount == DoorMount.Inset) return (low + s.Hinges.InsetGap, high - s.Hinges.InsetGap);

        // At the outside, up to the margin. At an inner board, up to its middle, less half of the gap to the next door.
        var t = s.Board.Thickness;
        var half = t / 2 - s.DoorGap / 2;
        return (low == t ? s.DoorMargin : Math.Ceiling((low - half) * 100) / 100,
            high == body - t ? body - s.DoorMargin : Math.Floor((high + half) * 100) / 100);
    }

    internal static decimal RoundDown(decimal value, WorkshopStandards s) => Math.Floor(value / s.SizeStep) * s.SizeStep;
}
