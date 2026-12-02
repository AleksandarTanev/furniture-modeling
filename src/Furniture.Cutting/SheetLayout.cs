using Furniture.Core.Cabinets;
using Furniture.Core.Parts;

namespace Furniture.Cutting;

/// <summary>Which way a saw cut runs on the sheet.</summary>
public enum CutDirection
{
    /// <summary>Across the sheet, at a distance from its left end (a cross cut).</summary>
    Across,

    /// <summary>Along the sheet, at a distance from its lower side (a rip cut).</summary>
    Along,
}

/// <summary>
/// A saw cut from one edge of a piece of the sheet to the opposite edge. Sizes in mm from the corner of the sheet,
/// with its trim. The saw takes away the kerf from Position to Position + kerf.
/// </summary>
/// <param name="Position">X of a cut across, Y of a cut along.</param>
/// <param name="From">Where the cut starts: Y of a cut across, X of a cut along.</param>
/// <param name="To">Where the cut ends.</param>
/// <param name="Size">
/// What the saw is set to: from the cut to the left edge (across) or the lower edge (along) of the piece it divides.
/// </param>
public sealed record SheetCut(CutDirection Direction, decimal Position, decimal From, decimal To, decimal Size);

/// <summary>
/// A part on a sheet, with its cut size. X runs along the length of the sheet, Y across it, from the corner of the sheet
/// with its trim.
/// </summary>
/// <param name="Piece">The index of the piece of furniture in the plan.</param>
/// <param name="Length">Size along the sheet.</param>
/// <param name="Width">Size across the sheet.</param>
/// <param name="Turned">The length of the part lies across the sheet.</param>
public sealed record PlacedPart(int Piece, Part Part, decimal X, decimal Y, decimal Length, decimal Width, bool Turned);

/// <summary>A part of a piece of furniture.</summary>
/// <param name="Piece">The index of the piece in the plan.</param>
public sealed record PiecePart(int Piece, Part Part);

/// <summary>
/// One sheet: its parts, and the cuts in the order a panel saw makes them, after the trim. A strip that is cut off is cut
/// into its parts before the rest of the sheet is cut further.
/// </summary>
public sealed record CutSheet(IReadOnlyList<PlacedPart> Parts, IReadOnlyList<SheetCut> Cuts)
{
    public decimal PartArea => Parts.Sum(p => p.Length * p.Width);
}

/// <summary>The sheets of one material.</summary>
public sealed record MaterialPlan(Material Material, IReadOnlyList<CutSheet> Sheets, decimal SheetLength, decimal SheetWidth)
{
    public int PartCount => Sheets.Sum(s => s.Parts.Count);

    public decimal PartArea => Sheets.Sum(s => s.PartArea);

    public decimal SheetArea => Sheets.Count * SheetLength * SheetWidth;

    /// <summary>The part of the sheets that is not a part, from 0 to 1: trim, kerf, offcuts and the rest of the last sheet.</summary>
    public decimal Waste => SheetArea == 0m ? 0m : 1m - PartArea / SheetArea;
}

/// <summary>The sheet and the saw. Sizes in mm.</summary>
/// <param name="Trim">Cut off every edge of a sheet first.</param>
public sealed record SheetRules(decimal SheetLength, decimal SheetWidth, decimal Kerf, decimal Trim)
{
    public decimal UsableLength => SheetLength - 2 * Trim;

    public decimal UsableWidth => SheetWidth - 2 * Trim;

    public static SheetRules From(WorkshopStandards s) => new(s.SheetLength, s.SheetWidth, s.Kerf, s.SheetTrim);
}

/// <summary>A piece of furniture whose parts are cut.</summary>
/// <param name="Name">Such as the name of its project file.</param>
/// <param name="PreMilling">Of its standards: it decides the cut size of its banded parts.</param>
public sealed record CuttingPiece(string Name, IReadOnlyList<Part> Parts, decimal PreMilling);

/// <summary>How the parts of one or more pieces of furniture are cut from sheets.</summary>
/// <param name="NotPlaced">Parts that are larger than a sheet without its trim, with their grain along the sheet.</param>
public sealed record CuttingPlan(
    SheetRules Rules, IReadOnlyList<CuttingPiece> Pieces, IReadOnlyList<MaterialPlan> Materials,
    IReadOnlyList<PiecePart> NotPlaced)
{
    public decimal SheetLength => Rules.SheetLength;

    public decimal SheetWidth => Rules.SheetWidth;

    public decimal Kerf => Rules.Kerf;

    public decimal Trim => Rules.Trim;

    public int SheetCount => Materials.Sum(m => m.Sheets.Count);

    /// <summary>Of all sheets, from 0 to 1.</summary>
    public decimal Waste
    {
        get
        {
            var area = Materials.Sum(m => m.SheetArea);
            return area == 0m ? 0m : 1m - Materials.Sum(m => m.PartArea) / area;
        }
    }
}

/// <summary>
/// Places parts on sheets for a panel saw: every cut runs from edge to edge of the piece it divides (guillotine cuts).
/// Each material has its own sheets, shared by all pieces of furniture. A part with grain keeps its grain along the
/// sheet; a part without may be turned. The layout is a good approximation, not proven to be the best: several orders
/// and rules are tried, and the one with the fewest sheets wins, then the one with the largest offcut, then the one with
/// the fewest cuts.
/// </summary>
public static class SheetLayout
{
    private enum FitRule
    {
        BestArea,
        BestShortSide,
        BestLongSide,
    }

    private enum SplitRule
    {
        AcrossFirst,
        AlongFirst,
        LargerRest,
        SmallerRest,
    }

    private sealed record Item(int Piece, Part Part, int Index, IReadOnlyList<(decimal Length, decimal Width, bool Turned)> Ways);

    private sealed record Rect(decimal X, decimal Y, decimal Length, decimal Width)
    {
        public decimal Area => Length * Width;
    }

    private sealed record Cut(CutDirection Direction, decimal Position, decimal From, decimal To);

    private sealed class SheetState(Rect usable)
    {
        public List<Rect> Free { get; } = [usable];

        public List<PlacedPart> Parts { get; } = [];

        public List<Cut> Cuts { get; } = [];
    }

    /// <summary>The parts of one cabinet, with the sheet and saw of its standards.</summary>
    public static CuttingPlan Calculate(IReadOnlyList<Part> parts, WorkshopStandards s, CancellationToken cancel = default) =>
        Calculate([new CuttingPiece("", parts, s.PreMilling)], SheetRules.From(s), cancel);

    public static CuttingPlan Calculate(IReadOnlyList<CuttingPiece> pieces, SheetRules rules, CancellationToken cancel = default)
    {
        if (rules.UsableLength <= 0m || rules.UsableWidth <= 0m || rules.Kerf < 0m)
            throw new ArgumentException("The sheet is not larger than its trim.", nameof(rules));

        var items = pieces.SelectMany((piece, p) => piece.Parts.Select(part => ItemOf(p, part, piece.PreMilling, rules)))
            .Select((item, i) => item with { Index = i }).ToList();
        var materials = items.Where(i => i.Ways.Count > 0)
            .GroupBy(i => i.Part.Material)
            .Select(g => new MaterialPlan(g.Key, Layout(g.ToList(), rules, cancel), rules.SheetLength, rules.SheetWidth))
            .ToList();
        var notPlaced = items.Where(i => i.Ways.Count == 0).Select(i => new PiecePart(i.Piece, i.Part)).ToList();
        return new CuttingPlan(rules, pieces, materials, notPlaced);
    }

    private static Item ItemOf(int piece, Part part, decimal preMilling, SheetRules rules)
    {
        var cut = CutSizeCalculator.Calculate(part.Size, part.Banding, preMilling);
        var straight = (cut.Length, cut.Width, false);
        var turned = (cut.Width, cut.Length, true);
        IEnumerable<(decimal Length, decimal Width, bool Turned)> ways = part.Grain switch
        {
            GrainDirection.AlongLength => [straight],
            GrainDirection.AlongWidth => [turned],
            _ => cut.Length == cut.Width ? [straight] : [straight, turned],
        };
        return new Item(piece, part, 0, ways.Where(w => w.Length <= rules.UsableLength && w.Width <= rules.UsableWidth).ToList());
    }

    private static IReadOnlyList<CutSheet> Layout(List<Item> items, SheetRules rules, CancellationToken cancel)
    {
        decimal Long(Item p) => p.Ways.Max(w => Math.Max(w.Length, w.Width));
        decimal Area(Item p) => p.Ways[0].Length * p.Ways[0].Width;
        var orders = new Func<Item, (decimal, decimal)>[]
        {
            p => (Area(p), Long(p)),
            p => (Long(p), Area(p)),
            p => (p.Ways.Max(w => w.Length), Area(p)),
            p => (p.Ways.Max(w => w.Width), Area(p)),
            p => (p.Ways[0].Length + p.Ways[0].Width, Area(p)),
        };

        List<SheetState>? best = null;
        foreach (var order in orders)
        {
            var sorted = items.OrderByDescending(p => order(p).Item1).ThenByDescending(p => order(p).Item2)
                .ThenBy(p => p.Index).ToList();
            foreach (var fit in Enum.GetValues<FitRule>())
                foreach (var split in Enum.GetValues<SplitRule>())
                {
                    cancel.ThrowIfCancellationRequested();
                    var result = Run(sorted, fit, split, rules);
                    if (best is null || IsBetter(result, best)) best = result;
                }
        }

        var usable = new Rect(rules.Trim, rules.Trim, rules.UsableLength, rules.UsableWidth);
        return (best ?? []).Select(sheet =>
        {
            var ordered = new List<SheetCut>();
            Order(usable, sheet.Cuts, ordered, rules.Kerf);
            return new CutSheet(sheet.Parts, ordered);
        }).ToList();
    }

    /// <summary>
    /// The cuts in the order of a panel saw. The first cut that was made in a piece divides all of it; then everything in
    /// the lower or left part is cut, then everything in the other part.
    /// </summary>
    private static void Order(Rect piece, List<Cut> cuts, List<SheetCut> ordered, decimal kerf)
    {
        if (cuts.Count == 0) return;
        var first = cuts[0];
        var rest = cuts.Skip(1).ToList();
        (Rect Low, Rect High) parts;
        decimal size;
        if (first.Direction == CutDirection.Across)
        {
            size = first.Position - piece.X;
            parts = (piece with { Length = size },
                piece with { X = first.Position + kerf, Length = piece.X + piece.Length - first.Position - kerf });
        }
        else
        {
            size = first.Position - piece.Y;
            parts = (piece with { Width = size },
                piece with { Y = first.Position + kerf, Width = piece.Y + piece.Width - first.Position - kerf });
        }

        ordered.Add(new SheetCut(first.Direction, first.Position, first.From, first.To, size));
        Order(parts.Low, rest.Where(c => Inside(c, parts.Low)).ToList(), ordered, kerf);
        Order(parts.High, rest.Where(c => Inside(c, parts.High)).ToList(), ordered, kerf);
    }

    private static bool Inside(Cut c, Rect r) => c.Direction == CutDirection.Across
        ? r.X < c.Position && c.Position < r.X + r.Length && r.Y <= c.From && c.To <= r.Y + r.Width
        : r.Y < c.Position && c.Position < r.Y + r.Width && r.X <= c.From && c.To <= r.X + r.Length;

    private static bool IsBetter(List<SheetState> a, List<SheetState> b)
    {
        if (a.Count != b.Count) return a.Count < b.Count;
        decimal Offcut(List<SheetState> sheets) => sheets.SelectMany(x => x.Free).Select(r => r.Area).DefaultIfEmpty(0m).Max();
        var (oa, ob) = (Offcut(a), Offcut(b));
        if (oa != ob) return oa > ob;
        return a.Sum(x => x.Cuts.Count) < b.Sum(x => x.Cuts.Count);
    }

    private static List<SheetState> Run(List<Item> items, FitRule fit, SplitRule split, SheetRules rules)
    {
        var usable = new Rect(rules.Trim, rules.Trim, rules.UsableLength, rules.UsableWidth);
        var sheets = new List<SheetState>();
        foreach (var item in items)
        {
            (SheetState Sheet, Rect Free, (decimal Length, decimal Width, bool Turned) Way, (decimal, decimal) Score)? choice = null;
            foreach (var sheet in sheets)
                foreach (var free in sheet.Free)
                    foreach (var way in item.Ways)
                    {
                        if (way.Length > free.Length || way.Width > free.Width) continue;
                        var score = Score(fit, free, way.Length, way.Width);
                        if (choice is null || score.CompareTo(choice.Value.Score) < 0) choice = (sheet, free, way, score);
                    }

            if (choice is null)
            {
                var sheet = new SheetState(usable);
                sheets.Add(sheet);
                var way = item.Ways.OrderBy(w => Score(fit, usable, w.Length, w.Width)).First();
                choice = (sheet, usable, way, default);
            }

            var (target, rect, (length, width, turned), _) = choice.Value;
            target.Free.Remove(rect);
            target.Parts.Add(new PlacedPart(item.Piece, item.Part, rect.X, rect.Y, length, width, turned));
            Split(target, rect, length, width, split, rules.Kerf);
        }

        return sheets;
    }

    private static (decimal, decimal) Score(FitRule fit, Rect free, decimal length, decimal width)
    {
        var (restLength, restWidth) = (free.Length - length, free.Width - width);
        var (shortRest, longRest) = (Math.Min(restLength, restWidth), Math.Max(restLength, restWidth));
        return fit switch
        {
            FitRule.BestArea => (free.Area - length * width, shortRest),
            FitRule.BestShortSide => (shortRest, longRest),
            _ => (longRest, shortRest),
        };
    }

    /// <summary>
    /// The part lies in the lower left corner of the free piece. Two cuts separate it: first one through the whole piece,
    /// then one through the strip that holds the part.
    /// </summary>
    private static void Split(SheetState sheet, Rect free, decimal length, decimal width, SplitRule rule, decimal kerf)
    {
        var restLength = free.Length - length - kerf;
        var restWidth = free.Width - width - kerf;
        var acrossFirst = rule switch
        {
            SplitRule.AcrossFirst => true,
            SplitRule.AlongFirst => false,
            _ => LargestRest(true) > LargestRest(false) == (rule == SplitRule.LargerRest),
        };

        // The largest piece that is left over, if the first cut goes across or along.
        decimal LargestRest(bool across) => across
            ? Math.Max(Math.Max(restLength, 0m) * free.Width, length * Math.Max(restWidth, 0m))
            : Math.Max(free.Length * Math.Max(restWidth, 0m), Math.Max(restLength, 0m) * width);

        var (x, y) = (free.X, free.Y);
        if (acrossFirst)
        {
            if (length < free.Length) sheet.Cuts.Add(new(CutDirection.Across, x + length, y, y + free.Width));
            if (width < free.Width) sheet.Cuts.Add(new(CutDirection.Along, y + width, x, x + length));
            if (restLength > 0m) sheet.Free.Add(new(x + length + kerf, y, restLength, free.Width));
            if (restWidth > 0m) sheet.Free.Add(new(x, y + width + kerf, length, restWidth));
        }
        else
        {
            if (width < free.Width) sheet.Cuts.Add(new(CutDirection.Along, y + width, x, x + free.Length));
            if (length < free.Length) sheet.Cuts.Add(new(CutDirection.Across, x + length, y, y + width));
            if (restWidth > 0m) sheet.Free.Add(new(x, y + width + kerf, free.Length, restWidth));
            if (restLength > 0m) sheet.Free.Add(new(x + length + kerf, y, restLength, width));
        }
    }
}
