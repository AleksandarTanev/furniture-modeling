using System.IO;
using System.Windows.Controls;
using System.Windows.Data;
using Furniture.App.ViewModels;
using Furniture.App.Views;
using Furniture.Core.Parts;
using Furniture.Rendering;
using Furniture.Storage;
using Xunit;

namespace Furniture.App.Tests;

public class OperationEditingTests
{
    private readonly MainViewModel _vm = new(
        new FakeDialogs(), new RecoveryStore(Path.Combine(Path.GetTempPath(), "furniture-test-unused")));

    private Part Of(PartRole role) => _vm.Parts.First(p => p.Slot.Role == role);

    private void Select(PartRole role) => _vm.SelectPart(Of(role).Id);

    private FieldViewModel Field(string id) => _vm.HoleFields.Concat(_vm.GrooveFields).Single(f => f.Id == id).Field;

    private OperationChoice Choice(string id) => _vm.OperationChoices.Single(c => c.Id == id);

    private void Choose(string id, string side) =>
        Choice(id).Selected = Choice(id).Options.Single(o => o.Name == side);

    private static void Visit(FieldViewModel field, params string[] texts)
    {
        field.BeginEdit();
        foreach (var text in texts) field.Text = text;
        field.EndEdit();
    }

    private PlacedHole Placed(PartRole role) => OperationGeometry.Place(Of(role), (Hole)Of(role).Operations[0]);

    [Fact]
    public void Operations_need_a_selected_part()
    {
        Assert.False(_vm.AddHoleCommand.CanExecute(null));
        Assert.False(_vm.RemoveOperationCommand.CanExecute(null));
        Select(PartRole.LeftSide);
        Assert.True(_vm.AddHoleCommand.CanExecute(null));
        Assert.True(_vm.AddGrooveCommand.CanExecute(null));
        Assert.True(_vm.AddRebateCommand.CanExecute(null));
    }

    [Fact]
    public void A_hole_can_be_placed_exactly()
    {
        Select(PartRole.LeftSide);
        _vm.AddHoleCommand.Execute(null);
        Visit(Field("HoleU"), "1", "10", "100");
        Visit(Field("HoleV"), "3", "37");
        Visit(Field("HoleDiameter"), "8");
        Visit(Field("HoleDepth"), "13.5");
        Assert.Equal(new Point3(18m, 37m, 100m), Placed(PartRole.LeftSide).Start);
        Assert.Equal((8m, 13.5m), (Placed(PartRole.LeftSide).Diameter, Placed(PartRole.LeftSide).Depth));
        Assert.Equal(("Hole Ø8, depth 13.5", "right face: 100 from bottom, 37 from front"),
            (_vm.Operations[0].Name.Replace(',', ','), _vm.Operations[0].Details));
    }

    [Fact]
    public void Each_visit_to_a_field_is_one_undo_step()
    {
        Select(PartRole.LeftSide);
        _vm.AddHoleCommand.Execute(null);
        Visit(Field("HoleU"), "1", "10", "100");
        _vm.UndoCommand.Execute(null);
        Assert.Equal("360", Field("HoleU").Text);
        _vm.UndoCommand.Execute(null);
        Assert.Empty(_vm.Operations);
        Assert.False(_vm.UndoCommand.CanExecute(null));
    }

    [Fact]
    public void An_empty_depth_is_a_through_hole()
    {
        Select(PartRole.LeftSide);
        _vm.AddHoleCommand.Execute(null);
        Visit(Field("HoleDepth"), "");
        Assert.True(Placed(PartRole.LeftSide).IsThrough);
        Assert.Equal("", Field("HoleDepth").Text);
        Visit(Field("HoleU"), "");
        Assert.Equal("360", Field("HoleU").Text);
    }

    [Theory]
    [InlineData("HoleUFrom", "Top")]
    [InlineData("HoleVFrom", "Back")]
    public void Measuring_from_the_other_edge_does_not_move_the_hole(string choice, string side)
    {
        Select(PartRole.LeftSide);
        _vm.AddHoleCommand.Execute(null);
        Visit(Field("HoleU"), "100");
        Visit(Field("HoleV"), "37");
        var before = Placed(PartRole.LeftSide);
        Choose(choice, side);
        Assert.Equal(before, Placed(PartRole.LeftSide));
        Assert.Equal(choice == "HoleUFrom" ? ("620", "37") : ("100", "523"), (Field("HoleU").Text, Field("HoleV").Text));
        _vm.UndoCommand.Execute(null);
        Assert.Equal(("100", "37"), (Field("HoleU").Text, Field("HoleV").Text));
    }

    [Theory]
    [InlineData("Left")]
    [InlineData("Right")]
    [InlineData("Bottom")]
    [InlineData("Top")]
    [InlineData("Front")]
    [InlineData("Back")]
    public void A_hole_can_be_moved_to_every_face(string face)
    {
        Select(PartRole.LeftSide);
        _vm.AddHoleCommand.Execute(null);
        Choose("OperationFace", face);
        Assert.Equal("", _vm.ErrorMessage);
        Assert.Equal(face, Of(PartRole.LeftSide).SideOf(Of(PartRole.LeftSide).Operations[0].Face).ToString());
        Assert.Equal(face, Choice("OperationFace").Selected!.Name);
    }

    [Fact]
    public void The_opposite_large_face_keeps_the_position()
    {
        Select(PartRole.LeftSide);
        _vm.AddHoleCommand.Execute(null);
        Visit(Field("HoleU"), "100");
        Choose("OperationFace", "Left");
        Assert.Equal(new Point3(0m, 280m, 100m), Placed(PartRole.LeftSide).Start);
    }

    [Fact]
    public void A_groove_can_be_edited()
    {
        Select(PartRole.LeftSide);
        _vm.AddGrooveCommand.Execute(null);
        Assert.Equal("Groove 4 wide, 8 deep", _vm.Operations[0].Name);
        Assert.Equal("right face: 10 from back", _vm.Operations[0].Details);
        Visit(Field("GrooveDistance"), "20");
        Visit(Field("GrooveWidth"), "6");
        Visit(Field("GrooveDepth"), "9");
        Visit(Field("GrooveStopLow"), "30");
        Visit(Field("GrooveStopHigh"), "40");
        var box = OperationGeometry.Place(Of(PartRole.LeftSide), (Groove)Of(PartRole.LeftSide).Operations[0]);
        Assert.Equal(new Box(new(9m, 534m, 30m), new(18m, 540m, 680m)), box);
        Choose("GrooveFrom", "Bottom");
        box = OperationGeometry.Place(Of(PartRole.LeftSide), (Groove)Of(PartRole.LeftSide).Operations[0]);
        Assert.Equal(new Box(new(9m, 30m, 20m), new(18m, 520m, 26m)), box);
    }

    [Fact]
    public void A_rebate_touches_the_edge()
    {
        Select(PartRole.LeftSide);
        _vm.AddRebateCommand.Execute(null);
        Assert.Equal("Rebate 10 wide, 8 deep", _vm.Operations[0].Name);
        Assert.Equal(new Box(new(10m, 550m, 0m), new(18m, 560m, 720m)),
            OperationGeometry.Place(Of(PartRole.LeftSide), (Groove)Of(PartRole.LeftSide).Operations[0]));
    }

    [Theory]
    [InlineData(PartRole.LeftSide, "Right")]
    [InlineData(PartRole.RightSide, "Left")]
    [InlineData(PartRole.Bottom, "Top")]
    [InlineData(PartRole.Top, "Bottom")]
    [InlineData(PartRole.Door, "Back")]
    [InlineData(PartRole.Back, "Front")]
    public void New_operations_start_on_the_face_that_looks_into_the_cabinet(PartRole role, string face)
    {
        Select(role);
        _vm.AddHoleCommand.Execute(null);
        Assert.Equal(("", face), (_vm.ErrorMessage, Choice("OperationFace").Selected!.Name));
        _vm.AddGrooveCommand.Execute(null);
        Assert.Equal(("", 2), (_vm.ErrorMessage, _vm.Operations.Count));
    }

    [Fact]
    public void An_impossible_value_is_explained_and_the_old_one_returns()
    {
        Select(PartRole.LeftSide);
        _vm.AddHoleCommand.Execute(null);
        Field("HoleU").BeginEdit();
        Field("HoleU").Text = "719";
        Assert.StartsWith("A hole or groove does not fit", _vm.ErrorMessage);
        Field("HoleU").EndEdit();
        Assert.Equal("360", Field("HoleU").Text);
    }

    [Fact]
    public void Operations_can_be_selected_and_removed()
    {
        Select(PartRole.LeftSide);
        _vm.AddHoleCommand.Execute(null);
        _vm.AddGrooveCommand.Execute(null);
        Assert.Equal((false, true), (_vm.IsHoleSelected, _vm.IsGrooveSelected));
        _vm.SelectedOperationItem = _vm.Operations[0];
        Assert.Equal((true, false), (_vm.IsHoleSelected, _vm.IsGrooveSelected));
        _vm.RemoveOperationCommand.Execute(null);
        Assert.StartsWith("Groove", Assert.Single(_vm.Operations).Name);
        Assert.False(_vm.RemoveOperationCommand.CanExecute(null));
        _vm.UndoCommand.Execute(null);
        Assert.Equal(2, _vm.Operations.Count);
    }

    [Fact]
    public void Selecting_changes_nothing()
    {
        Select(PartRole.LeftSide);
        _vm.AddHoleCommand.Execute(null);
        _vm.AddGrooveCommand.Execute(null);
        var parts = _vm.Parts;
        _vm.SelectedOperationItem = _vm.Operations[0];
        _vm.SelectedOperationItem = null;
        foreach (var choice in _vm.OperationChoices) choice.Selected = null;
        Select(PartRole.RightSide);
        Assert.Empty(_vm.Operations);
        Assert.Same(parts, _vm.Parts);
    }

    [Fact]
    public void Choices_are_kept_while_a_number_is_typed()
    {
        Select(PartRole.LeftSide);
        _vm.AddHoleCommand.Execute(null);
        var choices = _vm.OperationChoices;
        Visit(Field("HoleU"), "100");
        Assert.Same(choices, _vm.OperationChoices);
        Choose("OperationFace", "Left");
        Assert.Equal("100", Field("HoleU").Text);
        Assert.Equal(100m, ((Hole)Of(PartRole.LeftSide).Operations[0]).U.Offset);
    }

    [Fact]
    public void A_choice_works_in_the_real_list() => Ui.Run(vm =>
    {
        vm.SelectPart(vm.Parts[0].Id);
        vm.AddHoleCommand.Execute(null);
        var choice = vm.OperationChoices.Single(c => c.Id == "OperationFace");
        var box = new ChoiceBox { DataContext = choice };
        box.SetBinding(ItemsControl.ItemsSourceProperty, new Binding(nameof(choice.Options)));
        box.SetBinding(ChoiceBox.ChoiceProperty, new Binding(nameof(choice.Selected)));
        Ui.Pump();
        box.SelectedItem = choice.Options.Single(o => o.Name == "Left");
        Ui.Pump();
        Assert.Equal(PartFace.Low, vm.Parts[0].Operations[0].Face);
    });

    [Fact]
    public void An_operation_can_be_selected_in_the_real_list() => Ui.Run(vm =>
    {
        vm.SelectPart(vm.Parts[0].Id);
        vm.AddHoleCommand.Execute(null);
        vm.AddGrooveCommand.Execute(null);
        var list = new ListBox { DataContext = vm };
        list.SetBinding(ItemsControl.ItemsSourceProperty, new Binding(nameof(vm.Operations)));
        list.SetBinding(System.Windows.Controls.Primitives.Selector.SelectedItemProperty,
            new Binding(nameof(vm.SelectedOperationItem)) { Mode = BindingMode.TwoWay });
        Ui.Pump();
        list.SelectedItem = vm.Operations[0];
        Ui.Pump();
        Assert.True(vm.IsHoleSelected);
        var field = vm.HoleFields.Single(f => f.Id == "HoleU").Field;
        Visit(field, "1", "10", "100");
        Ui.Pump();
        Assert.Equal((true, "100"), (vm.IsHoleSelected, field.Text));
        Assert.Same(vm.Operations[0], list.SelectedItem);
        vm.UndoCommand.Execute(null);
        vm.SelectPart(vm.Parts[1].Id);
        Ui.Pump();
        Assert.Null(list.SelectedItem);
    });

    [Fact]
    public void Operations_survive_save_and_open()
    {
        var folder = Directory.CreateTempSubdirectory("furniture-test-").FullName;
        try
        {
            var dialogs = new FakeDialogs { Path = Path.Combine(folder, "a.furn") };
            var vm = new MainViewModel(dialogs, new RecoveryStore(Path.Combine(folder, "recovery")));
            vm.SelectPart(vm.Parts[0].Id);
            vm.AddHoleCommand.Execute(null);
            vm.AddRebateCommand.Execute(null);
            var parts = vm.Parts;
            vm.SaveCommand.Execute(null);
            vm.OpenCommand.Execute(null);
            Assert.Equal(parts, vm.Parts);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    // --- 3D

    [Fact]
    public void A_groove_is_really_cut_out_of_the_part()
    {
        Select(PartRole.LeftSide);
        _vm.AddGrooveCommand.Execute(null);
        var part = Of(PartRole.LeftSide);
        var box = OperationGeometry.Place(part, (Groove)part.Operations[0]);
        var mesh = PartMeshFactory.CreateMesh(part);
        Assert.Equal(Volume(part.Bounds) - Volume(box), MeshVolume(mesh), 0);
    }

    [Fact]
    public void Crossing_grooves_are_cut_out_once()
    {
        Select(PartRole.LeftSide);
        _vm.AddGrooveCommand.Execute(null);
        _vm.AddGrooveCommand.Execute(null);
        Choose("GrooveFrom", "Bottom");
        var expected = Volume(Of(PartRole.LeftSide).Bounds) - (720.0 * 4 * 8 + 560.0 * 4 * 8 - 4 * 4 * 8);
        Assert.Equal(expected, MeshVolume(PartMeshFactory.CreateMesh(Of(PartRole.LeftSide))), 0);
    }

    [Fact]
    public void A_part_without_operations_is_a_box()
    {
        foreach (var part in _vm.Parts)
        {
            Assert.Equal(Volume(part.Bounds), MeshVolume(PartMeshFactory.CreateMesh(part)), 0);
            Assert.Null(PartMeshFactory.CreateHoles(part));
        }
    }

    [Theory]
    [InlineData("Left", -0.2, 12)]
    [InlineData("Right", 6, 18.2)]
    public void A_hole_is_drawn_from_its_face_to_its_depth(string face, double minX, double maxX)
    {
        Select(PartRole.LeftSide);
        _vm.AddHoleCommand.Execute(null);
        Choose("OperationFace", face);
        var positions = PartMeshFactory.CreateHoles(Of(PartRole.LeftSide))!.Positions!;
        Assert.Equal((minX, maxX), (Math.Round(positions.Min(p => p.X), 2), Math.Round(positions.Max(p => p.X), 2)));
        Assert.Equal((277.5, 282.5), (Math.Round(positions.Min(p => p.Y), 2), Math.Round(positions.Max(p => p.Y), 2)));
        Assert.Equal((357.5, 362.5), (Math.Round(positions.Min(p => p.Z), 2), Math.Round(positions.Max(p => p.Z), 2)));
    }

    [Theory]
    [InlineData("Left", 12)]
    [InlineData("Right", 12)]
    [InlineData("Bottom", 12)]
    [InlineData("Top", 12)]
    [InlineData("Front", 12)]
    [InlineData("Back", 12)]
    public void A_hole_is_a_closed_body_whose_faces_all_look_outwards(string face, double depth)
    {
        Select(PartRole.LeftSide);
        _vm.AddHoleCommand.Execute(null);
        Choose("OperationFace", face);
        var polygon = 12 / 2.0 * 2.5 * 2.5 * Math.Sin(2 * Math.PI / 12); // area of a regular polygon with 12 corners
        Assert.Equal(polygon * (depth + 0.2), MeshVolume(PartMeshFactory.CreateHoles(Of(PartRole.LeftSide))!), 0.5);
    }

    [Fact]
    public void All_holes_and_edges_of_a_cabinet_are_one_object_each()
    {
        foreach (var role in new[] { PartRole.LeftSide, PartRole.Top })
        {
            Select(role);
            _vm.AddHoleCommand.Execute(null);
        }

        var one = PartMeshFactory.CreateHoles(Of(PartRole.Top))!;
        Assert.Equal(2 * one.Positions!.Count, PartMeshFactory.CreateHoles(_vm.Parts)!.Positions!.Count);
        Assert.Equal(_vm.Parts.Sum(p => PartMeshFactory.CreateOutline(p).Indices!.Count),
            PartMeshFactory.CreateOutlines(_vm.Parts).Indices!.Count);
    }

    private static double Volume(Box b) =>
        (double)((b.Max.X - b.Min.X) * (b.Max.Y - b.Min.Y) * (b.Max.Z - b.Min.Z));

    /// <summary>The volume inside a closed surface whose triangles all face outwards.</summary>
    private static double MeshVolume(HelixToolkit.SharpDX.MeshGeometry3D mesh)
    {
        var sum = 0.0;
        for (var i = 0; i < mesh.Indices!.Count; i += 3)
        {
            var (a, b, c) = (mesh.Positions![mesh.Indices[i]], mesh.Positions[mesh.Indices[i + 1]], mesh.Positions[mesh.Indices[i + 2]]);
            sum += (double)a.X * ((double)b.Y * c.Z - (double)b.Z * c.Y) - (double)a.Y * ((double)b.X * c.Z - (double)b.Z * c.X)
                + (double)a.Z * ((double)b.X * c.Y - (double)b.Y * c.X);
        }

        return sum / 6;
    }
}
