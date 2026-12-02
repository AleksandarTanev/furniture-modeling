using System.Windows;
using System.Windows.Input;
using Furniture.App.ViewModels;

namespace Furniture.App.Views;

/// <summary>
/// The measured room of the project. It edits the same document as the main window: Ctrl+Z here undoes the last
/// change, of the room or of the cabinet.
/// </summary>
public partial class RoomWindow : Window
{
    private readonly MainViewModel _viewModel;

    public RoomWindow(MainViewModel viewModel)
    {
        DataContext = _viewModel = viewModel;
        InitializeComponent();
        Plan.WallClicked += viewModel.SelectWall;
        Plan.InstanceClicked += id => viewModel.SelectInstance(id);
        Plan.DragStarted += viewModel.BeginInstanceDrag;
        Plan.Dragged += viewModel.DragInstanceTo;
        Plan.DragEnded += viewModel.EndInstanceDrag;
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        var command = (e.Key, Keyboard.Modifiers) switch
        {
            (Key.Z, ModifierKeys.Control) => _viewModel.UndoCommand,
            (Key.Y, ModifierKeys.Control) => _viewModel.RedoCommand,
            (Key.Z, ModifierKeys.Control | ModifierKeys.Shift) => _viewModel.RedoCommand,
            _ => null,
        };
        if (command is not null)
        {
            e.Handled = true;
            if (command.CanExecute(null)) command.Execute(null);
        }

        base.OnPreviewKeyDown(e);
    }

    private static FieldViewModel? FieldOf(object sender) => (sender as FrameworkElement)?.DataContext as FieldViewModel;

    private void OnFieldGotFocus(object sender, RoutedEventArgs e) => FieldOf(sender)?.BeginEdit();

    private void OnFieldLostFocus(object sender, RoutedEventArgs e) => FieldOf(sender)?.EndEdit();

    private void OnFit(object sender, RoutedEventArgs e) => View3D.Fit();
}
