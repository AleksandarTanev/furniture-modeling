using Furniture.Core.Cabinets;
using Furniture.Core.Editing;
using Furniture.Core.Rooms;
using Furniture.Core.Sections;
using Xunit;

namespace Furniture.Core.Tests;

/// <summary>Rooms worked out by hand. The first wall starts at 0, 0 along X; the room is on its left.</summary>
public class RoomTests
{
    private readonly CabinetDocument _document = new(new CabinetParameters(800m, 720m, 560m), WorkshopStandards.Default);

    private static Room Walls(params (decimal Length, decimal Angle)[] walls) =>
        new(new(walls.Select(w => new Wall(RoomItemId.New(), w.Length, w.Angle, 100m))), 2600m);

    private Room Room => _document.Parameters.Room!;

    private void Do(ICabinetCommand command) => Assert.Null(_document.Execute(command));

    private Wall WallAt(int number) => Room.Walls[number - 1];

    // 4200 × 3100: the last wall comes back from 0, 3100 to the start.
    [Fact]
    public void A_rectangle_closes_with_its_measured_last_wall()
    {
        var g = RoomGeometry.Of(Room.Rectangle(4200m, 3100m, 2600m, 100m));
        Assert.Equal([new(0m, 0m), new(4200m, 0m), new(4200m, 3100m), new Point2(0m, 3100m)], g.Floor);
        Assert.Equal([4200m, 3100m, 4200m, 3100m], g.Walls.Select(w => w.Length));
        Assert.All(g.Walls, w => Assert.Equal(90m, w.Angle));
        Assert.Equal(0m, g.LastWallDifference);
        Assert.Equal(13_020_000m, g.Area);
        Assert.True(g.IsSimple);

        // The outer corners are 100 outside.
        Assert.Equal([new(-100m, -100m), new(4300m, -100m), new(4300m, 3200m), new Point2(-100m, 3200m)],
            g.Walls.Select(w => w.OuterStart));
    }

    [Fact]
    public void The_difference_to_the_measured_last_wall_is_shown()
    {
        var g = RoomGeometry.Of(Walls((4200m, 90m), (3100m, 90m), (4200m, 90m), (3110m, 90m)));
        Assert.Equal(-10m, g.LastWallDifference);
    }

    // 4000 along X, up 1500, back 1500, up 2000 (a corner of 270 inside the room), back 2500, and down 3500 to the start.
    // Area: 4000 × 1500 + 2500 × 2000 = 11 000 000.
    [Fact]
    public void An_l_shaped_room_has_a_corner_of_270()
    {
        var g = RoomGeometry.Of(Walls((4000m, 90m), (1500m, 90m), (1500m, 90m), (2000m, 270m), (2500m, 90m), (3500m, 90m)));
        Assert.Equal(
            [new(0m, 0m), new(4000m, 0m), new(4000m, 1500m), new(2500m, 1500m), new(2500m, 3500m), new Point2(0m, 3500m)],
            g.Floor);
        Assert.Equal((3500m, 90m, 90m), (g.Walls[^1].Length, g.Walls[^1].Angle, g.Walls[0].Angle));
        Assert.Equal(11_000_000m, g.Area);
        Assert.True(g.IsSimple);
    }

    // 3000 along X and 4000 up: the last wall is the hypotenuse of 5000. Its corners are asin(3/5) = 36.87° at the top
    // and 53.13° at the start.
    [Fact]
    public void An_angled_last_wall_is_calculated()
    {
        var g = RoomGeometry.Of(Walls((3000m, 90m), (4000m, 90m), (5000m, 90m)));
        Assert.Equal((5000m, 36.87m, 53.13m), (g.Walls[2].Length, g.Walls[2].Angle, g.Walls[0].Angle));
    }

    // A wall of 1000 at a corner of 135 goes up to the left at 45°: 1000 × cos 45° = 707.11.
    [Fact]
    public void An_angled_wall_is_placed_exactly()
    {
        var g = RoomGeometry.Of(Walls((3000m, 90m), (1000m, 135m), (2000m, 135m), (1000m, 90m)));
        Assert.Equal(new Point2(3707.11m, 707.11m), g.Walls[2].Start);
    }

    [Fact]
    public void Walls_that_turn_the_wrong_way_or_cross_do_not_make_a_room()
    {
        // Corners of 270 everywhere go around clockwise.
        Assert.Equal(CabinetError.RoomDoesNotClose, RoomValidator.Validate(Walls((4000m, 90m), (3000m, 270m), (4000m, 270m), (3000m, 90m))));

        // The third wall goes down through the first one.
        Assert.Equal(CabinetError.RoomDoesNotClose, RoomValidator.Validate(Walls((2000m, 90m), (2000m, 45m), (3000m, 45m), (1000m, 90m))));

        // The third wall ends at the start, so the last one has no length.
        Assert.Equal(CabinetError.RoomDoesNotClose, RoomValidator.Validate(Walls((3000m, 90m), (4000m, 90m), (5000m, 36.87m), (1m, 90m))));
        Assert.Null(RoomValidator.Validate(Walls((3000m, 90m), (4000m, 90m), (5000m, 90m))));
    }

    [Theory]
    [InlineData(0, 90, 100, 2600)]
    [InlineData(1000.001, 90, 100, 2600)]
    [InlineData(1000, 360, 100, 2600)]
    [InlineData(1000, 0, 100, 2600)]
    [InlineData(1000, 90, 0, 2600)]
    [InlineData(1000, 90, 2000.5, 2600)]
    [InlineData(1000, 90, 100, 999)]
    public void Values_out_of_range_are_refused(decimal length, decimal angle, decimal thickness, decimal height)
    {
        var room = Room.Rectangle(1000m, 1000m, height, 100m);
        var walls = room.Walls.ToList();
        walls[1] = walls[1] with { Length = length, Angle = angle, Thickness = thickness };
        Assert.Equal(CabinetError.RoomInvalid, RoomValidator.Validate(room with { Walls = new(walls) }));
    }

    [Fact]
    public void Commands_change_the_room_and_can_be_undone_without_changing_the_cabinet()
    {
        var parts = _document.Parts;
        Assert.Equal(CabinetError.NoRoom, _document.Execute(new SetRoomHeight(2500m)));
        Do(new CreateRoom(4200m, 3100m, 2600m, 100m));
        Do(new SetRoomHeight(2500m));
        Do(new SetWall(WallAt(1).Id, 4300m, 90m, 150m));
        Assert.Equal(new Point2(4300m, 3100m), RoomGeometry.Of(Room).Walls[2].Start);
        Assert.Equal(parts, _document.Parts);

        Assert.True(_document.Undo());
        Assert.True(_document.Undo());
        Assert.Equal(2600m, Room.Height);
        Assert.True(_document.Undo());
        Assert.Null(_document.Parameters.Room);
        Assert.Equal(CabinetError.RoomItemNotFound, new Func<CabinetError?>(() =>
        {
            Do(new CreateRoom(4200m, 3100m, 2600m, 100m));
            return _document.Execute(new SetWall(RoomItemId.New(), 1000m, 90m, 100m));
        })());
        Assert.Equal(CabinetError.RoomInvalid, _document.Execute(new SetRoomColors(new("red", "#000000", "#FFFFFF"))));
        Do(new SetRoomColors(new("#FF0000", "#000000", "#ffffff")));
        Do(new RemoveRoom());
        Assert.Null(_document.Parameters.Room);
    }

    // A door of 900 at 500 in the first wall, 2000 high; a window of 1200 at 2500, from 900 to 2100.
    [Fact]
    public void Doors_and_windows_must_fit_in_their_wall()
    {
        Do(new CreateRoom(4200m, 3100m, 2600m, 100m));
        var wall = WallAt(1).Id;
        var door = new Opening(RoomItemId.New(), wall, OpeningKind.Door, 500m, 900m, 2000m, 0m);
        var window = new Opening(RoomItemId.New(), wall, OpeningKind.Window, 2500m, 1200m, 1200m, 900m);
        Do(new AddOpening(door));
        Do(new AddOpening(window));

        Assert.Equal(CabinetError.OpeningDoesNotFit, _document.Execute(new SetOpening(window with { Offset = 1300m })));
        Assert.Equal(CabinetError.OpeningDoesNotFit, _document.Execute(new SetOpening(window with { Offset = 3001m })));
        Assert.Equal(CabinetError.OpeningDoesNotFit, _document.Execute(new SetOpening(window with { Sill = 1401m })));
        Assert.Equal(CabinetError.RoomItemNotFound, _document.Execute(new SetOpening(window with { Wall = RoomItemId.New() })));
        Do(new SetOpening(window with { Offset = 1400m }));

        // On the last wall, its calculated length counts: 3100.
        Assert.Equal(CabinetError.OpeningDoesNotFit, _document.Execute(new AddOpening(door with { Id = RoomItemId.New(), Wall = WallAt(4).Id, Offset = 2201m })));
        Do(new AddOpening(door with { Id = RoomItemId.New(), Wall = WallAt(4).Id, Offset = 2200m }));
        Do(new RemoveOpening(door.Id));
        Assert.Equal(2, Room.Openings.Count);
    }

    // The first wall with a door from 500 to 1400, up to 2000: full wall to 500, the wall above the door, full wall
    // from 1400. The first block reaches the outer corner at -100, -100.
    [Fact]
    public void A_wall_is_cut_where_its_doors_are()
    {
        var room = Room.Rectangle(4200m, 3100m, 2600m, 100m);
        room = room with { Openings = new([new Opening(RoomItemId.New(), room.Walls[0].Id, OpeningKind.Door, 500m, 900m, 2000m, 0m)]) };
        var blocks = RoomGeometry.Of(room).WallBlocks(room);
        var first = blocks.Take(3).ToList();
        Assert.Equal([new(0m, 0m), new(500m, 0m), new(500m, -100m), new Point2(-100m, -100m)], first[0].Corners);
        Assert.Equal((0m, 2600m), (first[0].Bottom, first[0].Top));
        Assert.Equal([new(500m, 0m), new(1400m, 0m), new(1400m, -100m), new Point2(500m, -100m)], first[1].Corners);
        Assert.Equal((2000m, 2600m), (first[1].Bottom, first[1].Top));
        Assert.Equal([new(1400m, 0m), new(4200m, 0m), new(4300m, -100m), new Point2(1400m, -100m)], first[2].Corners);
        Assert.Equal(3 + 3, blocks.Count);
    }

    // A socket on the second wall (x 4200, going up): 300 from its start, 80 wide, 40 into the room.
    [Fact]
    public void An_obstacle_comes_out_of_its_wall_into_the_room()
    {
        var room = Room.Rectangle(4200m, 3100m, 2600m, 100m);
        var socket = new Obstacle(RoomItemId.New(), room.Walls[1].Id, ObstacleKind.Socket, 300m, 300m, 80m, 80m, 40m);
        var block = RoomGeometry.Of(room).BlockOf(socket);
        Assert.Equal([new(4200m, 300m), new(4200m, 380m), new(4160m, 380m), new Point2(4160m, 300m)], block.Corners);
        Assert.Equal((300m, 380m), (block.Bottom, block.Top));

        Assert.Null(RoomValidator.Validate(room with { Obstacles = new([socket]) }));
        Assert.Equal(CabinetError.OpeningDoesNotFit, RoomValidator.Validate(room with { Obstacles = new([socket with { Elevation = 2521m }]) }));
    }

    // Splitting the first wall of 4200 makes two of 2100 in a line; the door at 2500 moves to the new wall, at 400.
    [Fact]
    public void A_wall_is_split_without_changing_the_room()
    {
        Do(new CreateRoom(4200m, 3100m, 2600m, 100m));
        var first = WallAt(1).Id;
        var door = new Opening(RoomItemId.New(), first, OpeningKind.Door, 2500m, 900m, 2000m, 0m);
        Do(new AddOpening(door));
        var area = RoomGeometry.Of(Room).Area;

        var added = RoomItemId.New();
        Do(new InsertWall(first, added));
        Assert.Equal([2100m, 2100m, 3100m, 4200m, 3100m], RoomGeometry.Of(Room).Walls.Select(w => w.Length));
        Assert.Equal(area, RoomGeometry.Of(Room).Area);
        Assert.Equal((added, 400m), (Room.Openings[0].Wall, Room.Openings[0].Offset));

        // A door across the middle prevents a split.
        Do(new AddOpening(door with { Id = RoomItemId.New(), Wall = WallAt(3).Id, Offset = 1500m }));
        Assert.Equal(CabinetError.OpeningDoesNotFit, _document.Execute(new InsertWall(WallAt(3).Id, RoomItemId.New())));

        // Splitting the last wall keeps its corner.
        Do(new InsertWall(WallAt(5).Id, RoomItemId.New()));
        Assert.Equal(area, RoomGeometry.Of(Room).Area);
        Assert.Equal(6, Room.Walls.Count);
    }

    [Fact]
    public void A_removed_wall_takes_its_openings_and_the_room_closes_again()
    {
        Do(new CreateRoom(3000m, 4000m, 2600m, 100m));
        Do(new AddObstacle(new Obstacle(RoomItemId.New(), WallAt(3).Id, ObstacleKind.Radiator, 100m, 150m, 1000m, 600m, 100m)));

        // Without the third wall, the last one goes from 3000, 4000 to the start: 5000 long.
        Do(new RemoveWall(WallAt(3).Id));
        Assert.Empty(Room.Obstacles);
        Assert.Equal(5000m, RoomGeometry.Of(Room).Walls[^1].Length);
        Assert.Equal(CabinetError.RoomDoesNotClose, _document.Execute(new RemoveWall(WallAt(1).Id)));
    }
}
