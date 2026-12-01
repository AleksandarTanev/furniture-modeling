using Furniture.Core.Parts;

namespace Furniture.Core.Cabinets;

public enum CabinetError
{
    WidthTooSmall,
    HeightTooSmall,
    DepthTooSmall,
    TooLarge,
    TooPrecise,
    InvalidCount,
}

public static class CabinetValidator
{
    /// <summary>Returns the first problem found, or null if the cabinet can be built.</summary>
    public static CabinetError? Validate(CabinetParameters p, WorkshopStandards s)
    {
        if (p.ShelfCount < 0 || p.DoorCount < 0) return CabinetError.InvalidCount;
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
        var shelf = Cut(layout.Shelf, front);
        var door = Cut(layout.Door, EdgeBanding.All(s.Band));
        var hasShelf = p.ShelfCount > 0;
        var hasDoor = p.DoorCount > 0;

        if (topBottom.Length <= 0 || layout.Back.Length <= 0
            || (hasShelf && shelf.Length <= 0) || (hasDoor && door.Width <= 0))
            return CabinetError.WidthTooSmall;
        if (layout.ShelfOpening <= 0 || layout.Back.Width <= 0 || (hasDoor && door.Length <= 0))
            return CabinetError.HeightTooSmall;
        if (side.Width <= 0 || (hasShelf && shelf.Width <= 0))
            return CabinetError.DepthTooSmall;
        return null;
    }
}
