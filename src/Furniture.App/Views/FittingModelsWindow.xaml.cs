using System.Windows;
using Furniture.App.Resources;
using Furniture.App.ViewModels;
using Microsoft.Win32;

namespace Furniture.App.Views;

/// <summary>The models of fittings. Stays open beside the cabinet, so that Apply shows the result at once.</summary>
public partial class FittingModelsWindow : Window
{
    private readonly FittingModelsViewModel _viewModel;

    public FittingModelsWindow(FittingModelsViewModel viewModel)
    {
        DataContext = _viewModel = viewModel;
        InitializeComponent();
    }

    private void OnLoad(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not FittingModelRow row) return;
        var dialog = new OpenFileDialog { Filter = $"{Text.Get("ModelsFileType")} (*.stl;*.obj)|*.stl;*.obj" };
        if (dialog.ShowDialog(this) == true) _viewModel.Load(row, dialog.FileName);
    }

    private void OnClose(object sender, RoutedEventArgs e) => Close();
}
