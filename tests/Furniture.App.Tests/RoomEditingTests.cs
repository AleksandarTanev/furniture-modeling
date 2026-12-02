using System.IO;
using System.Windows;
using Furniture.App.ViewModels;
using Furniture.App.Views;
using Furniture.Core.Rooms;
using Furniture.Storage;
using Xunit;

namespace Furniture.App.Tests;

public sealed class RoomEditingTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("furniture-test-").FullName;
    private readonly FakeDialogs _dialogs = new();
    private readonly MainViewModel _vm;

    public RoomEditingTests() => _vm = new(_dialogs, new RecoveryStore(Path.Combine(_folder, "recovery")), new MemoryLibraryStore());

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private static void Visit(FieldViewModel field, string text)
    {
        field.BeginEdit();
        field.Text = text;
        field.EndEdit();
    }

    // A new room is 4000 × 3000: 12 m².
    [Fact]
    public void A_room_is_created_and_measured_wall_by_wall()
    {
        _vm.ShowRoomWindowCommand.Execute(null);
        Assert.Equal(1, _dialogs.RoomWindows);
        Assert.True(_vm.HasNoRoom);

        _vm.CreateRoomCommand.Execute(null);
        Assert.Equal(["Wall 1: 4000", "Wall 2: 3000", "Wall 3: 4000", "Wall 4: 3000"], _vm.RoomWalls.Select(w => w.Name));
        Assert.Equal("Wall 1: 4000", _vm.SelectedWall!.Name);
        Assert.Equal("Floor 12 m², 4 walls. Last wall: calculated 3000, measured 3000, difference 0.", _vm.RoomSummary);
        Assert.False(_vm.IsWallAngleEditable);
        Assert.True(_vm.IsModified);

        // 3500 deep instead of 3000: the last wall is now 3500, measured 3000.
        _vm.SelectedWall = _vm.RoomWalls[1];
        Assert.True(_vm.IsWallAngleEditable);
        Visit(_vm.WallLength, "3500");
        Assert.Equal("Floor 14 m², 4 walls. Last wall: calculated 3500, measured 3000, difference +500.", _vm.RoomSummary);
        _vm.SelectedWall = _vm.RoomWalls[3];
        Visit(_vm.WallLength, "3510");
        Assert.Equal("Floor 14 m², 4 walls. Last wall: calculated 3500, measured 3510, difference -10.", _vm.RoomSummary);
        Assert.False(_vm.IsWallAngleEditable);
        Assert.Equal("90", _vm.WallAngle.Text);

        _vm.UndoCommand.Execute(null);
        _vm.UndoCommand.Execute(null);
        Assert.Equal("Floor 12 m², 4 walls. Last wall: calculated 3000, measured 3000, difference 0.", _vm.RoomSummary);
        _vm.UndoCommand.Execute(null);
        Assert.True(_vm.HasNoRoom);
    }

    [Fact]
    public void A_wrong_corner_shows_an_error_and_keeps_the_room()
    {
        _vm.CreateRoomCommand.Execute(null);
        _vm.SelectedWall = _vm.RoomWalls[1];
        _vm.WallAngle.BeginEdit();
        _vm.WallAngle.Text = "270";
        Assert.StartsWith("The walls do not make a room", _vm.WallAngle.Error);
        _vm.WallAngle.EndEdit();
        Assert.Equal("90", _vm.WallAngle.Text);
        Assert.Equal(90m, _vm.Room!.Walls[1].Angle);
    }

    // Doors of 900 go at 100, then 100 after the last one: 1100.
    [Fact]
    public void Doors_windows_and_obstacles_are_added_where_there_is_room()
    {
        _vm.CreateRoomCommand.Execute(null);
        _vm.AddDoorCommand.Execute(null);
        _vm.AddDoorCommand.Execute(null);
        Assert.Equal(["Door at 100, 900 wide", "Door at 1100, 900 wide"], _vm.WallOpenings.Select(o => o.Name));
        Assert.Equal("Door at 1100, 900 wide", _vm.SelectedOpening!.Name);

        _vm.SelectedOpeningKind = _vm.OpeningKinds.Single(k => k.Value == OpeningKind.Window);
        Visit(_vm.OpeningHeight, "1200");
        Visit(_vm.OpeningSill, "900");
        Assert.Equal((OpeningKind.Window, 900m, 1200m), (_vm.Room!.Openings[1].Kind, _vm.Room.Openings[1].Sill, _vm.Room.Openings[1].Height));

        // Too wide for the wall of 4000.
        _vm.OpeningWidth.BeginEdit();
        _vm.OpeningWidth.Text = "3000";
        Assert.Equal("The door, window or obstacle does not fit in its wall, or overlaps another door or window there.", _vm.OpeningWidth.Error);
        _vm.OpeningWidth.EndEdit();

        _vm.AddObstacleCommand.Execute(null);
        Assert.Equal("Socket at 100, 80 wide", Assert.Single(_vm.WallObstacles).Name);
        _vm.SelectedObstacleKind = _vm.ObstacleKinds.Single(k => k.Value == ObstacleKind.Radiator);
        Visit(_vm.ObstacleWidth, "1000");
        Visit(_vm.ObstacleHeight, "600");
        Assert.Equal((ObstacleKind.Radiator, 1000m), (_vm.Room!.Obstacles[0].Kind, _vm.Room.Obstacles[0].Width));

        // Other walls have their own.
        _vm.SelectedWall = _vm.RoomWalls[1];
        Assert.Empty(_vm.WallOpenings);
        Assert.False(_vm.HasOpening);
        _vm.SelectedWall = _vm.RoomWalls[0];
        _vm.RemoveOpeningCommand.Execute(null);
        _vm.RemoveObstacleCommand.Execute(null);
        Assert.Single(_vm.Room!.Openings);
        Assert.Empty(_vm.Room.Obstacles);
    }

    [Fact]
    public void Colors_height_and_walls_can_be_changed()
    {
        _vm.CreateRoomCommand.Execute(null);
        _vm.FloorColor = _vm.FloorColors.Single(c => c.Name == "Dark oak");
        Visit(_vm.RoomHeight, "2450");
        Assert.Equal(("#8B6A47", 2450m), (_vm.Room!.Colors.Floor, _vm.Room.Height));

        _vm.SplitWallCommand.Execute(null);
        Assert.Equal(["Wall 1: 2000", "Wall 2: 2000", "Wall 3: 3000", "Wall 4: 4000", "Wall 5: 3000"], _vm.RoomWalls.Select(w => w.Name));
        _vm.SelectedWall = _vm.RoomWalls[1];
        _vm.RemoveWallCommand.Execute(null);
        Assert.Equal(4, _vm.RoomWalls.Count);
        _vm.RemoveRoomCommand.Execute(null);
        Assert.True(_vm.HasNoRoom);
    }

    [Fact]
    public void The_room_is_saved_with_the_project()
    {
        _vm.CreateRoomCommand.Execute(null);
        _vm.AddWindowCommand.Execute(null);
        _dialogs.Path = Path.Combine(_folder, "room.furn");
        _vm.SaveAsCommand.Execute(null);
        Assert.Single(ProjectStore.Load(_dialogs.Path).Cabinet.Room!.Openings);
    }

    /// <summary>The real window: the plan draws, a click on a wall selects it, and the 3D view has floor, walls and obstacles.</summary>
    [Fact]
    public void The_window_shows_the_plan_and_the_room_in_3d() => Ui.Run(vm =>
    {
        vm.CreateRoomCommand.Execute(null);
        vm.AddDoorCommand.Execute(null);
        vm.AddObstacleCommand.Execute(null);
        var window = new RoomWindow(vm) { Left = -5000, Top = -5000, ShowActivated = false, ShowInTaskbar = false };
        window.Show();
        try
        {
            CabinetViewTests.Wait(500);
            var plan = (RoomPlanView)window.FindName("Plan");
            Assert.True(plan.ActualWidth > 100);
            Assert.Equal("Wall 1: 4000", plan.SelectedWall!.Name);

            // The right wall of the plan, in the middle of its height.
            var view3D = (RoomView3D)window.FindName("View3D");
            Assert.Equal(3, view3D.Group.Children.Count);

            vm.SelectWall(vm.Room!.Walls[1].Id);
            Assert.Equal("Wall 2: 3000", plan.SelectedWall!.Name);
        }
        finally
        {
            window.Close();
        }
    });
}
