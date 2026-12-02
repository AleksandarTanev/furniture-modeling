using System.IO;
using Furniture.App.ViewModels;
using Furniture.Core.Drawers;
using Furniture.Core.Parts;
using Furniture.Storage;
using Xunit;

namespace Furniture.App.Tests;

public class CheckEditingTests
{
    private readonly FakeDialogs _dialogs = new();
    private readonly MainViewModel _vm;

    public CheckEditingTests() =>
        _vm = new(_dialogs, new RecoveryStore(Path.Combine(Path.GetTempPath(), "furniture-test-unused")));

    private Part Of(PartRole role) => _vm.Parts.First(p => p.Slot.Role == role);

    private static void Visit(FieldViewModel field, string text)
    {
        field.BeginEdit();
        field.Text = text;
        field.EndEdit();
    }

    [Fact]
    public void Warnings_appear_and_go()
    {
        Assert.Empty(_vm.Warnings);
        Visit(_vm.Height, "2900");
        Assert.Equal(5, _vm.Warnings.Count); // sides, doors and back
        Assert.Equal("Left side is larger than a sheet of 2800 × 2070 without 10 trim on every edge, with its grain along the sheet.", _vm.Warnings[0].Text);
        Visit(_vm.StandardFields.Single(f => f.Id == "SheetLength").Field, "3000");
        Assert.Empty(_vm.Warnings);
    }

    [Fact]
    public void A_click_on_a_warning_selects_the_hole()
    {
        _vm.SelectPart(Of(PartRole.LeftSide).Id);
        _vm.AddHoleCommand.Execute(null);
        _vm.AddHoleCommand.Execute(null);
        Assert.Equal(2, _vm.Warnings.Count);
        _vm.SelectPart(null);
        _vm.SelectedWarning = _vm.Warnings[1];
        Assert.Equal((Of(PartRole.LeftSide).Id, Of(PartRole.LeftSide).Operations[1].Id), (_vm.SelectedPartId!.Value, _vm.SelectedOperationId!.Value));
        Assert.Null(_vm.SelectedWarning);
    }

    [Fact]
    public void Warnings_are_not_steps_and_change_nothing()
    {
        Visit(_vm.Height, "2900");
        _vm.SelectedWarning = _vm.Warnings[0];
        _vm.UndoCommand.Execute(null);
        Assert.Empty(_vm.Warnings);
        Assert.False(_vm.UndoCommand.CanExecute(null));
    }

    [Theory]
    [InlineData("baseCabinet", "800", 8)]
    [InlineData("wardrobe", "1000", 29)]
    [InlineData("chestOfDrawers", "800", 29)]
    public void A_template_starts_a_new_project(string id, string width, int parts)
    {
        Visit(_vm.Height, "900");
        _dialogs.SaveAnswer = SaveChoice.Discard;
        _vm.NewFromTemplateCommand.Execute(id);
        Assert.Equal((width, parts), (_vm.Width.Text, _vm.Parts.Count));
        Assert.False(_vm.UndoCommand.CanExecute(null));
        Assert.False(_vm.IsModified);
    }

    [Fact]
    public void Every_template_has_a_name()
    {
        Assert.Equal(["Base cabinet", "Wall cabinet", "Bookcase", "Chest of drawers", "Wardrobe with drawers"], _vm.Templates.Select(t => t.Name));
    }

    [Fact]
    public void A_template_that_the_standards_do_not_allow_is_explained()
    {
        _vm.HingeChoice = _vm.HingeOptions.Single(o => o.Value.Equals(Furniture.Core.Doors.HingeType.Cup));
        _vm.PinChoice = _vm.PinOptions.Single(o => o.Value.Equals(Furniture.Core.Fittings.PinMode.Around));

        // A hinge that may not move away from a shelf pin.
        Visit(_vm.HingeFields.Single(f => f.Id == "hingeClearance").Field, "0");
        _vm.SaveAsDefaultCommand.Execute(null);
        _dialogs.SaveAnswer = SaveChoice.Discard;
        _vm.NewFromTemplateCommand.Execute("wardrobe");
        Assert.Contains("cannot be built", _dialogs.Errors.Last());
    }

    [Fact]
    public void Corner_dowels_are_chosen_in_the_standards()
    {
        Visit(_vm.Shelves, "0");
        Visit(_vm.SectionDrawers, "1");
        _vm.CornerChoice = _vm.CornerOptions.Single(o => o.Value.Equals(BoxCorners.Dowels));
        // Box 33 to 677: dowels from 63 to 647, 584 apart, so 4 spaces and 5 dowels in each of the 4 corners.
        Assert.Equal("20 × dowel", _vm.Hardware);
    }
}
