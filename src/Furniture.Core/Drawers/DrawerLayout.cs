using Furniture.Core.Cabinets;
using Furniture.Core.Doors;
using Furniture.Core.Parts;
using Furniture.Core.Sections;

namespace Furniture.Core.Drawers;

/// <param name="Set">The drawers it belongs to.</param>
/// <param name="Index">Its place in the set, from the bottom.</param>
/// <param name="Number">Its number in the cabinet, from 1.</param>
/// <param name="Front">The front, or null for an inner drawer.</param>
/// <param name="Outside">The box without the front, from outside.</param>
/// <param name="Opening">The section it is in.</param>
public sealed record PlacedDrawer(DrawerSet Set, int Index, int Number, Box? Front, Box Outside, Area Opening)
{
    /// <summary>The box is as long as the slide.</summary>
    public decimal SlideLength => Outside.Max.Y - Outside.Min.Y;

    public PartSlot Slot(PartRole role) => new(role, Index, Set.Section);
}

/// <summary>What a part knows about the drawer it belongs to.</summary>
public sealed record DrawerInfo(int Number, DrawerFront Front);

/// <summary>The sizes and positions of all drawers.</summary>
public static class DrawerLayout
{
    /// <exception cref="CabinetCommandException">The drawers do not fit.</exception>
    public static IReadOnlyList<PlacedDrawer> For(CabinetParameters p, WorkshopStandards s)
    {
        if (p.Drawers.Count == 0) return [];

        var (d, t) = (s.Drawers, s.Board.Thickness);
        var result = new List<PlacedDrawer>();
        foreach (var (section, area) in SectionLayout.For(p, s).Sections.Select(x => (x.Section.Id, x.Area)))
        {
            if (DrawerSet.Find(p.Drawers, section) is not { } set) continue;

            var (left, right) = (area.X, area.X + area.Width);
            var (low, high) = (area.Z, area.Z + area.Height);
            if (set.Front != DrawerFront.Inner)
            {
                var mount = set.Front == DrawerFront.Overlay ? DoorMount.Overlay : DoorMount.Inset;
                (left, right) = DoorLayout.Range(left, right, p.Width, mount, s);
                (low, high) = DoorLayout.Range(low, high, p.Height, mount, s);
            }

            // The front of the box: at the rear of the front, or set back.
            var y = set.Front switch { DrawerFront.Overlay => 0m, DrawerFront.Inset => t, _ => d.InnerSetback };
            var length = SlideLength(CabinetLayout.InnerDepth(p, s) - y, d);
            var width = DoorLayout.RoundDown(area.Width - 2 * d.SlideWidth, s);
            var frontWidth = DoorLayout.RoundDown(right - left, s);
            var x = area.X + d.SlideWidth;
            var z = low;
            foreach (var (height, i) in Heights(set, high - low, s).Select((h, i) => (h, i)))
            {
                // The box must be inside the opening, also if the front is larger.
                var bottom = Math.Max(z, area.Z) + d.Below;
                var top = bottom + DoorLayout.RoundDown(Math.Min(z + height, area.Z + area.Height) - d.Above - bottom, s);
                if (width <= 0m || top <= bottom || frontWidth <= 0m) throw DoesNotFit();

                result.Add(new PlacedDrawer(set, i, result.Count + 1,
                    set.Front == DrawerFront.Inner ? null
                        : new Box(new(left, y - t, z), new(left + frontWidth, y, z + height)),
                    new Box(new(x, y, bottom), new(x + width, y + length, top)), area));
                z += height + s.DoorGap;
            }
        }

        return result;
    }

    /// <summary>The longest slide that fits into a depth.</summary>
    private static decimal SlideLength(decimal depth, DrawerStandards d)
    {
        var room = Math.Min(depth - d.SlideFront - d.SlideBackGap, d.SlideMaxLength);
        return room < d.SlideMinLength ? throw DoesNotFit()
            : d.SlideMinLength + Math.Floor((room - d.SlideMinLength) / d.SlideLengthStep) * d.SlideLengthStep;
    }

    /// <summary>The automatic heights share what is left. The last one takes what does not divide evenly.</summary>
    private static List<decimal> Heights(DrawerSet set, decimal total, WorkshopStandards s)
    {
        var left = DoorLayout.RoundDown(total - (set.Count - 1) * s.DoorGap, s) - set.Heights.Sum(h => h ?? 0m);
        var automatic = set.Heights.Count == 0 ? set.Count : set.Heights.Count(h => h is null);
        var share = DoorLayout.RoundDown(left / automatic, s);
        if (share <= 0m) throw DoesNotFit();

        var last = set.Heights.Count == 0 ? set.Count - 1 : set.Heights.ToList().FindLastIndex(h => h is null);
        return Enumerable.Range(0, set.Count).Select(i => (set.Heights.Count == 0 ? null : set.Heights[i])
            ?? (i == last ? left - share * (automatic - 1) : share)).ToList();
    }

    private static CabinetCommandException DoesNotFit() => new(CabinetError.DrawersDoNotFit);
}
