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
    internal static void Wait(int milliseconds)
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

    internal static void InWindow(CabinetView view, Action test)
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
    public void Isolating_right_after_a_rotation_centers_the_part() => Ui.Run(vm =>
    {
        var view = new CabinetView { Parts = vm.Parts };
        InWindow(view, () =>
        {
            foreach (var part in vm.Parts)
            {
                view.Viewport.AddRotateForce(60, 5);
                Wait(60);
                view.HiddenParts = vm.Parts.Select(p => p.Id).Where(id => id != part.Id).ToHashSet();
                view.IsIsolated = true;
                view.ZoomToFit();
                Wait(500);
                var camera = (ProjectionCamera)view.Viewport.Camera!;
                var (a, b) = (ViewProjection.ToPoint(part.Bounds.Min), ViewProjection.ToPoint(part.Bounds.Max));
                var off = (camera.Position + camera.LookDirection - (a + (b - a) / 2)).Length;
                Assert.True(off < 0.01, $"{part.Slot}: {off:F2} mm off");
            }
        });
    });

    [Fact]
    public void Showing_all_right_after_a_rotation_centers_the_cabinet() => Ui.Run(vm =>
    {
        var view = new CabinetView { Parts = vm.Parts };
        InWindow(view, () =>
        {
            view.HiddenParts = vm.Parts.Skip(1).Select(p => p.Id).ToHashSet();
            view.IsIsolated = true;
            view.ZoomToFit();
            view.Viewport.AddRotateForce(60, 5);
            Wait(60);
            view.HiddenParts = null;
            view.IsIsolated = false;
            view.ZoomToFit();
            Wait(500);
            var camera = (ProjectionCamera)view.Viewport.Camera!;
            var off = (camera.Position + camera.LookDirection - new System.Windows.Media.Media3D.Point3D(400, 272.5, 360)).Length;
            Assert.True(off < 0.01, $"{off:F2} mm off");
        });
    });

    [Theory]
    [InlineData(ViewKind.Front)]
    [InlineData(ViewKind.Top)]
    public void A_flat_view_is_flat_right_after_a_rotation(ViewKind kind) => Ui.Run(vm =>
    {
        var view = new CabinetView { Parts = vm.Parts };
        InWindow(view, () =>
        {
            view.Viewport.AddRotateForce(60, 5);
            Wait(60);
            view.Kind = kind;
            Wait(500);
            var look = ((ProjectionCamera)view.Viewport.Camera!).LookDirection;
            look.Normalize();
            Assert.True((look - ViewCamera.DirectionOf(kind).Look).Length < 0.0001, $"{look}");
        });
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void After_moving_the_view_an_isolated_part_is_still_the_pivot(bool isolated) => Ui.Run(vm =>
    {
        var view = new CabinetView { Parts = vm.Parts };
        InWindow(view, () =>
        {
            var part = vm.Parts.First(p => p.Kind == PartKind.Shelf);
            view.HiddenParts = vm.Parts.Select(p => p.Id).Where(id => id != part.Id).ToHashSet();
            view.IsIsolated = isolated;
            view.ZoomToFit();
            var camera = (ProjectionCamera)view.Viewport.Camera!;
            var center = camera.Position + camera.LookDirection;
            camera.Position += new System.Windows.Media.Media3D.Vector3D(150, 0, 80); // what moving the view does
            var distance = (camera.Position - center).Length;
            view.Viewport.AddRotateForce(40, 10);
            Wait(300);
            Assert.Equal(isolated, Math.Abs((camera.Position - center).Length - distance) < 0.1);
        });
    });

    [Fact]
    public void The_dimensions_of_the_cabinet_are_not_drawn_around_a_single_part() => Ui.Run(vm =>
    {
        vm.ShowDimensions = true;
        var view = new CabinetView { Parts = vm.Parts, Dimensions = vm.Dimensions };
        InWindow(view, () =>
        {
            Assert.NotEmpty(view.Overlay.Children);
            view.IsIsolated = true;
            Assert.Empty(view.Overlay.Children);
            view.IsIsolated = false;
            Assert.NotEmpty(view.Overlay.Children);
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
