using Furniture.Core.Parts;
using Furniture.Core.Sections;

namespace Furniture.Core.Cabinets;

/// <summary>Sizes derived from the parameters. Shared by the validator and the builder.</summary>
internal readonly record struct CabinetLayout(
    decimal InnerHeight,
    PanelSize Side,
    PanelSize TopBottom,
    PanelSize Door,
    PanelSize Back)
{
    public static PanelSize SeparatorSize(PlacedSeparator x, CabinetParameters p, WorkshopStandards s) => x switch
    {
        { Direction: SplitDirection.Columns } => new(x.Area.Height, p.Depth),
        { IsFixed: true } => new(x.Area.Width, p.Depth),
        _ => new(x.Area.Width - s.ShelfWidthClearance, p.Depth - s.ShelfDepthReduction),
    };

    public static CabinetLayout From(CabinetParameters p, WorkshopStandards s)
    {
        decimal RoundDown(decimal value) => Math.Floor(value / s.SizeStep) * s.SizeStep;

        var t = s.Board.Thickness;
        var innerWidth = p.Width - 2 * t;
        var innerHeight = p.Height - 2 * t;
        var doorWidth = p.DoorCount == 0
            ? 0m
            : RoundDown((p.Width - 2 * s.DoorMargin - (p.DoorCount - 1) * s.DoorGap) / p.DoorCount);

        return new CabinetLayout(
            innerHeight,
            Side: new(p.Height, p.Depth),
            TopBottom: new(innerWidth, p.Depth),
            Door: new(p.Height - 2 * s.DoorMargin, doorWidth),
            Back: new(p.Width - 2 * s.BackMargin, p.Height - 2 * s.BackMargin));
    }
}
