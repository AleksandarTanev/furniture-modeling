using Furniture.Core.Cabinets;
using Furniture.Core.Checks;
using Furniture.Core.Editing;
using Furniture.Core.Parts;
using Furniture.Core.Templates;
using Xunit;

namespace Furniture.Cutting.Tests;

/// <summary>
/// Sheet 2800 × 2070 with the example kerf of 4 and trim of 10: parts are cut from 2780 × 2050, starting at 10, 10.
/// </summary>
public class SheetLayoutTests
{
    private static readonly WorkshopStandards S = WorkshopStandards.Default;
    private static readonly Material Board = new("Board 18", 18m, HasGrain: true);
    private static readonly Material Plain = new("White 18", 18m, HasGrain: false);

    private static int _number;

    private static Part PartOf(decimal length, decimal width, GrainDirection grain = GrainDirection.AlongLength,
        Material? material = null, EdgeBanding? banding = null) => new(
        PartId.New(), new PartSlot(PartRole.LeftSide, ++_number), _number, PartKind.Panel, new PanelSize(length, width),
        material ?? (grain == GrainDirection.None ? Plain : Board), banding ?? EdgeBanding.None, grain,
        new Placement(new Point3(0m, 0m, 0m), Axis.X, Axis.Y));

    private static CuttingPlan Plan(IReadOnlyList<Part> parts, WorkshopStandards? s = null)
    {
        var standards = s ?? S;
        var plan = SheetLayout.Calculate(parts, standards);
        Verify(plan, SheetRules.From(standards));
        return plan;
    }

    [Fact]
    public void The_first_part_lies_inside_the_trim()
    {
        var plan = Plan([PartOf(1000m, 500m)]);
        var placed = Assert.Single(Assert.Single(Assert.Single(plan.Materials).Sheets).Parts);
        Assert.Equal((10m, 10m, 1000m, 500m, false), (placed.X, placed.Y, placed.Length, placed.Width, placed.Turned));
    }

    // 1388 + 4 + 1388 = 2780: two fit along the sheet. 1389 + 4 + 1389 = 2782 does not.
    [Theory]
    [InlineData(1388, 1)]
    [InlineData(1389, 2)]
    public void The_kerf_lies_between_parts(int length, int sheets)
    {
        var plan = Plan([PartOf(length, 2050m), PartOf(length, 2050m)]);
        Assert.Equal(sheets, plan.SheetCount);
    }

    [Fact]
    public void A_part_larger_than_the_sheet_without_its_trim_is_not_placed()
    {
        var fits = PartOf(2780m, 2050m);
        var tooLong = PartOf(2780.1m, 2050m);
        var tooWide = PartOf(2780m, 2050.1m);
        var plan = Plan([fits, tooLong, tooWide]);
        Assert.Equal([tooLong, tooWide], plan.NotPlaced.Select(p => p.Part));
        Assert.Equal(fits, Assert.Single(Assert.Single(plan.Materials).Sheets).Parts.Single().Part);
        Assert.Equal([tooLong, tooWide], CabinetChecks.Find([fits, tooLong, tooWide], S)
            .Where(w => w.Kind == WarningKind.LargerThanSheet).Select(w => w.Part));
    }

    [Fact]
    public void Grain_runs_along_the_sheet()
    {
        var acrossPart = PartOf(300m, 2000m, GrainDirection.AlongWidth);
        var placed = Assert.Single(Plan([acrossPart]).Materials.Single().Sheets.Single().Parts);
        Assert.Equal((2000m, 300m, true), (placed.Length, placed.Width, placed.Turned));

        // 2600 across a sheet of 2050 does not fit; with grain the part cannot be turned.
        var withGrain = PartOf(300m, 2600m);
        Assert.Equal([withGrain], Plan([withGrain]).NotPlaced.Select(p => p.Part));

        var plain = PartOf(300m, 2600m, GrainDirection.None);
        var turned = Assert.Single(Plan([plain]).Materials.Single().Sheets.Single().Parts);
        Assert.Equal((2600m, 300m, true), (turned.Length, turned.Width, turned.Turned));
    }

    // Along the sheet 3 × 700 + 2 × 4 = 2108 fit, 4 would need 2812. Across 4 × 500 + 3 × 4 = 2012 fit, 5 would need 2516.
    // So 12 parts fit on a sheet. Waste: 1 - 12 × 700 × 500 / (2800 × 2070).
    [Fact]
    public void Twelve_parts_of_700_by_500_fit_on_one_sheet()
    {
        var twelve = Plan(Enumerable.Range(0, 12).Select(_ => PartOf(700m, 500m)).ToList());
        Assert.Equal(1, twelve.SheetCount);
        Assert.Equal(1m - 4_200_000m / 5_796_000m, twelve.Waste);
        Assert.Equal(2, Plan(Enumerable.Range(0, 13).Select(_ => PartOf(700m, 500m)).ToList()).SheetCount);
    }

    [Fact]
    public void Without_kerf_and_trim_four_quarters_fill_a_sheet()
    {
        var s = S with { Kerf = 0m, SheetTrim = 0m };
        var plan = Plan(Enumerable.Range(0, 4).Select(_ => PartOf(1400m, 1035m)).ToList(), s);
        Assert.Equal(1, plan.SheetCount);
        Assert.Equal(0m, plan.Waste);
    }

    // Section 5.3: seven parts of Board 18 and the back of Back 3, each on a sheet of its own material. The doors are cut
    // 714 × 394.5. The back is 796 × 716: 1 - 569 936 / 5 796 000 of its sheet is waste.
    [Fact]
    public void Each_material_has_its_own_sheets()
    {
        var document = new CabinetDocument(new CabinetParameters(800m, 720m, 560m), S);
        var plan = Plan(document.Parts);
        Assert.Equal([("Board 18", 1, 7), ("Back 3", 1, 1)],
            plan.Materials.Select(m => (m.Material.Name, m.Sheets.Count, m.Sheets.Sum(x => x.Parts.Count))));
        var doors = plan.Materials[0].Sheets[0].Parts.Where(p => p.Part.Kind == PartKind.Door).ToList();
        Assert.Equal(2, doors.Count);
        Assert.All(doors, d => Assert.Equal((714m, 394.5m), (d.Length, d.Width)));
        Assert.Equal(1m - 569_936m / 5_796_000m, plan.Materials[1].Waste);
    }

    [Fact]
    public void Every_template_is_laid_out()
    {
        foreach (var template in CabinetTemplate.All)
        {
            var document = new CabinetDocument(template.Create(S), S);
            Assert.Empty(Plan(document.Parts).NotPlaced);
        }
    }

    [Fact]
    public void Random_parts_are_all_placed_and_cut_with_guillotine_cuts()
    {
        var random = new Random(41);
        var other = new Material("Oak 18", 18m, HasGrain: true);
        for (var run = 0; run < 40; run++)
        {
            var s = S with { Kerf = random.Next(0, 9) * 0.5m, SheetTrim = random.Next(0, 4) * 5m };
            var parts = Enumerable.Range(0, random.Next(1, 60)).Select(_ =>
            {
                var grain = (GrainDirection)random.Next(3);
                var material = grain == GrainDirection.None ? Plain : random.Next(2) == 0 ? Board : other;
                return PartOf(random.Next(500, 25_000) / 10m, random.Next(500, 21_000) / 10m, grain, material,
                    random.Next(2) == 0 ? EdgeBanding.FrontOnly(S.Band) : EdgeBanding.None);
            }).ToList();
            var rules = SheetRules.From(s);
            var pieces = parts.Chunk(20).Select((c, i) => new CuttingPiece($"P{i}", c, random.Next(2) * 0.5m)).ToList();
            Verify(SheetLayout.Calculate(pieces, rules, TestContext.Current.CancellationToken), rules);
        }
    }

    // One part of 1000 × 500 at 10, 10: a cut at 1000 from the left edge of the trimmed sheet, and one at 500 from its
    // lower edge, in either order.
    [Fact]
    public void A_cut_gives_the_size_the_saw_is_set_to()
    {
        var sheet = Plan([PartOf(1000m, 500m)]).Materials.Single().Sheets.Single();
        Assert.Equal([(CutDirection.Across, 1000m), (CutDirection.Along, 500m)],
            sheet.Cuts.Select(c => (c.Direction, c.Size)).OrderBy(c => c.Direction));
    }

    // Two cabinets with one part of 1388 × 2050 each share a sheet (see the kerf above).
    [Fact]
    public void Pieces_share_sheets()
    {
        var part = PartOf(1388m, 2050m);
        var rules = SheetRules.From(S);
        var plan = SheetLayout.Calculate([new("A", [part], 0m), new("B", [part], 0m)], rules, TestContext.Current.CancellationToken);
        Verify(plan, rules);
        Assert.Equal(1, plan.SheetCount);
        Assert.Equal([0, 1], plan.Materials.Single().Sheets.Single().Parts.Select(p => p.Piece).Order());
    }

    // A part of 1000 × 500 with a band of 1 on every edge is cut 998 × 498. If the banding machine mills 1 off first,
    // it is cut 1000 × 500.
    [Fact]
    public void Each_piece_has_its_own_pre_milling()
    {
        var banded = PartOf(1000m, 500m, banding: EdgeBanding.All(S.Band));
        var rules = SheetRules.From(S);
        var plan = SheetLayout.Calculate([new("A", [banded], 0m), new("B", [banded], 1m)], rules, TestContext.Current.CancellationToken);
        Verify(plan, rules);
        Assert.Equal([(0, 998m, 498m), (1, 1000m, 500m)],
            plan.Materials.Single().Sheets.Single().Parts.Select(p => (p.Piece, p.Length, p.Width)).Order());
    }

    [Fact]
    public void The_layout_can_be_cancelled()
    {
        using var cancel = new CancellationTokenSource();
        cancel.Cancel();
        Assert.ThrowsAny<OperationCanceledException>(() => SheetLayout.Calculate([PartOf(100m, 100m)], S, cancel.Token));
    }

    [Theory]
    [InlineData(-1, 10)]
    [InlineData(20.01, 10)]
    [InlineData(4.001, 10)]
    [InlineData(4, -1)]
    [InlineData(4, 1035)]
    [InlineData(4, 0.001)]
    public void Kerf_and_trim_must_make_sense(decimal kerf, decimal trim)
    {
        Assert.False(StandardsValidator.IsValid(S with { Kerf = kerf, SheetTrim = trim }));
        Assert.True(StandardsValidator.IsValid(S with { Kerf = 20m, SheetTrim = 1034.99m }));
    }

    private sealed record Region(decimal X, decimal Y, decimal Length, decimal Width);

    /// <summary>
    /// Checks a plan without the layout code: every part that fits is placed once, with its cut size and its grain along
    /// the sheet. Then the cuts are made on an empty sheet, in their order: each must run from edge to edge of one piece,
    /// and a piece that was cut off is cut into its parts before anything else (the lower or left one first). Its size is
    /// measured from the lower or left edge of that piece. At the end, every part must be a piece of its own.
    /// </summary>
    private static void Verify(CuttingPlan plan, SheetRules rules)
    {
        var all = plan.Pieces.SelectMany((piece, i) => piece.Parts.Select(part => (i, part.Id.Value))).ToList();
        var placed = plan.Materials.SelectMany(m => m.Sheets.SelectMany(x => x.Parts.Select(p => (m.Material, p)))).ToList();
        Assert.Equal(all.Order(), placed.Select(p => (p.p.Piece, p.p.Part.Id.Value)).Concat(plan.NotPlaced.Select(p => (p.Piece, p.Part.Id.Value))).Order());
        Assert.Equal(plan.Materials.Count, plan.Materials.Select(m => m.Material).Distinct().Count());

        foreach (var (material, p) in placed)
        {
            Assert.Equal(material, p.Part.Material);
            var cut = CutSizeCalculator.Calculate(p.Part.Size, p.Part.Banding, plan.Pieces[p.Piece].PreMilling);
            Assert.Equal(p.Turned ? (cut.Width, cut.Length) : (cut.Length, cut.Width), (p.Length, p.Width));
            if (p.Part.Grain == GrainDirection.AlongLength) Assert.False(p.Turned);
            if (p.Part.Grain == GrainDirection.AlongWidth) Assert.True(p.Turned);
        }

        foreach (var p in plan.NotPlaced)
        {
            var cut = CutSizeCalculator.Calculate(p.Part.Size, p.Part.Banding, plan.Pieces[p.Piece].PreMilling);
            bool Fits(decimal along, decimal across) => along <= rules.UsableLength && across <= rules.UsableWidth;
            Assert.False(p.Part.Grain switch
            {
                GrainDirection.AlongLength => Fits(cut.Length, cut.Width),
                GrainDirection.AlongWidth => Fits(cut.Width, cut.Length),
                _ => Fits(cut.Length, cut.Width) || Fits(cut.Width, cut.Length),
            });
        }

        foreach (var sheet in plan.Materials.SelectMany(m => m.Sheets))
        {
            Assert.NotEmpty(sheet.Parts);
            var stack = new Stack<Region>([new(rules.Trim, rules.Trim, rules.UsableLength, rules.UsableWidth)]);
            var done = new List<Region>();
            for (var i = 0; i < sheet.Cuts.Count; i++)
            {
                var c = sheet.Cuts[i];
                var later = sheet.Cuts.Skip(i).ToList();
                while (stack.Count > 0 && !later.Any(l => Divides(l, stack.Peek()))) done.Add(stack.Pop());
                Assert.NotEmpty(stack);
                var piece = stack.Pop();
                Assert.True(Divides(c, piece), $"Cut {i + 1} does not divide the piece that is being cut.");
                if (c.Direction == CutDirection.Across)
                {
                    Assert.Equal(c.Position - piece.X, c.Size);
                    var rest = piece.X + piece.Length - c.Position - rules.Kerf;
                    if (rest > 0m) stack.Push(piece with { X = c.Position + rules.Kerf, Length = rest });
                    stack.Push(piece with { Length = c.Position - piece.X });
                }
                else
                {
                    Assert.Equal(c.Position - piece.Y, c.Size);
                    var rest = piece.Y + piece.Width - c.Position - rules.Kerf;
                    if (rest > 0m) stack.Push(piece with { Y = c.Position + rules.Kerf, Width = rest });
                    stack.Push(piece with { Width = c.Position - piece.Y });
                }
            }

            done.AddRange(stack);
            foreach (var p in sheet.Parts) Assert.Single(done, new Region(p.X, p.Y, p.Length, p.Width));
        }
    }

    /// <summary>The cut runs from edge to edge of the piece, inside it.</summary>
    private static bool Divides(SheetCut c, Region r) => c.Direction == CutDirection.Across
        ? r.Y == c.From && r.Y + r.Width == c.To && r.X < c.Position && c.Position < r.X + r.Length
        : r.X == c.From && r.X + r.Length == c.To && r.Y < c.Position && c.Position < r.Y + r.Width;
}
