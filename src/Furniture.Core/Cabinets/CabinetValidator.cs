using Furniture.Core.Doors;
using Furniture.Core.Drawers;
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
    NoDrawers,
    TooManyDrawers,
    DrawersNeedSpace,
    DrawersDoNotFit,
    DrawerHeights,

    /// <summary>A free panel has no size, or too many panels.</summary>
    PanelInvalid,

    /// <summary>A part that a free panel is attached to would not exist.</summary>
    PanelPartMissing,
    PanelNotFound,

    /// <summary>The room has a value out of range, or something refers to a wall that does not exist.</summary>
    RoomInvalid,

    /// <summary>The walls cross each other, or do not go around the room counterclockwise, or the last wall is too short.</summary>
    RoomDoesNotClose,

    /// <summary>A door, window or obstacle is not inside its wall, or two openings overlap.</summary>
    OpeningDoesNotFit,

    /// <summary>There is no room.</summary>
    NoRoom,

    /// <summary>The wall, opening or obstacle does not exist.</summary>
    RoomItemNotFound,

    /// <summary>A piece of furniture stands against the wall.</summary>
    WallInUse,

    /// <summary>There is no such design.</summary>
    DesignNotFound,

    /// <summary>The name of a design is empty, too long, or already used by another design.</summary>
    DesignNameInvalid,

    /// <summary>The design is placed in the room.</summary>
    DesignInUse,

    /// <summary>A project keeps at least one design.</summary>
    LastDesign,

    /// <summary>A project has at most 200 designs.</summary>
    TooManyDesigns,
}

public static class CabinetValidator
{
    /// <summary>Returns the first problem found, or null if the cabinet can be built.</summary>
    public static CabinetError? Validate(CabinetParameters p, WorkshopStandards s)
    {
        if (p.Doors.Any(d => d.Count < 0)) return CabinetError.InvalidCount;
        if (p.FreePanels.Count > Panels.FreePanel.MaxCount
            || p.FreePanels.Select(x => x.Id).Distinct().Count() != p.FreePanels.Count) return CabinetError.PanelInvalid;
        foreach (var panel in p.FreePanels)
            if (Panels.FreePanels.Check(panel, s) is { } panelError) return panelError;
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

        if ((CheckDoors(p, s) ?? CheckDrawers(p, s)) is { } doorError) return doorError;

        return SectionTree.CountSeparators(p.Interior) > SectionTree.MaxSeparators ? CabinetError.TooManyShelves : null;
    }

    private static CabinetError? CheckDrawers(CabinetParameters p, WorkshopStandards s)
    {
        foreach (var set in p.Drawers)
        {
            if (SectionTree.Find(p.Interior, set.Section) is not { } section) return CabinetError.SectionNotFound;
            if (section is not Space) return CabinetError.DrawersNeedSpace;
            if (set.Count <= 0) return CabinetError.InvalidCount;
            if (set.Count > DrawerSet.MaxCount) return CabinetError.TooManyDrawers;
            if (p.Drawers.Count(d => d.Section == set.Section) > 1) return CabinetError.DoorsOverlap;
            if (set.Front != DrawerFront.Inner && p.Doors.Any(d => DoorSet.Overlap(p.Interior, d.Section, set.Section)))
                return CabinetError.DoorsOverlap;
            if (set.Heights.Count == 0) continue;

            if (set.Heights.Count != set.Count || set.Heights.All(h => h is null) || set.Heights.All(h => h is not null)
                || set.Heights.Any(h => h is <= 0m || h > s.MaxDimension || h % s.SizeStep > 0m))
                return CabinetError.DrawerHeights;
        }

        try
        {
            foreach (var panel in DrawerLayout.For(p, s).SelectMany(d => DrawerBuilder.Panels(d, s)))
            {
                var cut = Cut(panel.Size, panel.Banding, s);
                if (cut.Length <= 0 || cut.Width <= 0) return CabinetError.DrawersDoNotFit;
            }
        }
        catch (CabinetCommandException e)
        {
            return e.Error;
        }

        return null;

        static PanelSize Cut(PanelSize size, EdgeBanding banding, WorkshopStandards s) =>
            CutSizeCalculator.Calculate(size, banding, s.PreMilling);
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
