using System.IO;
using Furniture.App.ViewModels;
using Furniture.Core.Parts;
using Furniture.Rendering;
using Furniture.Storage;
using Xunit;

namespace Furniture.App.Tests;

public class ViewToolsTests
{
    private readonly MainViewModel _vm = new(
        new FakeDialogs(), new RecoveryStore(Path.Combine(Path.GetTempPath(), "furniture-test-unused")));

    private Part Of(PartRole role, int index = 0) => _vm.Parts.Single(p => p.Slot == new PartSlot(role, index));

    private IEnumerable<Part> Shown => _vm.Parts.Where(p => !_vm.HiddenParts.Contains(p.Id));

    private TreeItem Tree(string name) => _vm.Tree.Single(i => i.Name == name);

    private static void Visit(FieldViewModel field, string text)
    {
        field.BeginEdit();
        field.Text = text;
        field.EndEdit();
    }

    [Fact]
    public void A_part_can_be_hidden_and_shown_again()
    {
        _vm.SelectPart(Of(PartRole.LeftSide).Id);
        _vm.HidePartCommand.Execute(null);
        Assert.DoesNotContain(Shown, p => p.Slot.Role == PartRole.LeftSide);
        Assert.Null(_vm.SelectedPartId);
        Assert.True(Tree("Left side").IsHidden);
        Assert.False(Tree("Right side").IsHidden);
        _vm.ShowAllCommand.Execute(null);
        Assert.Equal(_vm.Parts, Shown);
        Assert.False(Tree("Left side").IsHidden);
        Assert.False(_vm.ShowAllCommand.CanExecute(null));
    }

    [Fact]
    public void A_part_can_be_isolated()
    {
        _vm.SelectPart(Of(PartRole.Shelf).Id);
        _vm.IsolatePartCommand.Execute(null);
        Assert.Equal(PartRole.Shelf, Assert.Single(Shown).Slot.Role);
        Assert.Equal(Of(PartRole.Shelf).Id, _vm.SelectedPartId);
    }

    [Fact]
    public void Isolating_and_showing_all_move_the_camera_and_hiding_does_not()
    {
        var shown = new List<int>();
        _vm.FitRequested += () => shown.Add(Shown.Count());
        _vm.SelectPart(Of(PartRole.LeftSide).Id);
        _vm.HidePartCommand.Execute(null);
        _vm.ShowAllCommand.Execute(null);
        Assert.Empty(shown);

        _vm.SelectPart(Of(PartRole.Shelf).Id);
        _vm.IsolatePartCommand.Execute(null);
        Assert.Equal((1, true), (Assert.Single(shown), _vm.IsIsolated));
        _vm.ShowAllCommand.Execute(null);
        Assert.Equal([1, 8], shown);
        Assert.False(_vm.IsIsolated);
    }

    [Fact]
    public void A_new_project_is_not_isolated_and_is_shown_completely()
    {
        _vm.SelectPart(Of(PartRole.Shelf).Id);
        _vm.IsolatePartCommand.Execute(null);
        var requests = 0;
        _vm.FitRequested += () => requests++;
        _vm.NewCommand.Execute(null);
        Assert.Equal((false, 1), (_vm.IsIsolated, requests));
    }

    [Fact]
    public void Isolating_a_hidden_part_shows_it()
    {
        var id = Of(PartRole.LeftSide).Id;
        _vm.SelectPart(id);
        _vm.HidePartCommand.Execute(null);
        _vm.SelectPart(id);
        _vm.IsolatePartCommand.Execute(null);
        Assert.Equal(id, Assert.Single(Shown).Id);
    }

    [Fact]
    public void Hiding_needs_a_selected_part()
    {
        Assert.False(_vm.HidePartCommand.CanExecute(null));
        Assert.False(_vm.IsolatePartCommand.CanExecute(null));
        _vm.SelectPart(Of(PartRole.Back).Id);
        Assert.True(_vm.HidePartCommand.CanExecute(null));
        Assert.True(_vm.IsolatePartCommand.CanExecute(null));
    }

    [Fact]
    public void Without_doors_the_doors_are_hidden_too()
    {
        _vm.ShowDoors = false;
        Assert.Equal(["Door 1", "Door 2"], _vm.Tree.Where(i => i.IsHidden).Select(i => i.Name));
        Assert.DoesNotContain(Shown, p => p.Kind == PartKind.Door);
        _vm.ShowDoors = true;
        Assert.Equal(_vm.Parts, Shown);
    }

    [Fact]
    public void Show_all_also_shows_the_doors()
    {
        _vm.ShowDoors = false;
        Assert.True(_vm.ShowAllCommand.CanExecute(null));
        _vm.ShowAllCommand.Execute(null);
        Assert.True(_vm.ShowDoors);
        Assert.Equal(_vm.Parts, Shown);
    }

    [Fact]
    public void Hidden_parts_stay_hidden_when_the_cabinet_changes_and_stay_in_the_part_list()
    {
        _vm.SelectPart(Of(PartRole.LeftSide).Id);
        _vm.HidePartCommand.Execute(null);
        Visit(_vm.Width, "1000");
        Assert.DoesNotContain(Shown, p => p.Slot.Role == PartRole.LeftSide);
        Assert.Contains(_vm.Rows, r => (r.Name, r.Quantity) == ("Side", 2));
    }

    [Fact]
    public void View_settings_are_no_changes_of_the_project()
    {
        _vm.SelectPart(Of(PartRole.LeftSide).Id);
        _vm.HidePartCommand.Execute(null);
        _vm.IsTransparent = true;
        _vm.ShowDimensions = true;
        _vm.View = ViewKind.Front;
        _vm.IsMeasuring = true;
        _vm.Measure(new Point3(0m, 0m, 0m));
        Assert.False(_vm.IsModified);
        Assert.False(_vm.UndoCommand.CanExecute(null));
    }

    [Fact]
    public void A_new_project_shows_everything()
    {
        _vm.SelectPart(Of(PartRole.LeftSide).Id);
        _vm.HidePartCommand.Execute(null);
        _vm.IsMeasuring = true;
        _vm.Measure(new Point3(0m, 0m, 0m));
        _vm.NewCommand.Execute(null);
        Assert.Empty(_vm.HiddenParts);
        Assert.Empty(_vm.MeasuredPoints);
    }

    [Fact]
    public void Two_points_give_a_distance()
    {
        _vm.IsMeasuring = true;
        Assert.Equal("Click the first corner or edge center.", _vm.MeasureText);
        _vm.Measure(new Point3(19m, 20m, 18m));
        Assert.Equal("Click the second corner or edge center.", _vm.MeasureText);
        _vm.Measure(new Point3(19m, 20m, 351m));
        Assert.Equal("Width 0, depth 0, height 333 (straight 333)", _vm.MeasureText);
    }

    [Fact]
    public void A_third_point_starts_a_new_measurement()
    {
        _vm.IsMeasuring = true;
        _vm.Measure(new Point3(0m, 0m, 0m));
        _vm.Measure(new Point3(800m, 0m, 0m));
        _vm.Measure(new Point3(5m, 0m, 0m));
        Assert.Equal([new Point3(5m, 0m, 0m)], _vm.MeasuredPoints);
    }

    [Fact]
    public void A_click_beside_every_point_changes_nothing()
    {
        _vm.IsMeasuring = true;
        _vm.Measure(new Point3(0m, 0m, 0m));
        _vm.Measure(null);
        Assert.Single(_vm.MeasuredPoints);
    }

    [Fact]
    public void Any_change_of_the_cabinet_discards_the_measurement()
    {
        _vm.IsMeasuring = true;
        _vm.Measure(new Point3(0m, 0m, 0m));
        _vm.Measure(new Point3(800m, 0m, 0m));
        Visit(_vm.Width, "1000");
        Assert.Empty(_vm.MeasuredPoints);
        _vm.Measure(new Point3(0m, 0m, 0m));
        _vm.UndoCommand.Execute(null);
        Assert.Empty(_vm.MeasuredPoints);
    }

    [Fact]
    public void Selecting_keeps_the_measurement()
    {
        _vm.IsMeasuring = true;
        _vm.Measure(new Point3(0m, 0m, 0m));
        _vm.SelectPart(Of(PartRole.Back).Id);
        Assert.Single(_vm.MeasuredPoints);
    }

    [Fact]
    public void Ending_measuring_discards_the_points()
    {
        _vm.IsMeasuring = true;
        _vm.Measure(new Point3(0m, 0m, 0m));
        _vm.IsMeasuring = false;
        Assert.Empty(_vm.MeasuredPoints);
        Assert.Equal("", _vm.MeasureText);
    }

    [Fact]
    public void Dimensions_show_the_body_and_follow_it()
    {
        _vm.ShowDimensions = true;
        Assert.Equal(["800", "720", "560"], _vm.Dimensions.Select(d => d.Text));
        Visit(_vm.Width, "1000,5");
        Assert.Equal(1000.5m.ToString(), _vm.Dimensions[0].Text);
        Assert.Equal(1000.5m, new Measurement(_vm.Dimensions[0].From, _vm.Dimensions[0].To).Distance);
        _vm.ShowDimensions = false;
        Assert.Empty(_vm.Dimensions);
    }

    [Fact]
    public void Dimension_lines_are_outside_the_cabinet_with_its_doors()
    {
        _vm.ShowDimensions = true;
        var (w, h, d) = (_vm.Dimensions[0], _vm.Dimensions[1], _vm.Dimensions[2]);
        Assert.True(w.From.Z < 0m && w.From.Y < -18m);
        Assert.True(h.From.X < 0m && h.From.Y > 563m);
        Assert.True(d.From.X < 0m && d.From.Z < 0m);
    }
}
