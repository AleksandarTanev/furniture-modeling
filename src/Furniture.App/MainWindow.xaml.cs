using System.Windows;
using System.Windows.Input;
using Furniture.App.ViewModels;

namespace Furniture.App;

public partial class MainWindow : Window
{
    public MainWindow() => InitializeComponent();

    private MainViewModel ViewModel => (MainViewModel)DataContext;

    /// <summary>Handled here, before the text boxes, so that Ctrl+Z always undoes the cabinet change.</summary>
    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        var command = (e.Key, Keyboard.Modifiers) switch
        {
            (Key.Z, ModifierKeys.Control) => ViewModel.UndoCommand,
            (Key.Y, ModifierKeys.Control) => ViewModel.RedoCommand,
            (Key.Z, ModifierKeys.Control | ModifierKeys.Shift) => ViewModel.RedoCommand,
            _ => null,
        };
        if (command is not null)
        {
            if (command.CanExecute(null)) command.Execute(null);
            e.Handled = true;
        }

        base.OnPreviewKeyDown(e);
    }

    private static FieldViewModel? FieldOf(object sender) => (sender as FrameworkElement)?.DataContext as FieldViewModel;

    private void OnFieldGotFocus(object sender, RoutedEventArgs e) => FieldOf(sender)?.BeginEdit();

    private void OnFieldLostFocus(object sender, RoutedEventArgs e) => FieldOf(sender)?.EndEdit();

    private void OnZoomToFit(object sender, RoutedEventArgs e) => View.ZoomToFit();
}
