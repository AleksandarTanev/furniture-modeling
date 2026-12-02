using Furniture.Core.Cabinets;
using Furniture.Core.Editing;
using Furniture.Core.Fittings;
using Furniture.Core.Parts;
using Furniture.Core.Rooms;
using Xunit;

namespace Furniture.Core.Tests;

/// <summary>
/// A project with several designs and a room with instances of them. The cabinet of section 5.3 (800 × 720 × 560) takes
/// x 0 to 800, y -18 (doors) to 563 (the back of 3 behind the body) and z 0 to 720.
/// </summary>
public class DesignTests
{
    private readonly CabinetDocument _document = new(new CabinetParameters(800m, 720m, 560m), WorkshopStandards.Default);

    private Design First => _document.Designs[0];

    private void Do(IRoomCommand command) => Assert.Null(_document.Execute(command));

    private FurnitureInstance Against(int wall, decimal along, decimal gap = 0m, DesignId? design = null) =>
        new(RoomItemId.New(), design ?? First.Id, new WallPlacement(_document.Room!.Walls[wall - 1].Id, along, gap), 0m);

    private PlacedInstance Placed(FurnitureInstance instance) => InstanceGeometry.Place(
        instance, RoomGeometry.Of(_document.Room!), _document.ExtentsOf(instance.Design));

    [Fact]
    public void The_extents_of_a_cabinet_include_doors_and_back()
    {
        var e = _document.ExtentsOf(First.Id);
        Assert.Equal((new Point3(0m, -18m, 0m), new Point3(800m, 563m, 720m)), (e.Min, e.Max));
    }

    [Fact]
    public void Designs_are_added_renamed_and_removed()
    {
        Assert.Equal(CabinetDocument.DefaultName, First.Name);
        var wardrobe = new Design(DesignId.New(), "Wardrobe", new CabinetParameters(1000m, 2200m, 580m));
        Assert.Null(_document.AddDesign(wardrobe));
        Assert.Equal((wardrobe.Id, 1000m), (_document.Design.Id, _document.Parameters.Width));
        Assert.Equal(2, _document.Designs.Count);

        Assert.Equal(CabinetError.DesignNameInvalid, _document.RenameDesign(wardrobe.Id, "cabinet 1"));
        Assert.Equal(CabinetError.DesignNameInvalid, _document.RenameDesign(wardrobe.Id, " Wardrobe"));
        Assert.Null(_document.RenameDesign(wardrobe.Id, "Wardrobe hall"));
        Assert.Equal("Wardrobe hall", _document.Design.Name);

        Assert.Null(_document.RemoveDesign(wardrobe.Id));
        Assert.Equal(First.Id, _document.Design.Id);
        Assert.Equal(CabinetError.LastDesign, _document.RemoveDesign(First.Id));
    }

    [Fact]
    public void Choosing_a_design_is_not_a_change_and_undo_shows_the_design_it_changes()
    {
        var other = new Design(DesignId.New(), "Other", new CabinetParameters(600m, 720m, 560m));
        Assert.Null(_document.AddDesign(other));
        Assert.Null(_document.Select(First.Id));
        Assert.Null(_document.Execute(new SetWidth(900m)));

        var state = _document.CurrentState;
        Assert.Null(_document.Select(other.Id));
        Assert.Same(state, _document.CurrentState);

        // The undo changes the first design, so it is shown again.
        Assert.True(_document.Undo());
        Assert.Equal((First.Id, 800m), (_document.Design.Id, _document.Parameters.Width));
        Assert.Equal(CabinetError.DesignNotFound, _document.Select(DesignId.New()));
    }

    [Fact]
    public void Standards_apply_to_every_design()
    {
        var other = new Design(DesignId.New(), "Other", new CabinetParameters(600m, 720m, 560m));
        Assert.Null(_document.AddDesign(other));
        var board = new Material("Board 25", 25m, true);
        Assert.Null(_document.Execute(new SetStandards(_document.Standards with { Board = board })));
        Assert.All(_document.Designs, d => Assert.Contains(_document.PartsOf(d.Id), p => p.Material == board));
    }

    // A copy has new part IDs; the name of a part goes with it.
    [Fact]
    public void A_copy_gets_new_part_ids_and_keeps_changes_of_single_parts()
    {
        var side = _document.Parts.First(p => p.Slot.Role == PartRole.LeftSide);
        Assert.Null(_document.Execute(new SetPartName(side.Id, "Left with holes")));
        var copy = DesignId.New();
        Assert.Null(_document.CopyDesign(First.Id, copy, "Copy"));
        Assert.Equal(copy, _document.Design.Id);
        var copied = _document.Parts.First(p => p.Slot.Role == PartRole.LeftSide);
        Assert.Equal("Left with holes", copied.Name);
        Assert.Empty(_document.Parts.Select(p => p.Id).Intersect(_document.PartsOf(First.Id).Select(p => p.Id)));

        // Changing the copy leaves the original.
        Assert.Null(_document.Execute(new SetWidth(600m)));
        Assert.Equal(800m, First.Parameters.Width);
    }

    // Wall 1 of 4000 × 3000 runs along x at y 0. 100 from its start, the cabinet takes x 100 to 900 with its back on the
    // wall and its doors 581 into the room.
    [Fact]
    public void A_piece_against_the_first_wall_looks_into_the_room()
    {
        Do(new CreateRoom(4000m, 3000m, 2600m, 100m));
        var instance = Against(1, 100m);
        Do(new AddInstance(instance));
        var placed = Placed(instance);
        Assert.Equal(180m, placed.Angle);
        Assert.Equal([new(900m, 581m), new(100m, 581m), new(100m, 0m), new Point2(900m, 0m)], placed.Footprint);
        Assert.Equal((0m, 720m), (placed.Bottom, placed.Top));
    }

    // Wall 2 runs along y at x 4000. 300 from its start and 10 from it, the cabinet takes y 300 to 1100 and x 3409 to 3990.
    [Fact]
    public void A_piece_against_another_wall_turns_with_it()
    {
        Do(new CreateRoom(4000m, 3000m, 2600m, 100m));
        var placed = Placed(Against(2, 300m, 10m));
        Assert.Equal(270m, placed.Angle);
        Assert.Equal([new(3409m, 1100m), new(3409m, 300m), new(3990m, 300m), new Point2(3990m, 1100m)], placed.Footprint);
    }

    // Front left corner at 1000, 1500, turned 90°: the width goes along y, the back to -x.
    [Fact]
    public void A_free_piece_stands_where_it_is_put()
    {
        Do(new CreateRoom(4000m, 3000m, 2600m, 100m));
        var placed = Placed(new FurnitureInstance(RoomItemId.New(), First.Id, new FreePlacement(1000m, 1500m, 90m), 0m));
        Assert.Equal([new(1018m, 1500m), new(1018m, 2300m), new(437m, 2300m), new Point2(437m, 1500m)], placed.Footprint);
    }

    // On legs of 100, the lowest point is 100 below the body: standing on the floor, the body starts at 100.
    [Fact]
    public void A_piece_stands_on_its_base_or_hangs_at_a_height()
    {
        Assert.Null(_document.Execute(new SetStandards(_document.Standards with { Fittings = new() { Base = BaseType.Legs } })));
        Do(new CreateRoom(4000m, 3000m, 2600m, 100m));
        var placed = Placed(Against(1, 100m));
        Assert.Equal((100m, 0m, 820m), (placed.Origin.Z, placed.Bottom, placed.Top));
        Assert.Equal(1400m, Placed(Against(1, 100m) with { Elevation = 1400m }).Bottom);
    }

    [Fact]
    public void Editing_a_design_changes_its_instances()
    {
        Do(new CreateRoom(4000m, 3000m, 2600m, 100m));
        var instance = Against(1, 100m);
        Do(new AddInstance(instance));
        Assert.Null(_document.Execute(new SetWidth(600m)));
        Assert.Equal([new(700m, 581m), new(100m, 581m), new(100m, 0m), new Point2(700m, 0m)], Placed(instance).Footprint);
    }

    [Fact]
    public void Make_unique_lets_one_instance_show_its_own_copy()
    {
        Do(new CreateRoom(4000m, 3000m, 2600m, 100m));
        var (a, b) = (Against(1, 100m), Against(1, 1000m));
        Do(new AddInstance(a));
        Do(new AddInstance(b));
        var copy = DesignId.New();
        Assert.Null(_document.CopyDesign(First.Id, copy, "Narrow", b.Id));
        Assert.Null(_document.Execute(new SetWidth(500m)));
        Assert.Equal([First.Id, copy], _document.Room!.Instances.Select(i => i.Design));
        Assert.Equal(800m, Placed(a).Footprint[0].X - Placed(a).Footprint[1].X);
        Assert.Equal(500m, Placed(_document.Room.Instances[1]).Footprint[0].X - Placed(_document.Room.Instances[1]).Footprint[1].X);

        // One undo step brings back one design.
        Assert.True(_document.Undo());
        Assert.True(_document.Undo());
        Assert.Single(_document.Designs);
        Assert.Equal(First.Id, _document.Room!.Instances[1].Design);
    }

    [Fact]
    public void Instances_keep_their_design_and_wall()
    {
        Do(new CreateRoom(4000m, 3000m, 2600m, 100m));
        var instance = Against(1, 2500m);
        Do(new AddInstance(instance));
        Assert.Equal(CabinetError.DesignNotFound, _document.Execute(new AddInstance(instance with { Id = RoomItemId.New(), Design = DesignId.New() })));
        Assert.Equal(CabinetError.WallInUse, _document.Execute(new RemoveWall(_document.Room!.Walls[0].Id)));

        // Splitting the wall moves the piece at 2500 to the new wall, at 500, and it stays where it was.
        var footprint = Placed(instance).Footprint;
        Do(new InsertWall(_document.Room!.Walls[0].Id, RoomItemId.New()));
        var moved = _document.Room!.Instances[0];
        Assert.Equal((_document.Room.Walls[1].Id, 500m), (((WallPlacement)moved.Placement).Wall, ((WallPlacement)moved.Placement).Along));
        Assert.Equal(footprint, Placed(moved).Footprint);
    }

    [Fact]
    public void A_design_in_the_room_cannot_be_removed()
    {
        var other = new Design(DesignId.New(), "Other", new CabinetParameters(600m, 720m, 560m));
        Assert.Null(_document.AddDesign(other));
        Do(new CreateRoom(4000m, 3000m, 2600m, 100m));
        Do(new AddInstance(Against(1, 100m, design: other.Id)));
        Assert.Equal(CabinetError.DesignInUse, _document.RemoveDesign(other.Id));
    }
}
