using System.IO;
using Furniture.App.ViewModels;
using Furniture.Storage;
using Xunit;

namespace Furniture.App.Tests;

public class MainViewModelTests
{
    private readonly MainViewModel _vm = new(
        new FakeDialogs(), new RecoveryStore(Path.Combine(Path.GetTempPath(), "furniture-test-unused")));

    /// <summary>Replaces the text one character at a time, as typing over a selection does.</summary>
    private static void Type(FieldViewModel field, string text)
    {
        for (var i = 1; i <= text.Length; i++) field.Text = text[..i];
    }

    private static void Visit(FieldViewModel field, string text)
    {
        field.BeginEdit();
        Type(field, text);
        field.EndEdit();
    }

    [Fact]
    public void One_visit_to_a_field_is_one_undo_step()
    {
        Visit(_vm.Width, "1200");
        Assert.Equal("1200", _vm.Width.Text);
        _vm.UndoCommand.Execute(null);
        Assert.Equal("800", _vm.Width.Text);
        Assert.False(_vm.UndoCommand.CanExecute(null));
        _vm.RedoCommand.Execute(null);
        Assert.Equal("1200", _vm.Width.Text);
    }

    [Fact]
    public void Two_visits_are_two_undo_steps()
    {
        Visit(_vm.Width, "1200");
        Visit(_vm.Height, "900");
        _vm.UndoCommand.Execute(null);
        Assert.Equal(("1200", "720"), (_vm.Width.Text, _vm.Height.Text));
        _vm.UndoCommand.Execute(null);
        Assert.Equal(("800", "720"), (_vm.Width.Text, _vm.Height.Text));
    }

    [Fact]
    public void The_cabinet_updates_while_typing()
    {
        _vm.Width.BeginEdit();
        Type(_vm.Width, "1000");
        Assert.Contains(_vm.Rows, r => r.Finished.StartsWith("964 "));
        Assert.True(_vm.UndoCommand.CanExecute(null));
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("10")]
    public void Leaving_a_field_with_invalid_text_restores_the_value_from_before_the_visit(string text)
    {
        _vm.Width.BeginEdit();
        _vm.Width.Text = "900";
        _vm.Width.Text = text;
        Assert.NotEqual("", _vm.ErrorMessage);
        _vm.Width.EndEdit();
        Assert.Equal("800", _vm.Width.Text);
        Assert.Equal("", _vm.ErrorMessage);
        Assert.Contains(_vm.Rows, r => r.Finished.StartsWith("764 "));
        Assert.False(_vm.UndoCommand.CanExecute(null));
    }

    [Fact]
    public void Undo_with_invalid_text_first_restores_the_text_only()
    {
        Visit(_vm.Width, "900");
        _vm.Width.BeginEdit();
        _vm.Width.Text = "abc";
        _vm.UndoCommand.Execute(null);
        Assert.Equal("900", _vm.Width.Text);
        Assert.Equal("", _vm.ErrorMessage);
        _vm.UndoCommand.Execute(null);
        Assert.Equal("800", _vm.Width.Text);
    }

    [Fact]
    public void Undo_is_available_for_invalid_text_without_history()
    {
        _vm.Width.BeginEdit();
        _vm.Width.Text = "abc";
        Assert.True(_vm.UndoCommand.CanExecute(null));
        _vm.UndoCommand.Execute(null);
        Assert.Equal("800", _vm.Width.Text);
        Assert.False(_vm.UndoCommand.CanExecute(null));
    }

    [Fact]
    public void Typing_after_undo_in_the_same_field_is_one_new_step()
    {
        _vm.Width.BeginEdit();
        Type(_vm.Width, "1200");
        _vm.UndoCommand.Execute(null);
        Type(_vm.Width, "1300");
        _vm.Width.EndEdit();
        _vm.UndoCommand.Execute(null);
        Assert.Equal("800", _vm.Width.Text);
        Assert.False(_vm.UndoCommand.CanExecute(null));
    }

    [Fact]
    public void Text_being_typed_is_not_reformatted_until_the_field_is_left()
    {
        _vm.Width.BeginEdit();
        _vm.Width.Text = "800.50";
        Assert.Equal("800.50", _vm.Width.Text);
        _vm.Width.EndEdit();
        Assert.Equal(800.5m.ToString(), _vm.Width.Text);
    }

    [Theory]
    [InlineData("3", 3)]
    [InlineData("0", 0)]
    public void Shelf_count_can_be_changed_and_undone(string text, int expected)
    {
        Visit(_vm.Shelves, text);
        Assert.Equal(expected, _vm.Parts.Count(p => p.Kind == Core.Parts.PartKind.Shelf));
        _vm.UndoCommand.Execute(null);
        Assert.Single(_vm.Parts, p => p.Kind == Core.Parts.PartKind.Shelf);
    }

    [Theory]
    [InlineData("1.5")]
    [InlineData("-1")]
    [InlineData("99999999999999")]
    [InlineData("2147483647")]
    public void Invalid_counts_are_rejected(string text)
    {
        _vm.Doors.BeginEdit();
        _vm.Doors.Text = text;
        Assert.NotEqual("", _vm.ErrorMessage);
        Assert.Equal(2, _vm.Parts.Count(p => p.Kind == Core.Parts.PartKind.Door));
    }

    [Fact]
    public void Leaving_a_field_closes_its_undo_step()
    {
        Visit(_vm.Width, "1200");
        _vm.Width.Text = "1300"; // a change made without visiting a field
        _vm.UndoCommand.Execute(null);
        Assert.Equal("1200", _vm.Width.Text);
    }

    [Fact]
    public void A_typo_does_not_leave_a_half_typed_value()
    {
        Visit(_vm.Doors, "2147483647");
        Assert.Equal("2", _vm.Doors.Text);
        Assert.False(_vm.UndoCommand.CanExecute(null));
    }

    [Fact]
    public void A_discarded_edit_keeps_redo()
    {
        Visit(_vm.Width, "900");
        _vm.UndoCommand.Execute(null);
        Visit(_vm.Doors, "2147483647");
        Assert.True(_vm.RedoCommand.CanExecute(null));
        _vm.RedoCommand.Execute(null);
        Assert.Equal("900", _vm.Width.Text);
    }

    [Fact]
    public void Undo_with_invalid_text_also_discards_half_typed_values()
    {
        _vm.Doors.BeginEdit();
        Type(_vm.Doors, "2147483647");
        _vm.UndoCommand.Execute(null);
        Assert.Equal("2", _vm.Doors.Text);
        Assert.False(_vm.UndoCommand.CanExecute(null));
        Type(_vm.Doors, "3");
        _vm.Doors.EndEdit();
        Assert.Equal("3", _vm.Doors.Text);
        _vm.UndoCommand.Execute(null);
        Assert.Equal("2", _vm.Doors.Text);
    }

    [Theory]
    [InlineData("Too many shelves")]
    [InlineData("Too many doors")]
    public void Too_many_parts_are_named_in_the_message(string expected)
    {
        (expected.EndsWith("doors") ? _vm.Doors : _vm.Shelves).Text = "5000";
        Assert.StartsWith(expected, _vm.ErrorMessage);
    }

    [Fact]
    public void Show_doors_is_not_part_of_the_history()
    {
        _vm.ShowDoors = false;
        Assert.False(_vm.UndoCommand.CanExecute(null));
    }
}
