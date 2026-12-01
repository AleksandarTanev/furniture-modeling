using System.Windows;

namespace Furniture.App;

public partial class MainWindow : Window
{
    public MainWindow() => InitializeComponent();

    private void OnZoomToFit(object sender, RoutedEventArgs e) => View.ZoomToFit();
}
