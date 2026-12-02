using System.Globalization;
using Furniture.Core.Cabinets;
using Furniture.Core.Drawings;
using Furniture.Core.Fittings;
using Furniture.Core.Parts;
using Furniture.Cutting;
using Furniture.Output.Pdf;
using static Furniture.Output.Drawings.SheetKit;

namespace Furniture.Output.Drawings;

/// <summary>A piece of furniture in a cutting plan, with what its pages need. In the order of the plan.</summary>
public sealed record PlanPiece(string Name, CabinetDrawing Drawing, CutList CutList)
{
    public static PlanPiece From(string name, IReadOnlyList<Part> parts, CabinetParameters p, WorkshopStandards s) =>
        new(name, CabinetDrawing.From(parts, p, s), CutList.From(parts, p, s));
}

/// <summary>
/// The pages of a cutting plan: first the totals (sheets of each material, edge bands, hardware), then one page for each
/// sheet. A sheet page shows the sheet with its parts and numbered cuts at the left, seen from above with its length
/// across the page, and the parts and cuts at the right.
/// </summary>
public static class CuttingSheets
{
    public static Rgb WasteFill { get; } = Rgb.Gray(215);

    public static Rgb CutColor { get; } = new(190, 50, 40);

    public static IReadOnlyList<DrawingPage> Layout(
        CuttingPlan plan, IReadOnlyList<PlanPiece> pieces, SheetInfo info, DrawingWords words, DrawingFonts fonts)
    {
        if (pieces.Count != plan.Pieces.Count) throw new ArgumentException("One piece for each piece of the plan.", nameof(pieces));

        var plans = new Context(new SheetKit(info, words, fonts), plan, pieces);
        var pages = new List<List<Shape>> { plans.Totals() };
        foreach (var material in plan.Materials)
            for (var i = 0; i < material.Sheets.Count; i++)
                pages.AddRange(plans.SheetPages(material, i));
        return Number(pages, info, words);
    }

    /// <summary>The number of a part as on its drawing, such as 3a; with several pieces, with the piece first: 2-3a.</summary>
    public static string LabelOf(IReadOnlyList<PlanPiece> pieces, int piece, PartId part, DrawingWords words) =>
        pieces.Count == 1 ? pieces[0].Drawing.Labels[part]
            : words.Format("CuttingPieceLabel", piece + 1, pieces[piece].Drawing.Labels[part]);

    /// <summary>Such as "2 sheets, waste 27.5 %".</summary>
    public static string Describe(CuttingPlan plan, DrawingWords words) => words.Format("CuttingSummary",
        plan.SheetCount.ToString(CultureInfo.CurrentCulture), words.Number(Math.Round(plan.Waste * 100m, 1)));

    private static string Percent(decimal fraction, DrawingWords words) =>
        words.Format("CuttingPercent", words.Number(Math.Round(fraction * 100m, 1)));

    private sealed class Context(SheetKit kit, CuttingPlan plan, IReadOnlyList<PlanPiece> pieces)
    {
        private DrawingWords Words => kit.Words;

        private string Label(int piece, PartId part) => LabelOf(pieces, piece, part, Words);

        private PartDrawing DrawingOf(int piece, PartId part) => pieces[piece].Drawing.Drawings.First(d => d.Parts.Contains(part));

        private string? NotPlaced => plan.NotPlaced.Count == 0 ? null
            : Words.Format("CuttingNotPlaced", string.Join(", ", plan.NotPlaced.Select(p => Label(p.Piece, p.Part.Id)).Distinct()));

        // ---- Totals ------------------------------------------------------------------------------------------------

        public List<Shape> Totals()
        {
            var shapes = new List<Shape>();
            kit.Frame(shapes);
            var y = kit.Heading(shapes, Words.Word("CuttingTotals"));
            y = kit.Fields(shapes, y,
            [
                (Words.Word("DrawingProject"), kit.Info.Project, false),
                (Words.Word("CuttingSheets"), Describe(plan, Words), true),
                (Words.Word("CuttingSheetSize"), Words.Format("DrawingSize", Words.Number(plan.SheetLength), Words.Number(plan.SheetWidth)), false),
                (Words.Word("CuttingKerf"), Words.Number(plan.Kerf), false),
                (Words.Word("CuttingTrim"), Words.Number(plan.Trim), false),
                (Words.Word("DrawingDate"), kit.Info.Date, false),
            ]);
            y = kit.Note(shapes, y, Words.Word("CuttingTotalsNote"));
            if (NotPlaced is { } notPlaced) y = kit.Note(shapes, y, notPlaced);

            var bands = pieces.SelectMany(p => p.CutList.Bands).GroupBy(b => b.Band)
                .Select(g => new TableLine([g.Key.Name, Words.Number(g.Sum(b => b.Edges)), Words.Format("CuttingMeters", Words.Number(Math.Round(g.Sum(b => b.Length) / 1000m, 2)))]));
            var hardware = pieces.SelectMany(p => p.CutList.Hardware).GroupBy(h => (h.Kind, h.Length))
                .Select(g => new TableLine([Words.Hardware(g.First()), Words.Number(g.Sum(h => h.Quantity))])).ToList();
            if (hardware.Count == 0) hardware.Add(new TableLine([Words.Word("DrawingNoBands")]));
            List<TableLine> rows =
            [
                new([Words.Word("CuttingBands")], Heading: true),
                new([Words.Word("CuttingColumnBand"), Words.Word("CuttingColumnEdges"), Words.Word("CuttingColumnLength")]),
                .. bands,
                new([Words.Word("DrawingHardware")], Heading: true),
                .. hardware,
            ];

            // What does not fit in the column is left out rather than spread over pages: the cut list has it all.
            kit.Table(shapes, rows, 0, y, [0.5m, 0.2m, 0.3m]);

            var (left, top, _, _) = kit.DrawingArea;
            var x = left + 2m;
            var ty = top + Title;
            shapes.Add(new TextShape(x, ty, Words.Word("CuttingTitle"), Title, Bold: true));
            ty += Title * 2m;
            ty = Table(shapes, x, ty, Words.Word("CuttingPieces"), [12m, 110m, 25m],
                [Words.Word("DrawingColumnNumber"), Words.Word("DrawingProject"), Words.Word("CuttingColumnParts")],
                pieces.Select((p, i) => new[]
                {
                    (i + 1).ToString(CultureInfo.CurrentCulture), p.Name,
                    plan.Pieces[i].Parts.Count.ToString(CultureInfo.CurrentCulture),
                }).ToList());
            ty += Text * 2m;
            Table(shapes, x, ty, Words.Word("CuttingMaterials"), [62m, 25m, 25m, 25m],
                [Words.Word("DrawingColumnMaterial"), Words.Word("CuttingSheets"), Words.Word("CuttingColumnParts"), Words.Word("CuttingWaste")],
                plan.Materials.Select(m => new[]
                {
                    $"{m.Material.Name} ({Words.Number(m.Material.Thickness)})",
                    m.Sheets.Count.ToString(CultureInfo.CurrentCulture),
                    m.PartCount.ToString(CultureInfo.CurrentCulture),
                    Percent(m.Waste, Words),
                }).ToList());
            return shapes;
        }

        /// <summary>A title, column names and rows at fixed widths; returns where the text below begins.</summary>
        private decimal Table(List<Shape> shapes, decimal x, decimal y, string title, IReadOnlyList<decimal> widths,
            IReadOnlyList<string> names, IReadOnlyList<string[]> rows)
        {
            var bottom = kit.TableBottom;
            shapes.Add(new TextShape(x, y, title, Text, Bold: true));
            y += Text * Line + 1m;
            foreach (var (cells, header) in rows.Select(r => (r, false)).Prepend((names.ToArray(), true)))
            {
                if (y > bottom) break;
                var cx = x;
                for (var c = 0; c < cells.Length; c++)
                {
                    var cell = cells[c];
                    while (cell.Length > 1 && kit.Fonts.Width(cell, Small, header) > widths[c] - 1m) cell = cell[..^1];
                    shapes.Add(new TextShape(cx, y, cell, Small, Bold: header, Color: header ? Rgb.Gray(90) : Rgb.Black));
                    cx += widths[c];
                }

                y += Small * Line + 0.4m;
            }

            return y;
        }

        // ---- Sheets ------------------------------------------------------------------------------------------------

        public IEnumerable<List<Shape>> SheetPages(MaterialPlan material, int index)
        {
            var sheet = material.Sheets[index];
            List<TableLine> rows =
            [
                new([Words.Word("CuttingParts")], Heading: true),
                new([Words.Word("DrawingColumnNumber"), Words.Word("DrawingColumnPart"), Words.Word("DrawingColumnSize"), Words.Word("CuttingColumnPosition")]),
                .. sheet.Parts.OrderBy(p => p.Piece).ThenBy(p => DrawingOf(p.Piece, p.Part.Id).Row).ThenBy(p => DrawingOf(p.Piece, p.Part.Id).Variant)
                    .Select(p => new TableLine(
                    [
                        Label(p.Piece, p.Part.Id),
                        Words.PartName(DrawingOf(p.Piece, p.Part.Id)) + (p.Turned ? " (" + Words.Word("CuttingTurned") + ")" : ""),
                        Words.Format("DrawingSize", Words.Number(p.Length), Words.Number(p.Width)),
                        Words.Format("DrawingSize", Words.Number(p.X), Words.Number(p.Y)),
                    ])),
                new([Words.Format("CuttingCuts", Words.Number(plan.Trim))], Heading: true),
                new([Words.Word("DrawingColumnNumber"), Words.Word("CuttingColumnCut"), Words.Word("CuttingColumnSaw")]),
                .. sheet.Cuts.Select((c, i) => new TableLine(
                [
                    (i + 1).ToString(CultureInfo.CurrentCulture),
                    Words.Word(c.Direction == CutDirection.Across ? "CuttingAcross" : "CuttingAlong"),
                    Words.Number(c.Size),
                ])),
            ];

            var waste = 1m - sheet.PartArea / (plan.SheetLength * plan.SheetWidth);
            var row = 0;
            var first = true;
            do
            {
                var shapes = new List<Shape>();
                kit.Frame(shapes);
                Drawing(shapes, sheet);
                var y = kit.Heading(shapes, Words.Word("CuttingTitle") + (first ? "" : " " + Words.Word("DrawingContinued")));
                y = kit.Fields(shapes, y,
                [
                    (Words.Word("DrawingProject"), kit.Info.Project, false),
                    (Words.Word("DrawingMaterial"), $"{material.Material.Name} ({Words.Number(material.Material.Thickness)})", true),
                    (Words.Word("CuttingSheet"), Words.Format("LabelOf", index + 1, material.Sheets.Count), true),
                    (Words.Word("CuttingSheetSize"), Words.Format("DrawingSize", Words.Number(plan.SheetLength), Words.Number(plan.SheetWidth)), false),
                    (Words.Word("CuttingKerf"), Words.Number(plan.Kerf), false),
                    (Words.Word("CuttingTrim"), Words.Number(plan.Trim), false),
                    (Words.Word("CuttingWaste"), Percent(waste, Words), false),
                ]);
                if (first) y = kit.Note(shapes, y, Words.Word("CuttingNote"));
                row = kit.Table(shapes, rows, row, y, [0.12m, 0.4m, 0.24m, 0.24m]);
                first = false;
                yield return shapes;
            }
            while (row < rows.Count);
        }

        /// <summary>The sheet as large as the area allows: waste gray, parts white with their number and size, cuts numbered.</summary>
        private void Drawing(List<Shape> shapes, CutSheet sheet)
        {
            var (left, top, width, height) = kit.DrawingArea;
            const decimal padLeft = 12m;
            const decimal padBottom = 12m;
            var scale = Math.Min((width - padLeft) / plan.SheetLength, (height - padBottom) / plan.SheetWidth);
            var (w, h) = (plan.SheetLength * scale, plan.SheetWidth * scale);
            var x0 = left + padLeft;
            var y0 = top + (height - padBottom - h) / 2;
            var bottom = y0 + h;
            (decimal X, decimal Y) At(decimal x, decimal y) => (x0 + x * scale, bottom - y * scale);

            shapes.Add(new RectShape(x0, y0, w, h, Pen.Normal, WasteFill));
            var trim = plan.Trim * scale;
            if (trim > 0m)
                shapes.Add(new RectShape(x0 + trim, y0 + trim, w - 2 * trim, h - 2 * trim, new Pen(0.15m, Rgb.Gray(110), Dashed: true)));

            foreach (var p in sheet.Parts)
            {
                var (px, top2) = At(p.X, p.Y + p.Width);
                var (pw, ph) = (p.Length * scale, p.Width * scale);
                shapes.Add(new RectShape(px, top2, pw, ph, Pen.Thin, new Rgb(255, 255, 255)));
                var label = Label(p.Piece, p.Part.Id);
                var size = Words.Format("DrawingSize", Words.Number(p.Length), Words.Number(p.Width));

                // The number in bold, and the size below it if there is room.
                var big = Math.Min(Text * 1.2m, ph * 0.45m);
                if (big < 1.2m || kit.Fonts.Width(label, big, bold: true) > pw - 1m) continue;
                var withSize = ph > big * 2.6m && kit.Fonts.Width(size, Small, bold: false) < pw - 1m;
                var middle = top2 + ph / 2;
                shapes.Add(new TextShape(px + pw / 2, withSize ? middle - 0.3m : middle + big * 0.35m, label, big, Bold: true,
                    Align: TextAlign.Center));
                if (withSize) shapes.Add(new TextShape(px + pw / 2, middle + Small * 1.2m, size, Small, Align: TextAlign.Center));
            }

            // The number of each cut in a small box on the middle of its line.
            const decimal size2 = 1.9m;
            var pen = new Pen(0.15m, CutColor);
            for (var i = 0; i < sheet.Cuts.Count; i++)
            {
                var c = sheet.Cuts[i];
                var (cx, cy) = c.Direction == CutDirection.Across
                    ? At(c.Position + plan.Kerf / 2, (c.From + c.To) / 2)
                    : At((c.From + c.To) / 2, c.Position + plan.Kerf / 2);
                var text = (i + 1).ToString(CultureInfo.CurrentCulture);
                var tw = kit.Fonts.Width(text, size2, bold: false) + 0.8m;
                shapes.Add(new RectShape(cx - tw / 2, cy - size2 * 0.6m, tw, size2 * 1.2m, pen, new Rgb(255, 255, 255)));
                shapes.Add(new TextShape(cx, cy + size2 * 0.35m, text, size2, Align: TextAlign.Center, Color: CutColor));
            }

            kit.Dimension(shapes, x0, bottom + 6m, x0 + w, bottom + 6m, plan.SheetLength);
            kit.Dimension(shapes, x0 - 6m, bottom, x0 - 6m, y0, plan.SheetWidth);
        }
    }
}
