using Furniture.Core.Cabinets;
using Furniture.Core.Fittings;
using Furniture.Core.Parts;

namespace Furniture.Core.Checks;

public enum WarningKind
{
    /// <summary>Two parts are at the same place. What is in a groove or rebate of the other does not count.</summary>
    PartsOverlap,

    /// <summary>The part cannot be cut from one sheet without its trim, with its grain along the sheet.</summary>
    LargerThanSheet,

    /// <summary>A hole or groove of the user meets another hole or groove of the part.</summary>
    OperationsMeet,
}

/// <param name="Kind">What is wrong.</param>
/// <param name="Part">The part.</param>
/// <param name="Other">The other part, if two are involved.</param>
/// <param name="Operation">The hole or groove of the user, if it is about one.</param>
public sealed record CabinetWarning(WarningKind Kind, Part Part, Part? Other = null, OperationId? Operation = null);

/// <summary>Finds what can be built but is probably a mistake. Nothing is refused.</summary>
public static class CabinetChecks
{
    public static IReadOnlyList<CabinetWarning> Find(IReadOnlyList<Part> parts, WorkshopStandards s)
    {
        var warnings = new List<CabinetWarning>();
        for (var i = 0; i < parts.Count; i++)
            for (var j = i + 1; j < parts.Count; j++)
                if (Overlap(parts[i], parts[j])) warnings.Add(new(WarningKind.PartsOverlap, parts[i], parts[j]));

        foreach (var part in parts)
        {
            if (!FitsSheet(part, s)) warnings.Add(new(WarningKind.LargerThanSheet, part));
            foreach (var operation in MeetingOperations(part))
                warnings.Add(new(WarningKind.OperationsMeet, part, Operation: operation));
        }

        return warnings;
    }

    /// <summary>The cut size fits on a sheet without its trim, with the grain along the length of the sheet.</summary>
    public static bool FitsSheet(Part part, WorkshopStandards s)
    {
        var cut = CutSizeCalculator.Calculate(part.Size, part.Banding, s.PreMilling);
        bool Fits(decimal alongSheet, decimal across) => alongSheet <= s.UsableSheetLength && across <= s.UsableSheetWidth;
        return part.Grain switch
        {
            GrainDirection.AlongLength => Fits(cut.Length, cut.Width),
            GrainDirection.AlongWidth => Fits(cut.Width, cut.Length),
            _ => Fits(cut.Length, cut.Width) || Fits(cut.Width, cut.Length),
        };
    }

    private static bool Overlap(Part a, Part b)
    {
        if (!a.Bounds.Overlaps(b.Bounds)) return false;

        // A back in a groove, or the bottom of a drawer, is meant to be there.
        var common = Common(a.Bounds, b.Bounds);
        return !Grooves(a).Concat(Grooves(b)).Any(g => Contains(g, common));

        static IEnumerable<Box> Grooves(Part part) =>
            part.AllOperations.OfType<Groove>().Select(g => OperationGeometry.Place(part, g));
    }

    /// <summary>The holes and grooves of the user that meet any other of the part.</summary>
    private static IEnumerable<OperationId> MeetingOperations(Part part)
    {
        if (part.Operations.Count == 0) yield break;

        var all = part.AllOperations.Select(o => (o.Id, Box: FittingBuilder.BoundsOf(part, o))).ToList();
        foreach (var own in part.Operations)
        {
            var box = all.First(o => o.Id == own.Id).Box;
            if (all.Any(o => o.Id != own.Id && o.Box.Overlaps(box))) yield return own.Id;
        }
    }

    private static Box Common(Box a, Box b) => new(
        new(Math.Max(a.Min.X, b.Min.X), Math.Max(a.Min.Y, b.Min.Y), Math.Max(a.Min.Z, b.Min.Z)),
        new(Math.Min(a.Max.X, b.Max.X), Math.Min(a.Max.Y, b.Max.Y), Math.Min(a.Max.Z, b.Max.Z)));

    private static bool Contains(Box outer, Box inner) =>
        outer.Min.X <= inner.Min.X && outer.Min.Y <= inner.Min.Y && outer.Min.Z <= inner.Min.Z
        && outer.Max.X >= inner.Max.X && outer.Max.Y >= inner.Max.Y && outer.Max.Z >= inner.Max.Z;
}
