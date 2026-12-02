using System.Windows;
using Furniture.App.Resources;
using Furniture.App.ViewModels;
using Furniture.Core.Cabinets;
using Furniture.Storage;
using Microsoft.Win32;

namespace Furniture.App.Views;

public sealed class Dialogs(Window owner) : IDialogs
{
    private static string Filter => $"{Text.Get("FileType")} (*{ProjectStore.Extension})|*{ProjectStore.Extension}";

    public SaveChoice AskSave(string projectName) =>
        Ask(string.Format(Text.Get("AskSave"), projectName), MessageBoxImage.Question) switch
        {
            MessageBoxResult.Yes => SaveChoice.Save,
            MessageBoxResult.No => SaveChoice.Discard,
            _ => SaveChoice.Cancel,
        };

    public RecoverChoice AskRecover(string projectName, DateTimeOffset savedAt) =>
        Ask(string.Format(Text.Get("AskRecover"), projectName, savedAt.LocalDateTime), MessageBoxImage.Warning) switch
        {
            MessageBoxResult.Yes => RecoverChoice.Restore,
            MessageBoxResult.No => RecoverChoice.Delete,
            _ => RecoverChoice.Later,
        };

    public string? PickOpen()
    {
        var dialog = new OpenFileDialog { Filter = Filter, DefaultExt = ProjectStore.Extension };
        return dialog.ShowDialog(owner) == true ? dialog.FileName : null;
    }

    public IReadOnlyList<string> PickOpenMany()
    {
        var dialog = new OpenFileDialog { Filter = Filter, DefaultExt = ProjectStore.Extension, Multiselect = true };
        return dialog.ShowDialog(owner) == true ? dialog.FileNames : [];
    }

    public string? PickSave(string suggestedName)
    {
        var dialog = new SaveFileDialog
        {
            Filter = Filter,
            DefaultExt = ProjectStore.Extension,
            FileName = suggestedName,
        };
        return dialog.ShowDialog(owner) == true ? dialog.FileName : null;
    }

    public string? PickExport(string suggestedName, string extension)
    {
        var dialog = new SaveFileDialog
        {
            Filter = extension switch
            {
                "xlsx" => "Excel (*.xlsx)|*.xlsx",
                "pdf" => "PDF (*.pdf)|*.pdf",
                _ => "CSV (*.csv)|*.csv",
            },
            DefaultExt = extension,
            FileName = suggestedName,
        };
        return dialog.ShowDialog(owner) == true ? dialog.FileName : null;
    }

    public WorkshopStandards? EditLibrary(WorkshopStandards library)
    {
        var window = new LibraryWindow(library) { Owner = owner };
        return window.ShowDialog() == true ? window.Result : null;
    }

    public bool AskOverwrite(string projectName) => MessageBox.Show(
        owner, string.Format(Text.Get("AskOverwrite"), projectName), Text.Get("AppTitle"),
        MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes;

    public void ShowDrawings(DrawingsViewModel drawings) => new DrawingsWindow(drawings) { Owner = owner }.Show();

    public void ShowLabels(LabelsViewModel labels) => new LabelsWindow(labels) { Owner = owner }.Show();

    public void ShowCutting(CuttingViewModel cutting) => new CuttingWindow(cutting) { Owner = owner }.Show();

    public void ShowModels(FittingModelsViewModel models) => new FittingModelsWindow(models) { Owner = owner }.Show();

    private RoomWindow? _room;

    public void ShowRoom(MainViewModel viewModel)
    {
        if (_room is { IsLoaded: true })
        {
            _room.Activate();
            return;
        }

        _room = new RoomWindow(viewModel) { Owner = owner };
        _room.Show();
    }

    public void ShowError(string message) =>
        MessageBox.Show(owner, message, Text.Get("AppTitle"), MessageBoxButton.OK, MessageBoxImage.Error);

    private MessageBoxResult Ask(string message, MessageBoxImage image) =>
        MessageBox.Show(owner, message, Text.Get("AppTitle"), MessageBoxButton.YesNoCancel, image);
}
