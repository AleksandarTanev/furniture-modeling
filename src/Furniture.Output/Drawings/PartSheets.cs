using Furniture.Core.Drawings;
using Furniture.Core.Parts;
using Furniture.Output.Pdf;

namespace Furniture.Output.Drawings;

/// <summary>What every page shows besides the part.</summary>
/// <param name="Date">As it is printed.</param>
public sealed record SheetInfo(string Project, PaperSize Paper, string Date);

/// <summary>
/// Lays out part drawings on pages: the views at a standard scale with their dimensions on the left, the title block and
/// the table of holes and grooves on the right. A table that does not fit continues on the next page.
/// </summary>
public static class PartSheets
{
    /// <summary>Scales that fit are tried from large to small.</summary>
    public static IReadOnlyList<int> Scales { get; } = [1, 2, 5, 10, 20, 25, 50, 100, 200];

    private const decimal Margin = 10m;
    private const decimal Gap = 5m;
    private const decimal Text = 2.5m;
    private const decimal Small = 2.2m;
    private const decimal Title = 4.5m;
    private const decimal Line = 1.4m;

    // Room around a view: dimensions and the names of the edges.
    private const decimal PadLeft = 22m;
    private const decimal PadBottom = 21m;
    private const decimal PadRight = 9m;
    private const decimal PadTop = 13m;

    /// <summary>The colors of the 3D view (MarkColors), so that a hole has the same color on the screen and on paper.</summary>
    public static Rgb ColorOf(HolePurpose purpose) => purpose switch
    {
        HolePurpose.Dowel => new(40, 140, 60),
        HolePurpose.Screw => new(190, 50, 40),
        HolePurpose.Cam => new(120, 60, 160),
        HolePurpose.ShelfPin => new(0, 130, 150),
        HolePurpose.Hinge => new(140, 140, 0),
        HolePurpose.Slide => new(50, 70, 170),
        _ => new(31, 26, 20),
    };

    public static Rgb BandColor { get; } = new(230, 140, 20);

    public static IReadOnlyList<DrawingPage> Layout(
        IReadOnlyList<PartDrawing> drawings, SheetInfo info, DrawingWords words, DrawingFonts fonts)
    {
        var pages = drawings.SelectMany(d => new Sheet(d, info, words, fonts).Pages()).ToList();
        return pages.Select((shapes, i) =>
        {
            var (w, h) = Paper.Of(info.Paper);
            shapes.Add(new TextShape(w - Margin - 2m, h - Margin - 2m, words.Format("DrawingPage", i + 1, pages.Count), Text,
                Align: TextAlign.Right));
            return new DrawingPage(w, h, shapes);
        }).ToList();
    }

    /// <summary>The largest standard scale at which the views fit, as 1:n, and whether they are side by side.</summary>
    public static (int Scale, bool SideBySide) ScaleFor(IReadOnlyList<FaceView> views, decimal width, decimal height)
    {
        foreach (var scale in Scales)
        {
            var sizes = views.Select(v => (W: v.Width / scale + PadLeft + PadRight, H: v.Height / scale + PadTop + PadBottom))
                .ToList();
            if (sizes.Sum(s => s.W) <= width && sizes.Max(s => s.H) <= height) return (scale, true);
            if (sizes.Max(s => s.W) <= width && sizes.Sum(s => s.H) <= height) return (scale, false);
        }

        return (Scales[^1], true);
    }

    /// <summary>
    /// Sorted values as text: "37, 280, 523", or "100 to 612, every 32" for three or more with equal steps.
    /// </summary>
    public static string ListOf(IReadOnlyList<decimal> values, DrawingWords words)
    {
        if (values.Count >= 3 && values.Zip(values.Skip(1), (a, b) => b - a).Distinct().Count() == 1)
            return words.Format("DrawingEvery", words.Number(values[0]), words.Number(values[^1]), words.Number(values[1] - values[0]));
        return string.Join(", ", values.Select(words.Number));
    }

    /// <summary>A row of the table: a colored mark, what it is, and its positions.</summary>
    private sealed record TableRow(Rgb? Mark, string What, string X, string Y, bool Heading = false);

    private sealed class Sheet(PartDrawing drawing, SheetInfo info, DrawingWords words, DrawingFonts fonts)
    {
        private readonly decimal _pageWidth = Paper.Of(info.Paper).Width;
        private readonly decimal _pageHeight = Paper.Of(info.Paper).Height;

        private decimal ColumnWidth => info.Paper == PaperSize.A3 ? 125m : 105m;

        private decimal ColumnLeft => _pageWidth - Margin - ColumnWidth;

        public IEnumerable<List<Shape>> Pages()
        {
            var rows = Rows();
            var first = true;
            var index = 0;
            do
            {
                var shapes = new List<Shape>();
                Frame(shapes);
                var scale = Views(shapes);
                var y = TitleBlock(shapes, scale, continued: !first);
                index = Table(shapes, rows, index, y);
                first = false;
                yield return shapes;
            }
            while (index < rows.Count);
        }

        private void Frame(List<Shape> shapes)
        {
            shapes.Add(new RectShape(Margin, Margin, _pageWidth - 2 * Margin, _pageHeight - 2 * Margin, Pen.Normal));
            shapes.Add(new LineShape(ColumnLeft - Gap / 2, Margin, ColumnLeft - Gap / 2, _pageHeight - Margin, Pen.Thin));
        }

        private static string Letter(int view) => ((char)('A' + view)).ToString();

        // ---- Views -------------------------------------------------------------------------------------------------

        private int Views(List<Shape> shapes)
        {
            var (left, top) = (Margin + 3m, Margin + 3m);
            var (width, height) = (ColumnLeft - Gap - left, _pageHeight - Margin - 3m - top);
            var views = drawing.Views;
            var (scale, sideBySide) = ScaleFor(views, width, height);
            var (x, y) = (left, top);
            for (var i = 0; i < views.Count; i++)
            {
                var view = views[i];
                View(shapes, view, Letter(i), x + PadLeft, y + PadTop, scale);
                if (sideBySide) x += view.Width / scale + PadLeft + PadRight;
                else y += view.Height / scale + PadTop + PadBottom;
            }

            return scale;
        }

        /// <param name="left">Left edge of the part on paper.</param>
        /// <param name="top">Top edge of the part on paper.</param>
        private void View(List<Shape> shapes, FaceView view, string letter, decimal left, decimal top, int scale)
        {
            var (w, h) = (view.Width / scale, view.Height / scale);
            var (right, bottom) = (left + w, top + h);
            decimal Px(decimal x) => left + x / scale;
            decimal Py(decimal y) => bottom - y / scale;

            shapes.Add(new TextShape(left, top - 8.5m, words.Format("DrawingView", letter, words.Side(view.SeenFrom)), Text, Bold: true));

            foreach (var groove in view.Grooves)
                shapes.Add(new RectShape(Px(groove.X), Py(groove.Y + groove.Height), groove.Width / scale, groove.Height / scale,
                    Pen.Thin, Rgb.Gray(215)));

            shapes.Add(new RectShape(left, top, w, h, Pen.Normal));

            // Bands: a thick line just inside the edge.
            const decimal band = 0.8m;
            if (view.Bands.Left is not null) shapes.Add(new LineShape(left + band / 2, top, left + band / 2, bottom, new(band, BandColor)));
            if (view.Bands.Right is not null) shapes.Add(new LineShape(right - band / 2, top, right - band / 2, bottom, new(band, BandColor)));
            if (view.Bands.Bottom is not null) shapes.Add(new LineShape(left, bottom - band / 2, right, bottom - band / 2, new(band, BandColor)));
            if (view.Bands.Top is not null) shapes.Add(new LineShape(left, top + band / 2, right, top + band / 2, new(band, BandColor)));

            Grain(shapes, view, left, top, w, h);

            foreach (var hole in view.EdgeHoles)
            {
                var pen = new Pen(0.18m, ColorOf(hole.Purpose), Dashed: true);
                var length = (hole.Depth ?? (hole.Edge is ViewEdge.Left or ViewEdge.Right ? view.Width : view.Height)) / scale;
                var d = hole.Diameter / scale;
                shapes.Add(hole.Edge switch
                {
                    ViewEdge.Left => new RectShape(left, Py(hole.Along) - d / 2, length, d, pen),
                    ViewEdge.Right => new RectShape(right - length, Py(hole.Along) - d / 2, length, d, pen),
                    ViewEdge.Bottom => new RectShape(Px(hole.Along) - d / 2, bottom - length, d, length, pen),
                    _ => new RectShape(Px(hole.Along) - d / 2, top, d, length, pen),
                });
            }

            foreach (var hole in view.Holes)
            {
                var (cx, cy) = (Px(hole.X), Py(hole.Y));
                var r = Math.Max(hole.Diameter / 2 / scale, 0.35m);
                var pen = new Pen(0.2m, ColorOf(hole.Purpose));
                shapes.Add(new CircleShape(cx, cy, r, pen, hole.Depth is null ? null : Rgb.Gray(255)));
                if (hole.Depth is null)
                {
                    shapes.Add(new LineShape(cx - r, cy, cx + r, cy, pen));
                    shapes.Add(new LineShape(cx, cy - r, cx, cy + r, pen));
                }
            }

            Ordinates(shapes, view, left, bottom, scale);
            Overall(shapes, view, left, top, right, bottom);
            EdgeNames(shapes, view, left, top, right, bottom);
        }

        private void Grain(List<Shape> shapes, FaceView view, decimal left, decimal top, decimal w, decimal h)
        {
            if (view.Grain == ViewGrain.None) return;
            var pen = new Pen(0.25m, Rgb.Gray(140));
            var (cx, cy) = (left + w / 2, top + h / 2);
            var horizontal = view.Grain == ViewGrain.Horizontal;
            var half = Math.Min((horizontal ? w : h) * 0.2m, 20m);
            if (half < 3m) return;
            const decimal head = 1.5m;
            if (horizontal)
            {
                shapes.Add(new LineShape(cx - half, cy, cx + half, cy, pen));
                foreach (var (tip, dir) in new[] { (cx - half, 1m), (cx + half, -1m) })
                {
                    shapes.Add(new LineShape(tip, cy, tip + dir * head, cy - head * 0.6m, pen));
                    shapes.Add(new LineShape(tip, cy, tip + dir * head, cy + head * 0.6m, pen));
                }

                shapes.Add(new TextShape(cx, cy - 1m, words.Word("DrawingGrainArrow"), Small, Align: TextAlign.Center, Color: Rgb.Gray(120)));
            }
            else
            {
                shapes.Add(new LineShape(cx, cy - half, cx, cy + half, pen));
                foreach (var (tip, dir) in new[] { (cy - half, 1m), (cy + half, -1m) })
                {
                    shapes.Add(new LineShape(cx, tip, cx - head * 0.6m, tip + dir * head, pen));
                    shapes.Add(new LineShape(cx, tip, cx + head * 0.6m, tip + dir * head, pen));
                }

                shapes.Add(new TextShape(cx - 1m, cy, words.Word("DrawingGrainArrow"), Small, Align: TextAlign.Center, Upward: true,
                    Color: Rgb.Gray(120)));
            }
        }

        /// <summary>
        /// The positions of holes and grooves, measured from the lower left corner, below and left of the view. A value too
        /// close to the one before it is left out on the drawing; the table has all of them.
        /// </summary>
        private void Ordinates(List<Shape> shapes, FaceView view, decimal left, decimal bottom, int scale)
        {
            var xs = view.Holes.Select(h => h.X)
                .Concat(view.Grooves.Where(g => !g.Horizontal).SelectMany(g => new[] { g.X, g.X + g.Width }))
                .Concat(view.Grooves.Where(g => g.Horizontal).SelectMany(g => new[] { g.X, g.X + g.Width }))
                .Concat(view.EdgeHoles.Where(e => e.Edge is ViewEdge.Bottom or ViewEdge.Top).Select(e => e.Along))
                .Where(x => x > 0m && x < view.Width).Distinct().Order().ToList();
            var ys = view.Holes.Select(h => h.Y)
                .Concat(view.Grooves.SelectMany(g => new[] { g.Y, g.Y + g.Height }))
                .Concat(view.EdgeHoles.Where(e => e.Edge is ViewEdge.Left or ViewEdge.Right).Select(e => e.Along))
                .Where(y => y > 0m && y < view.Height).Distinct().Order().ToList();

            var room = Small * 1.15m;
            decimal? last = null;
            foreach (var x in xs)
            {
                var px = left + x / scale;
                if (px - last < room) continue;
                last = px;
                shapes.Add(new LineShape(px, bottom, px, bottom + 1.2m, Pen.Thin));
                shapes.Add(new TextShape(px + Small * 0.35m, bottom + 1.6m, words.Number(x), Small, Align: TextAlign.Right, Upward: true));
            }

            last = null;
            foreach (var y in ys)
            {
                var py = bottom - y / scale;
                if (last - py < room) continue;
                last = py;
                shapes.Add(new LineShape(left - 1.2m, py, left, py, Pen.Thin));
                shapes.Add(new TextShape(left - 1.6m, py + Small * 0.35m, words.Number(y), Small, Align: TextAlign.Right));
            }
        }

        /// <summary>The size of the part, with dimension lines below and left of the ordinates.</summary>
        private void Overall(List<Shape> shapes, FaceView view, decimal left, decimal top, decimal right, decimal bottom)
        {
            var below = bottom + 12m;
            shapes.Add(new LineShape(left, below, right, below, Pen.Thin));
            shapes.Add(new LineShape(left, bottom + 1.5m, left, below + 1.5m, Pen.Thin));
            shapes.Add(new LineShape(right, bottom + 1.5m, right, below + 1.5m, Pen.Thin));
            Ticks(shapes, left, below, right, below);
            shapes.Add(new TextShape((left + right) / 2, below - 0.7m, words.Number(view.Width), Text, Bold: true, Align: TextAlign.Center));

            var beside = left - 12m;
            shapes.Add(new LineShape(beside, top, beside, bottom, Pen.Thin));
            shapes.Add(new LineShape(left - 1.5m, top, beside - 1.5m, top, Pen.Thin));
            shapes.Add(new LineShape(left - 1.5m, bottom, beside - 1.5m, bottom, Pen.Thin));
            Ticks(shapes, beside, top, beside, bottom);
            shapes.Add(new TextShape(beside - 0.7m, (top + bottom) / 2, words.Number(view.Height), Text, Bold: true,
                Align: TextAlign.Center, Upward: true));
        }

        /// <summary>Oblique ticks at both ends of a dimension line.</summary>
        private static void Ticks(List<Shape> shapes, decimal x1, decimal y1, decimal x2, decimal y2)
        {
            const decimal t = 0.9m;
            var pen = new Pen(0.3m, Rgb.Black);
            foreach (var (x, y) in new[] { (x1, y1), (x2, y2) }) shapes.Add(new LineShape(x - t, y + t, x + t, y - t, pen));
        }

        /// <summary>The side of the cabinet at each edge, with its band.</summary>
        private void EdgeNames(List<Shape> shapes, FaceView view, decimal left, decimal top, decimal right, decimal bottom)
        {
            string Name(ViewEdge edge) => words.Side(view.Sides[edge]).ToUpperInvariant()
                + (view.Bands[edge] is { } band ? " — " + band.Name : "");
            var center = (left + right) / 2;
            var middle = (top + bottom) / 2;
            shapes.Add(new TextShape(center, top - 1.5m, Name(ViewEdge.Top), Small, Align: TextAlign.Center));
            shapes.Add(new TextShape(center, bottom + 18.5m, Name(ViewEdge.Bottom), Small, Align: TextAlign.Center));
            shapes.Add(new TextShape(left - 17.5m, middle, Name(ViewEdge.Left), Small, Align: TextAlign.Center, Upward: true));
            shapes.Add(new TextShape(right + 1.5m + Small * 0.8m, middle, Name(ViewEdge.Right), Small, Align: TextAlign.Center,
                Upward: true));
        }

        // ---- Title block and table ----------------------------------------------------------------------------------

        /// <summary>Returns where the table begins.</summary>
        private decimal TitleBlock(List<Shape> shapes, int scale, bool continued)
        {
            var (x, width) = (ColumnLeft, ColumnWidth);
            var y = Margin + 3m + Title;
            var heading = words.Format("DrawingPart", drawing.Label) + " " + words.PartName(drawing)
                + (continued ? " " + words.Word("DrawingContinued") : "");
            foreach (var line in Wrap(heading, width, Title, bold: true))
            {
                shapes.Add(new TextShape(x, y, line, Title, Bold: true));
                y += Title * Line;
            }

            var view = drawing.Views[0];
            var bands = Enum.GetValues<ViewEdge>().Where(e => view.Bands[e] is not null)
                .Select(e => $"{words.Side(view.Sides[e])}: {view.Bands[e]!.Name} ({words.Number(view.Bands[e]!.Thickness)})")
                .ToList();
            var fields = new (string Key, string Value)[]
            {
                ("DrawingProject", info.Project),
                ("DrawingQuantity", drawing.Quantity.ToString(System.Globalization.CultureInfo.CurrentCulture)),
                ("DrawingIds", string.Join(", ", drawing.Parts.Select(p => p.Value.ToString("N")[..8]))),
                ("DrawingMaterial", $"{drawing.Material.Name}, {words.Number(drawing.Material.Thickness)}"),
                ("DrawingFinished", Size(drawing.Finished)),
                ("DrawingCut", Size(drawing.Cut)),
                ("DrawingGrain", words.Grain(drawing.Grain)),
                ("DrawingBands", bands.Count == 0 ? words.Word("DrawingNoBands") : string.Join("; ", bands)),
                ("DrawingScale", "1:" + scale.ToString(System.Globalization.CultureInfo.InvariantCulture) + "   " + info.Paper),
                ("DrawingDate", info.Date),
            };

            y += 1m;
            const decimal label = 27m;
            foreach (var (key, value) in fields)
            {
                shapes.Add(new TextShape(x, y, words.Word(key), Text, Color: Rgb.Gray(90)));
                var bold = key is "DrawingFinished" or "DrawingCut" or "DrawingQuantity";
                foreach (var line in Wrap(value, width - label, Text, bold))
                {
                    shapes.Add(new TextShape(x + label, y, line, Text, Bold: bold));
                    y += Text * Line;
                }
            }

            y += 0.5m;
            foreach (var line in Wrap(words.Word("DrawingNote"), width, Small, bold: false))
            {
                shapes.Add(new TextShape(x, y, line, Small, Color: Rgb.Gray(60)));
                y += Small * Line;
            }

            shapes.Add(new LineShape(x, y, x + width, y, Pen.Thin));
            return y + 2m + Text;
        }

        private string Size(PanelSize size) => words.Format("DrawingSize", words.Number(size.Length), words.Number(size.Width));

        /// <summary>Writes rows from index until the page is full; returns the first row that did not fit.</summary>
        private int Table(List<Shape> shapes, IReadOnlyList<TableRow> rows, int index, decimal y)
        {
            var (x, width) = (ColumnLeft, ColumnWidth);
            var bottom = _pageHeight - Margin - 6m;
            var (what, along) = (width * 0.44m, width * 0.25m);
            var start = index;
            for (; index < rows.Count; index++)
            {
                var row = rows[index];
                var lines = row.Heading
                    ? Wrap(row.What, width, Text, bold: true).Select(l => (l, "", "")).ToList()
                    : Columns(Wrap(row.What, what - 3m, Small, false), Wrap(row.X, along - 1m, Small, false),
                        Wrap(row.Y, width - what - along, Small, false));
                var size = row.Heading ? Text : Small;
                var height = lines.Count * size * Line + (row.Heading ? 1.5m : 0.4m);

                // A heading needs a row after it on the same page.
                var needed = height + (row.Heading ? Small * Line : 0m);
                if (y + needed > bottom && index > start) break;

                if (row.Heading) y += 1m;
                if (row.Mark is { } mark) shapes.Add(new CircleShape(x + 0.9m, y - size * 0.35m, 0.9m, null, mark));
                foreach (var (a, b, c) in lines)
                {
                    if (row.Heading) shapes.Add(new TextShape(x, y, a, Text, Bold: true));
                    else
                    {
                        shapes.Add(new TextShape(x + 3m, y, a, Small));
                        shapes.Add(new TextShape(x + what, y, b, Small));
                        shapes.Add(new TextShape(x + what + along, y, c, Small));
                    }

                    y += size * Line;
                }

                y += row.Heading ? 0.5m : 0.4m;
            }

            return index;
        }

        private static List<(string, string, string)> Columns(List<string> a, List<string> b, List<string> c) =>
            Enumerable.Range(0, Math.Max(a.Count, Math.Max(b.Count, c.Count)))
                .Select(i => (i < a.Count ? a[i] : "", i < b.Count ? b[i] : "", i < c.Count ? c[i] : "")).ToList();

        /// <summary>The table: for each view its holes, grooves and the holes in the edges.</summary>
        private List<TableRow> Rows()
        {
            var rows = new List<TableRow>();
            for (var i = 0; i < drawing.Views.Count; i++)
            {
                var view = drawing.Views[i];
                rows.Add(new TableRow(null, words.Format("DrawingMeasured", Letter(i), words.Side(view.Sides.Left),
                    words.Side(view.Sides.Bottom)), "", "", Heading: true));

                foreach (var group in view.Holes.GroupBy(h => (h.Purpose, h.Diameter, h.Depth)).OrderBy(g => g.Key.Purpose))
                {
                    // Columns with the same heights become one row.
                    var columns = group.GroupBy(h => h.X).Select(c => (X: c.Key, Ys: c.Select(h => h.Y).Order().ToList()))
                        .GroupBy(c => string.Join(";", c.Ys), c => c)
                        .Select(g => (Xs: g.Select(c => c.X).Order().ToList(), g.First().Ys));
                    foreach (var (xs, ys) in columns)
                        rows.Add(new TableRow(ColorOf(group.Key.Purpose),
                            $"{xs.Count * ys.Count}× {HoleText(group.Key.Diameter, group.Key.Depth)} {words.Purpose(group.Key.Purpose)}",
                            "x " + ListOf(xs, words), "y " + ListOf(ys, words)));
                }

                foreach (var g in view.Grooves)
                    rows.Add(new TableRow(Rgb.Gray(150),
                        words.Format(g.IsRebate ? "DrawingRebate" : "DrawingGroove", words.Number(g.Horizontal ? g.Height : g.Width),
                            words.Number(g.Depth)),
                        "x " + words.Format("DrawingRange", words.Number(g.X), words.Number(g.X + g.Width)),
                        "y " + words.Format("DrawingRange", words.Number(g.Y), words.Number(g.Y + g.Height))));

                foreach (var group in view.EdgeHoles.GroupBy(h => (h.Edge, h.FromFace, h.Purpose, h.Diameter, h.Depth))
                    .OrderBy(g => g.Key.Edge).ThenBy(g => g.Key.Purpose))
                {
                    var along = ListOf(group.Select(h => h.Along).Order().ToList(), words);
                    var across = words.Format("DrawingFromFace", words.Number(group.Key.FromFace));
                    var horizontal = group.Key.Edge is ViewEdge.Bottom or ViewEdge.Top;
                    rows.Add(new TableRow(ColorOf(group.Key.Purpose),
                        $"{group.Count()}× {HoleText(group.Key.Diameter, group.Key.Depth)} {words.Purpose(group.Key.Purpose)}, "
                        + words.Format("DrawingInEdge", words.Side(view.Sides[group.Key.Edge])),
                        horizontal ? "x " + along : across, horizontal ? across : "y " + along));
                }

                if (view.Holes.Count == 0 && view.Grooves.Count == 0 && view.EdgeHoles.Count == 0)
                    rows.Add(new TableRow(null, words.Word("DrawingNothing"), "", ""));
            }

            return rows;
        }

        private string HoleText(decimal diameter, decimal? depth) => depth is { } d
            ? words.Format("DrawingHole", words.Number(diameter), words.Number(d))
            : words.Format("DrawingHoleThrough", words.Number(diameter));

        /// <summary>Breaks a text into lines at spaces; a word longer than a line is broken anywhere.</summary>
        private List<string> Wrap(string text, decimal width, decimal size, bool bold)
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
    }
}
