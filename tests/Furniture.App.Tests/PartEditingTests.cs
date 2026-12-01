using System.IO;
using Furniture.App.ViewModels;
using Furniture.Core.Parts;
using Furniture.Storage;
using Xunit;

namespace Furniture.App.Tests;

public class PartEditingTests
{
    private readonly MainViewModel _vm = new(
        new FakeDialogs(), new RecoveryStore(Path.Combine(Path.GetTempPath(), "furniture-test-unused")));

    private Part Of(PartRole role, int index = 0) => _vm.Parts.Single(p => p.Slot == new PartSlot(role, index));

    private void Select(PartRole role, int index = 0) => _vm.SelectPart(Of(role, index).Id);

    private static IEnumerable<TreeItem> All(IEnumerable<TreeItem> items) =>
        items.SelectMany(i => All(i.Children).Prepend(i));

    private TreeItem Tree(string name) => All(_vm.Tree).Single(i => i.Name == name);

    private static void Visit(FieldViewModel field, string text)
    {
        field.BeginEdit();
        field.Text = text;
        field.EndEdit();
    }

    [Fact]
    public void Every_part_can_be_selected_in_the_tree()
    {
        var items = All(_vm.Tree).Where(i => i.Part is not null).ToList();
        Assert.Equal(_vm.Parts.Select(p => p.Id).ToHashSet(), items.Select(i => i.Part!.Value).ToHashSet());
        foreach (var item in items)
        {
            item.IsSelected = true;
            Assert.Equal(item.Part, _vm.SelectedPartId);
            Assert.Equal([item], All(_vm.Tree).Where(i => i.IsSelected));
        }
    }

    [Fact]
    public void Spaces_can_be_selected_in_the_tree()
    {
        Tree("Space 2").IsSelected = true;
        Assert.Null(_vm.SelectedPartId);
        Assert.Equal("Section: 764 × 333", _vm.SelectionText);
    }

    [Fact]
    public void A_selection_is_shown_everywhere()
    {
        Select(PartRole.Shelf);
        Assert.Equal("Shelf 1", Assert.Single(All(_vm.Tree), i => i.IsSelected).Name);
        Assert.Equal("Board 1", Assert.Single(_vm.FrontItems, i => i.IsSelected).Name);
        Select(PartRole.LeftSide);
        Assert.Equal("Left side", Assert.Single(All(_vm.Tree), i => i.IsSelected).Name);
        Assert.Equal("Frame 1", Assert.Single(_vm.FrontItems, i => i.IsSelected).Name);
    }

    [Theory]
    [InlineData("Frame 1", PartRole.LeftSide)]
    [InlineData("Frame 2", PartRole.RightSide)]
    [InlineData("Frame 3", PartRole.Bottom)]
    [InlineData("Frame 4", PartRole.Top)]
    public void The_body_can_be_selected_in_the_front_view(string item, PartRole role)
    {
        _vm.FrontItems.Single(i => i.Name == item).Select.Execute(null);
        Assert.Equal(Of(role).Id, _vm.SelectedPartId);
    }

    [Fact]
    public void Clicking_nothing_selects_the_whole_inside()
    {
        Select(PartRole.Door);
        _vm.SelectPart(null);
        Assert.StartsWith("Whole inside", _vm.SelectionText);
        Assert.True(_vm.IsSectionSelected);
    }

    [Fact]
    public void The_panel_shows_the_properties()
    {
        Select(PartRole.Door, 1);
        Assert.Equal("Door 2", _vm.SelectionText);
        Assert.Equal(("", "716 × 396.5", "714 × 394.5"), (_vm.PartName.Text, _vm.PartFinished, _vm.PartCut));
        Assert.Equal(Of(PartRole.Door, 1).Id.Value.ToString(), _vm.PartIdText);
        Assert.Equal("Board 18", _vm.PartMaterial!.Name);
        Assert.Equal(GrainDirection.AlongLength, _vm.PartGrain!.Value);
        Assert.Equal(["Bottom edge", "Top edge", "Left edge", "Right edge"], _vm.PartEdges.Select(e => e.Label));
        Assert.All(_vm.PartEdges, e => Assert.Equal("Band 1", e.Selected!.Name));
    }

    [Fact]
    public void Only_materials_of_the_same_thickness_are_offered()
    {
        Select(PartRole.LeftSide);
        Assert.All(_vm.MaterialOptions, m => Assert.Equal(18m, m.Thickness));
        Assert.True(_vm.MaterialOptions.Count > 1);
        Select(PartRole.Back);
        Assert.All(_vm.MaterialOptions, m => Assert.Equal(3m, m.Thickness));
    }

    [Fact]
    public void A_part_can_be_edited_and_undone_step_by_step()
    {
        Select(PartRole.LeftSide);
        Visit(_vm.PartName, "Window side");
        _vm.PartMaterial = _vm.MaterialOptions.Single(m => m.Name == "White 18");
        _vm.PartEdges[3].Selected = _vm.PartEdges[3].Options.Single(o => o.Name == "Band 2");

        Assert.Contains(_vm.Rows, r =>
            (r.Name, r.Quantity, r.Cut, r.Material) == ("Window side", 1, "720 × 557", "White 18"));
        Assert.Equal("Window side", _vm.SelectionText);
        Assert.Equal("Window side", Tree("Window side").Name);

        _vm.UndoCommand.Execute(null);
        Assert.Equal("None", _vm.PartEdges[3].Selected!.Name);
        _vm.UndoCommand.Execute(null);
        Assert.Equal("Board 18", _vm.PartMaterial!.Name);
        _vm.UndoCommand.Execute(null);
        Assert.Equal("", _vm.PartName.Text);
        Assert.False(_vm.UndoCommand.CanExecute(null));
        Assert.Equal("Left side", _vm.SelectionText);
    }

    [Fact]
    public void Choosing_the_default_again_leaves_no_change()
    {
        Select(PartRole.LeftSide);
        var parts = _vm.Parts;
        _vm.PartMaterial = _vm.MaterialOptions.Single(m => m.Name == "White 18");
        _vm.PartMaterial = _vm.MaterialOptions.Single(m => m.Name == "Board 18");
        _vm.PartEdges[2].Selected = _vm.PartEdges[2].Options.Single(o => o.Name == "None");
        _vm.PartEdges[2].Selected = _vm.PartEdges[2].Options.Single(o => o.Name == "Band 1");
        _vm.PartGrain = _vm.GrainOptions.Single(g => g.Value == GrainDirection.AlongWidth);
        _vm.PartGrain = _vm.GrainOptions.Single(g => g.Value == GrainDirection.AlongLength);
        Assert.Equal(parts, _vm.Parts);
        Assert.False(_vm.ResetPartCommand.CanExecute(null));
    }

    [Fact]
    public void Grain_can_only_be_chosen_for_a_material_with_grain()
    {
        Select(PartRole.LeftSide);
        Assert.True(_vm.CanSetGrain);
        _vm.PartMaterial = _vm.MaterialOptions.Single(m => m.Name == "White 18");
        Assert.False(_vm.CanSetGrain);
    }

    [Fact]
    public void Reset_restores_the_default()
    {
        Select(PartRole.LeftSide);
        var parts = _vm.Parts;
        Visit(_vm.PartName, "x");
        _vm.PartMaterial = _vm.MaterialOptions.Single(m => m.Name == "White 18");
        _vm.ResetPartCommand.Execute(null);
        Assert.Equal(parts, _vm.Parts);
        Assert.Equal("", _vm.PartName.Text);
    }

    [Fact]
    public void Selecting_changes_nothing()
    {
        var parts = _vm.Parts;
        foreach (var part in parts) _vm.SelectPart(part.Id);
        _vm.SelectPart(null);
        Assert.Same(parts, _vm.Parts);
        Assert.False(_vm.IsModified);
        Assert.False(_vm.UndoCommand.CanExecute(null));
    }

    [Fact]
    public void A_list_that_loses_its_selection_while_updating_changes_nothing()
    {
        Select(PartRole.LeftSide);
        _vm.PartMaterial = null;
        _vm.PartGrain = null;
        _vm.PartEdges[0].Selected = null;
        Assert.False(_vm.UndoCommand.CanExecute(null));
    }

    [Fact]
    public void The_tree_and_lists_are_kept_while_only_sizes_change()
    {
        Select(PartRole.Shelf);
        var (tree, materials) = (_vm.Tree, _vm.MaterialOptions);
        Visit(_vm.Width, "1000");
        Assert.Same(tree, _vm.Tree);
        Assert.Same(materials, _vm.MaterialOptions);
        Assert.Equal("962 × 540", _vm.PartFinished);
    }

    [Fact]
    public void Adding_shelves_updates_the_tree_and_keeps_the_selection()
    {
        Select(PartRole.Door);
        var id = _vm.SelectedPartId;
        _vm.SelectPart(null);
        Visit(_vm.Shelves, "3");
        Assert.Equal(3, All(_vm.Tree).Count(i => i.Name.StartsWith("Shelf ")));
        _vm.SelectPart(id);
        _vm.UndoCommand.Execute(null);
        Assert.Equal(id, _vm.SelectedPartId);
        Assert.Equal("Door 1", Assert.Single(All(_vm.Tree), i => i.IsSelected).Name);
    }

    [Fact]
    public void A_selected_part_that_disappears_is_deselected()
    {
        Select(PartRole.Door, 1);
        Visit(_vm.Doors, "1");
        Assert.Null(_vm.SelectedPartId);
        Assert.StartsWith("Whole inside", _vm.SelectionText);
    }

    [Fact]
    public void Retyping_the_door_count_keeps_the_changes_of_a_door()
    {
        Select(PartRole.Door, 1);
        _vm.PartMaterial = _vm.MaterialOptions.Single(m => m.Name == "White 18");
        Visit(_vm.Doors, "2");
        _vm.Doors.BeginEdit();
        foreach (var text in new[] { "", "1", "12", "1", "2" }) _vm.Doors.Text = text;
        _vm.Doors.EndEdit();
        Assert.Equal("White 18", Of(PartRole.Door, 1).Material.Name);
    }

    [Fact]
    public void Changing_a_list_while_typing_a_name_keeps_both()
    {
        Select(PartRole.LeftSide);
        _vm.PartName.BeginEdit();
        _vm.PartName.Text = "Window side";
        _vm.PartMaterial = _vm.MaterialOptions.Single(m => m.Name == "White 18");
        _vm.PartName.EndEdit();
        Assert.Equal(("Window side", "White 18"), (Of(PartRole.LeftSide).Name, Of(PartRole.LeftSide).Material.Name));
        _vm.UndoCommand.Execute(null);
        Assert.Equal(("Window side", "Board 18"), (Of(PartRole.LeftSide).Name, Of(PartRole.LeftSide).Material.Name));
    }

    [Fact]
    public void Selecting_another_part_while_typing_a_name_names_the_first_part()
    {
        Select(PartRole.LeftSide);
        _vm.PartName.BeginEdit();
        _vm.PartName.Text = "First";
        Select(PartRole.RightSide);
        _vm.PartName.Text = "Second";
        _vm.PartName.EndEdit();
        Assert.Equal(("First", "Second"), (Of(PartRole.LeftSide).Name, Of(PartRole.RightSide).Name));
    }

    [Fact]
    public void Spaces_typed_in_a_name_are_kept_while_typing()
    {
        Select(PartRole.LeftSide);
        _vm.PartName.BeginEdit();
        _vm.PartName.Text = "Window ";
        Assert.Equal("Window ", _vm.PartName.Text);
        _vm.PartName.EndEdit();
        Assert.Equal("Window", _vm.PartName.Text);
    }

    [Fact]
    public void A_new_project_has_no_selection()
    {
        Select(PartRole.Door);
        _vm.NewCommand.Execute(null);
        Assert.Null(_vm.SelectedPartId);
    }
}
