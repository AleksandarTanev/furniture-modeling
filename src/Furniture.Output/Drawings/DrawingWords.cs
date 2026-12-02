using System.Globalization;
using Furniture.Core.Drawings;
using Furniture.Core.Parts;

namespace Furniture.Output.Drawings;

/// <summary>The words of the drawings. The app gives them in its language, the tool in English.</summary>
/// <param name="Word">A fixed text by its key; see <see cref="EnglishWords"/> for the keys and their placeholders.</param>
/// <param name="PartName">The name of the parts of a drawing.</param>
/// <param name="Side">A side of the cabinet, in lower case.</param>
/// <param name="Purpose">What a hole is for, in lower case.</param>
/// <param name="Grain">The direction of the grain.</param>
/// <param name="Number">A size.</param>
public sealed record DrawingWords(
    Func<string, string> Word, Func<PartDrawing, string> PartName, Func<CabinetSide, string> Side,
    Func<HolePurpose, string> Purpose, Func<GrainDirection, string> Grain, Func<decimal, string> Number)
{
    /// <summary>The keys of <see cref="Word"/>, in English.</summary>
    public static IReadOnlyDictionary<string, string> EnglishWords { get; } = new Dictionary<string, string>
    {
        ["DrawingPart"] = "Part {0}",
        ["DrawingProject"] = "Project",
        ["DrawingQuantity"] = "Quantity",
        ["DrawingIds"] = "Part IDs",
        ["DrawingMaterial"] = "Material",
        ["DrawingFinished"] = "Finished size",
        ["DrawingCut"] = "Cut size",
        ["DrawingGrain"] = "Grain",
        ["DrawingBands"] = "Edge bands",
        ["DrawingNoBands"] = "none",
        ["DrawingScale"] = "Scale",
        ["DrawingDate"] = "Date",
        ["DrawingPage"] = "Page {0} of {1}",
        ["DrawingNote"] = "Sizes in mm. Every position is measured on the finished part, with its edge bands.",
        ["DrawingView"] = "View {0}: seen from the {1}",
        ["DrawingMeasured"] = "View {0}: x from the {1} edge, y from the {2} edge",
        ["DrawingNothing"] = "No holes or grooves.",
        ["DrawingContinued"] = "(continued)",
        ["DrawingHole"] = "Ø{0} × {1}",
        ["DrawingHoleThrough"] = "Ø{0} through",
        ["DrawingInEdge"] = "{0} edge",
        ["DrawingFromFace"] = "{0} from this face",
        ["DrawingGroove"] = "Groove {0} wide, {1} deep",
        ["DrawingRebate"] = "Rebate {0} wide, {1} deep",
        ["DrawingRange"] = "{0} to {1}",
        ["DrawingEvery"] = "{0} to {1}, every {2}",
        ["DrawingGrainArrow"] = "grain",
        ["DrawingSize"] = "{0} × {1}",
    };

    public static DrawingWords English { get; } = new(
        k => EnglishWords[k],
        d => d.Name ?? d.Kind switch
        {
            PartKind.TopBottom => "Top / bottom",
            PartKind.DrawerFront => "Drawer front",
            PartKind.DrawerSide => "Drawer box side",
            PartKind.DrawerEnd => "Drawer box front / back",
            PartKind.DrawerBottom => "Drawer bottom",
            var k => k.ToString(),
        },
        s => s.ToString().ToLowerInvariant(),
        p => p switch
        {
            HolePurpose.Own => "own",
            HolePurpose.ShelfPin => "shelf pin",
            var other => other.ToString().ToLowerInvariant(),
        },
        g => g switch
        {
            GrainDirection.AlongLength => "along the length",
            GrainDirection.AlongWidth => "along the width",
            _ => "any direction",
        },
        n => n.ToString("0.##", CultureInfo.InvariantCulture));

    public string Format(string key, params object[] values) =>
        string.Format(CultureInfo.CurrentCulture, Word(key), values);
}
