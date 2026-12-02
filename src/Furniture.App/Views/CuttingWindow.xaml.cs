using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using Furniture.App.ViewModels;

namespace Furniture.App.Views;

/// <summary>Shows the cutting plan, prints it, and saves it as PDF.</summary>
public partial class CuttingWindow : Window
{
    private readonly CuttingViewModel _viewModel;

    public CuttingWindow(CuttingViewModel viewModel)
    {
        DataContext = _viewModel = viewModel;
        InitializeComponent();
        ShowPages();
        viewModel.PropertyChanged += OnChanged;
        Viewer.CommandBindings.Add(new CommandBinding(ApplicationCommands.Print, (_, _) => Print()));
    }

    private void OnChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(CuttingViewModel.Pages)) ShowPages();
    }

    private void ShowPages() => Viewer.Document = DrawingPageElement.Document(_viewModel.Pages);

    private void OnPrint(object sender, RoutedEventArgs e) => Print();

    private void Print() => DrawingPageElement.Print(_viewModel.Pages, _viewModel.Title);
}
