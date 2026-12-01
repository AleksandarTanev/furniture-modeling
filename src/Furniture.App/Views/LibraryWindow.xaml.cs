using System.Windows;
using Furniture.App.Resources;
using Furniture.App.ViewModels;
using Furniture.Core.Cabinets;
using Furniture.Storage;
using Microsoft.Win32;

namespace Furniture.App.Views;

public partial class LibraryWindow : Window
{
    private readonly LibraryViewModel _viewModel;

    public LibraryWindow(WorkshopStandards library)
    {
        DataContext = _viewModel = new LibraryViewModel(library);
        InitializeComponent();
    }

    /// <summary>The edited library, or null if it was cancelled.</summary>
    public WorkshopStandards? Result { get; private set; }

    private static string Filter =>
        $"{Text.Get("LibraryFileType")} (*{LibraryFile.Extension})|*{LibraryFile.Extension}";

    private void OnSave(object sender, RoutedEventArgs e)
    {
        Result = _viewModel.GetResult();
        if (Result is not null) DialogResult = true;
    }

    private void OnImport(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Filter = Filter, DefaultExt = LibraryFile.Extension };
        if (dialog.ShowDialog(this) == true) _viewModel.Import(dialog.FileName);
    }

    private void OnExport(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog { Filter = Filter, DefaultExt = LibraryFile.Extension, FileName = "library" };
        if (dialog.ShowDialog(this) == true) _viewModel.Export(dialog.FileName);
    }
}
