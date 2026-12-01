using Furniture.Core.Doors;
using Furniture.Core.Fittings;
using Furniture.Core.Parts;
using Furniture.Core.Sections;

namespace Furniture.Core.Cabinets;

public enum CabinetError
{
    WidthTooSmall,
    HeightTooSmall,
    DepthTooSmall,
    TooLarge,
    TooPrecise,
    InvalidCount,
    TooManyShelves,
    TooManyDoors,
    TooManyDividers,
    SectionTooNarrow,
    SectionSizeInvalid,
    FixedSizesTooLarge,
    NoAutomaticSection,
    AlreadyDivided,
    SectionNotFound,
    TooDeep,
    NameTooLong,
    MaterialThickness,
    PartTooSmall,
    StandardInvalid,
    OperationInvalid,
    OperationDoesNotFit,
    OperationNotFound,
    TooManyOperations,
    JointDoesNotFit,
    BackDoesNotFit,
    PinsDoNotFit,
    PlinthDoesNotFit,
    NoDoors,
    DoorsOverlap,
    DoorsDoNotFit,
    HingesDoNotFit,
}

public static class CabinetValidator
{
    /// <summary>Returns the first problem found, or null if the cabinet can be built.</summary>
    public static CabinetError? Validate(CabinetParameters p, WorkshopStandards s)
    {
        if (p.Doors.Any(d => d.Count < 0)) return CabinetError.InvalidCount;
        if (p.Width > s.MaxDimension || p.Height > s.MaxDimension || p.Depth > s.MaxDimension)
            return CabinetError.TooLarge;
        if (p.Width % s.SizeStep != 0 || p.Height % s.SizeStep != 0 || p.Depth % s.SizeStep != 0)
            return CabinetError.TooPrecise;

        var layout = CabinetLayout.From(p, s);
        PanelSize Cut(PanelSize size, EdgeBanding banding) =>
            CutSizeCalculator.Calculate(size, banding, s.PreMilling);

        var front = EdgeBanding.FrontOnly(s.Band);
        var side = Cut(layout.Side, front);
        var topBottom = Cut(layout.TopBottom, front);
        var door = Cut(layout.Door, EdgeBanding.All(s.Band));
        var hasDoor = DoorSet.Find(p.Doors, null) is { Count: > 0, Mount: DoorMount.Overlay };

        if (topBottom.Length <= 0 || layout.Back.Length <= 0
            || (hasDoor && p.DoorCount == 1 && door.Width <= 0))
            return CabinetError.WidthTooSmall;
        if (layout.InnerHeight <= 0 || layout.Back.Width <= 0 || (hasDoor && door.Length <= 0))
            return CabinetError.HeightTooSmall;
        if (hasDoor && door.Width <= 0) return CabinetError.TooManyDoors;
        if (side.Width <= 0 || CabinetLayout.InnerDepth(p, s) <= 0) return CabinetError.DepthTooSmall;

        var f = s.Fittings;
        if (f.Back == BackType.Groove && f.BackGrooveWidth < s.BackPanel.Thickness) return CabinetError.BackDoesNotFit;

        // The back must reach into the rebate or groove.
        if (f.Back != BackType.Overlay && (f.BackClearance >= f.BackDepth || f.BackDepth >= s.Board.Thickness))
            return CabinetError.BackDoesNotFit;
        if (f.HasPlinth && (f.PlinthGap >= f.BaseHeight || f.PlinthSetback + s.Board.Thickness > p.Depth))
            return CabinetError.PlinthDoesNotFit;

        SectionLayout sections;
        try
        {
            sections = SectionLayout.For(p, s);
        }
        catch (CabinetCommandException e)
        {
            return e.Error;
        }

        foreach (var separator in sections.Separators)
        {
            var cut = Cut(CabinetLayout.SeparatorSize(separator, p, s), front);
            if (cut.Length <= 0)
                return separator.Area.Width == topBottom.Length
                    ? CabinetError.WidthTooSmall : CabinetError.SectionTooNarrow;
            if (cut.Width <= 0) return CabinetError.DepthTooSmall;
        }

        if (CheckDoors(p, s) is { } doorError) return doorError;

        return SectionTree.CountSeparators(p.Interior) > SectionTree.MaxSeparators ? CabinetError.TooManyShelves : null;
    }

    private static CabinetError? CheckDoors(CabinetParameters p, WorkshopStandards s)
    {
        if (p.Doors.Any(d => d.Section is { } id && SectionTree.Find(p.Interior, id) is null)) return CabinetError.SectionNotFound;
        for (var i = 0; i < p.Doors.Count; i++)
            for (var j = 0; j < i; j++)
                if (DoorSet.Overlap(p.Interior, p.Doors[i].Section, p.Doors[j].Section)) return CabinetError.DoorsOverlap;

        // A cut width of at least one step limits the number, before doors are created one by one.
        if (p.Doors.Any(d => d.Count > p.Width / s.SizeStep)) return CabinetError.TooManyDoors;

        foreach (var door in DoorLayout.For(p, s))
        {
            var cut = CutSizeCalculator.Calculate(door.Size, EdgeBanding.All(s.Band), s.PreMilling);
            if (cut.Width <= 0) return CabinetError.TooManyDoors;
            if (cut.Length <= 0) return CabinetError.DoorsDoNotFit;
        }

        return null;
    }
}
