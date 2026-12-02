using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using Furniture.App.ViewModels;

namespace Furniture.App.Views;

/// <summary>Shows the labels, prints them, and saves them as PDF.</summary>
public partial class LabelsWindow : Window
{
    private readonly LabelsViewModel _viewModel;

    public LabelsWindow(LabelsViewModel viewModel)
    {
        DataContext = _viewModel = viewModel;
        InitializeComponent();
        ShowPages();
        viewModel.PropertyChanged += OnChanged;
        Viewer.CommandBindings.Add(new CommandBinding(ApplicationCommands.Print, (_, _) => Print()));
    }

    private void OnChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(LabelsViewModel.Pages)) ShowPages();
    }

    private void ShowPages() => Viewer.Document = DrawingPageElement.Document(_viewModel.Pages);

    private void OnPrint(object sender, RoutedEventArgs e) => Print();

    private void Print() => DrawingPageElement.Print(_viewModel.Pages, _viewModel.Title);
}
