using System.Globalization;
using Furniture.Core.Drawings;
using Furniture.Cutting;
using Furniture.Output.Pdf;
using static Furniture.Output.Drawings.SheetKit;

namespace Furniture.Output.Drawings;

/// <summary>
/// One page for each sheet of the cutting plan: the sheet with its parts at the left, seen from above with its length
/// across the page, and the parts with their positions at the right.
/// </summary>
public static class CuttingSheets
{
    public static Rgb WasteFill { get; } = Rgb.Gray(215);

    public static IReadOnlyList<DrawingPage> Layout(
        CuttingPlan plan, CabinetDrawing cabinet, SheetInfo info, DrawingWords words, DrawingFonts fonts)
    {
        var kit = new SheetKit(info, words, fonts);
        var drawings = cabinet.Drawings.SelectMany(d => d.Parts.Select(id => (id, d))).ToDictionary(x => x.id, x => x.d);
        var notPlaced = plan.NotPlaced.Count == 0 ? null
            : words.Format("CuttingNotPlaced", string.Join(", ", plan.NotPlaced.Select(p => drawings[p.Id].Label).Distinct()));

        var pages = new List<List<Shape>>();
        foreach (var material in plan.Materials)
            for (var i = 0; i < material.Sheets.Count; i++)
                pages.AddRange(Pages(kit, plan, material, i, drawings, pages.Count == 0 ? notPlaced : null));

        if (pages.Count == 0)
        {
            var shapes = new List<Shape>();
            kit.Frame(shapes);
            var y = kit.Heading(shapes, words.Word("CuttingTitle"));
            y = kit.Note(shapes, y, words.Word("CuttingNoParts"));
            if (notPlaced is not null) kit.Note(shapes, y, notPlaced);
            pages.Add(shapes);
        }

        return Number(pages, info, words);
    }

    private static IEnumerable<List<Shape>> Pages(SheetKit kit, CuttingPlan plan, MaterialPlan material, int index,
        IReadOnlyDictionary<Core.Parts.PartId, PartDrawing> drawings, string? notPlaced)
    {
        var words = kit.Words;
        var sheet = material.Sheets[index];
        var rows = sheet.Parts.OrderBy(p => drawings[p.Part.Id].Row).ThenBy(p => drawings[p.Part.Id].Variant)
            .Select(p => new TableLine(
            [
                drawings[p.Part.Id].Label,
                words.PartName(drawings[p.Part.Id]) + (p.Turned ? " (" + words.Word("CuttingTurned") + ")" : ""),
                words.Format("DrawingSize", words.Number(p.Length), words.Number(p.Width)),
                words.Format("DrawingSize", words.Number(p.X), words.Number(p.Y)),
            ])).ToList();
        var header = new TableLine(
        [
            words.Word("DrawingColumnNumber"), words.Word("DrawingColumnPart"), words.Word("DrawingColumnSize"),
            words.Word("CuttingColumnPosition"),
        ]);

        var waste = 1m - sheet.PartArea / (plan.SheetLength * plan.SheetWidth);
        var row = 0;
        var first = true;
        do
        {
            var shapes = new List<Shape>();
            kit.Frame(shapes);
            Drawing(shapes, kit, plan, sheet, drawings);
            var y = kit.Heading(shapes, words.Word("CuttingTitle") + (first ? "" : " " + words.Word("DrawingContinued")));
            y = kit.Fields(shapes, y,
            [
                (words.Word("DrawingProject"), kit.Info.Project, false),
                (words.Word("DrawingMaterial"), $"{material.Material.Name} ({words.Number(material.Material.Thickness)})", true),
                (words.Word("CuttingSheet"), words.Format("LabelOf", index + 1, material.Sheets.Count), true),
                (words.Word("CuttingSheetSize"), words.Format("DrawingSize", words.Number(plan.SheetLength), words.Number(plan.SheetWidth)), false),
                (words.Word("CuttingKerf"), words.Number(plan.Kerf), false),
                (words.Word("CuttingTrim"), words.Number(plan.Trim), false),
                (words.Word("CuttingWaste"), words.Format("CuttingPercent", words.Number(Math.Round(waste * 100m, 1))), false),
                (words.Word("DrawingDate"), kit.Info.Date, false),
            ]);
            y = kit.Note(shapes, y, words.Word("CuttingNote"));
            if (first && notPlaced is not null) y = kit.Note(shapes, y, notPlaced);

            // The column names are at the top of every page.
            var written = kit.Table(shapes, [header, .. rows.Skip(row)], 0, y, [0.1m, 0.42m, 0.24m, 0.24m]);
            row += Math.Max(written - 1, 1);
            first = false;
            yield return shapes;
        }
        while (row < rows.Count);
    }

    /// <summary>The sheet as large as the area allows: waste is gray, parts white with their number and size.</summary>
    private static void Drawing(List<Shape> shapes, SheetKit kit, CuttingPlan plan, CutSheet sheet,
        IReadOnlyDictionary<Core.Parts.PartId, PartDrawing> drawings)
    {
        var (left, top, width, height) = kit.DrawingArea;
        const decimal padLeft = 12m;
        const decimal padBottom = 12m;
        var scale = Math.Min((width - padLeft) / plan.SheetLength, (height - padBottom) / plan.SheetWidth);
        var (w, h) = (plan.SheetLength * scale, plan.SheetWidth * scale);
        var x0 = left + padLeft;
        var y0 = top + (height - padBottom - h) / 2;
        var bottom = y0 + h;

        shapes.Add(new RectShape(x0, y0, w, h, Pen.Normal, WasteFill));
        var trim = plan.Trim * scale;
        if (trim > 0m)
            shapes.Add(new RectShape(x0 + trim, y0 + trim, w - 2 * trim, h - 2 * trim, new Pen(0.15m, Rgb.Gray(110), Dashed: true)));

        foreach (var p in sheet.Parts)
        {
            var (px, py, pw, ph) = (x0 + p.X * scale, bottom - (p.Y + p.Width) * scale, p.Length * scale, p.Width * scale);
            shapes.Add(new RectShape(px, py, pw, ph, Pen.Thin, new Rgb(255, 255, 255)));
            var drawing = drawings[p.Part.Id];
            var label = drawing.Label;
            var size = kit.Words.Format("DrawingSize", kit.Words.Number(p.Length), kit.Words.Number(p.Width));

            // The number in bold, and the size below it if there is room.
            var big = Math.Min(Text * 1.2m, ph * 0.45m);
            if (big < 1.2m || kit.Fonts.Width(label, big, bold: true) > pw - 1m) continue;
            var withSize = ph > big * 2.6m && kit.Fonts.Width(size, Small, bold: false) < pw - 1m;
            var middle = py + ph / 2;
            shapes.Add(new TextShape(px + pw / 2, withSize ? middle - 0.3m : middle + big * 0.35m, label, big, Bold: true,
                Align: TextAlign.Center));
            if (withSize) shapes.Add(new TextShape(px + pw / 2, middle + Small * 1.2m, size, Small, Align: TextAlign.Center));
        }

        kit.Dimension(shapes, x0, bottom + 6m, x0 + w, bottom + 6m, plan.SheetLength);
        kit.Dimension(shapes, x0 - 6m, bottom, x0 - 6m, y0, plan.SheetWidth);
    }

    /// <summary>Such as "2 sheets, waste 27.5 %".</summary>
    public static string Describe(CuttingPlan plan, DrawingWords words) => words.Format("CuttingSummary",
        plan.SheetCount.ToString(CultureInfo.CurrentCulture), words.Number(Math.Round(plan.Waste * 100m, 1)));
}
