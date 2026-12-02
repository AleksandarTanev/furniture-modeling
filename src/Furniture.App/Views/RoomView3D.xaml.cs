using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using Furniture.App.ViewModels;
using Furniture.Core.Parts;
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

    public static readonly DependencyProperty PiecesProperty = DependencyProperty.Register(
        nameof(Pieces), typeof(IReadOnlyList<RoomPiece>), typeof(RoomView3D), new PropertyMetadata(null, (d, _) => ((RoomView3D)d).Rebuild(false)));

    private readonly DefaultEffectsManager _effects = new();
    private readonly PhongMaterial _board = CreateMaterial(Color.FromRgb(205, 168, 122));
    private readonly PhongMaterial _front = CreateMaterial(Color.FromRgb(225, 220, 210));
    private readonly PhongMaterial _back = CreateMaterial(Color.FromRgb(158, 140, 117));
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

    /// <summary>The pieces of furniture, drawn with all their parts.</summary>
    public IReadOnlyList<RoomPiece>? Pieces
    {
        get => (IReadOnlyList<RoomPiece>?)GetValue(PiecesProperty);
        set => SetValue(PiecesProperty, value);
    }

    internal GroupModel3D Group => RoomGroup;

    /// <summary>Turns the cabinet about its own vertical axis and moves it to where it stands, as PlacedInstance.ToRoom does.</summary>
    private static MatrixTransform3D TransformOf(PlacedInstance placed)
    {
        var (cos, sin) = InstanceGeometry.CosSin(placed.Angle);
        return new MatrixTransform3D(new Matrix3D(
            (double)cos, (double)sin, 0, 0,
            -(double)sin, (double)cos, 0, 0,
            0, 0, 1, 0,
            (double)placed.Origin.X, (double)placed.Origin.Y, (double)placed.Origin.Z, 1));
    }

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
        foreach (var piece in Pieces ?? [])
        {
            var transform = TransformOf(piece.Placed);
            foreach (var part in piece.Parts)
            {
                var material = part.Kind switch
                {
                    PartKind.Door or PartKind.DrawerFront => _front,
                    PartKind.Back => _back,
                    _ => _board,
                };
                var model = Mesh(PartMeshFactory.CreateMesh(part), material);
                model.Transform = transform;
                RoomGroup.Children.Add(model);
            }
        }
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
