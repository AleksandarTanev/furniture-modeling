using System.IO;
using Furniture.App.ViewModels;
using Furniture.Core.Parts;
using Furniture.Storage;
using Xunit;

namespace Furniture.App.Tests;

public class SectionEditingTests
{
    private readonly MainViewModel _vm = new(
        new FakeDialogs(), new RecoveryStore(Path.Combine(Path.GetTempPath(), "furniture-test-unused")));

    private static void Visit(FieldViewModel field, string text)
    {
        field.BeginEdit();
        for (var i = 1; i <= text.Length; i++) field.Text = text[..i];
        if (text == "") field.Text = "";
        field.EndEdit();
    }

    private void Click(string name) => _vm.FrontItems.Single(i => i.Name == name).Select.Execute(null);

    private int Count(PartKind kind) => _vm.Parts.Count(p => p.Kind == kind);

    private void BuildBookcase()
    {
        Visit(_vm.Shelves, "0");
        Visit(_vm.Dividers, "1");
        Click("Space 1");
        Visit(_vm.Shelves, "4");
        Click("Space 6");
        Visit(_vm.Shelves, "2");
    }

    [Fact]
    public void A_bookcase_can_be_designed()
    {
        Visit(_vm.Width, "1000");
        Visit(_vm.Height, "2000");
        Visit(_vm.Depth, "300");
        Visit(_vm.Doors, "0");
        BuildBookcase();
        Click("Space 6");
        Visit(_vm.SectionSize, "400");

        Assert.Equal((1, 6), (Count(PartKind.Divider), Count(PartKind.Shelf)));
        Assert.Contains(_vm.Rows, r => (r.Name, r.Quantity, r.Finished, r.Cut) == ("Divider", 1, "1964 × 300", "1964 × 299"));
        Assert.Contains(_vm.Rows, r => (r.Name, r.Quantity, r.Finished, r.Cut) == ("Shelf", 6, "471 × 280", "471 × 279"));
        Assert.Equal("Section: 473 × 400", _vm.SelectionText);
    }

    [Fact]
    public void The_whole_inside_is_selected_at_the_start()
    {
        Assert.Equal("Whole inside: 764 × 684", _vm.SelectionText);
        Assert.Equal((true, false, false), (_vm.CanSetShelves, _vm.CanSetDividers, _vm.CanSetSize));
        Assert.Equal(("1", "0", ""), (_vm.Shelves.Text, _vm.Dividers.Text, _vm.SectionSize.Text));
    }

    [Fact]
    public void Selecting_changes_what_the_fields_show()
    {
        BuildBookcase();
        Click("Space 2");
        Assert.Equal(("0", "0"), (_vm.Shelves.Text, _vm.Dividers.Text));
        Assert.True(_vm.CanSetSize);
        _vm.SelectParentCommand.Execute(null);
        Assert.Equal("4", _vm.Shelves.Text);
        _vm.SelectParentCommand.Execute(null);
        Assert.Equal("1", _vm.Dividers.Text);
        Assert.False(_vm.SelectParentCommand.CanExecute(null));
    }

    [Fact]
    public void Selecting_is_not_an_undo_step_and_changes_nothing()
    {
        var parts = _vm.Parts;
        Click("Space 1");
        Click("Board 1");
        _vm.SelectParentCommand.Execute(null);
        Assert.False(_vm.UndoCommand.CanExecute(null));
        Assert.Same(parts, _vm.Parts);
        Assert.False(_vm.IsModified);
    }

    [Fact]
    public void Retyping_the_divider_count_keeps_the_shelves()
    {
        BuildBookcase();
        _vm.SelectParentCommand.Execute(null);
        Visit(_vm.Dividers, "0");
        _vm.UndoCommand.Execute(null);
        _vm.Dividers.BeginEdit();
        foreach (var text in new[] { "", "0", "1" }) _vm.Dividers.Text = text;
        _vm.Dividers.EndEdit();
        Assert.Equal((1, 6), (Count(PartKind.Divider), Count(PartKind.Shelf)));
    }

    [Fact]
    public void A_shelf_can_be_removed_and_brought_back()
    {
        BuildBookcase();
        var ids = _vm.Parts.Select(p => p.Id).ToList();
        Click("Board 3");
        Assert.True(_vm.IsShelfSelected);
        _vm.RemoveSeparatorCommand.Execute(null);
        Assert.Equal(5, Count(PartKind.Shelf));
        Assert.False(_vm.RemoveSeparatorCommand.CanExecute(null));
        _vm.UndoCommand.Execute(null);
        Assert.Equal(ids, _vm.Parts.Select(p => p.Id));
    }

    [Fact]
    public void A_shelf_can_be_made_fixed()
    {
        Click("Board 1");
        Assert.False(_vm.IsShelfFixed);
        _vm.IsShelfFixed = true;
        Assert.True(_vm.IsShelfFixed);
        Assert.Contains(_vm.Rows, r => (r.Name, r.Finished) == ("Shelf", "764 × 560"));
        _vm.UndoCommand.Execute(null);
        Assert.False(_vm.IsShelfFixed);
    }

    [Fact]
    public void A_shelf_under_a_divider_cannot_be_made_loose()
    {
        Click("Space 2");
        Visit(_vm.Dividers, "1");
        var board = _vm.FrontItems.Where(i => i.Name.StartsWith("Board")).MaxBy(i => i.Width)!;
        board.Select.Execute(null);
        Assert.Equal((true, true, false), (_vm.IsShelfSelected, _vm.IsShelfFixed, _vm.CanChangeFixed));
        _vm.IsShelfFixed = false;
        Assert.True(_vm.IsShelfFixed);
    }

    [Fact]
    public void A_size_can_be_fixed_and_made_automatic_again()
    {
        Click("Space 1");
        Visit(_vm.SectionSize, "200");
        Assert.Equal("Section: 764 × 200", _vm.SelectionText);
        Visit(_vm.SectionSize, "");
        Assert.Equal("Section: 764 × 333", _vm.SelectionText); // (684 - 18) / 2
        Assert.Equal("", _vm.ErrorMessage);
    }

    [Fact]
    public void An_impossible_size_is_explained_and_the_old_one_returns()
    {
        Click("Space 1");
        Visit(_vm.SectionSize, "200");
        _vm.SectionSize.BeginEdit();
        _vm.SectionSize.Text = "900";
        Assert.StartsWith("The fixed sizes inside do not fit", _vm.ErrorMessage);
        _vm.SectionSize.EndEdit();
        Assert.Equal("200", _vm.SectionSize.Text);
    }

    [Fact]
    public void Selecting_while_typing_finishes_the_typing()
    {
        _vm.Shelves.BeginEdit();
        _vm.Shelves.Text = "3";
        Click("Space 1");
        _vm.Shelves.Text = "1"; // still focused, but now for the selected space
        _vm.Shelves.EndEdit();
        Assert.Equal(4, Count(PartKind.Shelf));
        _vm.UndoCommand.Execute(null);
        Assert.Equal(3, Count(PartKind.Shelf));
        _vm.UndoCommand.Execute(null);
        Assert.Equal(1, Count(PartKind.Shelf));
    }

    [Fact]
    public void Removing_while_typing_in_a_field_keeps_both_changes()
    {
        Click("Board 1");
        _vm.Width.BeginEdit();
        _vm.Width.Text = "900";
        _vm.RemoveSeparatorCommand.Execute(null);
        _vm.Width.EndEdit();
        Assert.Equal(("900", 0), (_vm.Width.Text, Count(PartKind.Shelf)));
        _vm.UndoCommand.Execute(null);
        Assert.Equal(("900", 1), (_vm.Width.Text, Count(PartKind.Shelf)));
        _vm.UndoCommand.Execute(null);
        Assert.Equal("800", _vm.Width.Text);
    }

    [Fact]
    public void A_selection_that_disappears_falls_back_to_the_whole_inside()
    {
        Visit(_vm.Shelves, "3");
        Click("Space 4");
        _vm.UndoCommand.Execute(null);
        Assert.StartsWith("Whole inside", _vm.SelectionText);
        _vm.NewCommand.Execute(null);
        Assert.StartsWith("Whole inside", _vm.SelectionText);
    }

    [Fact]
    public void The_front_view_shows_every_space_and_board_inside_the_body()
    {
        BuildBookcase();
        Assert.Equal((8, 7), (_vm.FrontItems.Count(i => i.IsSpace), _vm.FrontItems.Count(i => i.Name.StartsWith("Board"))));
        Assert.All(_vm.FrontItems.Where(i => i.IsSpace), i =>
        {
            Assert.InRange(i.Left, 18 - 0.001, _vm.FrontWidth);
            Assert.InRange(i.Top, 18 - 0.001, _vm.FrontHeight);
            Assert.True(i.Left + i.Width <= _vm.FrontWidth - 18);
            Assert.True(i.Top + i.Height <= _vm.FrontHeight - 18 + 0.001);
        });
        // Space 1 is the lowest one on the left.
        Assert.Equal(_vm.FrontItems.Where(i => i.IsSpace).Max(i => i.Top), _vm.FrontItems.First(i => i.IsSpace).Top, 6);
    }
}
