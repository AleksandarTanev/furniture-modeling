using System.IO;
using System.Runtime.ExceptionServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Threading;
using Furniture.App.ViewModels;
using Furniture.App.Views;
using Furniture.Core.Parts;
using Furniture.Storage;
using Xunit;

namespace Furniture.App.Tests;

/// <summary>Uses the real WPF control, because the view model alone cannot show problems of selection changes.</summary>
public class ChoiceBoxTests
{
    private static ChoiceBox Create(object context, string items, string choice)
    {
        var box = new ChoiceBox { DataContext = context };
        box.SetBinding(ItemsControl.ItemsSourceProperty, new Binding(items));
        box.SetBinding(ChoiceBox.ChoiceProperty, new Binding(choice));
        if (context is MainViewModel vm) box.SetBinding(ChoiceBox.TargetProperty, new Binding(nameof(vm.SelectedPartId)));
        Ui.Pump();
        return box;
    }

    private static Part Side(MainViewModel vm) => vm.Parts.Single(p => p.Slot == new PartSlot(PartRole.LeftSide));

    private static ChoiceBox CreateMaterials(MainViewModel vm) =>
        Create(vm, nameof(vm.MaterialOptions), nameof(vm.PartMaterial));

    [Fact]
    public void A_choice_is_applied_after_the_selection_change() => Ui.Run(vm =>
    {
        vm.SelectPart(Side(vm).Id);
        var box = CreateMaterials(vm);
        Assert.Equal("Board 18", ((Material)box.SelectedItem).Name);

        box.SelectedItem = vm.MaterialOptions.Single(m => m.Name == "White 18");
        Assert.Equal("Board 18", Side(vm).Material.Name); // not yet
        Ui.Pump();
        Assert.Equal("White 18", Side(vm).Material.Name);
    });

    [Fact]
    public void Undo_and_selecting_another_part_update_the_list() => Ui.Run(vm =>
    {
        vm.SelectPart(Side(vm).Id);
        var box = CreateMaterials(vm);
        box.SelectedItem = vm.MaterialOptions.Single(m => m.Name == "White 18");
        Ui.Pump();
        vm.UndoCommand.Execute(null);
        Ui.Pump();
        Assert.Equal("Board 18", ((Material)box.SelectedItem).Name);

        vm.SelectPart(vm.Parts.Single(p => p.Kind == PartKind.Back).Id);
        Ui.Pump();
        Assert.Equal("Back 3", ((Material)box.SelectedItem).Name);
        Assert.False(vm.UndoCommand.CanExecute(null));
    });

    [Fact]
    public void Showing_a_value_is_not_a_choice() => Ui.Run(vm =>
    {
        CreateMaterials(vm);
        Create(vm, nameof(vm.GrainOptions), nameof(vm.PartGrain));
        foreach (var part in vm.Parts)
        {
            vm.SelectPart(part.Id);
            Ui.Pump();
        }

        vm.SelectPart(null);
        Ui.Pump();
        Assert.False(vm.UndoCommand.CanExecute(null));
        Assert.False(vm.IsModified);
    });

    [Fact]
    public void A_band_can_be_chosen() => Ui.Run(vm =>
    {
        vm.SelectPart(Side(vm).Id);
        var edge = vm.PartEdges[3];
        var box = Create(edge, nameof(edge.Options), nameof(edge.Selected));
        box.SelectedItem = edge.Options.Single(o => o.Name == "Band 2");
        Ui.Pump();
        Assert.Equal(new EdgeBand("Band 2", 2m), Side(vm).Banding.Back);
    });

    [Fact]
    public void A_choice_for_a_part_that_is_no_longer_shown_is_not_applied() => Ui.Run(vm =>
    {
        vm.SelectPart(Side(vm).Id);
        var box = CreateMaterials(vm);
        box.SelectedItem = vm.MaterialOptions.Single(m => m.Name == "White 18");
        vm.SelectPart(vm.Parts.Single(p => p.Kind == PartKind.Back).Id);
        Ui.Pump();
        Assert.False(vm.UndoCommand.CanExecute(null));
        Assert.Equal("Back 3", ((Material)box.SelectedItem).Name);
    });

    [Fact]
    public void A_choice_is_never_applied_to_another_part_with_the_same_materials() => Ui.Run(vm =>
    {
        vm.SelectPart(Side(vm).Id);
        var box = CreateMaterials(vm);
        box.SelectedItem = vm.MaterialOptions.Single(m => m.Name == "White 18");
        vm.SelectPart(vm.Parts.Single(p => p.Slot == new PartSlot(PartRole.RightSide)).Id);
        Ui.Pump();
        Assert.All(vm.Parts, p => Assert.NotEqual("White 18", p.Material.Name));
        Assert.Equal("Board 18", ((Material)box.SelectedItem).Name);
    });

    [Fact]
    public void The_window_uses_no_other_lists()
    {
        // The path of this source file, because the tests can also be built into another folder.
        var folder = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(ThisFile())!, "..", ".."));
        foreach (var file in Directory.GetFiles(Path.Combine(folder, "src"), "*.xaml", SearchOption.AllDirectories))
        {
            var text = File.ReadAllText(file);
            Assert.DoesNotContain("<ComboBox", text);
            foreach (var choice in new[] { "PartMaterial", "PartGrain" }.Where(c => text.Contains($"Choice=\"{{Binding {c}}}\"")))
                Assert.Contains($"Choice=\"{{Binding {choice}}}\" Target=\"{{Binding SelectedPartId}}\"", text);
        }
    }

    private static string ThisFile([System.Runtime.CompilerServices.CallerFilePath] string path = "") => path;
}
