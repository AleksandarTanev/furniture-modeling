using System.Globalization;
using Furniture.Core.Cabinets;
using Furniture.Core.Fittings;
using Furniture.Core.Parts;

namespace Furniture.Output;

/// <summary>A cell: text, or a number that stays a number in Excel.</summary>
public readonly record struct Cell(string? Text, decimal? Number)
{
    public static implicit operator Cell(string text) => new(text, null);

    public static implicit operator Cell(decimal number) => new(null, number);

    public static implicit operator Cell(int number) => new(null, number);

    public override string ToString() => Text ?? Number!.Value.ToString("0.###", CultureInfo.InvariantCulture);
}

/// <summary>A titled table.</summary>
public sealed record Sheet(string Title, IReadOnlyList<string> Header, IReadOnlyList<IReadOnlyList<Cell>> Rows);

/// <summary>The words of the cut list. The app gives them in its language, the tool in English.</summary>
public sealed record CutListWords(
    Func<string, string> Column, Func<PartListRow, string> PartName, Func<GrainDirection, string> Grain,
    Func<HardwareItem, string> Hardware, string CutList, string Materials, string Bands, string HardwareTitle);

/// <summary>The cut list as tables, for CSV and Excel.</summary>
public static class CutListTable
{
    public static IReadOnlyList<Sheet> Of(CutList list, CutListWords w)
    {
        var parts = new Sheet(w.CutList,
            new[] { "Number", "Part", "Quantity", "Material", "Thickness", "FinishedLength", "FinishedWidth", "CutLength", "CutWidth",
                "Grain", "BandEnd1", "BandEnd2", "BandSide1", "BandSide2" }.Select(w.Column).ToList(),
            list.Rows.Select(r => (IReadOnlyList<Cell>)
            [
                r.Number, w.PartName(r), r.Quantity, r.Material.Name, r.Material.Thickness,
                r.Finished.Length, r.Finished.Width, r.Cut.Length, r.Cut.Width, w.Grain(r.Grain),
                r.Banding.Start?.Name ?? "", r.Banding.End?.Name ?? "", r.Banding.Front?.Name ?? "", r.Banding.Back?.Name ?? "",
            ]).ToList());
        var materials = new Sheet(w.Materials, new[] { "Material", "Thickness", "Parts", "AreaM2" }.Select(w.Column).ToList(),
            list.Materials.Select(m => (IReadOnlyList<Cell>)[m.Material.Name, m.Material.Thickness, m.Parts, Math.Round(m.Area / 1_000_000m, 3)]).ToList());
        var bands = new Sheet(w.Bands, new[] { "Band", "Thickness", "Edges", "LengthM" }.Select(w.Column).ToList(),
            list.Bands.Select(b => (IReadOnlyList<Cell>)[b.Band.Name, b.Band.Thickness, b.Edges, Math.Round(b.Length / 1000m, 2)]).ToList());
        var hardware = new Sheet(w.HardwareTitle, new[] { "Item", "Quantity" }.Select(w.Column).ToList(),
            list.Hardware.Select(h => (IReadOnlyList<Cell>)[w.Hardware(h), h.Quantity]).ToList());
        return [parts, materials, bands, hardware];
    }
}
