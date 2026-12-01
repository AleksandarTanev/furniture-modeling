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
}

public static class CabinetValidator
{
    /// <summary>Returns the first problem found, or null if the cabinet can be built.</summary>
    public static CabinetError? Validate(CabinetParameters p, WorkshopStandards s)
    {
        if (p.DoorCount < 0) return CabinetError.InvalidCount;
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
        var hasDoor = p.DoorCount > 0;

        if (topBottom.Length <= 0 || layout.Back.Length <= 0
            || (p.DoorCount == 1 && door.Width <= 0))
            return CabinetError.WidthTooSmall;
        if (layout.InnerHeight <= 0 || layout.Back.Width <= 0 || (hasDoor && door.Length <= 0))
            return CabinetError.HeightTooSmall;
        if (hasDoor && door.Width <= 0) return CabinetError.TooManyDoors;
        if (side.Width <= 0) return CabinetError.DepthTooSmall;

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

        return SectionTree.CountSeparators(p.Interior) > SectionTree.MaxSeparators ? CabinetError.TooManyShelves : null;
    }
}
