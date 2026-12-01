using Furniture.Core.Parts;

namespace Furniture.Core.Cabinets;

/// <summary>Identical parts as one row of the part list.</summary>
public sealed record PartListRow(
    int Number,
    PartKind Kind,
    int Quantity,
    PanelSize Finished,
    PanelSize Cut,
    Material Material,
    EdgeBanding Banding,
    GrainDirection Grain,
    string? Name = null);

public static class PartList
{
    public static IReadOnlyList<PartListRow> From(IEnumerable<Part> parts, WorkshopStandards standards) =>
        parts
            .GroupBy(p => (p.Kind, p.Size, p.Material, p.Banding, p.Grain, p.Name, p.Operations))
            .Select((g, i) => new PartListRow(
                i + 1,
                g.Key.Kind,
                g.Count(),
                g.Key.Size,
                CutSizeCalculator.Calculate(g.Key.Size, g.Key.Banding, standards.PreMilling),
                g.Key.Material,
                g.Key.Banding,
                g.Key.Grain,
                g.Key.Name))
            .ToList();
}
