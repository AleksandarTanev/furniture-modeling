using System.IO;
using System.Runtime.ExceptionServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Furniture.App.ViewModels;
using Furniture.App.Views;
using Furniture.Core.Parts;
using Furniture.Storage;
using Xunit;

namespace Furniture.App.Tests;

/// <summary>Runs a test with real WPF controls.</summary>
public static class Ui
{
    public static void Run(Action<MainViewModel> test)
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                test(new MainViewModel(
                    new FakeDialogs(), new RecoveryStore(Path.Combine(Path.GetTempPath(), "furniture-test-unused"))));
            }
            catch (Exception e)
            {
                error = e;
            }
            finally
            {
                Dispatcher.CurrentDispatcher.InvokeShutdown();
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (error is not null) ExceptionDispatchInfo.Throw(error);
    }

    public static void Pump() => Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
}

/// <summary>Uses the real tree, because WPF changes the selection of a tree by itself.</summary>
public class PartTreeTests
{
    private static void Run(Action<MainViewModel, PartTree> test) => Ui.Run(vm =>
    {
        var tree = new PartTree { DataContext = vm };
        var window = new Window
        {
            Content = tree, Left = -5000, Top = -5000, Width = 300, Height = 600,
            ShowInTaskbar = false, ShowActivated = false, WindowStartupLocation = WindowStartupLocation.Manual,
        };
        window.Show();
        Ui.Pump();
        try
        {
            test(vm, tree);
        }
        finally
        {
            window.Close();
        }
    });

    private static IEnumerable<TreeViewItem> Lines(DependencyObject root)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is TreeViewItem line) yield return line;
            foreach (var inner in Lines(child)) yield return inner;
        }
    }

    private static string Selected(PartTree tree) =>
        string.Join(",", Lines(tree).Where(l => l.IsSelected).Select(l => ((TreeItem)l.DataContext).Name));

    private static void Click(PartTree tree, string name)
    {
        Lines(tree).Single(l => ((TreeItem)l.DataContext).Name == name).IsSelected = true;
        Ui.Pump();
    }

    private static void Type(FieldViewModel field, params string[] texts)
    {
        field.BeginEdit();
        foreach (var text in texts)
        {
            field.Text = text;
            Ui.Pump();
        }
    }

    [Fact]
    public void Clicking_a_line_selects_it() => Run((vm, tree) =>
    {
        foreach (var name in new[] { "Door 2", "Shelf 1", "Space 2", "Inside", "Left side" })
        {
            Click(tree, name);
            Assert.Equal(name, Selected(tree));
        }

        Assert.Equal("Left side", vm.SelectionText);
    });

    [Fact]
    public void Selecting_elsewhere_is_shown() => Run((vm, tree) =>
    {
        foreach (var part in vm.Parts)
        {
            vm.SelectPart(part.Id);
            Ui.Pump();
            Assert.Equal(vm.SelectionText, Selected(tree));
        }
    });

    [Fact]
    public void Typing_a_shelf_count_keeps_the_selection() => Run((vm, tree) =>
    {
        Click(tree, "Back");
        Click(tree, "Inside");
        Type(vm.Shelves, "", "1", "12");
        Assert.Equal("Inside", Selected(tree));
        Assert.Null(vm.SelectedPartId);
        Assert.Equal("12", vm.Shelves.Text);
        vm.Shelves.EndEdit();
        vm.UndoCommand.Execute(null);
        Ui.Pump();
        Assert.Equal("Inside", Selected(tree));
        Assert.False(vm.UndoCommand.CanExecute(null));
    });

    [Fact]
    public void Renaming_keeps_the_selection() => Run((vm, tree) =>
    {
        Click(tree, "Door 2");
        Type(vm.PartName, "F", "Fr", "Front");
        Assert.Equal("Front", Selected(tree));
        Assert.Equal(vm.Parts.Single(p => p.Name == "Front").Id, vm.SelectedPartId);
    });

    [Fact]
    public void Removing_the_selected_shelf_selects_the_inside() => Run((vm, tree) =>
    {
        Click(tree, "Shelf 1");
        vm.RemoveSeparatorCommand.Execute(null);
        Ui.Pump();
        Assert.Equal("Inside", Selected(tree));
        Assert.Null(vm.SelectedPartId);
    });

    [Fact]
    public void A_new_project_selects_the_inside() => Run((vm, tree) =>
    {
        Click(tree, "Door 2");
        vm.NewCommand.Execute(null);
        Ui.Pump();
        Assert.Equal("Inside", Selected(tree));
    });

    [Fact]
    public void Clicking_a_line_while_a_field_is_invalid_discards_the_text_and_selects() => Run((vm, tree) =>
    {
        Click(tree, "Inside");
        Type(vm.Shelves, "9", "99", "99999");
        Click(tree, "Right side");
        Assert.Equal("Right side", Selected(tree));
        Assert.Single(vm.Parts, p => p.Kind == PartKind.Shelf);
        Assert.Equal("", vm.ErrorMessage);
    });
}
