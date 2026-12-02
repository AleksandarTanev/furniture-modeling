using Furniture.Core.Cabinets;
using Furniture.Core.Drawings;
using Furniture.Core.Editing;
using Furniture.Core.Joints;
using Furniture.Core.Parts;
using Xunit;

namespace Furniture.Core.Tests;

/// <summary>
/// Worked out by hand for the cabinet of section 5.3: 800 x 720 x 560, 18 mm board.
/// Left side: x 0-18, y 0-560, z 0-720. Shelf: x 19-781, y 20-560, z 351-369. Door 1: x 2-398.5, y -18-0, z 2-718.
/// A face is seen from outside the part, with up in the cabinet up on the page; faces that look up or down have the back
/// at the top of the page.
/// </summary>
public class PartDrawingTests
{
    private readonly CabinetDocument _document = new(new CabinetParameters(800m, 720m, 560m), WorkshopStandards.Default);

    private Part Of(PartRole role, int index = 0) => _document.Parts.Single(p => p.Slot == new PartSlot(role, index));

    private void Add(PartRole role, Operation operation) =>
        Assert.Null(_document.Execute(new SetOperation(Of(role).Id, operation)));

    private static Hole Hole(PartFace face, Measure u, Measure v, decimal diameter = 5m, decimal? depth = 12m) =>
        new(OperationId.New(), face, u, v, diameter, depth);

    [Fact]
    public void The_inside_of_the_left_side_is_seen_from_the_right_with_the_front_at_the_left()
    {
        // 100 from the bottom and 37 from the front.
        Add(PartRole.LeftSide, Hole(PartFace.High, new(100m), new(37m)));
        var view = Assert.Single(PartDrawings.ViewsOf(Of(PartRole.LeftSide)));

        Assert.Equal((PartFace.High, CabinetSide.Right, 560m, 720m), (view.Face, view.SeenFrom, view.Width, view.Height));
        Assert.Equal(new ViewSides(CabinetSide.Front, CabinetSide.Back, CabinetSide.Bottom, CabinetSide.Top), view.Sides);
        Assert.Equal(new ViewBands(WorkshopStandards.Default.Band, null, null, null), view.Bands);
        Assert.Equal(ViewGrain.Vertical, view.Grain);
        Assert.Equal([new DrawnHole(37m, 100m, 5m, 12m, HolePurpose.Own)], view.Holes);
    }

    [Fact]
    public void The_inside_of_the_right_side_is_seen_from_the_left_with_the_front_at_the_right()
    {
        // 100 from the bottom and 37 from the front: 560 - 37 = 523 from the back, which is at the left.
        Add(PartRole.RightSide, Hole(PartFace.Low, new(100m), new(37m)));
        var view = Assert.Single(PartDrawings.ViewsOf(Of(PartRole.RightSide)));

        Assert.Equal((PartFace.Low, CabinetSide.Left), (view.Face, view.SeenFrom));
        Assert.Equal(new ViewSides(CabinetSide.Back, CabinetSide.Front, CabinetSide.Bottom, CabinetSide.Top), view.Sides);
        Assert.Equal(new ViewBands(null, WorkshopStandards.Default.Band, null, null), view.Bands);
        Assert.Equal([new DrawnHole(523m, 100m, 5m, 12m, HolePurpose.Own)], view.Holes);
    }

    [Fact]
    public void The_back_of_a_door_is_seen_from_behind_with_the_right_at_the_left()
    {
        // At x 24.5 and z 102: 398.5 - 24.5 = 374 from the right end of the door, 102 - 2 = 100 from its bottom.
        Add(PartRole.Door, Hole(PartFace.High, new(100m), new(22.5m), 35m, 13m));
        var view = Assert.Single(PartDrawings.ViewsOf(Of(PartRole.Door)));

        Assert.Equal((PartFace.High, CabinetSide.Back, 396.5m, 716m), (view.Face, view.SeenFrom, view.Width, view.Height));
        Assert.Equal(new ViewSides(CabinetSide.Right, CabinetSide.Left, CabinetSide.Bottom, CabinetSide.Top), view.Sides);
        Assert.Equal([new DrawnHole(374m, 100m, 35m, 13m, HolePurpose.Own)], view.Holes);
        var band = WorkshopStandards.Default.Band;
        Assert.Equal(new ViewBands(band, band, band, band), view.Bands);
    }

    [Fact]
    public void The_underside_of_a_shelf_is_seen_from_below_with_the_back_at_the_top()
    {
        // At x 771 and y 550: 781 - 771 = 10 from the right end, which is at the left; 550 - 20 = 530 from the front.
        Add(PartRole.Shelf, Hole(PartFace.Low, new(10m, true), new(10m, true)));
        var view = Assert.Single(PartDrawings.ViewsOf(Of(PartRole.Shelf)));

        Assert.Equal((PartFace.Low, CabinetSide.Bottom, 762m, 540m), (view.Face, view.SeenFrom, view.Width, view.Height));
        Assert.Equal(new ViewSides(CabinetSide.Right, CabinetSide.Left, CabinetSide.Front, CabinetSide.Back), view.Sides);
        Assert.Equal(new ViewBands(null, null, WorkshopStandards.Default.Band, null), view.Bands);
        Assert.Equal(ViewGrain.Horizontal, view.Grain);
        Assert.Equal([new DrawnHole(10m, 530m, 5m, 12m, HolePurpose.Own)], view.Holes);
    }

    [Fact]
    public void A_groove_is_a_rectangle_of_the_view()
    {
        // 10 from the back, 4 wide: y 546-550, the whole height. Seen from the right, the front is at the left.
        Add(PartRole.LeftSide, new Groove(OperationId.New(), PartFace.High, true, new(10m, true), 4m, 8m));
        // A rebate along the bottom of the outside, stopped 20 before the back: seen from the left, the back is at the left.
        Add(PartRole.LeftSide, new Groove(OperationId.New(), PartFace.Low, false, new(0m), 6m, 5m, 0m, 20m));

        var views = PartDrawings.ViewsOf(Of(PartRole.LeftSide));
        Assert.Equal([PartFace.High, PartFace.Low], views.Select(v => v.Face));
        Assert.Equal([new DrawnGroove(546m, 0m, 4m, 720m, 8m, false, false)], views[0].Grooves);
        Assert.Equal([new DrawnGroove(20m, 0m, 540m, 6m, 5m, true, true)], views[1].Grooves);
    }

    [Fact]
    public void Holes_in_an_edge_belong_to_the_edge_of_the_view()
    {
        // The bottom end of the left side, 50 from the front and 9 into the board: the inside face is 18 - 9 = 9 away.
        Add(PartRole.LeftSide, Hole(PartFace.Start, new(50m), new(9m), 8m, 20m));
        Add(PartRole.LeftSide, Hole(PartFace.Front, new(600m), new(6m), 8m, null));
        var view = Assert.Single(PartDrawings.ViewsOf(Of(PartRole.LeftSide)));

        Assert.Equal(PartFace.High, view.Face);
        Assert.Empty(view.Holes);
        Assert.Equal(
            [
                new DrawnEdgeHole(ViewEdge.Left, 600m, 12m, 8m, null, HolePurpose.Own),
                new DrawnEdgeHole(ViewEdge.Bottom, 50m, 9m, 8m, 20m, HolePurpose.Own),
            ], view.EdgeHoles);
    }

    [Fact]
    public void Only_the_first_view_has_the_holes_of_the_edges()
    {
        Add(PartRole.LeftSide, Hole(PartFace.High, new(100m), new(37m)));
        Add(PartRole.LeftSide, Hole(PartFace.Low, new(100m), new(37m)));
        Add(PartRole.LeftSide, Hole(PartFace.Start, new(50m), new(9m), 8m, 20m));

        var views = PartDrawings.ViewsOf(Of(PartRole.LeftSide));
        Assert.Single(views[0].EdgeHoles);
        Assert.Empty(views[1].EdgeHoles);
    }

    [Fact]
    public void Each_row_of_the_cut_list_has_a_drawing()
    {
        var drawings = PartDrawings.From(_document.Parts, _document.Standards);
        var rows = PartList.From(_document.Parts, _document.Standards);

        Assert.Equal(rows.Select(r => (r.Number, r.Quantity, r.Finished, r.Cut)),
            drawings.Select(d => (d.Row, d.Quantity, d.Finished, d.Cut)));
        Assert.All(drawings, d => Assert.Equal(0, d.Variant));
        Assert.Equal(["1", "2", "3", "4", "5"], drawings.Select(d => d.Label));
        Assert.Equal(_document.Parts.Select(p => p.Id.Value).Order(), drawings.SelectMany(d => d.Parts).Select(p => p.Value).Order());
    }

    [Fact]
    public void Sides_drilled_as_mirror_images_get_a_drawing_each_and_top_and_bottom_share_one()
    {
        Assert.Null(_document.Execute(new SetStandards(_document.Standards with
        {
            Joints = new JointStandards { TopBottom = JointType.Dowel },
        })));
        var drawings = PartDrawings.From(_document.Parts, _document.Standards);

        // Dowels at 37, 280 and 523 from the front, 9 above the bottom and 9 below the top (see JointTests).
        var sides = drawings.Where(d => d.Row == 1).ToList();
        Assert.Equal(["1a", "1b"], sides.Select(d => d.Label));
        Assert.Equal([Of(PartRole.LeftSide).Id], sides[0].Parts);
        Assert.Equal([Of(PartRole.RightSide).Id], sides[1].Parts);
        foreach (var side in sides)
        {
            var view = Assert.Single(side.Views);
            Assert.Equal(
                new[] { 9m, 711m }.SelectMany(y => new[] { 37m, 280m, 523m }.Select(x => new DrawnHole(x, y, 8m, 12m, HolePurpose.Dowel))),
                view.Holes);
        }

        // The ends of top and bottom, seen from above: 20 deep, 9 from the face.
        var topBottom = Assert.Single(drawings, d => d.Row == 2);
        Assert.Equal(2, topBottom.Quantity);
        Assert.Equal(
            new[] { ViewEdge.Left, ViewEdge.Right }.SelectMany(e => new[] { 37m, 280m, 523m }
                .Select(a => new DrawnEdgeHole(e, a, 9m, 8m, 20m, HolePurpose.Dowel))),
            Assert.Single(topBottom.Views).EdgeHoles);
    }

    [Theory]
    [InlineData(1, "4a")]
    [InlineData(26, "4z")]
    [InlineData(27, "4aa")]
    public void Variants_are_lettered(int variant, string label) =>
        Assert.Equal(label, (PartDrawings.From(_document.Parts, _document.Standards)[3] with { Variant = variant }).Label);
}
