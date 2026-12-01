using Furniture.Core.Cabinets;
using Furniture.Core.Editing;
using Furniture.Core.Parts;
using Furniture.Core.Sections;
using Xunit;

namespace Furniture.Core.Tests;

public class PartOverrideTests
{
    private static readonly WorkshopStandards Standards = WorkshopStandards.Default;
    private static readonly Material White = new("White", 18m, HasGrain: false);
    private static readonly Material Oak = new("Oak", 18m, HasGrain: true);
    private static readonly EdgeBand Thick = new("Band 2", 2m);

    private readonly CabinetDocument _document = new(new CabinetParameters(800m, 720m, 560m), Standards);

    private Part Of(PartRole role, int index = 0) => _document.Parts.Single(p => p.Slot == new PartSlot(role, index));

    private PartListRow Row(PartKind kind) =>
        PartList.From(_document.Parts, Standards).Single(r => r.Kind == kind);

    private void Do(ICabinetCommand command) => Assert.Null(_document.Execute(command));

    [Fact]
    public void A_part_can_be_named()
    {
        Do(new SetPartName(Of(PartRole.LeftSide).Id, "  Window side "));
        Assert.Equal("Window side", Of(PartRole.LeftSide).Name);
        Assert.Null(Of(PartRole.RightSide).Name);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void An_empty_name_means_the_default(string? name)
    {
        Do(new SetPartName(Of(PartRole.LeftSide).Id, "x"));
        Do(new SetPartName(Of(PartRole.LeftSide).Id, name));
        Assert.Null(Of(PartRole.LeftSide).Name);
        Assert.Empty(_document.Parameters.Overrides);
    }

    [Fact]
    public void Too_long_names_are_rejected() =>
        Assert.Equal(CabinetError.NameTooLong,
            _document.Execute(new SetPartName(Of(PartRole.LeftSide).Id, new string('x', PartOverride.MaxNameLength + 1))));

    [Fact]
    public void A_material_of_the_same_thickness_can_be_chosen()
    {
        Do(new SetPartMaterial(Of(PartRole.LeftSide).Id, Oak));
        Assert.Equal(Oak, Of(PartRole.LeftSide).Material);
        Assert.Equal(Standards.Board, Of(PartRole.RightSide).Material);
    }

    [Fact]
    public void A_material_of_another_thickness_is_rejected()
    {
        var before = _document.Parameters;
        Assert.Equal(CabinetError.MaterialThickness,
            _document.Execute(new SetPartMaterial(Of(PartRole.LeftSide).Id, White with { Thickness = 16m })));
        Assert.Equal(before, _document.Parameters);
        Assert.False(_document.CanUndo);
    }

    [Fact]
    public void A_material_without_grain_has_no_grain_direction()
    {
        var id = Of(PartRole.LeftSide).Id;
        Do(new SetPartGrain(id, GrainDirection.AlongWidth));
        Do(new SetPartMaterial(id, White));
        Assert.Equal(GrainDirection.None, Of(PartRole.LeftSide).Grain);
        Do(new SetPartMaterial(id, Oak));
        Assert.Equal(GrainDirection.AlongWidth, Of(PartRole.LeftSide).Grain);
    }

    // 800 x 720 x 560: the side is 720 x 560 finished, 720 x 559 with 1 mm on the front (section 5.3).
    [Theory]
    [InlineData(PartEdge.Start, 718, 559)]
    [InlineData(PartEdge.End, 718, 559)]
    [InlineData(PartEdge.Front, 720, 558)]
    [InlineData(PartEdge.Back, 720, 557)]
    public void Banding_can_be_chosen_per_edge(PartEdge edge, decimal length, decimal width)
    {
        foreach (var role in new[] { PartRole.LeftSide, PartRole.RightSide })
            Do(new SetPartBand(Of(role).Id, edge, new BandChoice(Thick)));
        Assert.Equal(new PanelSize(720m, 560m), Row(PartKind.Side).Finished);
        Assert.Equal(new PanelSize(length, width), Row(PartKind.Side).Cut);
    }

    [Fact]
    public void Banding_can_be_removed_from_an_edge_and_reset()
    {
        var id = Of(PartRole.Back).Id;
        Do(new SetPartBand(Of(PartRole.Shelf).Id, PartEdge.Front, new BandChoice(null)));
        Assert.Equal(new PanelSize(762m, 540m), Row(PartKind.Shelf).Cut);
        Do(new SetPartBand(Of(PartRole.Shelf).Id, PartEdge.Front, null));
        Assert.Equal(new PanelSize(762m, 539m), Row(PartKind.Shelf).Cut);
        Assert.Empty(_document.Parameters.Overrides);
        Assert.Equal(EdgeBanding.None, _document.Parts.Single(p => p.Id == id).Banding);
    }

    [Fact]
    public void Changed_parts_get_their_own_row_in_the_part_list()
    {
        Do(new SetPartName(Of(PartRole.LeftSide).Id, "Window side"));
        var rows = PartList.From(_document.Parts, Standards).Where(r => r.Kind == PartKind.Side).ToList();
        Assert.Equal([("Window side", 1), (null, 1)], rows.Select(r => (r.Name, r.Quantity)));
    }

    [Fact]
    public void Changes_stay_when_the_cabinet_is_resized()
    {
        var id = Of(PartRole.Door, 1).Id;
        Do(new SetPartMaterial(id, Oak));
        Do(new SetWidth(1000m));
        Do(new SetShelfCount(4));
        Assert.Equal(Oak, _document.Parts.Single(p => p.Id == id).Material);
    }

    [Fact]
    public void Changes_disappear_with_the_part_and_return_with_undo()
    {
        var id = Of(PartRole.Door, 1).Id;
        Do(new SetPartMaterial(id, Oak));
        Do(new SetDoorCount(1));
        Assert.Empty(_document.Parameters.Overrides);
        _document.Undo();
        Assert.Equal(Oak, _document.Parts.Single(p => p.Id == id).Material);
        Do(new SetDoorCount(1));
        Do(new SetDoorCount(2));
        Assert.Equal(Standards.Board, Of(PartRole.Door, 1).Material);
    }

    [Fact]
    public void Retyping_a_count_keeps_the_changes()
    {
        Do(new SetPartMaterial(Of(PartRole.Door, 1).Id, Oak));
        var before = _document.Parameters;
        _document.BeginGroup();
        Do(new SetDoorCount(1));
        Do(new SetDoorCount(2));
        _document.EndGroup();
        Assert.Equal(before, _document.Parameters);
        Assert.Equal(Oak, Of(PartRole.Door, 1).Material);
    }

    [Fact]
    public void Reset_removes_every_change_of_one_part()
    {
        var parts = _document.Parts;
        var id = Of(PartRole.LeftSide).Id;
        Do(new SetPartName(id, "x"));
        Do(new SetPartMaterial(id, Oak));
        Do(new SetPartGrain(id, GrainDirection.AlongWidth));
        Do(new SetPartBand(id, PartEdge.Back, new BandChoice(Thick)));
        Do(new ResetPart(id));
        Assert.Equal(parts, _document.Parts);
        Assert.Empty(_document.Parameters.Overrides);
    }

    [Fact]
    public void Every_change_can_be_undone_and_redone()
    {
        var id = Of(PartRole.LeftSide).Id;
        ICabinetCommand[] commands =
        [
            new SetPartName(id, "x"), new SetPartMaterial(id, Oak), new SetPartGrain(id, GrainDirection.AlongWidth),
            new SetPartBand(id, PartEdge.Back, new BandChoice(Thick)), new ResetPart(id),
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
        }
    }

    [Fact]
    public void A_change_of_a_part_that_does_not_exist_does_nothing()
    {
        Do(new SetPartName(PartId.New(), "x"));
        Assert.False(_document.CanUndo);
        Assert.Empty(_document.Parameters.Overrides);
    }

    [Fact]
    public void Banding_thicker_than_the_part_is_rejected()
    {
        Do(new SetDoorCount(0));
        Do(new SetShelfCount(0));
        Do(new SetDepth(10m));
        Assert.Equal(CabinetError.PartTooSmall, _document.Execute(
            new SetPartBand(Of(PartRole.LeftSide).Id, PartEdge.Back, new BandChoice(new EdgeBand("x", 9m)))));
    }

    [Fact]
    public void A_resize_that_leaves_nothing_of_a_changed_part_is_rejected()
    {
        Do(new SetDoorCount(0));
        Do(new SetShelfCount(0));
        Do(new SetPartBand(Of(PartRole.LeftSide).Id, PartEdge.Back, new BandChoice(new EdgeBand("x", 9m))));
        Assert.Equal(CabinetError.PartTooSmall, _document.Execute(new SetDepth(10m)));
        Assert.Null(_document.Execute(new SetDepth(11m))); // 11 - 1 - 9 = 1
    }

    [Fact]
    public void The_default_of_a_changed_part_is_known()
    {
        var before = Of(PartRole.LeftSide);
        Do(new SetPartMaterial(before.Id, Oak));
        Assert.Equal(before, _document.DefaultOf(before.Id));
    }

    [Theory]
    [InlineData(PartRole.LeftSide, "Bottom Top Front Back")]
    [InlineData(PartRole.Bottom, "Left Right Front Back")]
    [InlineData(PartRole.Shelf, "Left Right Front Back")]
    [InlineData(PartRole.Door, "Bottom Top Left Right")]
    [InlineData(PartRole.Back, "Left Right Bottom Top")]
    public void Edges_are_described_by_where_they_are_in_the_cabinet(PartRole role, string expected)
    {
        var part = Of(role);
        Assert.Equal(expected, string.Join(" ", Enum.GetValues<PartEdge>().Select(e => part.SideOf(e))));
    }
}
