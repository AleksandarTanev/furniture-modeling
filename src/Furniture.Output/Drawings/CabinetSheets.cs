using System.Globalization;
using Furniture.Core.Cabinets;
using Furniture.Core.Doors;
using Furniture.Core.Drawings;
using Furniture.Core.Fittings;
using Furniture.Core.Parts;
using Furniture.Output.Pdf;
using static Furniture.Output.Drawings.SheetKit;

namespace Furniture.Output.Drawings;

/// <summary>What the drawings of the whole cabinet need.</summary>
/// <param name="Width">Width of the body.</param>
/// <param name="Height">Height of the body.</param>
/// <param name="Depth">Depth of the body.</param>
public sealed record CabinetDrawing(
    IReadOnlyList<Part> Parts, IReadOnlyList<FittingShape> Fittings, IReadOnlyList<PartDrawing> Drawings,
    IReadOnlyList<HardwareItem> Hardware, decimal Width, decimal Height, decimal Depth)
{
    public static CabinetDrawing From(IReadOnlyList<Part> parts, CabinetParameters p, WorkshopStandards s) => new(
        parts, FittingBuilder.Shapes(parts, p, s), PartDrawings.From(parts, s), CutList.From(parts, p, s).Hardware,
        p.Width, p.Height, p.Depth);

    /// <summary>The label of the drawing of each part, such as 3a.</summary>
    public IReadOnlyDictionary<PartId, string> Labels { get; } =
        Drawings.SelectMany(d => d.Parts.Select(id => (id, d.Label))).ToDictionary(x => x.id, x => x.Label);
}

/// <summary>Which drawings a set has.</summary>
public enum DrawingContent
{
    All,
    Cabinet,
    Parts,
}

/// <summary>The overall and assembly drawings first, then the part drawings, numbered together.</summary>
public static class DrawingSet
{
    /// <param name="parts">The part drawings to include; by default all of the cabinet.</param>
    public static IReadOnlyList<DrawingPage> Layout(
        CabinetDrawing cabinet, DrawingContent content, SheetInfo info, DrawingWords words, DrawingFonts fonts,
        IReadOnlyList<PartDrawing>? parts = null)
    {
        var pages = new List<List<Shape>>();
        if (content != DrawingContent.Parts) pages.AddRange(CabinetSheets.Pages(cabinet, info, words, fonts));
        if (content != DrawingContent.Cabinet) pages.AddRange(PartSheets.Pages(parts ?? cabinet.Drawings, info, words, fonts));
        return Number(pages, info, words);
    }
}

/// <summary>
/// The overall drawing (front with doors, right side, top, with the outside sizes) and the assembly drawing (front without
/// doors and drawer fronts, side without the right side, with part numbers, clear sizes, the parts and the hardware).
/// </summary>
public static class CabinetSheets
{
    // Room around a view: dimension chains at the left and below, the title above.
    private const decimal PadLeft = 24m;
    private const decimal PadBottom = 20m;
    private const decimal PadRight = 8m;
    private const decimal PadTop = 10m;
    private const decimal Balloon = 2.2m;

    public static IReadOnlyList<DrawingPage> Layout(CabinetDrawing cabinet, SheetInfo info, DrawingWords words, DrawingFonts fonts) =>
        Number(Pages(cabinet, info, words, fonts).ToList(), info, words);

    internal static IEnumerable<List<Shape>> Pages(CabinetDrawing cabinet, SheetInfo info, DrawingWords words, DrawingFonts fonts)
    {
        var sheet = new Sheet(cabinet, new SheetKit(info, words, fonts));
        return sheet.Overall().Concat(sheet.Assembly());
    }

    /// <summary>The largest standard scale at which views of these sizes fit, in a grid of rows and columns.</summary>
    /// <param name="grid">The size of each view by row and column, in mm of the cabinet; null where there is none.</param>
    public static int ScaleFor(IReadOnlyList<IReadOnlyList<(decimal W, decimal H)?>> grid, decimal width, decimal height)
    {
        foreach (var scale in PartSheets.Scales)
        {
            var columns = grid.Max(r => r.Count);
            var w = Enumerable.Range(0, columns).Sum(c =>
                grid.Max(r => c < r.Count && r[c] is { } v ? v.W / scale + PadLeft + PadRight : 0m));
            var h = grid.Sum(r => r.Max(v => v is { } x ? x.H / scale + PadTop + PadBottom : 0m));
            if (w <= width && h <= height) return scale;
        }

        return PartSheets.Scales[^1];
    }

    private sealed class Sheet(CabinetDrawing cabinet, SheetKit kit)
    {
        private DrawingWords Words => kit.Words;

        private CabinetView View(ViewFrom from, Func<Part, bool>? include = null) =>
            CabinetViews.Of(cabinet.Parts, cabinet.Fittings, from, include);

        // ---- Overall drawing ---------------------------------------------------------------------------------------

        public IEnumerable<List<Shape>> Overall()
        {
            var (front, right, top) = (View(ViewFrom.Front), View(ViewFrom.Right), View(ViewFrom.Top));
            var (left, top0, width, height) = kit.DrawingArea;
            var scale = ScaleFor([[(front.Width, front.Height), (right.Width, right.Height)], [(top.Width, top.Height)]], width, height);

            var shapes = new List<Shape>();
            kit.Frame(shapes);
            var row2 = top0 + Math.Max(front.Height, right.Height) / scale + PadTop + PadBottom;
            var x2 = left + front.Width / scale + PadLeft + PadRight;

            var fronts = new[] { PartKind.Door, PartKind.DrawerFront, PartKind.Plinth };
            Draw(shapes, front, left + PadLeft, top0 + PadTop, scale, Words.Word("DrawingFromFront"),
                i => KindOf(i) is { } k && fronts.Contains(k));
            Draw(shapes, right, x2 + PadLeft, top0 + PadTop, scale, Words.Word("DrawingFromRight"), _ => false);
            Draw(shapes, top, left + PadLeft, row2 + PadTop, scale, Words.Word("DrawingFromTop"), _ => false);

            // Width below the front; height at its left, split into base and body if there is a base.
            var (fl, ft) = (left + PadLeft, top0 + PadTop);
            Chain(shapes, front, fl, ft, scale, [front.X1, front.X2], horizontal: true, offset: 8m, bold: true);
            var heights = new[] { front.Y1, 0m, front.Y2 }.Where(v => v >= front.Y1 && v <= front.Y2).Distinct().Order().ToList();
            Chain(shapes, front, fl, ft, scale, heights, horizontal: false, offset: 8m, bold: heights.Count == 2);
            if (heights.Count > 2) Chain(shapes, front, fl, ft, scale, [front.Y1, front.Y2], horizontal: false, offset: 16m, bold: true);

            // Depth below the side: doors, body and back.
            var depths = new[] { right.X1, 0m, cabinet.Depth, right.X2 }.Where(v => v >= right.X1 && v <= right.X2).Distinct()
                .Order().ToList();
            Chain(shapes, right, x2 + PadLeft, ft, scale, depths, horizontal: true, offset: 8m, bold: depths.Count == 2);
            if (depths.Count > 2) Chain(shapes, right, x2 + PadLeft, ft, scale, [right.X1, right.X2], horizontal: true, offset: 15m, bold: true);

            var y = kit.Heading(shapes, Words.Word("DrawingOverall"));
            y = kit.Fields(shapes, y, Fields(scale,
            [
                (Words.Word("DrawingOutside"), Words.Format("DrawingWhd", N(front.Width), N(front.Height), N(right.Width)), true),
                (Words.Word("DrawingBody"), Words.Format("DrawingWhd", N(cabinet.Width), N(cabinet.Height), N(cabinet.Depth)), false),
                .. front.Y1 < 0m ? [(Words.Word("DrawingBase"), Words.Format("DrawingHigh", N(-front.Y1)), false)]
                    : Array.Empty<(string, string, bool)>(),
            ]));
            kit.Note(shapes, y, Words.Word("DrawingOverallNote"));
            yield return shapes;
        }

        // ---- Assembly drawing --------------------------------------------------------------------------------------

        public IEnumerable<List<Shape>> Assembly()
        {
            var open = View(ViewFrom.Front, p => p.Kind is not (PartKind.Door or PartKind.DrawerFront));
            var side = View(ViewFrom.Right, p => p.Slot.Role != PartRole.RightSide);
            var (left, top, width, height) = kit.DrawingArea;
            var besides = ScaleFor([[(open.Width, open.Height), (side.Width, side.Height)]], width, height);
            var below = ScaleFor([[(open.Width, open.Height)], [(side.Width, side.Height)]], width, height);
            var (scale, sideBySide) = besides <= below ? (besides, true) : (below, false);

            var rows = Rows();
            var index = 0;
            var first = true;
            do
            {
                var shapes = new List<Shape>();
                kit.Frame(shapes);
                var (ol, ot) = (left + PadLeft, top + PadTop);
                var (sl, st) = sideBySide
                    ? (left + open.Width / scale + PadLeft + PadRight + PadLeft, top + PadTop)
                    : (left + PadLeft, top + open.Height / scale + PadTop + PadBottom + PadTop);
                Draw(shapes, open, ol, ot, scale, Words.Word("DrawingWithoutFronts"), i => i.Part is not null);
                Draw(shapes, side, sl, st, scale, Words.Word("DrawingWithoutRight"), i => i.Part is not null);
                ClearSizes(shapes, open, ol, ot, scale);
                var depths = new[] { side.X1, 0m, cabinet.Depth, side.X2 }.Where(v => v >= side.X1 && v <= side.X2)
                    .Distinct().Order().ToList();
                Chain(shapes, side, sl, st, scale, depths, horizontal: true, offset: 8m, bold: false);

                var y = kit.Heading(shapes, Words.Word("DrawingAssembly") + (first ? "" : " " + Words.Word("DrawingContinued")));
                y = kit.Fields(shapes, y, Fields(scale, []));
                y = kit.Note(shapes, y, Words.Word("DrawingAssemblyNote"));
                index = kit.Table(shapes, rows, index, y, [0.1m, 0.33m, 0.08m, 0.27m, 0.22m]);
                first = false;
                yield return shapes;
            }
            while (index < rows.Count);
        }

        /// <summary>The widths of the columns below, and the clear heights inside each column.</summary>
        private void ClearSizes(List<Shape> shapes, CabinetView view, decimal left, decimal top, int scale)
        {
            var boards = view.Items.Where(i => KindOf(i) is PartKind.Side or PartKind.Divider)
                .SelectMany(i => new[] { i.X1, i.X2 }).Distinct().Order().ToList();
            if (boards.Count > 1) Chain(shapes, view, left, top, scale, boards, horizontal: true, offset: 8m, bold: false);
            if (boards.Count > 2)
                Chain(shapes, view, left, top, scale, [boards[0], boards[^1]], horizontal: true, offset: 15m, bold: true);

            foreach (var column in CabinetViews.Columns(cabinet.Parts))
            {
                // A third into the column: the edges have the drawer boxes and the middle has part numbers.
                var x = left + (column.X1 + (column.X2 - column.X1) / 3 - view.X1) / scale;
                for (var i = 0; i + 1 < column.Levels.Count; i++)
                {
                    var (low, high) = (column.Levels[i].High, column.Levels[i + 1].Low);
                    if (high <= low) continue;
                    kit.Dimension(shapes, x, top + (view.Y2 - high) / scale, x, top + (view.Y2 - low) / scale, high - low,
                        place: 0);
                }
            }
        }

        /// <summary>The part list: one row for each part drawing, then the hardware.</summary>
        private List<TableLine> Rows()
        {
            var rows = new List<TableLine>
            {
                new([Words.Word("DrawingParts")], Heading: true),
                new([Words.Word("DrawingColumnNumber"), Words.Word("DrawingColumnPart"), Words.Word("DrawingColumnQuantity"),
                    Words.Word("DrawingColumnSize"), Words.Word("DrawingColumnMaterial")]),
            };
            rows.AddRange(cabinet.Drawings.Select(d => new TableLine(
            [
                d.Label, Words.PartName(d), d.Quantity.ToString(CultureInfo.CurrentCulture),
                Words.Format("DrawingWhd", N(d.Finished.Length), N(d.Finished.Width), N(d.Material.Thickness)), d.Material.Name,
            ])));
            if (cabinet.Hardware.Count > 0)
            {
                rows.Add(new TableLine([Words.Word("DrawingHardware")], Heading: true));
                rows.AddRange(cabinet.Hardware.Select(h => new TableLine(
                    [h.Quantity.ToString(CultureInfo.CurrentCulture) + "×", Words.Hardware(h)])));
            }

            return rows;
        }

        // ---- Drawing a view ----------------------------------------------------------------------------------------

        private PartKind? KindOf(ViewItem item) =>
            item.Part is { } id ? cabinet.Parts.FirstOrDefault(p => p.Id == id)?.Kind : null;

        /// <summary>The parts from the farthest to the nearest, each hiding what is behind it, then the part numbers.</summary>
        /// <param name="left">Left edge of the view on paper.</param>
        /// <param name="top">Top edge of the view on paper.</param>
        private void Draw(List<Shape> shapes, CabinetView view, decimal left, decimal top, int scale, string title,
            Func<ViewItem, bool> numbered)
        {
            decimal Px(decimal x) => left + (x - view.X1) / scale;
            decimal Py(decimal y) => top + (view.Y2 - y) / scale;

            shapes.Add(new TextShape(left, top - 4.5m, title, Text, Bold: true));
            foreach (var item in view.Items)
            {
                var (x, y, w, h) = (Px(item.X1), Py(item.Y2), (item.X2 - item.X1) / scale, (item.Y2 - item.Y1) / scale);
                shapes.Add(new RectShape(x, y, w, h, item.Fitting is null ? Pen.Normal : Pen.Thin,
                    item.Fitting is null ? Rgb.Gray(255) : Rgb.Gray(225)));

                // Dashed lines from the corners at the handle meet at the side of the hinges.
                if (view.From == ViewFrom.Front && item.Door is { } door)
                {
                    var pen = new Pen(0.18m, Rgb.Gray(110), Dashed: true);
                    var (hinge, handle) = door.Hinges == DoorSide.Left ? (x, x + w) : (x + w, x);
                    shapes.Add(new LineShape(handle, y, hinge, y + h / 2, pen));
                    shapes.Add(new LineShape(handle, y + h, hinge, y + h / 2, pen));
                }
            }

            foreach (var item in view.Items.Where(i => i.Part is { } id && cabinet.Labels.ContainsKey(id) && numbered(i)))
            {
                if (view.VisiblePoint(item) is not { } point) continue;
                var label = cabinet.Labels[item.Part!.Value];
                var radius = Math.Max(Balloon, kit.Fonts.Width(label, Small, bold: true) / 2 + 0.6m);
                var (cx, cy) = (Px(point.X), Py(point.Y));
                shapes.Add(new CircleShape(cx, cy, radius, new Pen(0.25m, Rgb.Black), Rgb.Gray(255)));
                shapes.Add(new TextShape(cx, cy + Small * 0.35m, label, Small, Bold: true, Align: TextAlign.Center));
            }
        }

        /// <summary>A chain of dimensions between the given positions, below the view or at its left.</summary>
        private void Chain(List<Shape> shapes, CabinetView view, decimal left, decimal top, int scale,
            IReadOnlyList<decimal> positions, bool horizontal, decimal offset, bool bold)
        {
            if (positions.Count < 2) return;
            if (horizontal)
            {
                var bottom = top + view.Height / scale;
                var y = bottom + offset;
                decimal Px(decimal x) => left + (x - view.X1) / scale;
                foreach (var p in positions) shapes.Add(new LineShape(Px(p), bottom + 1m, Px(p), y + 1.2m, Pen.Thin));
                for (var i = 0; i + 1 < positions.Count; i++)
                    kit.Dimension(shapes, Px(positions[i]), y, Px(positions[i + 1]), y, positions[i + 1] - positions[i], bold,
                        Place(i, positions.Count - 1));
            }
            else
            {
                var x = left - offset;
                decimal Py(decimal v) => top + (view.Y2 - v) / scale;
                foreach (var p in positions) shapes.Add(new LineShape(left - 1m, Py(p), x - 1.2m, Py(p), Pen.Thin));
                for (var i = 0; i + 1 < positions.Count; i++)
                    kit.Dimension(shapes, x, Py(positions[i + 1]), x, Py(positions[i]), positions[i + 1] - positions[i], bold,
                        Place(i, positions.Count - 1));
            }
        }

        /// <summary>A short value of the first segment goes before it, of the last after it, others off the line.</summary>
        private static int Place(int segment, int count) => segment == count - 1 ? 1 : segment == 0 ? -1 : 0;

        private IEnumerable<(string, string, bool)> Fields(int scale, IEnumerable<(string, string, bool)> more) =>
        [
            (Words.Word("DrawingProject"), kit.Info.Project, false),
            .. more,
            (Words.Word("DrawingScale"), "1:" + scale.ToString(CultureInfo.InvariantCulture) + "   " + kit.Info.Paper, false),
            (Words.Word("DrawingDate"), kit.Info.Date, false),
        ];

        private string N(decimal value) => Words.Number(value);
    }
}
