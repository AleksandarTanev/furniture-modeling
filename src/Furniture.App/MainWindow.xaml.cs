using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Furniture.App.ViewModels;
using Furniture.App.Views;
using Furniture.Storage;

namespace Furniture.App;

public partial class MainWindow : Window
{
    private static readonly TimeSpan AutosaveInterval = TimeSpan.FromSeconds(60);

    private readonly RecoveryStore _recovery = new(DataFolder.Recovery);
    private readonly MainViewModel _viewModel;
    private readonly DispatcherTimer _autosave;

    public MainWindow()
    {
        _viewModel = new MainViewModel(
            new Dialogs(this), _recovery, new SqliteLibraryStore(DataFolder.Library), new ProjectLocks(DataFolder.Locks));
        DataContext = _viewModel;
        InitializeComponent();
        View.PartClicked += _viewModel.SelectPart;
        View.OperationClicked += _viewModel.SelectOperation;
        View.PointClicked += _viewModel.Measure;
        View.PanelDragStarted += _viewModel.BeginPanelDrag;
        View.PanelDragged += _viewModel.DragPanel;
        View.PanelDragEnded += _viewModel.EndPanelDrag;
        _viewModel.FitRequested += View.ZoomToFit;

        _autosave = new DispatcherTimer(
            AutosaveInterval, DispatcherPriority.Background, (_, _) => _viewModel.Autosave(), Dispatcher);
        Application.Current.DispatcherUnhandledException += (_, _) => _viewModel.Autosave();
    }

    protected override void OnContentRendered(EventArgs e)
    {
        base.OnContentRendered(e);
        _viewModel.RecoverAtStart();
        View.ZoomToFit();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (!_viewModel.TryClose()) e.Cancel = true;
    }

    protected override void OnClosed(EventArgs e)
    {
        _autosave.Stop();
        _recovery.Dispose();
        _viewModel.ReleaseProject();
        base.OnClosed(e);
    }

    /// <summary>Handled here, before the text boxes, so that Ctrl+Z always undoes the cabinet change.</summary>
    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        var command = (e.Key, Keyboard.Modifiers) switch
        {
            (Key.Z, ModifierKeys.Control) => _viewModel.UndoCommand,
            (Key.Y, ModifierKeys.Control) => _viewModel.RedoCommand,
            (Key.Z, ModifierKeys.Control | ModifierKeys.Shift) => _viewModel.RedoCommand,
            (Key.N, ModifierKeys.Control) => _viewModel.NewCommand,
            (Key.O, ModifierKeys.Control) => _viewModel.OpenCommand,
            (Key.S, ModifierKeys.Control) => _viewModel.SaveCommand,
            (Key.S, ModifierKeys.Control | ModifierKeys.Shift) => _viewModel.SaveAsCommand,
            _ => null,
        };
        if (command is not null)
        {
            e.Handled = true;
            if (command.CanExecute(null)) command.Execute(null);
        }

        if (e.Key == Key.Escape && _viewModel.IsMeasuring) _viewModel.IsMeasuring = false;

        base.OnPreviewKeyDown(e);
    }

    private static FieldViewModel? FieldOf(object sender) => (sender as FrameworkElement)?.DataContext as FieldViewModel;

    private void OnFieldGotFocus(object sender, RoutedEventArgs e) => FieldOf(sender)?.BeginEdit();

    private void OnFieldLostFocus(object sender, RoutedEventArgs e) => FieldOf(sender)?.EndEdit();

    private void OnZoomToFit(object sender, RoutedEventArgs e) => View.ZoomToFit();

    private void OnListSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (sender is ListBox { SelectedItem: { } item } list) list.ScrollIntoView(item);
    }

    private void OnExit(object sender, RoutedEventArgs e) => Close();
}
