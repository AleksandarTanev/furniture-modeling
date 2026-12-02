using System.IO;
using Furniture.App.ViewModels;
using Furniture.App.Views;
using Furniture.Core.Rooms;
using Furniture.Storage;
using Xunit;

namespace Furniture.App.Tests;

public sealed class DesignEditingTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("furniture-test-").FullName;
    private readonly FakeDialogs _dialogs = new();
    private readonly MainViewModel _vm;

    public DesignEditingTests() => _vm = new(_dialogs, new RecoveryStore(Path.Combine(_folder, "recovery")), new MemoryLibraryStore());

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private static void Visit(FieldViewModel field, string text)
    {
        field.BeginEdit();
        field.Text = text;
        field.EndEdit();
    }

    [Fact]
    public void Designs_are_added_chosen_and_undone()
    {
        Assert.Equal(["Cabinet 1"], _vm.DesignChoices.Select(d => d.Name));
        Assert.False(_vm.RemoveDesignCommand.CanExecute(null));

        _vm.NewDesignCommand.Execute(null);
        Assert.Equal(["Cabinet 1", "Cabinet 2"], _vm.DesignChoices.Select(d => d.Name));
        Assert.Equal("Cabinet 2", _vm.SelectedDesign!.Name);
        Assert.Equal("Untitled (Cabinet 2) - Furniture", _vm.Title.TrimStart('*'));
        Visit(_vm.Width, "900");

        _vm.SelectedDesign = _vm.DesignChoices[0];
        Assert.Equal(("Cabinet 1", "800"), (_vm.DesignName.Text, _vm.Width.Text));

        // Undo changes the second design, so it is shown again.
        _vm.UndoCommand.Execute(null);
        Assert.Equal(("Cabinet 2", "800"), (_vm.SelectedDesign!.Name, _vm.Width.Text));

        Visit(_vm.DesignName, "Base unit");
        Assert.Equal(["Cabinet 1", "Base unit"], _vm.DesignChoices.Select(d => d.Name));
        _vm.DesignName.BeginEdit();
        _vm.DesignName.Text = "cabinet 1";
        Assert.StartsWith("The name of a design must be", _vm.DesignName.Error);
        _vm.DesignName.EndEdit();
        Assert.Equal("Base unit", _vm.DesignName.Text);

        _vm.CopyDesignCommand.Execute(null);
        Assert.Equal("Base unit (1)", _vm.SelectedDesign!.Name);
        _vm.RemoveDesignCommand.Execute(null);
        Assert.Equal(2, _vm.DesignChoices.Count);
    }

    [Fact]
    public void Choosing_a_design_clears_the_selection_of_the_other()
    {
        _vm.SelectPart(_vm.Parts[0].Id);
        _vm.NewDesignCommand.Execute(null);
        Assert.Null(_vm.SelectedPartId);
    }

    // Cabinet 1 (800 wide, 581 deep with doors and back) at wall 1 of 4000 × 3000, then a second one after it, at 800.
    [Fact]
    public void Pieces_are_placed_edited_and_made_unique()
    {
        _vm.CreateRoomCommand.Execute(null);
        _vm.PlaceDesignCommand.Execute(null);
        _vm.PlaceDesignCommand.Execute(null);
        Assert.Equal(["1: Cabinet 1, wall 1 at 0", "2: Cabinet 1, wall 1 at 800"], _vm.RoomInstances.Select(i => i.Name));
        Assert.Equal("2: Cabinet 1, wall 1 at 800", _vm.SelectedInstance!.Name);
        Assert.Equal([new(1600m, 581m), new(800m, 581m), new(800m, 0m), new Point2(1600m, 0m)], _vm.RoomPieces[1].Placed.Footprint);

        // Editing the design changes both pieces.
        Visit(_vm.Width, "600");
        Assert.All(_vm.RoomPieces, p => Assert.Equal(600m, p.Placed.Footprint[0].X - p.Placed.Footprint[1].X));

        Visit(_vm.InstanceAlong, "1000");
        Visit(_vm.InstanceElevation, "1400");
        Assert.Equal((1400m, 2120m), (_vm.RoomPieces[1].Placed.Bottom, _vm.RoomPieces[1].Placed.Top));
        Assert.Equal(1000m, ((WallPlacement)_vm.Room!.Instances[1].Placement).Along);

        _vm.MakeUniqueCommand.Execute(null);
        Assert.Equal(["Cabinet 1", "Cabinet 1 (1)"], _vm.DesignChoices.Select(d => d.Name));
        Assert.Equal("Cabinet 1 (1)", _vm.SelectedDesign!.Name);
        Visit(_vm.Width, "500");
        Assert.Equal([600m, 500m], _vm.RoomPieces.Select(p => p.Placed.Footprint[0].X - p.Placed.Footprint[1].X));

        _vm.SelectedInstance = _vm.RoomInstances[0];
        _vm.EditInstanceDesignCommand.Execute(null);
        Assert.Equal("Cabinet 1", _vm.SelectedDesign!.Name);
        _vm.RemoveDesignCommand.Execute(null);
        Assert.Equal("This design is placed in the room. Remove its pieces there first.", _vm.ErrorMessage);
    }

    // Free, the piece keeps where it stands: its front left corner at 600, 581 (the body front, 18 behind the doors), turned 180.
    [Fact]
    public void A_piece_can_stand_free()
    {
        _vm.CreateRoomCommand.Execute(null);
        _vm.PlaceDesignCommand.Execute(null);
        var footprint = _vm.RoomPieces[0].Placed.Footprint;
        _vm.InstanceWall = _vm.InstanceWalls[0];
        Assert.True(_vm.IsInstanceFree);
        Assert.Equal(new FreePlacement(800m, 563m, 180m), _vm.Room!.Instances[0].Placement);
        Assert.Equal(footprint, _vm.RoomPieces[0].Placed.Footprint);
        Visit(_vm.InstanceAngle, "90");
        Assert.Equal(90m, _vm.RoomPieces[0].Placed.Angle);
    }

    // Dragged so that its middle is 50 off where its back touches wall 2 (x 4000, depth 581): it stands against wall 2,
    // 600 from its start. One drag is one undo step.
    [Fact]
    public void A_dragged_piece_snaps_to_a_wall_and_is_one_undo_step()
    {
        _vm.CreateRoomCommand.Execute(null);
        _vm.PlaceDesignCommand.Execute(null);
        var start = _vm.Room!.Instances[0].Placement;
        _vm.BeginInstanceDrag(_vm.Room.Instances[0].Id);
        _vm.DragInstanceTo(new Point2(2000m, 1500m), 100m);
        Assert.IsType<FreePlacement>(_vm.Room!.Instances[0].Placement);
        _vm.DragInstanceTo(new Point2(3659.5m, 1000m), 100m);
        _vm.EndInstanceDrag();
        Assert.Equal(new WallPlacement(_vm.Room!.Walls[1].Id, 600m, 0m), _vm.Room.Instances[0].Placement);
        Assert.Equal("600", _vm.InstanceAlong.Text);

        _vm.UndoCommand.Execute(null);
        Assert.Equal(start, _vm.Room!.Instances[0].Placement);
    }

    [Fact]
    public void Pieces_that_collide_are_reported()
    {
        _vm.CreateRoomCommand.Execute(null);
        _vm.PlaceDesignCommand.Execute(null);
        _vm.PlaceDesignCommand.Execute(null);
        Assert.Empty(_vm.RoomWarnings);
        Visit(_vm.InstanceAlong, "700");
        Assert.Equal(["Pieces 1 and 2 take the same space."], _vm.RoomWarnings);
        Assert.Equal(2, _vm.WarnedInstances.Count);
        Visit(_vm.InstanceElevation, "1400");
        Assert.Empty(_vm.RoomWarnings);
        Visit(_vm.InstanceAlong, "3500");
        Assert.Equal(["Piece 2 reaches into a wall or stands outside the room."], _vm.RoomWarnings);
    }

    [Fact]
    public void The_room_window_draws_the_pieces() => Ui.Run(vm =>
    {
        vm.CreateRoomCommand.Execute(null);
        vm.PlaceDesignCommand.Execute(null);
        var window = new RoomWindow(vm) { Left = -5000, Top = -5000, ShowActivated = false, ShowInTaskbar = false };
        window.Show();
        try
        {
            CabinetViewTests.Wait(500);
            var view3D = (RoomView3D)window.FindName("View3D");
            Assert.Equal(2 + vm.Parts.Count, view3D.Group.Children.Count); // floor, walls, and every part
            var plan = (RoomPlanView)window.FindName("Plan");
            Assert.Single(plan.Pieces!);
        }
        finally
        {
            window.Close();
        }
    });
}
