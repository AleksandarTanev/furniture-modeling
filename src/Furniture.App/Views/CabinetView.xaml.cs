using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Furniture.Core.Parts;
using Furniture.Rendering;
using HelixToolkit.SharpDX;
using HelixToolkit.Wpf.SharpDX;

namespace Furniture.App.Views;

/// <summary>Shows parts in 3D. All use of the 3D library in the app stays in this control.</summary>
public partial class CabinetView : UserControl
{
    public static readonly DependencyProperty PartsProperty = DependencyProperty.Register(
        nameof(Parts), typeof(IReadOnlyList<Part>), typeof(CabinetView),
        new PropertyMetadata(null, (d, _) => ((CabinetView)d).Rebuild()));

    public static readonly DependencyProperty ShowDoorsProperty = DependencyProperty.Register(
        nameof(ShowDoors), typeof(bool), typeof(CabinetView),
        new PropertyMetadata(true, (d, _) => ((CabinetView)d).Rebuild()));

    private readonly DefaultEffectsManager _effects = new();
    private readonly PhongMaterial _board = CreateMaterial(0.80f, 0.66f, 0.48f);
    private readonly PhongMaterial _door = CreateMaterial(0.88f, 0.86f, 0.82f);
    private readonly PhongMaterial _back = CreateMaterial(0.62f, 0.55f, 0.46f);

    public CabinetView()
    {
        InitializeComponent();
        Viewport.EffectsManager = _effects;
        Dispatcher.ShutdownStarted += (_, _) => _effects.Dispose();
        Rebuild();
    }

    public IReadOnlyList<Part>? Parts
    {
        get => (IReadOnlyList<Part>?)GetValue(PartsProperty);
        set => SetValue(PartsProperty, value);
    }

    public bool ShowDoors
    {
        get => (bool)GetValue(ShowDoorsProperty);
        set => SetValue(ShowDoorsProperty, value);
    }

    public void ZoomToFit() => Viewport.ZoomExtents(200);

    private void Rebuild()
    {
        foreach (var model in PartsGroup.Children.ToList())
        {
            PartsGroup.Children.Remove(model);
            model.Dispose();
        }

        foreach (var part in Parts ?? [])
        {
            if (part.Kind == PartKind.Door && !ShowDoors) continue;

            PartsGroup.Children.Add(new MeshGeometryModel3D
            {
                Geometry = PartMeshFactory.CreateMesh(part),
                Material = MaterialFor(part.Kind),
                // Keeps the outline from flickering against the faces.
                DepthBias = 100,
                SlopeScaledDepthBias = 1,
            });
            PartsGroup.Children.Add(new LineGeometryModel3D
            {
                Geometry = PartMeshFactory.CreateOutline(part),
                Color = Color.FromRgb(60, 50, 40),
                Thickness = 1,
            });
        }
    }

    private PhongMaterial MaterialFor(PartKind kind) => kind switch
    {
        PartKind.Door => _door,
        PartKind.Back => _back,
        _ => _board,
    };

    private static PhongMaterial CreateMaterial(float r, float g, float b) => new()
    {
        AmbientColor = new HelixToolkit.Maths.Color4(r, g, b, 1f),
        DiffuseColor = new HelixToolkit.Maths.Color4(r, g, b, 1f),
        SpecularColor = new HelixToolkit.Maths.Color4(0.05f, 0.05f, 0.05f, 1f),
    };
}
