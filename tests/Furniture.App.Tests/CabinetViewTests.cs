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

    private static void InWindow(CabinetView view, Action test)
    {
        var window = new Window
        {
            Content = view, Left = -5000, Top = -5000, Width = 900, Height = 600,
            ShowInTaskbar = false, ShowActivated = false, WindowStartupLocation = WindowStartupLocation.Manual,
        };
        window.Show();
        Wait(800);
        try
        {
            test();
        }
        finally
        {
            window.Close();
        }
    }

    [Theory]
    [InlineData(ViewKind.Perspective, false)]
    [InlineData(ViewKind.Perspective, true)]
    [InlineData(ViewKind.Front, true)]
    [InlineData(ViewKind.Top, false)]
    public void An_isolated_part_is_in_the_middle_and_the_camera_turns_around_it(ViewKind kind, bool dimensions) => Ui.Run(vm =>
    {
        vm.ShowDimensions = dimensions;
        var view = new CabinetView { Parts = vm.Parts, Dimensions = vm.Dimensions };
        InWindow(view, () =>
        {
            view.Kind = kind;
            foreach (var part in vm.Parts)
            {
                view.HiddenParts = vm.Parts.Select(p => p.Id).Where(id => id != part.Id).ToHashSet();
                view.IsIsolated = true;
                view.ZoomToFit();
                var camera = (ProjectionCamera)view.Viewport.Camera!;
                var (a, b) = (ViewProjection.ToPoint(part.Bounds.Min), ViewProjection.ToPoint(part.Bounds.Max));
                var center = a + (b - a) / 2;
                Assert.True((camera.Position + camera.LookDirection - center).Length < 0.01, part.Slot.ToString());

                var middle = view.CreateProjection()!.Project(center)!.Value;
                Assert.True((middle - new Point(view.Viewport.ActualWidth / 2, view.Viewport.ActualHeight / 2)).Length < 1);
            }

            if (kind != ViewKind.Perspective) return;

            // A real rotation by the 3D library keeps the part in the middle.
            var turned = (ProjectionCamera)view.Viewport.Camera!;
            var (before, target) = (turned.LookDirection, turned.Position + turned.LookDirection);
            view.Viewport.AddRotateForce(40, 15);
            Wait(600);
            Assert.True((turned.LookDirection - before).Length > 1, "the camera did not turn");
            Assert.True((turned.Position + turned.LookDirection - target).Length < 0.01, "the pivot moved");
        });
    });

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
