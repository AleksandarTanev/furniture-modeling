using System.Windows;
using System.Windows.Threading;
using Furniture.App.Views;
using Furniture.Core.Parts;
using Furniture.Rendering;
using HelixToolkit.Wpf.SharpDX;
using Xunit;

namespace Furniture.App.Tests;

/// <summary>Compares with what the 3D library really draws. Needs a graphics card, or the Windows software renderer.</summary>
public class CabinetViewTests
{
    private static void Wait(int milliseconds)
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(milliseconds) };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            frame.Continue = false;
        };
        timer.Start();
        Dispatcher.PushFrame(frame);
    }

    [Fact]
    public void Every_point_is_where_the_3D_library_draws_it() => Ui.Run(vm =>
    {
        vm.ShowDimensions = true;
        var view = new CabinetView { Parts = vm.Parts, Dimensions = vm.Dimensions };
        var window = new Window
        {
            Content = view, Left = -5000, Top = -5000, Width = 900, Height = 600,
            ShowInTaskbar = false, ShowActivated = false, WindowStartupLocation = WindowStartupLocation.Manual,
        };
        window.Show();
        Wait(1000);
        try
        {
            foreach (var kind in Enum.GetValues<ViewKind>().Append(ViewKind.Perspective))
            {
                view.Kind = kind;
                Wait(300);
                var projection = view.CreateProjection()!;
                foreach (var point in vm.Parts.SelectMany(Measurement.SnapPoints).Select(ViewProjection.ToPoint))
                {
                    var drawn = view.Viewport.Project(point);
                    var calculated = projection.Project(point)!.Value;
                    Assert.True((new Point(drawn.X, drawn.Y) - calculated).Length < 1.5, $"{kind}: {drawn} {calculated}");
                }
            }
        }
        finally
        {
            window.Close();
        }
    });
}
