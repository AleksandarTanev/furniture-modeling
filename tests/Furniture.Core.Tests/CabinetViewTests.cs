using Furniture.Core.Cabinets;
using Furniture.Core.Drawings;
using Furniture.Core.Editing;
using Furniture.Core.Fittings;
using Furniture.Core.Parts;
using Furniture.Core.Sections;
using Xunit;

namespace Furniture.Core.Tests;

/// <summary>
/// Worked out by hand for the cabinet of section 5.3: 800 x 720 x 560, 18 mm board, 2 doors, 1 shelf.
/// Left side: x 0-18, y 0-560, z 0-720. Shelf: x 19-781, y 20-560, z 351-369. Door 1: x 2-398.5, y -18-0, z 2-718.
/// Back: x 2-798, y 560-563, z 2-718.
/// </summary>
public class CabinetViewTests
{
    private readonly CabinetDocument _document = new(new CabinetParameters(800m, 720m, 560m), WorkshopStandards.Default);

    private Part Of(PartRole role, int index = 0) => _document.Parts.Single(p => p.Slot == new PartSlot(role, index));

    private CabinetView View(ViewFrom from, Func<Part, bool>? include = null) =>
        CabinetViews.Of(_document.Parts, FittingBuilder.Shapes(_document.Parts, _document.Parameters, _document.Standards),
            from, include);

    private static ViewItem ItemOf(CabinetView view, Part part) => view.Items.Single(i => i.Part == part.Id);

    [Fact]
    public void From_the_front_width_is_across_and_height_up()
    {
        var view = View(ViewFrom.Front);
        Assert.Equal((0m, 0m, 800m, 720m), (view.X1, view.Y1, view.X2, view.Y2));
        var door = ItemOf(view, Of(PartRole.Door));
        Assert.Equal((2m, 2m, 398.5m, 718m), (door.X1, door.Y1, door.X2, door.Y2));
        Assert.NotNull(door.Door);

        // Doors are nearest, the back is farthest, and they are drawn in that order backwards.
        Assert.Equal(Of(PartRole.Back).Id, view.Items[0].Part);
        Assert.All(view.Items.TakeLast(2), i => Assert.Equal(PartKind.Door, _document.Parts.Single(p => p.Id == i.Part).Kind));
    }

    [Fact]
    public void From_the_right_the_front_is_at_the_left()
    {
        // From the front of the doors (-18) to the back of the back panel (563): 581 deep.
        var view = View(ViewFrom.Right);
        Assert.Equal((-18m, 0m, 563m, 720m), (view.X1, view.Y1, view.X2, view.Y2));
        var shelf = ItemOf(view, Of(PartRole.Shelf));
        Assert.Equal((20m, 351m, 560m, 369m), (shelf.X1, shelf.Y1, shelf.X2, shelf.Y2));
        Assert.Equal(Of(PartRole.RightSide).Id, view.Items[^1].Part);
    }

    [Fact]
    public void From_above_the_back_is_at_the_top()
    {
        var view = View(ViewFrom.Top);
        Assert.Equal((0m, -18m, 800m, 563m), (view.X1, view.Y1, view.X2, view.Y2));
        var top = ItemOf(view, Of(PartRole.Top));
        Assert.Equal((18m, 0m, 782m, 560m), (top.X1, top.Y1, top.X2, top.Y2));
    }

    [Fact]
    public void A_visible_point_is_one_that_no_nearer_part_covers()
    {
        // The center of the back (400, 360) is behind the shelf (351-369). Points left and right of it (x 320.4 and
        // 479.6) are behind the doors. Below the center, x 400 and y 2 + 716 × 4 / 10 = 288.4, lies in the gap of 3
        // between the doors (398.5-401.5).
        var view = View(ViewFrom.Front);
        Assert.Equal((400m, 288.4m), view.VisiblePoint(ItemOf(view, Of(PartRole.Back))));

        var open = View(ViewFrom.Front, p => p.Kind != PartKind.Door);
        Assert.Equal((400m, 360m), open.VisiblePoint(ItemOf(open, Of(PartRole.Shelf))));

        // From the right, the right side covers the left side completely.
        var side = View(ViewFrom.Right);
        Assert.Null(side.VisiblePoint(ItemOf(side, Of(PartRole.LeftSide))));
    }

    [Fact]
    public void A_column_has_the_clear_heights_between_its_boards()
    {
        // 720 - 2 × 18 = 684 inside, with an 18 shelf in the middle: 333 below and above it.
        var column = Assert.Single(CabinetViews.Columns(_document.Parts));
        Assert.Equal((18m, 782m), (column.X1, column.X2));
        Assert.Equal([333m, 333m], column.ClearHeights);
    }

    [Fact]
    public void Columns_lie_between_sides_and_dividers()
    {
        // One divider in the middle: 764 inside, (764 - 18) / 2 = 373 per column, so x 18-391 and 409-782.
        Assert.Null(_document.Execute(new SetShelfCount(0, _document.Parameters.Interior.Id)));
        Assert.Null(_document.Execute(new SetDividerCount(_document.Parameters.Interior.Id, 1)));
        var columns = CabinetViews.Columns(_document.Parts);
        Assert.Equal([(18m, 391m), (409m, 782m)], columns.Select(c => (c.X1, c.X2)));
    }

    [Fact]
    public void Legs_are_in_the_views()
    {
        Assert.Null(_document.Execute(new SetStandards(_document.Standards with
        {
            Fittings = _document.Standards.Fittings with { Base = BaseType.Legs },
        })));
        var view = View(ViewFrom.Front);
        var legs = view.Items.Where(i => i.Fitting == HardwareKind.Leg).ToList();
        Assert.NotEmpty(legs);
        Assert.Equal(-_document.Standards.Fittings.BaseHeight, view.Y1);
        Assert.All(legs, l => Assert.Equal(0m, l.Y2));
    }
}
