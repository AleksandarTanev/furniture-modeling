using Furniture.Output.Pdf;

namespace Furniture.Output.Drawings;

/// <summary>A row of a table on a sheet.</summary>
/// <param name="Cells">One text for each column. A heading has one, over the whole width.</param>
/// <param name="Mark">A colored dot before the row, or null.</param>
public sealed record TableLine(IReadOnlyList<string> Cells, Rgb? Mark = null, bool Heading = false);

/// <summary>What all sheets have in common: sizes of text and margins, the frame, tables and wrapped text.</summary>
internal sealed class SheetKit(SheetInfo info, DrawingWords words, DrawingFonts fonts)
{
    public const decimal Margin = 10m;
    public const decimal Gap = 5m;
    public const decimal Text = 2.5m;
    public const decimal Small = 2.2m;
    public const decimal Title = 4.5m;
    public const decimal Line = 1.4m;

    public SheetInfo Info => info;

    public DrawingWords Words => words;

    public DrawingFonts Fonts => fonts;

    public decimal PageWidth { get; } = Paper.Of(info.Paper).Width;

    public decimal PageHeight { get; } = Paper.Of(info.Paper).Height;

    public decimal ColumnWidth => info.Paper == PaperSize.A3 ? 125m : 105m;

    /// <summary>The left edge of the column of text at the right.</summary>
    public decimal ColumnLeft => PageWidth - Margin - ColumnWidth;

    /// <summary>The room for views at the left.</summary>
    public (decimal Left, decimal Top, decimal Width, decimal Height) DrawingArea =>
        (Margin + 3m, Margin + 3m, ColumnLeft - Gap - Margin - 3m, PageHeight - 2 * Margin - 6m);

    /// <summary>Where a table must end.</summary>
    public decimal TableBottom => PageHeight - Margin - 6m;

    public void Frame(List<Shape> shapes)
    {
        shapes.Add(new RectShape(Margin, Margin, PageWidth - 2 * Margin, PageHeight - 2 * Margin, Pen.Normal));
        shapes.Add(new LineShape(ColumnLeft - Gap / 2, Margin, ColumnLeft - Gap / 2, PageHeight - Margin, Pen.Thin));
    }

    /// <summary>A heading at the top of the column; returns where the text below it begins.</summary>
    public decimal Heading(List<Shape> shapes, string text)
    {
        var y = Margin + 3m + Title;
        foreach (var line in Wrap(text, ColumnWidth, Title, bold: true))
        {
            shapes.Add(new TextShape(ColumnLeft, y, line, Title, Bold: true));
            y += Title * Line;
        }

        return y + 1m;
    }

    /// <summary>Names and values below each other; returns where the text below them begins.</summary>
    public decimal Fields(List<Shape> shapes, decimal y, IEnumerable<(string Name, string Value, bool Bold)> fields)
    {
        const decimal label = 27m;
        foreach (var (name, value, bold) in fields)
        {
            shapes.Add(new TextShape(ColumnLeft, y, name, Text, Color: Rgb.Gray(90)));
            foreach (var line in Wrap(value, ColumnWidth - label, Text, bold))
            {
                shapes.Add(new TextShape(ColumnLeft + label, y, line, Text, Bold: bold));
                y += Text * Line;
            }
        }

        return y;
    }

    /// <summary>A small gray note and a line under it; returns where the text below begins.</summary>
    public decimal Note(List<Shape> shapes, decimal y, string text)
    {
        y += 0.5m;
        foreach (var line in Wrap(text, ColumnWidth, Small, bold: false))
        {
            shapes.Add(new TextShape(ColumnLeft, y, line, Small, Color: Rgb.Gray(60)));
            y += Small * Line;
        }

        shapes.Add(new LineShape(ColumnLeft, y, ColumnLeft + ColumnWidth, y, Pen.Thin));
        return y + 2m + Text;
    }

    /// <summary>
    /// Writes rows from index until the column is full, and returns the first row that did not fit.
    /// The widths are parts of the column; the last column takes the rest.
    /// </summary>
    public int Table(List<Shape> shapes, IReadOnlyList<TableLine> rows, int index, decimal y, IReadOnlyList<decimal> widths)
    {
        var x = ColumnLeft;
        var indent = rows.Any(r => r.Mark is not null) ? 3m : 0m;
        var lefts = new List<decimal> { x + indent };
        foreach (var w in widths.SkipLast(1)) lefts.Add(lefts[^1] + w * ColumnWidth - (lefts.Count == 1 ? indent : 0m));
        decimal WidthOf(int column) =>
            (column + 1 < lefts.Count ? lefts[column + 1] : x + ColumnWidth) - lefts[column] - 1m;

        var start = index;
        for (; index < rows.Count; index++)
        {
            var row = rows[index];
            var size = row.Heading ? Text : Small;
            var cells = row.Heading
                ? [Wrap(row.Cells[0], ColumnWidth, Text, bold: true)]
                : row.Cells.Select((c, i) => Wrap(c, WidthOf(i), Small, bold: false)).ToList();
            var lines = cells.Max(c => c.Count);
            var height = lines * size * Line + (row.Heading ? 1.5m : 0.4m);

            // A heading needs a row after it on the same page.
            if (y + height + (row.Heading ? Small * Line : 0m) > TableBottom && index > start) break;

            if (row.Heading) y += 1m;
            if (row.Mark is { } mark) shapes.Add(new CircleShape(x + 0.9m, y - size * 0.35m, 0.9m, null, mark));
            for (var l = 0; l < lines; l++)
            {
                for (var c = 0; c < cells.Count; c++)
                    if (l < cells[c].Count && cells[c][l].Length > 0)
                        shapes.Add(new TextShape(row.Heading ? x : lefts[c], y, cells[c][l], size, Bold: row.Heading));
                y += size * Line;
            }

            y += row.Heading ? 0.5m : 0.4m;
        }

        return index;
    }

    /// <summary>A dimension line with ticks and its value above or left of it.</summary>
    /// <param name="place">
    /// Where a value that is longer than its line goes: -1 before the start, 1 after the end, 0 off the line in the middle.
    /// For a vertical line the start is the lower end.
    /// </param>
    public void Dimension(
        List<Shape> shapes, decimal x1, decimal y1, decimal x2, decimal y2, decimal value, bool bold = false, int place = 1)
    {
        shapes.Add(new LineShape(x1, y1, x2, y2, Pen.Thin));
        const decimal t = 0.9m;
        var pen = new Pen(0.3m, Rgb.Black);
        foreach (var (x, y) in new[] { (x1, y1), (x2, y2) }) shapes.Add(new LineShape(x - t, y + t, x + t, y - t, pen));
        var size = bold ? Text : Small;
        var text = words.Number(value);
        var length = Math.Max(Math.Abs(x2 - x1), Math.Abs(y2 - y1));

        // A value longer than its line is written beside it.
        var outside = fonts.Width(text, size, bold) + 1m > length;
        if (y1 == y2)
        {
            var (low, high) = (Math.Min(x1, x2), Math.Max(x1, x2));
            shapes.Add(!outside ? new TextShape((low + high) / 2, y1 - 0.7m, text, size, bold, TextAlign.Center)
                : place switch
                {
                    < 0 => new TextShape(low - 1.2m, y1 + size * 0.35m, text, size, bold, TextAlign.Right),
                    > 0 => new TextShape(high + 1.2m, y1 + size * 0.35m, text, size, bold),
                    _ => new TextShape((low + high) / 2, y1 - 2.4m, text, size, bold, TextAlign.Center),
                });
        }
        else
        {
            var (upper, lower) = (Math.Min(y1, y2), Math.Max(y1, y2));
            shapes.Add(!outside ? new TextShape(x1 - 0.7m, (upper + lower) / 2, text, size, bold, TextAlign.Center, Upward: true)
                : place switch
                {
                    < 0 => new TextShape(x1 + size * 0.35m, lower + 1.2m, text, size, bold, TextAlign.Right, Upward: true),
                    > 0 => new TextShape(x1 + size * 0.35m, upper - 1.2m, text, size, bold, TextAlign.Left, Upward: true),
                    _ => new TextShape(x1 - 2.4m, (upper + lower) / 2, text, size, bold, TextAlign.Center, Upward: true),
                });
        }
    }

    /// <summary>Breaks a text into lines at spaces; a word longer than a line is broken anywhere.</summary>
    public List<string> Wrap(string text, decimal width, decimal size, bool bold)
    {
        var lines = new List<string>();
        var line = "";
        foreach (var word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var candidate = line.Length == 0 ? word : line + " " + word;
            if (fonts.Width(candidate, size, bold) <= width)
            {
                line = candidate;
                continue;
            }

            if (line.Length > 0) lines.Add(line);
            line = word;
            while (line.Length > 1 && fonts.Width(line, size, bold) > width)
            {
                var fit = line.Length - 1;
                while (fit > 1 && fonts.Width(line[..fit], size, bold) > width) fit--;
                lines.Add(line[..fit]);
                line = line[fit..];
            }
        }

        if (line.Length > 0 || lines.Count == 0) lines.Add(line);
        return lines;
    }

    /// <summary>Adds "Page n of m" to every page.</summary>
    public static IReadOnlyList<DrawingPage> Number(IReadOnlyList<List<Shape>> pages, SheetInfo info, DrawingWords words)
    {
        var (w, h) = Paper.Of(info.Paper);
        return pages.Select((shapes, i) =>
        {
            shapes.Add(new TextShape(w - Margin - 2m, h - Margin - 2m, words.Format("DrawingPage", i + 1, pages.Count), Text,
                Align: TextAlign.Right));
            return new DrawingPage(w, h, shapes);
        }).ToList();
    }
}
