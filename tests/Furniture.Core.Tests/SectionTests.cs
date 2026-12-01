using Furniture.Core.Cabinets;
using Furniture.Core.Editing;
using Furniture.Core.Parts;
using Furniture.Core.Sections;
using Xunit;

namespace Furniture.Core.Tests;

public class SectionTests
{
    private static readonly WorkshopStandards Standards = WorkshopStandards.Default;

    private readonly CabinetDocument _document = new(
        new CabinetParameters(1000m, 2000m, 300m, DoorCount: 0) { Interior = SectionTree.WithShelves(0) }, Standards);

    private Section Root => _document.Parameters.Interior;

    private Split RootSplit => (Split)Root;

    private Section Child(int index) => RootSplit.Children[index].Section;

    private void Do(ICabinetCommand command) => Assert.Null(_document.Execute(command));

    private CabinetError? Try(ICabinetCommand command) => _document.Execute(command);

    private SectionLayout Layout => SectionLayout.For(_document.Parameters, Standards);

    private Area AreaOf(Section section) => Layout.Sections.Single(s => s.Section.Id == section.Id).Area;

    private List<Part> PartsOf(PartKind kind) => _document.Parts.Where(p => p.Kind == kind).ToList();

    private void BuildBookcase()
    {
        Do(new SetDividerCount(Root.Id, 1));
        Do(new SetShelfCount(4, Child(0).Id));
        Do(new SetShelfCount(2, Child(1).Id));
        Do(new SetSectionSize(((Split)Child(1)).Children[0].Section.Id, 400m));
    }

    [Fact]
    public void The_bookcase_matches_the_hand_calculation()
    {
        BuildBookcase();

        // Inside: 1000 - 36 = 964 wide, 2000 - 36 = 1964 high. Columns: (964 - 18) / 2 = 473.
        var divider = Assert.Single(PartsOf(PartKind.Divider));
        Assert.Equal(new PanelSize(1964m, 300m), divider.Size);
        Assert.Equal(new Point3(491m, 0m, 18m), divider.Bounds.Min);
        Assert.Equal(new Point3(509m, 300m, 1982m), divider.Bounds.Max);

        // Loose shelves: 473 - 2 = 471 wide, 300 - 20 = 280 deep. Left openings: (1964 - 72) / 5 = 378.4.
        var shelves = PartsOf(PartKind.Shelf);
        Assert.Equal(6, shelves.Count);
        Assert.All(shelves, s => Assert.Equal(new PanelSize(471m, 280m), s.Size));
        Assert.Equal([396.4m, 792.8m, 1189.2m, 1585.6m],
            shelves.Where(s => s.Bounds.Min.X == 19m).Select(s => s.Bounds.Min.Z));

        // Right openings: 400 fixed, then (1964 - 36 - 400) / 2 = 764 each.
        Assert.Equal([418m, 1200m], shelves.Where(s => s.Bounds.Min.X == 510m).Select(s => s.Bounds.Min.Z));

        var rows = PartList.From(_document.Parts, Standards);
        Assert.Equal(new PanelSize(1964m, 299m), Assert.Single(rows, r => r.Kind == PartKind.Divider).Cut);
        Assert.Equal((6, new PanelSize(471m, 279m)),
            Assert.Single(rows, r => r.Kind == PartKind.Shelf) is var row ? (row.Quantity, row.Cut) : default);
    }

    [Fact]
    public void Fixed_sizes_stay_and_automatic_sizes_follow_when_the_cabinet_grows()
    {
        BuildBookcase();
        Do(new SetHeight(2200m));
        // (2200 - 36 - 36 - 400) / 2 = 864
        Assert.Equal([400m, 864m, 864m], ((Split)Child(1)).Children.Select(c => AreaOf(c.Section).Height));
    }

    [Fact]
    public void Columns_inside_a_row_and_rows_inside_a_column_are_possible()
    {
        Do(new SetShelfCount(1, Root.Id));
        Do(new SetDividerCount(Child(1).Id, 2));
        Do(new SetShelfCount(3, ((Split)Child(1)).Children[1].Section.Id));
        Assert.Equal(2, PartsOf(PartKind.Divider).Count);
        Assert.Equal(4, PartsOf(PartKind.Shelf).Count);
        AssertNoOverlap(_document.Parts);
    }

    [Fact]
    public void What_does_not_divide_evenly_goes_to_the_last_space()
    {
        Do(new SetShelfCount(2, Root.Id)); // (1964 - 36) / 3 = 642.66...
        Assert.Equal([642.6m, 642.6m, 642.8m], RootSplit.Children.Select(c => AreaOf(c.Section).Height));
    }

    [Fact]
    public void A_fixed_shelf_fills_the_opening()
    {
        BuildBookcase();
        var shelf = ((Split)Child(0)).Separators[1];
        Do(new SetShelfFixed(shelf.Id, true));
        var part = _document.Parts.Single(p => p.Id == shelf.Id);
        Assert.Equal(new PanelSize(473m, 300m), part.Size);
        Assert.Equal(new Point3(18m, 0m, 792.8m), part.Bounds.Min);
        AssertNoOverlap(_document.Parts);
    }

    [Theory]
    [InlineData(0)] // divider below the shelf
    [InlineData(1)] // divider above the shelf
    public void A_shelf_that_touches_a_divider_is_always_fixed(int child)
    {
        Do(new SetShelfCount(1, Root.Id));
        var shelf = RootSplit.Separators[0].Id;
        Assert.Equal(new PanelSize(962m, 280m), _document.Parts.Single(p => p.Id == shelf).Size);
        Do(new SetDividerCount(Child(child).Id, 1));
        Assert.Equal(new PanelSize(964m, 300m), _document.Parts.Single(p => p.Id == shelf).Size);
        Assert.True(Layout.Separators.Single(s => s.Separator.Id == shelf).IsForcedFixed);
    }

    [Fact]
    public void A_shelf_that_does_not_touch_a_divider_stays_loose()
    {
        Do(new SetShelfCount(1, Root.Id));
        var outer = RootSplit.Separators[0].Id;
        Do(new SetShelfCount(1, Child(1).Id));
        Do(new SetDividerCount(((Split)Child(1)).Children[1].Section.Id, 1));
        Assert.Equal(280m, _document.Parts.Single(p => p.Id == outer).Size.Width);
    }

    [Fact]
    public void Changing_a_count_keeps_the_content_of_the_remaining_spaces()
    {
        BuildBookcase();
        var ids = PartsOf(PartKind.Shelf).Select(p => p.Id).ToList();
        Do(new SetDividerCount(Root.Id, 2));
        Assert.Equal(ids, PartsOf(PartKind.Shelf).Select(p => p.Id));
        Do(new SetDividerCount(Root.Id, 1));
        Assert.Equal(ids, PartsOf(PartKind.Shelf).Select(p => p.Id));
    }

    [Fact]
    public void Retyping_a_count_keeps_the_content()
    {
        BuildBookcase();
        var before = _document.Parameters;
        _document.BeginGroup();
        Do(new SetDividerCount(Root.Id, 0));
        Do(new SetDividerCount(Root.Id, 1));
        _document.EndGroup();
        Assert.Equal(before, _document.Parameters);
    }

    [Fact]
    public void Setting_the_count_to_zero_keeps_the_first_space()
    {
        BuildBookcase();
        var first = Child(0);
        var id = Root.Id;
        Do(new SetDividerCount(Root.Id, 0));
        Assert.Equal(id, Root.Id); // the selection stays valid
        Assert.Equal(((Split)first).Children, RootSplit.Children);
        Assert.Equal(4, PartsOf(PartKind.Shelf).Count);
    }

    [Fact]
    public void The_other_direction_cannot_be_counted_in_a_divided_section()
    {
        BuildBookcase();
        Assert.Equal(CabinetError.AlreadyDivided, Try(new SetShelfCount(1, Root.Id)));
        Assert.Null(Try(new SetShelfCount(0, Root.Id)));
        Assert.Equal(6, PartsOf(PartKind.Shelf).Count);
    }

    [Fact]
    public void Removing_a_shelf_removes_exactly_that_shelf()
    {
        Do(new SetShelfCount(3, Root.Id));
        var ids = RootSplit.Separators.Select(s => s.Id).ToList();
        Do(new RemoveSeparator(ids[1]));
        Assert.Equal([ids[0], ids[2]], PartsOf(PartKind.Shelf).Select(p => p.Id));
        Assert.Equal(3, RootSplit.Children.Count);
    }

    [Fact]
    public void Removing_a_shelf_between_a_divided_and_an_empty_space_keeps_the_divided_one()
    {
        Do(new SetShelfCount(1, Root.Id));
        Do(new SetDividerCount(Child(1).Id, 2));
        Do(new RemoveSeparator(RootSplit.Separators[0].Id));
        Assert.Equal(SplitDirection.Columns, RootSplit.Direction);
        Assert.Equal(2, PartsOf(PartKind.Divider).Count);
        Assert.Empty(PartsOf(PartKind.Shelf));
    }

    [Fact]
    public void Removing_the_last_separator_leaves_an_undivided_space()
    {
        Do(new SetShelfCount(1, Root.Id));
        Do(new RemoveSeparator(RootSplit.Separators[0].Id));
        Assert.IsType<Space>(Root);
    }

    [Fact]
    public void Removing_a_separator_joins_fixed_sizes()
    {
        Do(new SetShelfCount(2, Root.Id));
        Do(new SetSectionSize(Child(0).Id, 300m));
        Do(new SetSectionSize(Child(1).Id, 200m));
        Do(new RemoveSeparator(RootSplit.Separators[0].Id));
        Assert.Equal(518m, AreaOf(Child(0)).Height); // 300 + 18 + 200
    }

    [Fact]
    public void One_space_must_stay_automatic()
    {
        Do(new SetShelfCount(1, Root.Id));
        Do(new SetSectionSize(Child(0).Id, 300m));
        Assert.Equal(CabinetError.NoAutomaticSection, Try(new SetSectionSize(Child(1).Id, 300m)));
    }

    [Fact]
    public void Removing_the_automatic_space_makes_the_last_one_automatic()
    {
        Do(new SetShelfCount(2, Root.Id));
        Do(new SetSectionSize(Child(0).Id, 300m));
        Do(new SetSectionSize(Child(1).Id, 300m));
        Do(new SetShelfCount(1, Root.Id));
        Assert.Equal([300m, null], RootSplit.Children.Select(c => c.Size));
    }

    [Fact]
    public void A_size_can_be_made_automatic_again()
    {
        Do(new SetShelfCount(1, Root.Id));
        Do(new SetSectionSize(Child(0).Id, 300m));
        Do(new SetSectionSize(Child(0).Id, null));
        Assert.Equal(973m, AreaOf(Child(0)).Height); // (1964 - 18) / 2
    }

    [Theory]
    [InlineData(0, CabinetError.SectionSizeInvalid)]
    [InlineData(-5, CabinetError.SectionSizeInvalid)]
    [InlineData(100.05, CabinetError.TooPrecise)]
    [InlineData(6000, CabinetError.TooLarge)]
    [InlineData(1946, CabinetError.FixedSizesTooLarge)] // 1964 - 18 leaves nothing for the other space
    [InlineData(1945, null)]
    public void Fixed_sizes_are_checked(double size, CabinetError? expected)
    {
        Do(new SetShelfCount(1, Root.Id));
        Assert.Equal(expected, Try(new SetSectionSize(Child(0).Id, (decimal)size)));
    }

    [Fact]
    public void A_cabinet_cannot_shrink_below_its_fixed_sizes()
    {
        Do(new SetShelfCount(1, Root.Id));
        Do(new SetSectionSize(Child(0).Id, 1000m));
        Assert.Equal(CabinetError.FixedSizesTooLarge, Try(new SetHeight(1054m)));
        Assert.Null(Try(new SetHeight(1055m))); // 1055 - 36 - 18 - 1000 = 1
    }

    [Theory]
    [InlineData(54, CabinetError.TooManyDividers)] // 54 * 18 = 972 > 964
    [InlineData(53, null)]                         // leaves 10 mm for 54 spaces
    [InlineData(int.MaxValue, CabinetError.TooManyDividers)]
    [InlineData(-1, CabinetError.InvalidCount)]
    public void Divider_counts_are_checked(int count, CabinetError? expected) =>
        Assert.Equal(expected, Try(new SetDividerCount(Root.Id, count)));

    [Fact]
    public void A_column_too_narrow_for_its_shelf_is_rejected()
    {
        Do(new SetDividerCount(Root.Id, 1));
        Do(new SetShelfCount(1, Child(0).Id));
        Assert.Equal(CabinetError.SectionTooNarrow, Try(new SetSectionSize(Child(0).Id, 2m)));
        Assert.Null(Try(new SetSectionSize(Child(0).Id, 3m)));
    }

    [Fact]
    public void Nesting_is_limited()
    {
        Do(new SetWidth(5000m));
        Do(new SetHeight(5000m));
        var target = Root.Id;
        CabinetError? error = null;
        var depth = 0;
        for (; depth < 50 && error is null; depth++)
        {
            ICabinetCommand command = depth % 2 == 0 ? new SetShelfCount(1, target) : new SetDividerCount(target, 1);
            error = Try(command);
            if (error is null) target = ((Split)SectionTree.Find(Root, target)!).Children[0].Section.Id;
        }

        Assert.Equal(CabinetError.TooDeep, error);
        Assert.Equal(SectionTree.MaxDepth, depth - 1);
    }

    [Fact]
    public void Commands_for_a_section_that_no_longer_exists_are_rejected()
    {
        Assert.Equal(CabinetError.SectionNotFound, Try(new SetShelfCount(1, SectionId.New())));
        Assert.Equal(CabinetError.SectionNotFound, Try(new SetSectionSize(SectionId.New(), 1m)));
        Assert.Equal(CabinetError.SectionNotFound, Try(new SetSectionSize(Root.Id, 100m)));
        Assert.Equal(CabinetError.SectionNotFound, Try(new RemoveSeparator(PartId.New())));
        Assert.Equal(CabinetError.SectionNotFound, Try(new SetShelfFixed(PartId.New(), true)));
    }

    [Fact]
    public void Every_structure_command_can_be_undone_and_redone()
    {
        BuildBookcase();
        ICabinetCommand[] commands =
        [
            new SetDividerCount(Root.Id, 2),
            new SetShelfCount(1, Child(0).Id),
            new SetSectionSize(Child(0).Id, 300m),
            new SetShelfFixed(((Split)Child(0)).Separators[0].Id, true),
            new RemoveSeparator(RootSplit.Separators[0].Id),
        ];
        foreach (var command in commands)
        {
            var before = (_document.Parameters, _document.Parts);
            Do(command);
            var after = (_document.Parameters, _document.Parts);
            Assert.NotEqual(before, after);
            _document.Undo();
            Assert.Equal(before, (_document.Parameters, _document.Parts));
            _document.Redo();
            Assert.Equal(after, (_document.Parameters, _document.Parts));
            _document.Undo();
        }
    }

    [Fact]
    public void Random_structures_are_always_consistent()
    {
        var random = new Random(3);
        var accepted = 0;
        for (var run = 0; run < 100; run++)
        {
            var document = new CabinetDocument(new(1200m, 2000m, 400m), Standards);
            for (var step = 0; step < 40; step++)
            {
                var layout = SectionLayout.For(document.Parameters, Standards);
                var section = layout.Sections[random.Next(layout.Sections.Count)].Section.Id;
                var separator = layout.Separators.Count == 0
                    ? PartId.New() : layout.Separators[random.Next(layout.Separators.Count)].Separator.Id;
                ICabinetCommand command = random.Next(8) switch
                {
                    0 or 1 => new SetShelfCount(random.Next(0, 4), section),
                    2 or 3 => new SetDividerCount(section, random.Next(0, 4)),
                    4 => new SetSectionSize(section, random.Next(2) == 0 ? null : random.Next(1, 800)),
                    5 => new SetShelfFixed(separator, random.Next(2) == 0),
                    6 => new RemoveSeparator(separator),
                    _ => new SetWidth(random.Next(400, 2400)),
                };
                var before = (document.Parameters, document.Parts);
                if (document.Execute(command) is not null)
                {
                    Assert.Equal(before, (document.Parameters, document.Parts));
                    continue;
                }

                accepted++;
                AssertNoOverlap(document.Parts);
                var p = document.Parameters;
                Assert.All(document.Parts.Where(x => x.Kind is PartKind.Shelf or PartKind.Divider), x =>
                {
                    Assert.True(x.Bounds.Min.X >= 18m && x.Bounds.Max.X <= p.Width - 18m);
                    Assert.True(x.Bounds.Min.Z >= 18m && x.Bounds.Max.Z <= p.Height - 18m);
                    Assert.True(x.Bounds.Min.Y >= 0m && x.Bounds.Max.Y <= p.Depth);
                });
                Assert.All(PartList.From(document.Parts, Standards),
                    r => Assert.True(r.Cut.Length > 0 && r.Cut.Width > 0));
                Assert.Equal(document.Parts.Count, document.Parts.Select(x => x.Id).Distinct().Count());
                Assert.Equal(document.Parts.Count, document.Parts.Select(x => x.Slot).Distinct().Count());
                AssertFilled(p);
            }
        }

        Assert.True(accepted > 1000, $"only {accepted} edits were accepted");
    }

    /// <summary>The spaces and separators of every split add up exactly to its size.</summary>
    private static void AssertFilled(CabinetParameters p)
    {
        var layout = SectionLayout.For(p, Standards);
        foreach (var placed in layout.Sections)
        {
            if (placed.Section is not Split split) continue;
            decimal Along(Area a) => split.Direction == SplitDirection.Columns ? a.Width : a.Height;
            var children = split.Children.Select(c => layout.Sections.Single(s => s.Section.Id == c.Section.Id).Area);
            Assert.Equal(Along(placed.Area), children.Sum(Along) + 18m * split.Separators.Count);
            Assert.Contains(split.Children, c => c.Size is null);
        }
    }

    private static void AssertNoOverlap(IReadOnlyList<Part> parts)
    {
        for (var i = 0; i < parts.Count; i++)
            for (var j = i + 1; j < parts.Count; j++)
                Assert.False(parts[i].Bounds.Overlaps(parts[j].Bounds), $"{parts[i]} overlaps {parts[j]}");
    }
}
