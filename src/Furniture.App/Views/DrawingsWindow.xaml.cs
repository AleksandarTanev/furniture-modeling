using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using Furniture.App.ViewModels;

namespace Furniture.App.Views;

/// <summary>Shows the part drawings, prints them, and saves them as PDF.</summary>
public partial class DrawingsWindow : Window
{
    private readonly DrawingsViewModel _viewModel;

    public DrawingsWindow(DrawingsViewModel viewModel)
    {
        DataContext = _viewModel = viewModel;
        InitializeComponent();
        ShowPages();
        viewModel.PropertyChanged += OnChanged;

        // The print button of the viewer prints with the right paper too.
        Viewer.CommandBindings.Add(new CommandBinding(ApplicationCommands.Print, (_, _) => Print()));
    }

    private void OnChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(DrawingsViewModel.Pages)) ShowPages();
    }

    private void ShowPages() => Viewer.Document = DrawingPageElement.Document(_viewModel.Pages);

    private void OnPrint(object sender, RoutedEventArgs e) => Print();

    private void Print() => DrawingPageElement.Print(_viewModel.Pages, _viewModel.Title);
}
