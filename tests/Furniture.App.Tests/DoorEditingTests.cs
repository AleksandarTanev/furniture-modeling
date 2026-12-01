using System.IO;
using Furniture.App.ViewModels;
using Furniture.App.Views;
using Furniture.Core.Doors;
using Furniture.Core.Parts;
using Furniture.Core.Sections;
using Furniture.Storage;
using Xunit;

namespace Furniture.App.Tests;

public class DoorEditingTests
{
    private readonly MainViewModel _vm = new(
        new FakeDialogs(), new RecoveryStore(Path.Combine(Path.GetTempPath(), "furniture-test-unused")));

    private List<Part> Doors => _vm.Parts.Where(p => p.Kind == PartKind.Door).ToList();

    private static void Visit(FieldViewModel field, params string[] texts)
    {
        field.BeginEdit();
        foreach (var text in texts) field.Text = text;
        field.EndEdit();
    }

    private void Select(string space) => _vm.FrontItems.Single(i => i.Name == space).Select.Execute(null);

    private void TwoColumns()
    {
        Visit(_vm.Shelves, "0");
        Visit(_vm.Dividers, "1");
        Select("Space 2");
    }

    private static FittingOption Option(IReadOnlyList<FittingOption> options, Enum value) => options.Single(o => o.Value.Equals(value));

    [Fact]
    public void A_space_gets_its_own_doors()
    {
        TwoColumns();
        Assert.Equal("0", _vm.SectionDoors.Text);
        Visit(_vm.SectionDoors, "1");
        Assert.Equal(401.5m, Assert.Single(Doors).Bounds.Min.X);
        Assert.Equal(("1", "0"), (_vm.SectionDoors.Text, _vm.Doors.Text));
        Select("Space 1");
        Assert.Equal("0", _vm.SectionDoors.Text);
        _vm.UndoCommand.Execute(null);
        Assert.Equal(("2", 2), (_vm.Doors.Text, Doors.Count));
    }

    [Fact]
    public void Typing_a_number_is_one_step_and_loses_nothing()
    {
        TwoColumns();
        Visit(_vm.SectionDoors, "1", "12", "1", "2");
        Assert.Equal(2, Doors.Count);
        _vm.UndoCommand.Execute(null);
        Assert.Equal("2", _vm.Doors.Text);
    }

    [Fact]
    public void The_doors_of_the_whole_inside_are_those_on_the_left()
    {
        Assert.Equal("2", _vm.SectionDoors.Text);
        Visit(_vm.SectionDoors, "3");
        Assert.Equal("3", _vm.Doors.Text);
        Visit(_vm.Doors, "1");
        Assert.Equal("1", _vm.SectionDoors.Text);
    }

    [Fact]
    public void Doors_on_the_left_replace_those_of_spaces()
    {
        TwoColumns();
        Visit(_vm.SectionDoors, "1");
        Visit(_vm.Doors, "2");
        Assert.Equal("0", _vm.SectionDoors.Text);
        Assert.False(_vm.HasSectionDoors);
    }

    [Fact]
    public void Mount_and_hinges_belong_to_the_selected_space()
    {
        TwoColumns();
        Assert.False(_vm.HasSectionDoors);
        Assert.Null(_vm.SectionMount);
        Visit(_vm.SectionDoors, "1");
        Assert.True(_vm.HasSectionDoors);
        Assert.True(_vm.CanSetHingeSide);
        _vm.SectionMount = Option(_vm.MountOptions, DoorMount.Inset);
        _vm.SectionHinges = Option(_vm.HingeSideOptions, DoorSide.Right);
        Assert.Equal((DoorMount.Inset, DoorSide.Right), (Doors[0].Door!.Mount, Doors[0].Door!.Hinges));
        Select("Space 1");
        Assert.Null(_vm.SectionMount);
        Select("Space 2");
        Assert.Equal(DoorMount.Inset, _vm.SectionMount!.Value);
        Visit(_vm.SectionDoors, "2");
        Assert.False(_vm.CanSetHingeSide);
        _vm.UndoCommand.Execute(null);
        _vm.UndoCommand.Execute(null);
        Assert.Equal(DoorSide.Left, _vm.SectionHinges!.Value);
    }

    [Fact]
    public void Names_and_the_tree_number_all_doors()
    {
        TwoColumns();
        Visit(_vm.SectionDoors, "2");
        Select("Space 1");
        Visit(_vm.SectionDoors, "1");
        Assert.Equal(["Door 1", "Door 2", "Door 3"], _vm.Tree.Where(i => i.Name.StartsWith("Door")).Select(i => i.Name));
        _vm.SelectPart(Doors[2].Id);
        Assert.Equal("Door 3", _vm.SelectionText);
    }

    [Fact]
    public void An_inset_door_in_front_of_a_fixed_shelf_is_explained()
    {
        _vm.SelectPart(_vm.Parts.Single(p => p.Kind == PartKind.Shelf).Id);
        _vm.IsShelfFixed = true;
        _vm.SelectPart(null);
        _vm.SectionMount = Option(_vm.MountOptions, DoorMount.Inset);
        Assert.Contains("inset door", _vm.ErrorMessage);
        Assert.Equal(DoorMount.Overlay, _vm.SectionMount!.Value);
    }

    [Fact]
    public void Hinges_are_chosen_in_the_standards()
    {
        Assert.Equal(HingeType.None, _vm.HingeChoice!.Value);
        _vm.HingeChoice = Option(_vm.HingeOptions, HingeType.Cup);
        Assert.Equal("4 × hinge for a door in front of a side", _vm.Hardware);
        Visit(_vm.HingeFields.Single(f => f.Id == "hingeEnd").Field, "1", "12", "120");
        Assert.Equal(120m, Doors[0].Calculated.OfType<Hole>().First().U.Offset);
        _vm.SelectPart(Doors[0].Id);
        Assert.Equal(6, _vm.JointHoles.Count);
        Assert.StartsWith("Hole Ø35", _vm.JointHoles[0].Name);
        _vm.UndoCommand.Execute(null);
        _vm.UndoCommand.Execute(null);
        Assert.Equal("", _vm.Hardware);
    }

    [Fact]
    public void Notices_name_the_door_and_the_shelf()
    {
        _vm.HingeChoice = Option(_vm.HingeOptions, HingeType.Cup);
        Visit(_vm.Doors, "3");
        Assert.Equal("Door 2: there is no side or divider behind its edge, so it has no hinges.", _vm.FittingNotices);
        Visit(_vm.Doors, "1");
        Select("Space 1");
        Visit(_vm.SectionSize, "60");
        Assert.Equal("Door 1: Shelf 1 may be in the way of a hinge.", _vm.FittingNotices);
    }

    [Fact]
    public void Every_measurement_has_a_field() =>
        Assert.Equal(HingeStandards.Fields.Select(f => f.Name), _vm.HingeFields.Select(f => f.Id));

    [Fact]
    public void Real_lists_follow_the_selected_space() => Ui.Run(vm =>
    {
        var box = new ChoiceBox { DataContext = vm, DisplayMemberPath = "Name" };
        box.SetBinding(System.Windows.Controls.ItemsControl.ItemsSourceProperty, "MountOptions");
        box.SetBinding(ChoiceBox.ChoiceProperty, new System.Windows.Data.Binding("SectionMount") { Mode = System.Windows.Data.BindingMode.TwoWay });
        box.SetBinding(ChoiceBox.TargetProperty, "DoorTarget");
        Ui.Pump();
        Assert.Equal(DoorMount.Overlay, ((FittingOption)box.SelectedItem!).Value);
        box.SelectedItem = Option(vm.MountOptions, DoorMount.Inset);
        Ui.Pump();
        Assert.All(vm.Parts.Where(p => p.Kind == PartKind.Door), d => Assert.Equal(DoorMount.Inset, d.Door!.Mount));
        vm.FrontItems.Single(i => i.Name == "Space 1").Select.Execute(null);
        Ui.Pump();
        Assert.Null(box.SelectedItem);
        vm.SectionDoors.BeginEdit();
        vm.SectionDoors.Text = "1";
        vm.SectionDoors.EndEdit();
        Ui.Pump();
        Assert.Equal(DoorMount.Overlay, ((FittingOption)box.SelectedItem!).Value);
    });

    [Fact]
    public void A_choice_does_not_land_on_another_space() => Ui.Run(vm =>
    {
        void Type(FieldViewModel field, string text)
        {
            field.BeginEdit();
            field.Text = text;
            field.EndEdit();
        }

        foreach (var space in new[] { "Space 1", "Space 2" })
        {
            vm.FrontItems.Single(i => i.Name == space).Select.Execute(null);
            Type(vm.SectionDoors, "1");
        }

        var box = new ChoiceBox { DataContext = vm };
        box.SetBinding(System.Windows.Controls.ItemsControl.ItemsSourceProperty, "MountOptions");
        box.SetBinding(ChoiceBox.ChoiceProperty, "SectionMount");
        box.SetBinding(ChoiceBox.TargetProperty, "DoorTarget");
        Ui.Pump();
        box.SelectedItem = Option(vm.MountOptions, DoorMount.Inset);
        vm.FrontItems.Single(i => i.Name == "Space 1").Select.Execute(null);
        Ui.Pump();
        Assert.All(vm.Parts.Where(p => p.Kind == PartKind.Door), d => Assert.Equal(DoorMount.Overlay, d.Door!.Mount));
    });
}
