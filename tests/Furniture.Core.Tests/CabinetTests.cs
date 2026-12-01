using Furniture.Core.Cabinets;
using Furniture.Core.Editing;
using Furniture.Core.Parts;
using Furniture.Core.Sections;
using Xunit;

namespace Furniture.Core.Tests;

public class CabinetTests
{
    private static readonly WorkshopStandards Standards = WorkshopStandards.Default;
    private static readonly CabinetParameters Example = new(800m, 720m, 560m);

    private static IReadOnlyList<Part> Build(CabinetParameters p, WorkshopStandards? s = null) =>
        CabinetBuilder.Build(p, s ?? Standards);

    private static void AssertRow(IReadOnlyList<PartListRow> list, PartKind kind, int quantity,
        decimal length, decimal width, decimal cutLength, decimal cutWidth, decimal thickness)
    {
        var row = Assert.Single(list, r => r.Kind == kind);
        Assert.Equal(quantity, row.Quantity);
        Assert.Equal(new PanelSize(length, width), row.Finished);
        Assert.Equal(new PanelSize(cutLength, cutWidth), row.Cut);
        Assert.Equal(thickness, row.Material.Thickness);
    }

    [Fact]
    public void Matches_the_worked_example_in_section_5_3()
    {
        var list = PartList.From(Build(Example), Standards);

        Assert.Equal(5, list.Count);
        AssertRow(list, PartKind.Side, 2, 720m, 560m, 720m, 559m, 18m);
        AssertRow(list, PartKind.TopBottom, 2, 764m, 560m, 764m, 559m, 18m);
        AssertRow(list, PartKind.Shelf, 1, 762m, 540m, 762m, 539m, 18m);
        AssertRow(list, PartKind.Door, 2, 716m, 396.5m, 714m, 394.5m, 18m);
        AssertRow(list, PartKind.Back, 1, 796m, 716m, 796m, 716m, 3m);
    }

    [Fact]
    public void Matches_a_second_cabinet_calculated_by_hand()
    {
        var list = PartList.From(Build(new(1000m, 800m, 500m)), Standards);

        Assert.Equal(5, list.Count);
        AssertRow(list, PartKind.Side, 2, 800m, 500m, 800m, 499m, 18m);
        AssertRow(list, PartKind.TopBottom, 2, 964m, 500m, 964m, 499m, 18m);
        AssertRow(list, PartKind.Shelf, 1, 962m, 480m, 962m, 479m, 18m);
        AssertRow(list, PartKind.Door, 2, 796m, 496.5m, 794m, 494.5m, 18m);
        AssertRow(list, PartKind.Back, 1, 996m, 796m, 996m, 796m, 3m);
    }

    [Theory]
    [InlineData(1, 2)]
    [InlineData(0, 0)]
    [InlineData(4, 3)]
    public void Parts_never_overlap(int shelves, int doors)
    {
        var parts = Build(Example with { Interior = SectionTree.WithShelves(shelves), DoorCount = doors });
        for (var i = 0; i < parts.Count; i++)
            for (var j = i + 1; j < parts.Count; j++)
                Assert.False(parts[i].Bounds.Overlaps(parts[j].Bounds), $"{parts[i]} overlaps {parts[j]}");
    }

    [Fact]
    public void Body_fills_exactly_the_requested_size()
    {
        var body = Build(Example).Where(p => p.Kind is PartKind.Side or PartKind.TopBottom)
            .Select(p => p.Bounds).ToList();

        Assert.Equal(new Point3(0m, 0m, 0m),
            new Point3(body.Min(b => b.Min.X), body.Min(b => b.Min.Y), body.Min(b => b.Min.Z)));
        Assert.Equal(new Point3(800m, 560m, 720m),
            new Point3(body.Max(b => b.Max.X), body.Max(b => b.Max.Y), body.Max(b => b.Max.Z)));
    }

    [Fact]
    public void Doors_are_in_front_and_the_back_is_behind()
    {
        var parts = Build(Example);
        Assert.All(parts.Where(p => p.Kind == PartKind.Door), d =>
        {
            Assert.Equal(-18m, d.Bounds.Min.Y);
            Assert.Equal(0m, d.Bounds.Max.Y);
        });
        var back = Assert.Single(parts, p => p.Kind == PartKind.Back);
        Assert.Equal(560m, back.Bounds.Min.Y);
        Assert.Equal(563m, back.Bounds.Max.Y);
    }

    [Fact]
    public void Door_margins_and_gap_are_respected()
    {
        var doors = Build(Example).Where(p => p.Kind == PartKind.Door).OrderBy(p => p.Bounds.Min.X).ToList();
        Assert.Equal(2m, doors[0].Bounds.Min.X);
        Assert.Equal(3m, doors[1].Bounds.Min.X - doors[0].Bounds.Max.X);
        Assert.Equal(2m, 800m - doors[1].Bounds.Max.X);
        Assert.Equal(2m, doors[0].Bounds.Min.Z);
        Assert.Equal(718m, doors[0].Bounds.Max.Z);
    }

    [Fact]
    public void Shelf_is_centered_and_flush_with_the_rear()
    {
        var shelf = Assert.Single(Build(Example), p => p.Kind == PartKind.Shelf).Bounds;
        Assert.Equal(new Point3(19m, 20m, 351m), shelf.Min);
        Assert.Equal(new Point3(781m, 560m, 369m), shelf.Max);
    }

    private static readonly Dictionary<string, Func<WorkshopStandards, WorkshopStandards>> StandardChanges = new()
    {
        ["board"] = s => s with { Board = s.Board with { Thickness = 16m } },
        ["back"] = s => s with { BackPanel = s.BackPanel with { Thickness = 5m } },
        ["band"] = s => s with { Band = s.Band with { Thickness = 2m } },
        ["back margin"] = s => s with { BackMargin = 3m },
        ["shelf clearance"] = s => s with { ShelfWidthClearance = 4m },
        ["shelf depth"] = s => s with { ShelfDepthReduction = 30m },
        ["door margin"] = s => s with { DoorMargin = 4m },
        ["door gap"] = s => s with { DoorGap = 5m },
        ["pre-milling"] = s => s with { PreMilling = 0.5m },
    };

    public static TheoryData<string> StandardNames => new(StandardChanges.Keys);

    [Theory]
    [MemberData(nameof(StandardNames))]
    public void Every_standard_affects_the_part_list(string name)
    {
        var changed = StandardChanges[name](Standards);
        Assert.NotEqual(
            PartList.From(Build(Example), Standards),
            PartList.From(Build(Example, changed), changed));
    }

    [Fact]
    public void Sizes_that_do_not_divide_evenly_round_down_to_a_tenth()
    {
        // (800 - 2*2 - 2*3) / 3 = 263.33...
        var doors = Build(Example with { DoorCount = 3 }).Where(p => p.Kind == PartKind.Door);
        Assert.All(doors, d => Assert.Equal(263.3m, d.Size.Width));
    }

    [Theory]
    [InlineData(10, 720, 560, CabinetError.WidthTooSmall)]
    [InlineData(800, 10, 560, CabinetError.HeightTooSmall)]
    [InlineData(800, 720, 10, CabinetError.DepthTooSmall)]
    [InlineData(800, 720, 20, CabinetError.DepthTooSmall)] // no depth left for the shelf
    [InlineData(38, 720, 560, CabinetError.WidthTooSmall)] // no width left for the shelf
    [InlineData(800, 54, 560, CabinetError.TooManyShelves)] // shelf fills the whole inside
    [InlineData(0, 720, 560, CabinetError.WidthTooSmall)]
    [InlineData(-800, 720, 560, CabinetError.WidthTooSmall)]
    [InlineData(800, 720, 99999, CabinetError.TooLarge)]
    [InlineData(800.55, 720, 560, CabinetError.TooPrecise)]
    public void Invalid_sizes_are_rejected(double w, double h, double d, CabinetError expected)
    {
        var p = new CabinetParameters((decimal)w, (decimal)h, (decimal)d);
        Assert.Equal(expected, CabinetValidator.Validate(p, Standards));
        Assert.Throws<ArgumentException>(() => Build(p));
    }

    [Theory]
    [InlineData(38, 2, CabinetError.TooManyShelves)] // 38 * 18 = 684 fills the whole inside (720 - 36)
    [InlineData(37, 2, null)]                        // leaves 18 mm for 38 openings
    [InlineData(1, 160, CabinetError.TooManyDoors)]  // (796 - 159 * 3) / 160 = 1.99 -> 1.9, less 2 mm of band
    [InlineData(1, 156, null)]                       // (796 - 155 * 3) / 156 = 2.12 -> 2.1, less 2 mm of band
    [InlineData(1, 1000, CabinetError.TooManyDoors)]
    public void Too_many_parts_are_rejected(int shelves, int doors, CabinetError? expected) =>
        Assert.Equal(expected, SetCounts(shelves, doors));

    private static CabinetError? SetCounts(int shelves, int doors)
    {
        var document = new CabinetDocument(Example, Standards);
        return document.Execute(new SetShelfCount(shelves)) ?? document.Execute(new SetDoorCount(doors));
    }

    [Theory]
    [InlineData(-1, 2)]
    [InlineData(1, -1)]
    public void Negative_counts_are_rejected(int shelves, int doors) =>
        Assert.Equal(CabinetError.InvalidCount, SetCounts(shelves, doors));

    [Fact]
    public void Every_accepted_size_gives_positive_cut_sizes()
    {
        for (var size = 1m; size <= 120m; size++)
        {
            foreach (var p in new[] { Example with { Width = size }, Example with { Height = size }, Example with { Depth = size } })
            {
                if (CabinetValidator.Validate(p, Standards) is not null) continue;
                Assert.All(PartList.From(Build(p), Standards),
                    r => Assert.True(r.Cut.Length > 0 && r.Cut.Width > 0, $"{p}: {r}"));
            }
        }
    }

    [Fact]
    public void Part_numbers_start_at_one_and_are_unique()
    {
        var parts = Build(Example);
        Assert.Equal(Enumerable.Range(1, parts.Count), parts.Select(p => p.Number));
    }
}
