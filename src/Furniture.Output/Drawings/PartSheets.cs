using System.Globalization;
using Furniture.Core.Drawings;
using Furniture.Core.Parts;
using Furniture.Output.Pdf;
using static Furniture.Output.Drawings.SheetKit;

namespace Furniture.Output.Drawings;

/// <summary>What every page shows besides the drawing.</summary>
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

    /// <summary>The pages of the drawings, numbered.</summary>
    public static IReadOnlyList<DrawingPage> Layout(
        IReadOnlyList<PartDrawing> drawings, SheetInfo info, DrawingWords words, DrawingFonts fonts) =>
        Number(Pages(drawings, info, words, fonts).ToList(), info, words);

    /// <summary>The pages without numbers, to be put together with others.</summary>
    internal static IEnumerable<List<Shape>> Pages(
        IReadOnlyList<PartDrawing> drawings, SheetInfo info, DrawingWords words, DrawingFonts fonts)
    {
        var kit = new SheetKit(info, words, fonts);
        return drawings.SelectMany(d => new Sheet(d, kit).Pages());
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

    private sealed class Sheet(PartDrawing drawing, SheetKit kit)
    {
        private DrawingWords Words => kit.Words;

        public IEnumerable<List<Shape>> Pages()
        {
            var rows = Rows();
            var first = true;
            var index = 0;
            do
            {
                var shapes = new List<Shape>();
                kit.Frame(shapes);
                var scale = Views(shapes);
                var y = TitleBlock(shapes, scale, continued: !first);
                index = kit.Table(shapes, rows, index, y, [0.44m, 0.25m, 0.31m]);
                first = false;
                yield return shapes;
            }
            while (index < rows.Count);
        }

        private static string Letter(int view) => ((char)('A' + view)).ToString();

        // ---- Views -------------------------------------------------------------------------------------------------

        private int Views(List<Shape> shapes)
        {
            var (left, top, width, height) = kit.DrawingArea;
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

            shapes.Add(new TextShape(left, top - 8.5m, Words.Format("DrawingView", letter, Words.Side(view.SeenFrom)), Text, Bold: true));

            foreach (var groove in view.Grooves)
                shapes.Add(new RectShape(Px(groove.X), Py(groove.Y + groove.Height), groove.Width / scale, groove.Height / scale,
                    Pen.Thin, Rgb.Gray(215)));

            shapes.Add(new RectShape(left, top, w, h, Pen.Normal));

            // Bands: a thick line just inside the edge.
            const decimal band = 0.8m;
            var bandPen = new Pen(band, BandColor);
            if (view.Bands.Left is not null) shapes.Add(new LineShape(left + band / 2, top, left + band / 2, bottom, bandPen));
            if (view.Bands.Right is not null) shapes.Add(new LineShape(right - band / 2, top, right - band / 2, bottom, bandPen));
            if (view.Bands.Bottom is not null) shapes.Add(new LineShape(left, bottom - band / 2, right, bottom - band / 2, bandPen));
            if (view.Bands.Top is not null) shapes.Add(new LineShape(left, top + band / 2, right, top + band / 2, bandPen));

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

                shapes.Add(new TextShape(cx, cy - 1m, Words.Word("DrawingGrainArrow"), Small, Align: TextAlign.Center, Color: Rgb.Gray(120)));
            }
            else
            {
                shapes.Add(new LineShape(cx, cy - half, cx, cy + half, pen));
                foreach (var (tip, dir) in new[] { (cy - half, 1m), (cy + half, -1m) })
                {
                    shapes.Add(new LineShape(cx, tip, cx - head * 0.6m, tip + dir * head, pen));
                    shapes.Add(new LineShape(cx, tip, cx + head * 0.6m, tip + dir * head, pen));
                }

                shapes.Add(new TextShape(cx - 1m, cy, Words.Word("DrawingGrainArrow"), Small, Align: TextAlign.Center, Upward: true,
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
                .Concat(view.Grooves.SelectMany(g => new[] { g.X, g.X + g.Width }))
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
                shapes.Add(new TextShape(px + Small * 0.35m, bottom + 1.6m, Words.Number(x), Small, Align: TextAlign.Right, Upward: true));
            }

            last = null;
            foreach (var y in ys)
            {
                var py = bottom - y / scale;
                if (last - py < room) continue;
                last = py;
                shapes.Add(new LineShape(left - 1.2m, py, left, py, Pen.Thin));
                shapes.Add(new TextShape(left - 1.6m, py + Small * 0.35m, Words.Number(y), Small, Align: TextAlign.Right));
            }
        }

        /// <summary>The size of the part, with dimension lines below and left of the ordinates.</summary>
        private void Overall(List<Shape> shapes, FaceView view, decimal left, decimal top, decimal right, decimal bottom)
        {
            var below = bottom + 12m;
            shapes.Add(new LineShape(left, bottom + 1.5m, left, below + 1.5m, Pen.Thin));
            shapes.Add(new LineShape(right, bottom + 1.5m, right, below + 1.5m, Pen.Thin));
            kit.Dimension(shapes, left, below, right, below, view.Width, bold: true);

            var beside = left - 12m;
            shapes.Add(new LineShape(left - 1.5m, top, beside - 1.5m, top, Pen.Thin));
            shapes.Add(new LineShape(left - 1.5m, bottom, beside - 1.5m, bottom, Pen.Thin));
            kit.Dimension(shapes, beside, top, beside, bottom, view.Height, bold: true);
        }

        /// <summary>The side of the cabinet at each edge, with its band.</summary>
        private void EdgeNames(List<Shape> shapes, FaceView view, decimal left, decimal top, decimal right, decimal bottom)
        {
            string Name(ViewEdge edge) => Words.Side(view.Sides[edge]).ToUpperInvariant()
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
            var y = kit.Heading(shapes, Words.Format("DrawingPart", drawing.Label) + " " + Words.PartName(drawing)
                + (continued ? " " + Words.Word("DrawingContinued") : ""));

            var view = drawing.Views[0];
            var bands = Enum.GetValues<ViewEdge>().Where(e => view.Bands[e] is not null)
                .Select(e => $"{Words.Side(view.Sides[e])}: {view.Bands[e]!.Name} ({Words.Number(view.Bands[e]!.Thickness)})")
                .ToList();
            y = kit.Fields(shapes, y,
            [
                (Words.Word("DrawingProject"), kit.Info.Project, false),
                (Words.Word("DrawingQuantity"), drawing.Quantity.ToString(CultureInfo.CurrentCulture), true),
                (Words.Word("DrawingIds"), string.Join(", ", drawing.Parts.Select(p => p.Value.ToString("N")[..8])), false),
                (Words.Word("DrawingMaterial"), $"{drawing.Material.Name}, {Words.Number(drawing.Material.Thickness)}", false),
                (Words.Word("DrawingFinished"), Size(drawing.Finished), true),
                (Words.Word("DrawingCut"), Size(drawing.Cut), true),
                (Words.Word("DrawingGrain"), Words.Grain(drawing.Grain), false),
                (Words.Word("DrawingBands"), bands.Count == 0 ? Words.Word("DrawingNoBands") : string.Join("; ", bands), false),
                (Words.Word("DrawingScale"), "1:" + scale.ToString(CultureInfo.InvariantCulture) + "   " + kit.Info.Paper, false),
                (Words.Word("DrawingDate"), kit.Info.Date, false),
            ]);
            return kit.Note(shapes, y, Words.Word("DrawingNote"));
        }

        private string Size(PanelSize size) => Words.Format("DrawingSize", Words.Number(size.Length), Words.Number(size.Width));

        /// <summary>The table: for each view its holes, grooves and the holes in the edges.</summary>
        private List<TableLine> Rows()
        {
            var rows = new List<TableLine>();
            for (var i = 0; i < drawing.Views.Count; i++)
            {
                var view = drawing.Views[i];
                rows.Add(new TableLine([Words.Format("DrawingMeasured", Letter(i), Words.Side(view.Sides.Left),
                    Words.Side(view.Sides.Bottom))], Heading: true));

                foreach (var group in view.Holes.GroupBy(h => (h.Purpose, h.Diameter, h.Depth)).OrderBy(g => g.Key.Purpose))
                {
                    // Columns with the same heights become one row.
                    var columns = group.GroupBy(h => h.X).Select(c => (X: c.Key, Ys: c.Select(h => h.Y).Order().ToList()))
                        .GroupBy(c => string.Join(";", c.Ys), c => c)
                        .Select(g => (Xs: g.Select(c => c.X).Order().ToList(), g.First().Ys));
                    foreach (var (xs, ys) in columns)
                        rows.Add(new TableLine(
                        [
                            $"{xs.Count * ys.Count}× {HoleText(group.Key.Diameter, group.Key.Depth)} {Words.Purpose(group.Key.Purpose)}",
                            "x " + ListOf(xs, Words), "y " + ListOf(ys, Words),
                        ], ColorOf(group.Key.Purpose)));
                }

                foreach (var g in view.Grooves)
                    rows.Add(new TableLine(
                    [
                        Words.Format(g.IsRebate ? "DrawingRebate" : "DrawingGroove", Words.Number(g.Horizontal ? g.Height : g.Width),
                            Words.Number(g.Depth)),
                        "x " + Words.Format("DrawingRange", Words.Number(g.X), Words.Number(g.X + g.Width)),
                        "y " + Words.Format("DrawingRange", Words.Number(g.Y), Words.Number(g.Y + g.Height)),
                    ], Rgb.Gray(150)));

                foreach (var group in view.EdgeHoles.GroupBy(h => (h.Edge, h.FromFace, h.Purpose, h.Diameter, h.Depth))
                    .OrderBy(g => g.Key.Edge).ThenBy(g => g.Key.Purpose))
                {
                    var along = ListOf(group.Select(h => h.Along).Order().ToList(), Words);
                    var across = Words.Format("DrawingFromFace", Words.Number(group.Key.FromFace));
                    var horizontal = group.Key.Edge is ViewEdge.Bottom or ViewEdge.Top;
                    rows.Add(new TableLine(
                    [
                        $"{group.Count()}× {HoleText(group.Key.Diameter, group.Key.Depth)} {Words.Purpose(group.Key.Purpose)}, "
                            + Words.Format("DrawingInEdge", Words.Side(view.Sides[group.Key.Edge])),
                        horizontal ? "x " + along : across, horizontal ? across : "y " + along,
                    ], ColorOf(group.Key.Purpose)));
                }

                if (view.Holes.Count == 0 && view.Grooves.Count == 0 && view.EdgeHoles.Count == 0)
                    rows.Add(new TableLine([Words.Word("DrawingNothing"), "", ""]));
            }

            return rows;
        }

        private string HoleText(decimal diameter, decimal? depth) => depth is { } d
            ? Words.Format("DrawingHole", Words.Number(diameter), Words.Number(d))
            : Words.Format("DrawingHoleThrough", Words.Number(diameter));
    }
}
