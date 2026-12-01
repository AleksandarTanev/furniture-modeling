using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;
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

    public static readonly DependencyProperty SelectedPartProperty = DependencyProperty.Register(
        nameof(SelectedPart), typeof(PartId?), typeof(CabinetView),
        new PropertyMetadata(null, (d, _) => ((CabinetView)d).ShowSelection()));

    /// <summary>A mouse movement up to this many pixels is still a click.</summary>
    private const double ClickTolerance = 4;

    private readonly DefaultEffectsManager _effects = new();
    private readonly PhongMaterial _board = CreateMaterial(0.80f, 0.66f, 0.48f);
    private readonly PhongMaterial _door = CreateMaterial(0.88f, 0.86f, 0.82f);
    private readonly PhongMaterial _back = CreateMaterial(0.62f, 0.55f, 0.46f);

    private readonly PhongMaterial _selected = CreateMaterial(0.25f, 0.55f, 0.90f);
    private readonly Dictionary<MeshGeometryModel3D, Part> _models = [];
    private Point? _pressed;

    public CabinetView()
    {
        InitializeComponent();
        Viewport.EffectsManager = _effects;
        Dispatcher.ShutdownStarted += (_, _) => _effects.Dispose();
        Rebuild();
        Loaded += (_, _) => ZoomToFit();
        Viewport.PreviewMouseLeftButtonDown += (_, e) => _pressed = e.GetPosition(Viewport);
        Viewport.PreviewMouseLeftButtonUp += OnMouseUp;
    }

    public IReadOnlyList<Part>? Parts
    {
        get => (IReadOnlyList<Part>?)GetValue(PartsProperty);
        set => SetValue(PartsProperty, value);
    }

    /// <summary>Raised when a part was clicked, or null when nothing was hit.</summary>
    public event Action<PartId?>? PartClicked;

    public PartId? SelectedPart
    {
        get => (PartId?)GetValue(SelectedPartProperty);
        set => SetValue(SelectedPartProperty, value);
    }

    public bool ShowDoors
    {
        get => (bool)GetValue(ShowDoorsProperty);
        set => SetValue(ShowDoorsProperty, value);
    }

    /// <summary>Fits the visible parts in the view, keeping the viewing direction.</summary>
    /// <remarks>Viewport3DX.ZoomExtents (3.1.2) moved the cabinet out of view, so the fit is calculated here.</remarks>
    public void ZoomToFit()
    {
        if (Parts is not { Count: > 0 } || Viewport.ActualWidth <= 0 || Viewport.ActualHeight <= 0
            || Viewport.Camera is not HelixToolkit.Wpf.SharpDX.PerspectiveCamera camera)
            return;

        var bounds = Parts.Where(IsShown).Select(p => p.Bounds).ToList();
        if (bounds.Count == 0) return;

        var min = new Point3D((double)bounds.Min(b => b.Min.X), (double)bounds.Min(b => b.Min.Y), (double)bounds.Min(b => b.Min.Z));
        var max = new Point3D((double)bounds.Max(b => b.Max.X), (double)bounds.Max(b => b.Max.Y), (double)bounds.Max(b => b.Max.Z));
        var center = min + (max - min) / 2;
        var radius = (max - min).Length / 2;

        // FieldOfView is horizontal; the smaller of the two angles decides the distance.
        var horizontal = camera.FieldOfView * Math.PI / 180 / 2;
        var vertical = Math.Atan(Math.Tan(horizontal) * Viewport.ActualHeight / Viewport.ActualWidth);
        var distance = radius / Math.Sin(Math.Min(horizontal, vertical));

        var direction = camera.LookDirection;
        direction.Normalize();
        camera.Position = center - direction * distance;
        camera.LookDirection = direction * distance;
        camera.UpDirection = new Vector3D(0, 0, 1);
    }

    private bool IsShown(Part part) => ShowDoors || part.Kind != PartKind.Door;

    private void OnMouseUp(object sender, MouseButtonEventArgs e)
    {
        var position = e.GetPosition(Viewport);
        if (_pressed is not { } pressed || (position - pressed).Length > ClickTolerance) return;

        _pressed = null;
        PartId? hit = null;
        foreach (var result in Viewport.FindHits(position).OrderBy(h => h.Distance))
        {
            if (result.ModelHit is not MeshGeometryModel3D model || !_models.TryGetValue(model, out var part)) continue;
            hit = part.Id;
            break;
        }

        PartClicked?.Invoke(hit);
    }

    private void ShowSelection()
    {
        foreach (var (model, part) in _models) model.Material = MaterialFor(part);
    }

    private void Rebuild()
    {
        _models.Clear();
        foreach (var model in PartsGroup.Children.ToList())
        {
            PartsGroup.Children.Remove(model);
            model.Dispose();
        }

        foreach (var part in Parts ?? [])
        {
            if (!IsShown(part)) continue;

            var model = new MeshGeometryModel3D
            {
                Geometry = PartMeshFactory.CreateMesh(part),
                Material = MaterialFor(part),
                // Keeps the outline from flickering against the faces.
                DepthBias = 100,
                SlopeScaledDepthBias = 1,
            };
            _models.Add(model, part);
            PartsGroup.Children.Add(model);
            PartsGroup.Children.Add(new LineGeometryModel3D
            {
                Geometry = PartMeshFactory.CreateOutline(part),
                Color = Color.FromRgb(60, 50, 40),
                Thickness = 1,
                IsHitTestVisible = false,
            });
        }
    }

    private PhongMaterial MaterialFor(Part part) => part.Kind switch
    {
        _ when part.Id == SelectedPart => _selected,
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
