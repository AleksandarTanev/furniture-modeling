using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using Furniture.Core.Rooms;
using Furniture.Rendering;
using HelixToolkit.SharpDX;
using HelixToolkit.Wpf.SharpDX;

namespace Furniture.App.Views;

/// <summary>
/// The room in 3D: floor, walls with their doors and windows, and obstacles, without a ceiling so that it can be seen
/// from above. Turns like the cabinet.
/// </summary>
public partial class RoomView3D : UserControl
{
    public static readonly DependencyProperty RoomProperty = DependencyProperty.Register(
        nameof(Room), typeof(Room), typeof(RoomView3D), new PropertyMetadata(null, (d, e) => ((RoomView3D)d).Rebuild(e.OldValue is null)));

    private readonly DefaultEffectsManager _effects = new();
    private readonly PhongMaterial _obstacle = CreateMaterial(Color.FromRgb(230, 140, 40));

    public RoomView3D()
    {
        InitializeComponent();
        Viewport.EffectsManager = _effects;
        Dispatcher.ShutdownStarted += (_, _) => _effects.Dispose();
        Loaded += (_, _) => Fit();
    }

    public Room? Room
    {
        get => (Room?)GetValue(RoomProperty);
        set => SetValue(RoomProperty, value);
    }

    internal GroupModel3D Group => RoomGroup;

    private void Rebuild(bool fit)
    {
        foreach (var model in RoomGroup.Children.ToList())
        {
            RoomGroup.Children.Remove(model);
            model.Dispose();
        }

        if (Room is not { } room || RoomValidator.Validate(room) is not null) return;
        var g = RoomGeometry.Of(room);
        RoomGroup.Children.Add(Mesh(RoomMeshFactory.CreateFloor(g), CreateMaterial(Parse(room.Colors.Floor))));
        if (RoomMeshFactory.CreateBlocks(g.WallBlocks(room)) is { } walls) RoomGroup.Children.Add(Mesh(walls, CreateMaterial(Parse(room.Colors.Walls))));
        if (RoomMeshFactory.CreateBlocks(room.Obstacles.Select(g.BlockOf)) is { } obstacles) RoomGroup.Children.Add(Mesh(obstacles, _obstacle));
        if (fit) Fit();
    }

    /// <summary>Shows the whole room, seen from the front left and above.</summary>
    public void Fit()
    {
        if (Room is not { } room || RoomValidator.Validate(room) is not null || ActualWidth < 1 || ActualHeight < 1) return;
        var g = RoomGeometry.Of(room);
        var points = g.Walls.SelectMany(w => new[] { w.OuterStart, w.Start })
            .SelectMany(p => new[] { new Point3D((double)p.X, (double)p.Y, 0), new Point3D((double)p.X, (double)p.Y, (double)room.Height) })
            .ToList();
        var fit = ViewCamera.Fit(points, new Vector3D(1, 1.4, -1.2), new Vector3D(0, 0, 1), false, new Size(ActualWidth, ActualHeight));
        if (Viewport.Camera is not HelixToolkit.Wpf.SharpDX.ProjectionCamera camera) return;
        camera.Position = fit.Position;
        camera.LookDirection = fit.Look;
        camera.UpDirection = fit.Up;
    }

    private static Color Parse(string hex) => (Color)ColorConverter.ConvertFromString(hex);

    private static MeshGeometryModel3D Mesh(HelixToolkit.SharpDX.MeshGeometry3D geometry, PhongMaterial material) =>
        new() { Geometry = geometry, Material = material, CullMode = SharpDX.Direct3D11.CullMode.None };

    private static PhongMaterial CreateMaterial(Color c) => new()
    {
        AmbientColor = new HelixToolkit.Maths.Color4(c.R / 400f, c.G / 400f, c.B / 400f, 1f),
        DiffuseColor = new HelixToolkit.Maths.Color4(c.R / 300f, c.G / 300f, c.B / 300f, 1f),
        SpecularColor = new HelixToolkit.Maths.Color4(0.03f, 0.03f, 0.03f, 1f),
    };
}
