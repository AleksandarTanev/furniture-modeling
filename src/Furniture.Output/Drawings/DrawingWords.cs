using System.Globalization;
using Furniture.Core.Drawings;
using Furniture.Core.Fittings;
using Furniture.Core.Parts;

namespace Furniture.Output.Drawings;

/// <summary>The words of the drawings. The app gives them in its language, the tool in English.</summary>
/// <param name="Word">A fixed text by its key; see <see cref="EnglishWords"/> for the keys and their placeholders.</param>
/// <param name="PartName">The name of the parts of a drawing.</param>
/// <param name="Side">A side of the cabinet, in lower case.</param>
/// <param name="Purpose">What a hole is for, in lower case.</param>
/// <param name="Grain">The direction of the grain.</param>
/// <param name="Number">A size.</param>
/// <param name="Hardware">A fitting to buy, with its length if it has one.</param>
public sealed record DrawingWords(
    Func<string, string> Word, Func<PartDrawing, string> PartName, Func<CabinetSide, string> Side,
    Func<HolePurpose, string> Purpose, Func<GrainDirection, string> Grain, Func<decimal, string> Number,
    Func<HardwareItem, string> Hardware)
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
        ["DrawingOverall"] = "Overall drawing",
        ["DrawingAssembly"] = "Assembly drawing",
        ["DrawingFromFront"] = "Seen from the front",
        ["DrawingFromRight"] = "Seen from the right, front at the left",
        ["DrawingFromTop"] = "Seen from above, front at the bottom",
        ["DrawingWithoutFronts"] = "Seen from the front, without doors and drawer fronts",
        ["DrawingWithoutRight"] = "Seen from the right, without the right side",
        ["DrawingOutside"] = "Outside",
        ["DrawingBody"] = "Body",
        ["DrawingBase"] = "Base",
        ["DrawingWhd"] = "{0} × {1} × {2}",
        ["DrawingHigh"] = "{0} high",
        ["DrawingOverallNote"] = "Sizes in mm: width × height × depth. Outside includes doors, back and base. The dashed lines on a door meet at the side of its hinges.",
        ["DrawingAssemblyNote"] = "Numbers in circles are those of the part drawings, which show the drilling of each part. Clear heights are given inside each column, widths below.",
        ["DrawingParts"] = "Parts",
        ["DrawingHardware"] = "Hardware",
        ["DrawingColumnNumber"] = "No.",
        ["DrawingColumnPart"] = "Part",
        ["DrawingColumnQuantity"] = "Qty",
        ["DrawingColumnSize"] = "Size",
        ["DrawingColumnMaterial"] = "Material",
        ["LabelCut"] = "Cut {0} × {1}",
        ["LabelOf"] = "{0} of {1}",
        ["LabelFormat"] = "{0} × {1} labels of {2} × {3} mm",
        ["CuttingTitle"] = "Cutting plan",
        ["CuttingTotals"] = "Cutting plan: totals",
        ["CuttingSheet"] = "Sheet",
        ["CuttingSheets"] = "Sheets",
        ["CuttingSheetSize"] = "Sheet size",
        ["CuttingKerf"] = "Saw kerf",
        ["CuttingTrim"] = "Edge trim",
        ["CuttingWaste"] = "Waste",
        ["CuttingPercent"] = "{0} %",
        ["CuttingMeters"] = "{0} m",
        ["CuttingNote"] = "Sizes in mm. Parts are shown with their cut size, length × width as on the sheet. Positions are measured from the lower left corner of the sheet, before trimming. The grain runs from left to right. Gray is waste. Red numbers are the cuts: after each cut, cut the lower or left piece into its parts first, then go on with the rest. \"Saw at\" is measured from the cut to the lower or left edge of the piece that is cut.",
        ["CuttingTotalsNote"] = "All pieces share the sheets. Waste is everything of the sheets that is not a part: trim, kerf, offcuts and the rest of the last sheet. Edge bands include the extra per edge.",
        ["CuttingNotPlaced"] = "Larger than a sheet, not placed: {0}",
        ["CuttingColumnPosition"] = "Position",
        ["CuttingColumnParts"] = "Parts",
        ["CuttingColumnBand"] = "Band",
        ["CuttingColumnEdges"] = "Edges",
        ["CuttingColumnLength"] = "Length",
        ["CuttingColumnCut"] = "Cut",
        ["CuttingColumnSaw"] = "Saw at",
        ["CuttingParts"] = "Parts",
        ["CuttingCuts"] = "Cuts, in this order, after {0} is trimmed off every edge",
        ["CuttingAcross"] = "across the sheet",
        ["CuttingAlong"] = "along the sheet",
        ["CuttingPieces"] = "Pieces",
        ["CuttingMaterials"] = "Sheets of each material",
        ["CuttingBands"] = "Edge bands",
        ["CuttingPieceLabel"] = "{0}-{1}",
        ["CuttingTurned"] = "turned",
        ["CuttingNoParts"] = "No parts to cut.",
        ["CuttingSummary"] = "{0} sheets, waste {1} %",
    };

    /// <summary>The names of fittings, in English.</summary>
    public static IReadOnlyDictionary<HardwareKind, string> EnglishHardware { get; } = new Dictionary<HardwareKind, string>
    {
        [HardwareKind.Dowel] = "dowel",
        [HardwareKind.Confirmat] = "confirmat screw",
        [HardwareKind.Cam] = "cam with bolt",
        [HardwareKind.ShelfPin] = "shelf pin",
        [HardwareKind.Leg] = "leg",
        [HardwareKind.HingeFull] = "hinge for a door in front of a side",
        [HardwareKind.HingeHalf] = "hinge for a door in front of half a divider",
        [HardwareKind.HingeInset] = "hinge for an inset door",
        [HardwareKind.Slides] = "pair of slides",
        [HardwareKind.FrontScrew] = "screw for a drawer front",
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
        n => n.ToString("0.##", CultureInfo.InvariantCulture),
        h => EnglishHardware[h.Kind] + (h.Length is { } l ? " " + l.ToString("0.##", CultureInfo.InvariantCulture) : ""));

    public string Format(string key, params object[] values) =>
        string.Format(CultureInfo.CurrentCulture, Word(key), values);
}
