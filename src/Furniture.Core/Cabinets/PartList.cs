using Furniture.Core.Parts;
using Furniture.Core.Sections;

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
        Groups(parts)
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

    /// <summary>The parts of each row, in the order of the rows.</summary>
    internal static IEnumerable<IGrouping<RowKey, Part>> Groups(IEnumerable<Part> parts) =>
        parts.GroupBy(p => new RowKey(p.Kind, p.Size, p.Material, p.Banding, p.Grain, p.Name, p.Operations));

    internal readonly record struct RowKey(
        PartKind Kind, PanelSize Size, Material Material, EdgeBanding Banding, GrainDirection Grain, string? Name,
        ValueList<Operation> Operations);
}
