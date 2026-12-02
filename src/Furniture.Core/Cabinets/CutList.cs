using Furniture.Core.Fittings;
using Furniture.Core.Parts;

namespace Furniture.Core.Cabinets;

/// <param name="Material">The material.</param>
/// <param name="Parts">Number of parts.</param>
/// <param name="Area">Cut area in square millimeters.</param>
public sealed record MaterialTotal(Material Material, int Parts, decimal Area);

/// <param name="Band">The band.</param>
/// <param name="Edges">Number of edges.</param>
/// <param name="Length">In millimeters: the finished length of the edges, and the extra for each edge.</param>
public sealed record BandTotal(EdgeBand Band, int Edges, decimal Length);

/// <summary>What the workshop cuts, bands and buys for a cabinet.</summary>
public sealed record CutList(
    IReadOnlyList<PartListRow> Rows, IReadOnlyList<MaterialTotal> Materials, IReadOnlyList<BandTotal> Bands,
    IReadOnlyList<HardwareItem> Hardware)
{
    public static CutList From(IReadOnlyList<Part> parts, CabinetParameters p, WorkshopStandards s)
    {
        var rows = PartList.From(parts, s);
        var materials = rows.GroupBy(r => r.Material)
            .Select(g => new MaterialTotal(g.Key, g.Sum(r => r.Quantity), g.Sum(r => r.Quantity * r.Cut.Length * r.Cut.Width)))
            .ToList();

        // The bands at the ends of the length are as long as the width, and those of the long sides as the length.
        var edges = rows.SelectMany(r => new[]
        {
            (r.Banding.Start, r.Finished.Width), (r.Banding.End, r.Finished.Width),
            (r.Banding.Front, r.Finished.Length), (r.Banding.Back, r.Finished.Length),
        }.Where(e => e.Item1 is not null).Select(e => (Band: e.Item1!, Length: e.Item2, r.Quantity)));
        var bands = edges.GroupBy(e => e.Band)
            .Select(g => new BandTotal(g.Key, g.Sum(e => e.Quantity), g.Sum(e => e.Quantity * (e.Length + s.BandAllowance))))
            .ToList();
        return new CutList(rows, materials, bands, FittingBuilder.Hardware(parts, p, s));
    }
}
