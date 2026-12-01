using Furniture.Core.Fittings;
using Furniture.Core.Parts;
using Furniture.Core.Sections;

namespace Furniture.Core.Cabinets;

/// <summary>Sizes derived from the parameters. Shared by the validator and the builder.</summary>
internal readonly record struct CabinetLayout(
    decimal InnerHeight,
    PanelSize Side,
    PanelSize TopBottom,
    PanelSize Door,
    PanelSize Back,
    Point3 BackOrigin)
{
    public static PanelSize SeparatorSize(PlacedSeparator x, CabinetParameters p, WorkshopStandards s) => x switch
    {
        { Direction: SplitDirection.Columns } => new(x.Area.Height, InnerDepth(p, s)),
        { IsFixed: true } => new(x.Area.Width, InnerDepth(p, s)),
        _ => new(x.Area.Width - s.ShelfWidthClearance, InnerDepth(p, s) - s.ShelfDepthReduction),
    };

    /// <summary>How deep shelves and dividers can be: up to the rebate or groove of the back.</summary>
    public static decimal InnerDepth(CabinetParameters p, WorkshopStandards s) => s.Fittings.Back switch
    {
        BackType.Rebate => p.Depth - s.BackPanel.Thickness,
        BackType.Groove => p.Depth - s.Fittings.BackGrooveDistance - s.Fittings.BackGrooveWidth,
        _ => p.Depth,
    };

    private static (PanelSize Size, Point3 Origin) BackOf(CabinetParameters p, WorkshopStandards s)
    {
        var f = s.Fittings;
        if (f.Back == BackType.Overlay)
            return (new(p.Width - 2 * s.BackMargin, p.Height - 2 * s.BackMargin), new(s.BackMargin, p.Depth, s.BackMargin));

        // In the middle of the width of a groove. A rebate is exactly as wide as the back.
        var y = f.Back == BackType.Rebate ? InnerDepth(p, s)
            : InnerDepth(p, s) + Math.Round((f.BackGrooveWidth - s.BackPanel.Thickness) / 2, 2);
        var edge = s.Board.Thickness - f.BackDepth + f.BackClearance;
        return (new(p.Width - 2 * edge, p.Height - 2 * edge), new(edge, y, edge));
    }

    public static CabinetLayout From(CabinetParameters p, WorkshopStandards s)
    {
        decimal RoundDown(decimal value) => Math.Floor(value / s.SizeStep) * s.SizeStep;

        var t = s.Board.Thickness;
        var innerWidth = p.Width - 2 * t;
        var innerHeight = p.Height - 2 * t;
        var doorWidth = p.DoorCount == 0
            ? 0m
            : RoundDown((p.Width - 2 * s.DoorMargin - (p.DoorCount - 1) * s.DoorGap) / p.DoorCount);

        var (back, backOrigin) = BackOf(p, s);
        return new CabinetLayout(
            innerHeight,
            Side: new(p.Height + (s.Fittings.Base == BaseType.SidesToFloor ? s.Fittings.BaseHeight : 0m), p.Depth),
            TopBottom: new(innerWidth, p.Depth),
            Door: new(p.Height - 2 * s.DoorMargin, doorWidth),
            back,
            backOrigin);
    }
}
