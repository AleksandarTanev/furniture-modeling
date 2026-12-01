using System.Windows;
using Furniture.Core.Cabinets;

namespace Furniture.App;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        View.Parts = CabinetBuilder.Build(new CabinetParameters(800m, 720m, 560m), WorkshopStandards.Default);
    }
}
