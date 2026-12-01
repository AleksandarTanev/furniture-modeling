using System.IO;
using Furniture.App.ViewModels;
using Furniture.Core.Drawers;
using Furniture.Core.Parts;
using Furniture.Storage;
using Xunit;

namespace Furniture.App.Tests;

public class DrawerEditingTests
{
    private readonly MainViewModel _vm = new(
        new FakeDialogs(), new RecoveryStore(Path.Combine(Path.GetTempPath(), "furniture-test-unused")));

    private List<Part> Fronts => _vm.Parts.Where(p => p.Kind == PartKind.DrawerFront).ToList();

    private static void Visit(FieldViewModel field, params string[] texts)
    {
        field.BeginEdit();
        foreach (var text in texts) field.Text = text;
        field.EndEdit();
    }

    private static FittingOption Option(IReadOnlyList<FittingOption> options, Enum value) => options.Single(o => o.Value.Equals(value));

    private void Drawers(string count)
    {
        Visit(_vm.Shelves, "0");
        Visit(_vm.SectionDrawers, count);
    }

    [Fact]
    public void A_space_gets_drawers_and_loses_its_doors()
    {
        Drawers("3");
        Assert.Equal(3, Fronts.Count);
        Assert.Equal(("0", "0"), (_vm.Doors.Text, _vm.SectionDoors.Text));
        _vm.UndoCommand.Execute(null);
        Assert.Equal(("2", "0"), (_vm.Doors.Text, _vm.SectionDrawers.Text));
    }

    [Fact]
    public void Only_spaces_can_have_drawers()
    {
        Assert.False(_vm.CanSetDrawers);
        Visit(_vm.Shelves, "0");
        Assert.True(_vm.CanSetDrawers);
        Assert.False(_vm.HasSectionDrawers);
        Visit(_vm.SectionDrawers, "1");
        Assert.True(_vm.HasSectionDrawers);
        Visit(_vm.Shelves, "1");
        Assert.Single(Fronts);
        _vm.Shelves.Text = "1";
        Assert.Contains("not divided", _vm.ErrorMessage);
    }

    [Fact]
    public void Doors_turn_drawers_into_inner_ones_and_back()
    {
        Drawers("2");
        Assert.Equal(DrawerFront.Overlay, _vm.SectionDrawerFront!.Value);
        Visit(_vm.Doors, "2");
        Assert.Equal(DrawerFront.Inner, _vm.SectionDrawerFront!.Value);
        Assert.Empty(Fronts);
        _vm.SectionDrawerFront = Option(_vm.DrawerFrontOptions, DrawerFront.Inset);
        Assert.Equal((2, "0", "0"), (Fronts.Count, _vm.Doors.Text, _vm.SectionDoors.Text));
    }

    [Fact]
    public void Heights_are_typed_from_the_bottom()
    {
        Drawers("3");
        Assert.Equal("", _vm.DrawerHeights.Text);
        Visit(_vm.DrawerHeights, ";;140");
        Assert.Equal([285m, 285m, 140m], Fronts.Select(f => f.Size.Length));
        Assert.Equal("; ; 140", _vm.DrawerHeights.Text);
        Visit(_vm.DrawerHeights, " 300,5 ; ; 140.0");
        Assert.Equal([300.5m, 269.5m, 140m], Fronts.Select(f => f.Size.Length));
        Assert.Equal($"{300.5m:0.##}; ; 140", _vm.DrawerHeights.Text);
        Visit(_vm.DrawerHeights, "");
        Assert.Equal(236.6m, Fronts[0].Size.Length);
    }

    [Fact]
    public void Trailing_automatic_heights_survive_a_visit()
    {
        Drawers("3");
        Visit(_vm.DrawerHeights, "300;;");
        var text = _vm.DrawerHeights.Text;
        Visit(_vm.DrawerHeights, text + " ");
        Assert.Equal(300m, Fronts[0].Size.Length);
        Assert.Equal("", _vm.ErrorMessage);
    }

    [Theory]
    [InlineData("300;;x", "number")]
    [InlineData("300", "one height for every drawer")]
    [InlineData("300;200;100", "at least one empty")]
    [InlineData("700;;", "do not fit")]
    public void Wrong_heights_are_explained_and_the_old_ones_return(string text, string message)
    {
        Drawers("3");
        Visit(_vm.DrawerHeights, ";;140");
        _vm.DrawerHeights.BeginEdit();
        _vm.DrawerHeights.Text = text;
        Assert.Contains(message, _vm.ErrorMessage);
        _vm.DrawerHeights.EndEdit();
        Assert.Equal("; ; 140", _vm.DrawerHeights.Text);
    }

    [Fact]
    public void Changing_the_number_updates_the_heights()
    {
        Drawers("3");
        Visit(_vm.DrawerHeights, "300;;");
        Visit(_vm.SectionDrawers, "2");
        Assert.Equal("300;", _vm.DrawerHeights.Text);
    }

    [Fact]
    public void The_tree_shows_drawers_in_their_space()
    {
        Drawers("2");
        var inside = _vm.Tree.Single(i => i.Name == "Inside");
        Assert.Equal(12, inside.Children.Count);
        Assert.Equal(["Drawer 1: front", "Drawer 1: left side", "Drawer 1: right side", "Drawer 1: box front", "Drawer 1: box back", "Drawer 1: bottom"],
            inside.Children.Take(6).Select(c => c.Name));
        Assert.DoesNotContain(_vm.Tree, i => i.Name.StartsWith("Drawer"));
        inside.Children[7].IsSelected = true;
        Assert.Equal("Drawer 2: left side", _vm.SelectionText);
    }

    [Fact]
    public void The_part_list_names_the_parts()
    {
        Drawers("2");
        Assert.Equal(["Drawer front", "Drawer box side", "Drawer box front / back", "Drawer bottom"],
            _vm.Rows.Select(r => r.Name).Where(n => n.StartsWith("Drawer")));
    }

    [Fact]
    public void Fronts_are_hidden_together_with_doors()
    {
        Drawers("2");
        _vm.ShowDoors = false;
        Assert.Equal(Fronts.Select(f => f.Id).ToHashSet(), _vm.HiddenParts);
        _vm.SelectPart(Fronts[0].Id);
        _vm.IsolatePartCommand.Execute(null);
        Assert.True(_vm.ShowDoors);
    }

    [Fact]
    public void Slides_are_chosen_in_the_standards()
    {
        Drawers("3");
        _vm.SlideChoice = Option(_vm.SlideOptions, SlideType.Side);
        Assert.Equal("6 × screw for a drawer front, 3 × pair of slides 550", _vm.Hardware);
        Visit(_vm.DrawerFields.Single(f => f.Id == "slideMaxLength").Field, "4", "45", "450");
        Assert.Equal("6 × screw for a drawer front, 3 × pair of slides 450", _vm.Hardware);
        _vm.UndoCommand.Execute(null);
        _vm.UndoCommand.Execute(null);
        Assert.Equal("", _vm.Hardware);
    }

    [Fact]
    public void Box_materials_are_chosen_in_the_standards()
    {
        Drawers("1");
        Assert.Contains(_vm.BoardOptions, m => m.Name == "Drawer 16");
        _vm.DrawerBoard = _vm.BoardOptions.Single(m => m.Name == "Oak 18");
        _vm.DrawerBottom = _vm.BoardOptions.Single(m => m.Name == "White 3");
        Assert.Equal(["Oak 18"], _vm.Parts.Where(p => p.Kind is PartKind.DrawerSide or PartKind.DrawerEnd).Select(p => p.Material.Name).Distinct());
        Assert.Equal("White 3", _vm.Parts.Single(p => p.Kind == PartKind.DrawerBottom).Material.Name);
        _vm.UndoCommand.Execute(null);
        Assert.Equal("Drawer bottom 8", _vm.DrawerBottom!.Name);
    }

    [Fact]
    public void Saving_as_default_keeps_the_box_materials_in_the_library()
    {
        var library = new MemoryLibraryStore();
        var vm = new MainViewModel(new FakeDialogs(), new RecoveryStore(Path.Combine(Path.GetTempPath(), "furniture-test-unused")), library);
        vm.SaveAsDefaultCommand.Execute(null);
        Assert.Contains(library.Load().Standards.Materials, m => m.Name == "Drawer 16");
        Assert.Contains(library.Load().Standards.Materials, m => m.Name == "Drawer bottom 8");
    }

    [Fact]
    public void Every_measurement_has_a_field() =>
        Assert.Equal(DrawerStandards.Fields.Select(f => f.Name), _vm.DrawerFields.Select(f => f.Id));
}
