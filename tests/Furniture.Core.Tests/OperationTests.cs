using Furniture.Core.Cabinets;
using Furniture.Core.Editing;
using Furniture.Core.Parts;
using Furniture.Core.Sections;
using Xunit;

namespace Furniture.Core.Tests;

/// <summary>Positions are worked out by hand for the cabinet of section 5.3: 800 x 720 x 560, 18 mm board.</summary>
public class OperationTests
{
    private readonly CabinetDocument _document = new(new CabinetParameters(800m, 720m, 560m), WorkshopStandards.Default);

    private Part Of(PartRole role, int index = 0) => _document.Parts.Single(p => p.Slot == new PartSlot(role, index));

    private static Hole Hole(PartFace face, Measure u, Measure v, decimal diameter = 5m, decimal? depth = 12m) =>
        new(OperationId.New(), face, u, v, diameter, depth);

    private static Groove Groove(
        PartFace face, bool alongU, Measure distance, decimal width = 4m, decimal depth = 8m, decimal low = 0m, decimal high = 0m) =>
        new(OperationId.New(), face, alongU, distance, width, depth, low, high);

    private CabinetError? Add(PartRole role, Operation operation) =>
        _document.Execute(new SetOperation(Of(role).Id, operation));

    private PlacedHole Place(PartRole role, Hole hole)
    {
        Assert.Null(Add(role, hole));
        return OperationGeometry.Place(Of(role), hole);
    }

    private Box Place(PartRole role, Groove groove)
    {
        Assert.Null(Add(role, groove));
        return OperationGeometry.Place(Of(role), groove);
    }

    // Left side: x 0-18, y 0-560, z 0-720. Right side: x 782-800. Bottom: x 18-782, z 0-18.
    // Shelf: x 19-781, y 20-560, z 351-369. Door 1: x 2-398.5, y -18-0, z 2-718. Back: x 2-798, y 560-563, z 2-718.
    [Theory]
    [InlineData(PartRole.LeftSide, PartFace.High, 100, false, 37, false, 18, 37, 100, Axis.X, false)]
    [InlineData(PartRole.LeftSide, PartFace.Low, 100, false, 37, false, 0, 37, 100, Axis.X, true)]
    [InlineData(PartRole.LeftSide, PartFace.High, 100, true, 37, true, 18, 523, 620, Axis.X, false)]
    [InlineData(PartRole.RightSide, PartFace.Low, 100, false, 37, false, 782, 37, 100, Axis.X, true)]
    [InlineData(PartRole.LeftSide, PartFace.Start, 50, false, 9, false, 9, 50, 0, Axis.Z, true)]
    [InlineData(PartRole.LeftSide, PartFace.End, 50, false, 9, false, 9, 50, 720, Axis.Z, false)]
    [InlineData(PartRole.LeftSide, PartFace.Front, 50, false, 9, false, 9, 0, 50, Axis.Y, true)]
    [InlineData(PartRole.LeftSide, PartFace.Back, 50, false, 9, false, 9, 560, 50, Axis.Y, false)]
    [InlineData(PartRole.Bottom, PartFace.High, 64, false, 37, false, 82, 37, 18, Axis.Z, false)]
    [InlineData(PartRole.Bottom, PartFace.Start, 37, false, 9, false, 18, 37, 9, Axis.X, true)]
    [InlineData(PartRole.Bottom, PartFace.End, 37, false, 6, true, 782, 37, 12, Axis.X, false)]
    [InlineData(PartRole.Shelf, PartFace.Low, 10, true, 10, true, 771, 550, 351, Axis.Z, true)]
    [InlineData(PartRole.Door, PartFace.High, 100, false, 22.5, false, 24.5, 0, 102, Axis.Y, false)]
    [InlineData(PartRole.Door, PartFace.High, 100, true, 22.5, true, 376, 0, 618, Axis.Y, false)]
    public void A_hole_is_exactly_where_it_belongs(
        PartRole role, PartFace face, decimal u, bool uEnd, decimal v, bool vEnd,
        decimal x, decimal y, decimal z, Axis axis, bool positive)
    {
        var placed = Place(role, Hole(face, new(u, uEnd), new(v, vEnd)));
        Assert.Equal(new Point3(x, y, z), placed.Start);
        Assert.Equal((axis, positive, 12m, 5m, false), (placed.Axis, placed.IsPositive, placed.Depth, placed.Diameter, placed.IsThrough));
    }

    [Theory]
    [InlineData(PartRole.LeftSide, PartFace.High, true, 10, true, 0, 0, 10, 546, 0, 18, 550, 720)]     // along z, 10 from the back
    [InlineData(PartRole.LeftSide, PartFace.Low, true, 10, false, 0, 0, 0, 10, 0, 8, 14, 720)]         // outside, 10 from the front
    [InlineData(PartRole.LeftSide, PartFace.High, false, 100, false, 0, 0, 10, 0, 100, 18, 560, 104)]  // along y, 100 from the bottom
    [InlineData(PartRole.LeftSide, PartFace.High, false, 100, true, 5, 20, 10, 5, 616, 18, 540, 620)]  // stopped at both ends
    [InlineData(PartRole.Bottom, PartFace.High, true, 10, true, 0, 0, 18, 546, 10, 782, 550, 18)]
    [InlineData(PartRole.Top, PartFace.Low, true, 10, true, 30, 40, 48, 546, 702, 742, 550, 710)]
    public void A_groove_is_exactly_where_it_belongs(
        PartRole role, PartFace face, bool alongU, decimal distance, bool fromEnd, decimal low, decimal high,
        decimal x1, decimal y1, decimal z1, decimal x2, decimal y2, decimal z2)
    {
        var box = Place(role, Groove(face, alongU, new(distance, fromEnd), low: low, high: high));
        Assert.Equal(new Box(new(x1, y1, z1), new(x2, y2, z2)), box);
    }

    [Fact]
    public void A_rebate_for_the_back_is_a_groove_at_the_edge()
    {
        var rebate = Groove(PartFace.High, true, new(0m, true), 10m, 8m);
        Assert.Equal(new Box(new(10m, 550m, 0m), new(18m, 560m, 720m)), Place(PartRole.LeftSide, rebate));
        Assert.True(OperationGeometry.IsRebate(Of(PartRole.LeftSide), rebate));
        Assert.True(OperationGeometry.IsRebate(Of(PartRole.LeftSide), rebate with { Distance = new(550m) }));
        Assert.False(OperationGeometry.IsRebate(Of(PartRole.LeftSide), rebate with { Distance = new(1m) }));
    }

    [Fact]
    public void A_through_hole_comes_out_on_the_other_side()
    {
        var placed = Place(PartRole.LeftSide, Hole(PartFace.High, new(100m), new(37m), depth: null));
        Assert.Equal((18m, true), (placed.Depth, placed.IsThrough));
    }

    [Fact]
    public void Positions_follow_the_edge_they_are_measured_from()
    {
        var fromStart = Hole(PartFace.High, new(100m), new(37m));
        var fromEnd = Hole(PartFace.High, new(100m, true), new(37m, true));
        Place(PartRole.LeftSide, fromStart);
        Place(PartRole.LeftSide, fromEnd);
        Assert.Null(_document.Execute(new SetHeight(1000m)));
        Assert.Null(_document.Execute(new SetDepth(400m)));
        Assert.Equal(new Point3(18m, 37m, 100m), OperationGeometry.Place(Of(PartRole.LeftSide), fromStart).Start);
        Assert.Equal(new Point3(18m, 363m, 900m), OperationGeometry.Place(Of(PartRole.LeftSide), fromEnd).Start);
    }

    [Theory]
    [InlineData(2.5, 2.5, 5, 12, null)]
    [InlineData(717.5, 557.5, 5, 18, null)]
    [InlineData(2.4, 37, 5, 12, CabinetError.OperationDoesNotFit)]
    [InlineData(100, 2.4, 5, 12, CabinetError.OperationDoesNotFit)]
    [InlineData(717.6, 37, 5, 12, CabinetError.OperationDoesNotFit)]
    [InlineData(100, 557.6, 5, 12, CabinetError.OperationDoesNotFit)]
    [InlineData(100, 37, 5, 18.1, CabinetError.OperationDoesNotFit)]
    [InlineData(100, 37, 600, 12, CabinetError.OperationDoesNotFit)]
    [InlineData(100, 37, 0, 12, CabinetError.OperationInvalid)]
    [InlineData(100, 37, -5, 12, CabinetError.OperationInvalid)]
    [InlineData(100, 37, 5, 0, CabinetError.OperationInvalid)]
    [InlineData(-100, 37, 5, 12, CabinetError.OperationInvalid)]
    [InlineData(100.001, 37, 5, 12, CabinetError.OperationInvalid)]
    [InlineData(10001, 37, 5, 12, CabinetError.OperationInvalid)]
    public void Holes_are_checked(double u, double v, double diameter, double depth, CabinetError? expected)
    {
        var before = _document.Parts;
        Assert.Equal(expected, Add(PartRole.LeftSide,
            Hole(PartFace.High, new((decimal)u), new((decimal)v), (decimal)diameter, (decimal)depth)));
        if (expected is not null) Assert.Equal(before, _document.Parts);
    }

    [Theory]
    [InlineData(8, 60, null)]
    [InlineData(18, 60, null)]
    [InlineData(18.1, 60, CabinetError.OperationDoesNotFit)]
    [InlineData(8, 721, CabinetError.OperationDoesNotFit)]
    public void Holes_in_an_edge_must_stay_inside_the_board(double diameter, double depth, CabinetError? expected) =>
        Assert.Equal(expected, Add(PartRole.LeftSide, Hole(PartFace.Start, new(50m), new(9m), (decimal)diameter, (decimal)depth)));

    [Theory]
    [InlineData(PartFace.High, 10, 4, 8, 0, 0, null)]
    [InlineData(PartFace.High, 556, 4, 17.9, 0, 0, null)]
    [InlineData(PartFace.High, 557, 4, 8, 0, 0, CabinetError.OperationDoesNotFit)]
    [InlineData(PartFace.High, 0, 560, 8, 0, 0, CabinetError.OperationDoesNotFit)]
    [InlineData(PartFace.High, 10, 4, 18, 0, 0, CabinetError.OperationDoesNotFit)]
    [InlineData(PartFace.High, 10, 4, 8, 360, 360, CabinetError.OperationDoesNotFit)]
    [InlineData(PartFace.High, 10, 4, 8, 360, 359, null)]
    [InlineData(PartFace.Front, 10, 4, 8, 0, 0, CabinetError.OperationInvalid)]
    [InlineData(PartFace.High, 10, 0, 8, 0, 0, CabinetError.OperationInvalid)]
    [InlineData(PartFace.High, 10, 4, 0, 0, 0, CabinetError.OperationInvalid)]
    [InlineData(PartFace.High, -1, 4, 8, 0, 0, CabinetError.OperationInvalid)]
    [InlineData(PartFace.High, 10, 4, 8, -1, 0, CabinetError.OperationInvalid)]
    public void Grooves_are_checked(
        PartFace face, double distance, double width, double depth, double low, double high, CabinetError? expected) =>
        Assert.Equal(expected, Add(PartRole.LeftSide, Groove(
            face, true, new((decimal)distance), (decimal)width, (decimal)depth, (decimal)low, (decimal)high)));

    [Fact]
    public void A_resize_that_would_lose_an_operation_is_rejected()
    {
        Place(PartRole.LeftSide, Hole(PartFace.High, new(700m), new(37m)));
        Assert.Equal(CabinetError.OperationDoesNotFit, _document.Execute(new SetHeight(700m)));
        Assert.Null(_document.Execute(new SetHeight(702.5m)));
        Assert.Equal(720m - 17.5m, _document.Parameters.Height);
    }

    [Fact]
    public void A_thinner_board_that_is_thinner_than_a_hole_is_rejected()
    {
        Place(PartRole.LeftSide, Hole(PartFace.High, new(100m), new(37m), depth: 17m));
        var thin = WorkshopStandards.Default with { Board = new Material("16", 16m, true) };
        Assert.Equal(CabinetError.OperationDoesNotFit, _document.Execute(new SetStandards(thin)));
    }

    [Fact]
    public void Operations_can_be_changed_and_removed()
    {
        var hole = Hole(PartFace.High, new(100m), new(37m));
        var groove = Groove(PartFace.High, true, new(10m, true));
        Assert.Null(Add(PartRole.LeftSide, hole));
        Assert.Null(Add(PartRole.LeftSide, groove));
        Assert.Null(Add(PartRole.LeftSide, hole with { Diameter = 8m }));
        Assert.Equal([hole with { Diameter = 8m }, groove], Of(PartRole.LeftSide).Operations);
        Assert.Empty(Of(PartRole.RightSide).Operations);

        Assert.Null(_document.Execute(new RemoveOperation(Of(PartRole.LeftSide).Id, hole.Id)));
        Assert.Equal([groove], Of(PartRole.LeftSide).Operations);
        Assert.Equal(CabinetError.OperationNotFound,
            _document.Execute(new RemoveOperation(Of(PartRole.LeftSide).Id, hole.Id)));
        Assert.Null(_document.Execute(new RemoveOperation(Of(PartRole.LeftSide).Id, groove.Id)));
        Assert.Empty(_document.Parameters.Overrides);
    }

    [Fact]
    public void Every_change_can_be_undone_and_redone()
    {
        var hole = Hole(PartFace.High, new(100m), new(37m));
        var id = Of(PartRole.LeftSide).Id;
        ICabinetCommand[] commands =
            [new SetOperation(id, hole), new SetOperation(id, hole with { Depth = null }), new RemoveOperation(id, hole.Id)];
        foreach (var command in commands)
        {
            var before = (_document.Parameters, _document.Parts);
            Assert.Null(_document.Execute(command));
            var after = (_document.Parameters, _document.Parts);
            Assert.NotEqual(before, after);
            _document.Undo();
            Assert.Equal(before, (_document.Parameters, _document.Parts));
            _document.Redo();
            Assert.Equal(after, (_document.Parameters, _document.Parts));
        }
    }

    [Fact]
    public void Drilled_parts_get_their_own_row_in_the_part_list()
    {
        Place(PartRole.LeftSide, Hole(PartFace.High, new(100m), new(37m)));
        Assert.Equal([1, 1], PartList.From(_document.Parts, WorkshopStandards.Default)
            .Where(r => r.Kind == PartKind.Side).Select(r => r.Quantity));
    }

    [Fact]
    public void Operations_do_not_change_sizes_and_disappear_with_reset()
    {
        var before = _document.Parts;
        Place(PartRole.LeftSide, Groove(PartFace.High, true, new(10m)));
        Assert.Equal(before.Select(p => (p.Size, p.Bounds)), _document.Parts.Select(p => (p.Size, p.Bounds)));
        Assert.Null(_document.Execute(new ResetPart(Of(PartRole.LeftSide).Id)));
        Assert.Equal(before, _document.Parts);
    }

    [Fact]
    public void The_number_of_operations_is_limited()
    {
        var operations = Enumerable.Range(0, OperationGeometry.MaxPerPart)
            .Select(i => (Operation)Hole(PartFace.High, new(10m + i), new(37m)));
        var id = Of(PartRole.LeftSide).Id;
        var parameters = _document.Parameters with
        {
            Overrides = PartOverrides.Empty.With(id, new PartOverride { Operations = new(operations) }),
        };
        var ids = _document.Parts.ToDictionary(p => p.Slot, p => p.Id);
        var full = new CabinetDocument(parameters, WorkshopStandards.Default, ids);
        Assert.Equal(CabinetError.TooManyOperations,
            full.Execute(new SetOperation(id, Hole(PartFace.High, new(10m), new(100m)))));
    }

    [Theory]
    [InlineData(PartRole.LeftSide, "Left Right Bottom Top Front Back")]
    [InlineData(PartRole.Shelf, "Bottom Top Left Right Front Back")]
    [InlineData(PartRole.Door, "Front Back Bottom Top Left Right")]
    [InlineData(PartRole.Back, "Front Back Left Right Bottom Top")]
    public void Faces_are_described_by_where_they_are_in_the_cabinet(PartRole role, string expected) =>
        Assert.Equal(expected, string.Join(" ", Enum.GetValues<PartFace>().Select(f => Of(role).SideOf(f))));

    // --- Removing a shelf keeps the others in place

    [Fact]
    public void Removing_a_shelf_keeps_the_others_in_place()
    {
        Assert.Null(_document.Execute(new SetShelfCount(4)));
        var shelves = _document.Parts.Where(p => p.Kind == PartKind.Shelf).ToList();
        Assert.Null(_document.Execute(new RemoveSeparator(shelves[1].Id)));
        Assert.Equal(new[] { shelves[0], shelves[2], shelves[3] }.Select(s => (s.Id, s.Bounds)),
            _document.Parts.Where(p => p.Kind == PartKind.Shelf).Select(s => (s.Id, s.Bounds)));
        Assert.Single(((Split)_document.Parameters.Interior).Children, c => c.Size is null);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Removing_a_divider_keeps_the_others_in_place(int index)
    {
        var root = _document.Parameters.Interior.Id;
        Assert.Null(_document.Execute(new SetShelfCount(0)));
        Assert.Null(_document.Execute(new SetDividerCount(root, 3)));
        var dividers = _document.Parts.Where(p => p.Kind == PartKind.Divider).ToList();
        Assert.Null(_document.Execute(new RemoveSeparator(dividers[index].Id)));
        dividers.RemoveAt(index);
        Assert.Equal(dividers.Select(d => (d.Id, d.Bounds)),
            _document.Parts.Where(p => p.Kind == PartKind.Divider).Select(d => (d.Id, d.Bounds)));
    }

    [Fact]
    public void Removing_a_board_between_two_fixed_spaces_keeps_automatic_spaces_automatic()
    {
        Assert.Null(_document.Execute(new SetShelfCount(3)));
        var split = (Split)_document.Parameters.Interior;
        Assert.Null(_document.Execute(new SetSectionSize(split.Children[0].Section.Id, 100m)));
        Assert.Null(_document.Execute(new SetSectionSize(split.Children[1].Section.Id, 50m)));
        Assert.Null(_document.Execute(new RemoveSeparator(split.Separators[0].Id)));
        Assert.Equal([168m, null, null], ((Split)_document.Parameters.Interior).Children.Select(c => c.Size));
    }

    [Fact]
    public void Removing_a_board_works_when_sizes_are_not_in_whole_steps()
    {
        var odd = WorkshopStandards.Default with { Board = new Material("16.45", 16.45m, true) };
        Assert.Null(_document.Execute(new SetStandards(odd)));
        Assert.Null(_document.Execute(new SetShelfCount(3)));
        var split = (Split)_document.Parameters.Interior;
        Assert.Null(_document.Execute(new RemoveSeparator(split.Separators[0].Id)));
        Assert.Equal(2, _document.Parts.Count(p => p.Kind == PartKind.Shelf));
    }
}
