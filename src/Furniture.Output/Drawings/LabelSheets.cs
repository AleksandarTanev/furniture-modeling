using System.Globalization;
using Furniture.Core.Drawings;
using Furniture.Core.Parts;
using Furniture.Output.Pdf;

namespace Furniture.Output.Drawings;

/// <summary>A sheet of sticky labels in A4, portrait. Sizes in mm.</summary>
/// <param name="Id">For the tool, such as 70x37.</param>
/// <param name="Left">From the left edge of the paper to the first label.</param>
/// <param name="Top">From the top edge of the paper to the first label.</param>
/// <param name="PitchX">From the left of one label to the left of the next.</param>
/// <param name="PitchY">From the top of one label to the top of the next.</param>
public sealed record LabelFormat(
    string Id, int Columns, int Rows, decimal Width, decimal Height, decimal Left, decimal Top, decimal PitchX, decimal PitchY)
{
    public const decimal PaperWidth = 210m;
    public const decimal PaperHeight = 297m;

    public int PerSheet => Columns * Rows;

    /// <summary>Labels that touch each other, in the middle of the sheet.</summary>
    private static LabelFormat Touching(string id, int columns, int rows, decimal width, decimal height) =>
        new(id, columns, rows, width, height, (PaperWidth - columns * width) / 2, (PaperHeight - rows * height) / 2, width, height);

    /// <summary>Common sheets. The first is the default.</summary>
    public static IReadOnlyList<LabelFormat> All { get; } =
    [
        Touching("70x37", 3, 8, 70m, 37m),
        Touching("70x42.3", 3, 7, 70m, 42.3m),
        Touching("105x37", 2, 8, 105m, 37m),
        new("63.5x38.1", 3, 7, 63.5m, 38.1m, 7.21m, 15.15m, 66.04m, 38.1m),
        new("99.1x38.1", 2, 7, 99.1m, 38.1m, 4.65m, 15.15m, 101.6m, 38.1m),
    ];

    /// <summary>Where a label is: its index on the sheet counts by rows, from the top left.</summary>
    public (decimal X, decimal Y) Position(int index) => (Left + index % Columns * PitchX, Top + index / Columns * PitchY);
}

/// <summary>One label: the part it is for, and which of the parts of its drawing it is.</summary>
public sealed record PartLabel(PartDrawing Drawing, PartId Part, int Index);

/// <summary>Labels for the parts, one for each part, on sheets of sticky labels.</summary>
public static class LabelSheets
{
    /// <summary>One label for each part, in the order of the drawings.</summary>
    public static IReadOnlyList<PartLabel> Labels(IEnumerable<PartDrawing> drawings) =>
        drawings.SelectMany(d => d.Parts.Select((p, i) => new PartLabel(d, p, i + 1))).ToList();

    /// <param name="start">The first free label of the first sheet, from 1.</param>
    /// <param name="outlines">Draws the outline of every label, to check a print on plain paper against a sheet.</param>
    public static IReadOnlyList<DrawingPage> Layout(
        IReadOnlyList<PartLabel> labels, LabelFormat format, int start, bool outlines, string project, DrawingWords words,
        DrawingFonts fonts)
    {
        if (start < 1 || start > format.PerSheet) throw new ArgumentOutOfRangeException(nameof(start));

        var pages = new List<DrawingPage>();
        var shapes = new List<Shape>();
        var slot = start - 1;
        foreach (var label in labels)
        {
            if (slot == format.PerSheet)
            {
                pages.Add(Page(shapes, format, outlines));
                shapes = [];
                slot = 0;
            }

            var (x, y) = format.Position(slot++);
            Label(shapes, label, x, y, format, project, words, fonts);
        }

        if (shapes.Count > 0 || pages.Count == 0) pages.Add(Page(shapes, format, outlines));
        return pages;
    }

    private static DrawingPage Page(List<Shape> shapes, LabelFormat format, bool outlines)
    {
        if (outlines)
            for (var i = 0; i < format.PerSheet; i++)
            {
                var (x, y) = format.Position(i);
                shapes.Insert(0, new RectShape(x, y, format.Width, format.Height, new Pen(0.1m, Rgb.Gray(170), Dashed: true)));
            }

        return new DrawingPage(LabelFormat.PaperWidth, LabelFormat.PaperHeight, shapes);
    }

    /// <summary>
    /// Number and name at the top; the finished size in bold; cut size and material; project, ID and count at the bottom.
    /// At the right, the part as a rectangle with its length across: thick lines on banded edges, and the grain.
    /// </summary>
    private static void Label(List<Shape> shapes, PartLabel label, decimal x, decimal y, LabelFormat format, string project,
        DrawingWords words, DrawingFonts fonts)
    {
        const decimal pad = 2.5m;
        var d = label.Drawing;
        var (w, h) = (format.Width - 2 * pad, format.Height - 2 * pad);
        var (left, top) = (x + pad, y + pad);

        // The diagram takes a quarter of the width, at most 22 mm.
        var diagram = Math.Min(w / 4, 22m);
        var text = w - diagram - 2m;
        var big = Math.Min(7m, h / 4);
        var line = Math.Min(3.1m, h / 8.5m);

        string Fit(string value, decimal size, bool bold = false)
        {
            if (fonts.Width(value, size, bold) <= text) return value;
            while (value.Length > 1 && fonts.Width(value + "…", size, bold) > text) value = value[..^1];
            return value + "…";
        }

        var baseline = top + big * 0.8m;
        shapes.Add(new TextShape(left, baseline, d.Label, big, Bold: true));
        var nameLeft = left + fonts.Width(d.Label, big, bold: true) + 1.5m;
        var name = words.PartName(d);
        var nameWidth = left + text - nameLeft;
        while (name.Length > 1 && fonts.Width(name, line) > nameWidth) name = name[..^1];
        shapes.Add(new TextShape(nameLeft, baseline, name, line));

        var y2 = baseline + line * 1.6m;
        shapes.Add(new TextShape(left, y2, Fit(words.Format("DrawingWhd", words.Number(d.Finished.Length),
            words.Number(d.Finished.Width), words.Number(d.Material.Thickness)), line * 1.15m, bold: true), line * 1.15m, Bold: true));
        y2 += line * 1.35m;
        shapes.Add(new TextShape(left, y2, Fit(words.Format("LabelCut", words.Number(d.Cut.Length), words.Number(d.Cut.Width)), line), line));
        y2 += line * 1.25m;
        shapes.Add(new TextShape(left, y2, Fit(d.Material.Name, line), line));

        var foot = top + h - 0.3m;
        var count = words.Format("LabelOf", label.Index, d.Quantity);
        shapes.Add(new TextShape(left, foot, Fit($"{project} · {label.Part.Value.ToString("N")[..8]} · {count}", line * 0.9m),
            line * 0.9m, Color: Rgb.Gray(60)));

        Diagram(shapes, d, left + w - diagram, top + big * 0.2m, diagram, h - big * 0.2m - line * 1.4m);
    }

    /// <summary>The part with its length across and its front edge at the bottom; banded edges are thick.</summary>
    private static void Diagram(List<Shape> shapes, PartDrawing d, decimal x, decimal y, decimal width, decimal height)
    {
        // As the part, but at least a third as high as wide so that it can be seen.
        var ratio = d.Finished.Length == 0m ? 1m : Math.Clamp(d.Finished.Width / d.Finished.Length, 0.33m, 1m);
        var (w, h) = (width, width * ratio);
        if (h > height) (w, h) = (height / ratio, height);
        var (dx, dy) = (x + (width - w) / 2, y + (height - h) / 2);

        shapes.Add(new RectShape(dx, dy, w, h, new Pen(0.2m, Rgb.Gray(120))));
        var band = new Pen(0.9m, Rgb.Black);
        const decimal inset = 0.45m;
        if (d.Banding.Start is not null) shapes.Add(new LineShape(dx + inset, dy, dx + inset, dy + h, band));
        if (d.Banding.End is not null) shapes.Add(new LineShape(dx + w - inset, dy, dx + w - inset, dy + h, band));
        if (d.Banding.Front is not null) shapes.Add(new LineShape(dx, dy + h - inset, dx + w, dy + h - inset, band));
        if (d.Banding.Back is not null) shapes.Add(new LineShape(dx, dy + inset, dx + w, dy + inset, band));

        if (d.Grain == GrainDirection.None) return;
        var pen = new Pen(0.2m, Rgb.Gray(110));
        var (cx, cy) = (dx + w / 2, dy + h / 2);
        if (d.Grain == GrainDirection.AlongLength)
        {
            var half = w * 0.3m;
            shapes.Add(new LineShape(cx - half, cy, cx + half, cy, pen));
            shapes.Add(new LineShape(cx + half, cy, cx + half - 1m, cy - 0.6m, pen));
            shapes.Add(new LineShape(cx + half, cy, cx + half - 1m, cy + 0.6m, pen));
            shapes.Add(new LineShape(cx - half, cy, cx - half + 1m, cy - 0.6m, pen));
            shapes.Add(new LineShape(cx - half, cy, cx - half + 1m, cy + 0.6m, pen));
        }
        else
        {
            var half = h * 0.3m;
            shapes.Add(new LineShape(cx, cy - half, cx, cy + half, pen));
            shapes.Add(new LineShape(cx, cy - half, cx - 0.6m, cy - half + 1m, pen));
            shapes.Add(new LineShape(cx, cy - half, cx + 0.6m, cy - half + 1m, pen));
            shapes.Add(new LineShape(cx, cy + half, cx - 0.6m, cy + half - 1m, pen));
            shapes.Add(new LineShape(cx, cy + half, cx + 0.6m, cy + half - 1m, pen));
        }
    }

    /// <summary>Such as "3 × 8 labels of 70 × 37 mm".</summary>
    public static string Describe(LabelFormat format, DrawingWords words) => words.Format("LabelFormat",
        format.Columns.ToString(CultureInfo.CurrentCulture), format.Rows.ToString(CultureInfo.CurrentCulture),
        words.Number(format.Width), words.Number(format.Height));
}
