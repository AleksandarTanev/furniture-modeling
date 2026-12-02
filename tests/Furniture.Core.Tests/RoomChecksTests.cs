using Furniture.Core.Cabinets;
using Furniture.Core.Editing;
using Furniture.Core.Rooms;
using Xunit;

namespace Furniture.Core.Tests;

/// <summary>
/// Pieces of the cabinet of section 5.3 in a room of 4000 × 3000: 800 wide, 581 deep with doors and back, 720 high.
/// Its middle is at 400, 272.5 in its own coordinates.
/// </summary>
public class RoomChecksTests
{
    private readonly CabinetDocument _document = new(new CabinetParameters(800m, 720m, 560m), WorkshopStandards.Default);

    public RoomChecksTests() => Assert.Null(_document.Execute(new CreateRoom(4000m, 3000m, 2600m, 100m)));

    private Room Room => _document.Room!;

    private RoomGeometry Geometry => RoomGeometry.Of(Room);

    private RoomItemId Wall(int number) => Room.Walls[number - 1].Id;

    private FurnitureInstance Add(InstancePlacement placement, decimal elevation = 0m)
    {
        var instance = new FurnitureInstance(RoomItemId.New(), _document.Design.Id, placement, elevation);
        Assert.Null(_document.Execute(new AddInstance(instance)));
        return instance;
    }

    private PlacedInstance Placed(FurnitureInstance i) => InstanceGeometry.Place(i, Geometry, _document.ExtentsOf(i.Design));

    private IReadOnlyList<RoomWarning> Warnings =>
        RoomChecks.Find(Room, Geometry, Room.Instances.Select(Placed).ToList());

    [Fact]
    public void Pieces_side_by_side_touch_and_do_not_collide()
    {
        Add(new WallPlacement(Wall(1), 0m, 0m));
        Add(new WallPlacement(Wall(1), 800m, 0m));
        Assert.Empty(Warnings);
    }

    [Fact]
    public void Pieces_that_overlap_are_reported_unless_one_hangs_above()
    {
        var a = Add(new WallPlacement(Wall(1), 0m, 0m));
        var b = Add(new WallPlacement(Wall(1), 700m, 0m));
        Assert.Equal([new RoomWarning(RoomWarningKind.PiecesOverlap, a.Id, b.Id)], Warnings);

        // A wall unit from 1400 is above the base unit, which ends at 720.
        Assert.Null(_document.Execute(new SetInstance(b with { Elevation = 1400m })));
        Assert.Empty(Warnings);
    }

    // At 3500 along wall 1 the piece reaches to 4300, through wall 2 at 4000.
    [Fact]
    public void A_piece_through_a_wall_is_reported()
    {
        var a = Add(new WallPlacement(Wall(1), 3500m, 0m));
        Assert.Equal([new RoomWarning(RoomWarningKind.PieceInWall, a.Id)], Warnings);
        Assert.Null(_document.Execute(new SetInstance(a with { Placement = new WallPlacement(Wall(1), 3200m, 0m) })));
        Assert.Empty(Warnings);
    }

    // An L-shaped room has its inner corner at 2500, 1500. A square turned by 45° around it has every corner on a wall,
    // but the wall passes through it.
    [Fact]
    public void A_piece_across_the_inner_corner_of_an_l_shaped_room_is_in_the_wall()
    {
        Wall W(decimal length, decimal angle) => new(RoomItemId.New(), length, angle, 100m);
        var room = RoomGeometry.Of(new Room(new([W(4000m, 90m), W(1500m, 90m), W(1500m, 90m), W(2000m, 270m), W(2500m, 90m), W(3500m, 90m)]), 2600m));
        Assert.False(RoomChecks.Inside([new(2500m, 1100m), new(2900m, 1500m), new(2500m, 1900m), new Point2(2100m, 1500m)], room));
        Assert.True(RoomChecks.Inside([new(2000m, 1000m), new(2500m, 1000m), new(2500m, 1500m), new Point2(2000m, 1500m)], room));
    }

    // A radiator 100 to 1100 along wall 1, 150 to 750 high, 100 deep.
    [Fact]
    public void A_piece_in_front_of_a_radiator_meets_it()
    {
        var radiator = new Obstacle(RoomItemId.New(), Wall(1), ObstacleKind.Radiator, 100m, 150m, 1000m, 600m, 100m);
        Assert.Null(_document.Execute(new AddObstacle(radiator)));
        var a = Add(new WallPlacement(Wall(1), 0m, 0m));
        Assert.Equal([new RoomWarning(RoomWarningKind.PieceMeetsObstacle, a.Id, Obstacle: radiator.Id)], Warnings);
        Assert.Null(_document.Execute(new SetInstance(a with { Elevation = 1400m })));
        Assert.Empty(Warnings);
    }

    private InstancePlacement Drag(FurnitureInstance moving, decimal x, decimal y) => RoomSnapping.Drag(
        Geometry, Placed(moving), _document.ExtentsOf(moving.Design), new Point2(x, y), 100m,
        Room.Instances.Where(i => i.Id != moving.Id).Select(i => (Placed(i), _document.ExtentsOf(i.Design))).ToList());

    // Wall 2 is at x 4000; a middle 340.5 from it is 50 off where its back would touch the wall (581 / 2 = 290.5).
    // 1000 along the wall is 600 to its side.
    [Fact]
    public void A_piece_dragged_near_a_wall_stands_against_it()
    {
        var a = Add(new WallPlacement(Wall(1), 0m, 0m));
        Assert.Equal(new WallPlacement(Wall(2), 600m, 0m), Drag(a, 3659.5m, 1000m));

        // 30 from the start of the wall snaps to the start.
        Assert.Equal(new WallPlacement(Wall(2), 0m, 0m), Drag(a, 3659.5m, 430m));
    }

    // Another piece stands at 0 to 800 on wall 1. A middle at 1250 puts the side at 850: it snaps to 800, next to it.
    [Fact]
    public void A_piece_snaps_next_to_another_on_the_same_wall()
    {
        Add(new WallPlacement(Wall(1), 0m, 0m));
        var b = Add(new WallPlacement(Wall(1), 2000m, 0m));
        Assert.Equal(new WallPlacement(Wall(1), 800m, 0m), Drag(b, 1250m, 290.5m));
    }

    // Away from the walls, turned 180° as against wall 1: the front left corner is 400 to the right of the middle and
    // 272.5 above it: 2400, 1772.5, rounded to 1773.
    [Fact]
    public void A_piece_dragged_into_the_room_stands_free()
    {
        var a = Add(new WallPlacement(Wall(1), 0m, 0m));
        Assert.Equal(new FreePlacement(2400m, 1773m, 180m), Drag(a, 2000m, 1500m));
    }
}
