using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using System.Windows.Shapes;
using Furniture.App.ViewModels;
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

    public static readonly DependencyProperty HiddenPartsProperty = DependencyProperty.Register(
        nameof(HiddenParts), typeof(IReadOnlySet<PartId>), typeof(CabinetView),
        new PropertyMetadata(null, (d, _) => ((CabinetView)d).Rebuild()));

    /// <summary>Only one part is shown. The dimensions of the body are then neither drawn nor fitted.</summary>
    public static readonly DependencyProperty IsIsolatedProperty = DependencyProperty.Register(
        nameof(IsIsolated), typeof(bool), typeof(CabinetView),
        new PropertyMetadata(false, (d, _) => ((CabinetView)d).DrawOverlay()));

    public static readonly DependencyProperty IsTransparentProperty = DependencyProperty.Register(
        nameof(IsTransparent), typeof(bool), typeof(CabinetView),
        new PropertyMetadata(false, (d, _) => ((CabinetView)d).Rebuild()));

    public static readonly DependencyProperty KindProperty = DependencyProperty.Register(
        nameof(Kind), typeof(ViewKind), typeof(CabinetView),
        new PropertyMetadata(ViewKind.Perspective, (d, _) => ((CabinetView)d).ShowKind()));

    public static readonly DependencyProperty DimensionsProperty = DependencyProperty.Register(
        nameof(Dimensions), typeof(IReadOnlyList<DimensionLine>), typeof(CabinetView),
        new PropertyMetadata(null, (d, _) => ((CabinetView)d).DrawOverlay()));

    public static readonly DependencyProperty IsMeasuringProperty = DependencyProperty.Register(
        nameof(IsMeasuring), typeof(bool), typeof(CabinetView),
        new PropertyMetadata(false, (d, _) => ((CabinetView)d).ShowMeasuring()));

    public static readonly DependencyProperty MeasuredPointsProperty = DependencyProperty.Register(
        nameof(MeasuredPoints), typeof(IReadOnlyList<Point3>), typeof(CabinetView),
        new PropertyMetadata(null, (d, _) => ((CabinetView)d).DrawOverlay()));

    public static readonly DependencyProperty SelectedPartProperty = DependencyProperty.Register(
        nameof(SelectedPart), typeof(PartId?), typeof(CabinetView),
        new PropertyMetadata(null, (d, _) => ((CabinetView)d).ShowSelection()));

    /// <summary>A mouse movement up to this many pixels is still a click.</summary>
    private const double ClickTolerance = 4;

    /// <summary>A point this many pixels from the mouse is found when measuring.</summary>
    private const double SnapRadius = 14;

    private readonly DefaultEffectsManager _effects = new();
    private readonly PhongMaterial _board = CreateMaterial(0.80f, 0.66f, 0.48f);
    private readonly PhongMaterial _door = CreateMaterial(0.88f, 0.86f, 0.82f);
    private readonly PhongMaterial _back = CreateMaterial(0.62f, 0.55f, 0.46f);

    private readonly PhongMaterial _clearBoard = CreateMaterial(0.80f, 0.66f, 0.48f, 0.3f);
    private readonly PhongMaterial _clearDoor = CreateMaterial(0.88f, 0.86f, 0.82f, 0.25f);
    private readonly PhongMaterial _clearBack = CreateMaterial(0.62f, 0.55f, 0.46f, 0.3f);
    private readonly PhongMaterial _hole = CreateMaterial(0.12f, 0.10f, 0.08f);
    private readonly PhongMaterial _selected = CreateMaterial(0.25f, 0.55f, 0.90f);
    private readonly Dictionary<MeshGeometryModel3D, Part> _models = [];
    private Point? _pressed;
    private Point3? _snapPoint;
    private bool _isMoving;

    public CabinetView()
    {
        InitializeComponent();
        Viewport.EffectsManager = _effects;
        Dispatcher.ShutdownStarted += (_, _) => _effects.Dispose();
        Rebuild();
        Loaded += (_, _) => ShowKind();
        SizeChanged += (_, _) => DrawOverlay();
        Viewport.MouseMove += (_, e) => ShowSnapPoint(e.GetPosition(Viewport));
        Viewport.MouseLeave += (_, _) => ShowSnapPoint(null);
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

    /// <summary>Raised while measuring, with the point that was clicked, or null when there is none.</summary>
    public event Action<Point3?>? PointClicked;

    public IReadOnlySet<PartId>? HiddenParts
    {
        get => (IReadOnlySet<PartId>?)GetValue(HiddenPartsProperty);
        set => SetValue(HiddenPartsProperty, value);
    }

    public bool IsIsolated
    {
        get => (bool)GetValue(IsIsolatedProperty);
        set => SetValue(IsIsolatedProperty, value);
    }

    public bool IsTransparent
    {
        get => (bool)GetValue(IsTransparentProperty);
        set => SetValue(IsTransparentProperty, value);
    }

    public ViewKind Kind
    {
        get => (ViewKind)GetValue(KindProperty);
        set => SetValue(KindProperty, value);
    }

    public IReadOnlyList<DimensionLine>? Dimensions
    {
        get => (IReadOnlyList<DimensionLine>?)GetValue(DimensionsProperty);
        set => SetValue(DimensionsProperty, value);
    }

    public bool IsMeasuring
    {
        get => (bool)GetValue(IsMeasuringProperty);
        set => SetValue(IsMeasuringProperty, value);
    }

    public IReadOnlyList<Point3>? MeasuredPoints
    {
        get => (IReadOnlyList<Point3>?)GetValue(MeasuredPointsProperty);
        set => SetValue(MeasuredPointsProperty, value);
    }

    private IReadOnlyList<Part> ShownParts =>
        (Parts ?? []).Where(p => HiddenParts?.Contains(p.Id) != true).ToList();

    private bool CanShow => Viewport.ActualWidth > 0 && Viewport.ActualHeight > 0;

    /// <summary>Fits the visible parts and dimensions in the view, keeping the viewing direction.</summary>
    /// <remarks>Viewport3DX.ZoomExtents (3.1.2) moved the cabinet out of view, so the fit is calculated here.</remarks>
    public void ZoomToFit()
    {
        if (Viewport.Camera is HelixToolkit.Wpf.SharpDX.ProjectionCamera camera) Fit(camera.LookDirection, camera.UpDirection);
    }

    private void ShowKind()
    {
        var (look, up) = ViewCamera.DirectionOf(Kind);
        HelixToolkit.Wpf.SharpDX.Camera camera = Kind == ViewKind.Perspective
            ? new HelixToolkit.Wpf.SharpDX.PerspectiveCamera
            {
                FieldOfView = ViewCamera.FieldOfView, NearPlaneDistance = 10, FarPlaneDistance = 100000,
            }
            : new HelixToolkit.Wpf.SharpDX.OrthographicCamera { NearPlaneDistance = 1, FarPlaneDistance = 100000 };
        camera.Changed += (_, _) => DrawOverlay();
        Viewport.Camera = camera;
        Viewport.IsRotationEnabled = Kind == ViewKind.Perspective; // A front view must stay a front view.
        Fit(look, up);
    }

    private void Fit(Vector3D look, Vector3D up)
    {
        if (!CanShow) return;

        var points = ShownParts.SelectMany(Measurement.SnapPoints)
            .Concat((IsIsolated ? [] : Dimensions ?? []).SelectMany(d => new[] { d.From, d.To }))
            .Select(ViewProjection.ToPoint).ToList();
        if (points.Count == 0) return;

        var fit = ViewCamera.Fit(
            points, look, up, Kind != ViewKind.Perspective, new Size(Viewport.ActualWidth, Viewport.ActualHeight));
        if (Viewport.Camera is not HelixToolkit.Wpf.SharpDX.ProjectionCamera camera) return;

        // A single part stays the point that the camera turns around, also after the view was moved. Inertia is off in
        // this view: a coasting camera would continue around the point it turned around before, whatever is set here.
        Viewport.FixedRotationPoint = fit.Position + fit.Look;
        Viewport.FixedRotationPointEnabled = IsIsolated;

        // Between these lines the camera can look along its own up axis, which has no picture.
        _isMoving = true;
        camera.Position = fit.Position;
        camera.LookDirection = fit.Look;
        camera.UpDirection = fit.Up;
        if (camera is HelixToolkit.Wpf.SharpDX.OrthographicCamera parallel) parallel.Width = fit.Scale;
        _isMoving = false;
        DrawOverlay();
    }

    internal ViewProjection? CreateProjection()
    {
        if (!CanShow || Viewport.Camera is not HelixToolkit.Wpf.SharpDX.ProjectionCamera camera) return null;

        var scale = camera switch
        {
            HelixToolkit.Wpf.SharpDX.PerspectiveCamera p => p.FieldOfView,
            HelixToolkit.Wpf.SharpDX.OrthographicCamera o => o.Width,
            _ => 1,
        };
        return new ViewProjection(
            new ViewCamera(camera.Position, camera.LookDirection, camera.UpDirection,
                camera is HelixToolkit.Wpf.SharpDX.OrthographicCamera, scale),
            new Size(Viewport.ActualWidth, Viewport.ActualHeight));
    }

    private void ShowMeasuring()
    {
        Viewport.Cursor = IsMeasuring ? Cursors.Cross : null;
        _snapPoint = null;
        DrawOverlay();
    }

    internal void ShowSnapPoint(Point? mouse)
    {
        var point = IsMeasuring && mouse is { } m
            ? CreateProjection()?.FindSnapPoint(ShownParts, m, SnapRadius, IsTransparent) : null;
        if (point == _snapPoint) return;

        _snapPoint = point;
        DrawOverlay();
    }

    /// <summary>Draws dimensions and the measurement over the 3D view, where the camera shows them now.</summary>
    private void DrawOverlay()
    {
        if (_isMoving) return;

        Overlay.Children.Clear();
        if (CreateProjection() is not { } projection) return;

        foreach (var line in IsIsolated ? [] : Dimensions ?? [])
            DrawLine(projection, line.From, line.To, line.Text, Brushes.DimGray);

        var measured = MeasuredPoints ?? [];
        if (measured.Count == 2) DrawLine(projection, measured[0], measured[1], null, Brushes.Crimson);
        foreach (var point in measured) DrawPoint(projection, point, Brushes.Crimson);
        if (_snapPoint is { } snap) DrawPoint(projection, snap, Brushes.DodgerBlue);
    }

    private void DrawLine(ViewProjection projection, Point3 from, Point3 to, string? text, Brush brush)
    {
        if (projection.Project(ViewProjection.ToPoint(from)) is not { } a
            || projection.Project(ViewProjection.ToPoint(to)) is not { } b)
            return;

        // Seen end on, as the depth in a front view.
        var length = (b - a).Length;
        if (length < 2) return;

        Overlay.Children.Add(new Line { X1 = a.X, Y1 = a.Y, X2 = b.X, Y2 = b.Y, Stroke = brush, StrokeThickness = 1.5 });
        if (text is null) return;

        var across = new Vector(-(b - a).Y, (b - a).X) / length * 5;
        foreach (var end in new[] { a, b })
            Overlay.Children.Add(new Line
            {
                X1 = end.X - across.X, Y1 = end.Y - across.Y, X2 = end.X + across.X, Y2 = end.Y + across.Y,
                Stroke = brush, StrokeThickness = 1.5,
            });

        var label = new TextBlock
        {
            Text = text, FontSize = 13, FontWeight = FontWeights.SemiBold, Padding = new Thickness(4, 0, 4, 1),
            Background = new SolidColorBrush(Color.FromRgb(0xF2, 0xF2, 0xF0)),
        };
        label.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        Canvas.SetLeft(label, (a.X + b.X - label.DesiredSize.Width) / 2);
        Canvas.SetTop(label, (a.Y + b.Y - label.DesiredSize.Height) / 2);
        Overlay.Children.Add(label);
    }

    private void DrawPoint(ViewProjection projection, Point3 point, Brush brush)
    {
        if (projection.Project(ViewProjection.ToPoint(point)) is not { } p) return;

        var mark = new Ellipse { Width = 11, Height = 11, Stroke = brush, StrokeThickness = 2.5 };
        Canvas.SetLeft(mark, p.X - 5.5);
        Canvas.SetTop(mark, p.Y - 5.5);
        Overlay.Children.Add(mark);
    }

    private void OnMouseUp(object sender, MouseButtonEventArgs e)
    {
        var position = e.GetPosition(Viewport);
        if (_pressed is not { } pressed || (position - pressed).Length > ClickTolerance) return;

        _pressed = null;
        Click(position);
    }

    /// <summary>A click at a position of the viewport.</summary>
    internal void Click(Point position)
    {
        if (IsMeasuring)
        {
            PointClicked?.Invoke(CreateProjection()?.FindSnapPoint(ShownParts, position, SnapRadius, IsTransparent));
            return;
        }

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
        foreach (var (model, part) in _models)
        {
            model.Material = MaterialFor(part);
            model.IsTransparent = IsTransparent && part.Id != SelectedPart;
        }
    }

    private void Rebuild()
    {
        _models.Clear();
        foreach (var model in PartsGroup.Children.ToList())
        {
            PartsGroup.Children.Remove(model);
            model.Dispose();
        }

        foreach (var part in ShownParts)
        {
            var model = new MeshGeometryModel3D
            {
                Geometry = PartMeshFactory.CreateMesh(part),
                Material = MaterialFor(part),
                // Keeps the outline from flickering against the faces.
                DepthBias = 100,
                SlopeScaledDepthBias = 1,
                IsTransparent = IsTransparent && part.Id != SelectedPart,
            };
            _models.Add(model, part);
            PartsGroup.Children.Add(model);
        }

        // One object for all holes and one for all edges. Thousands of separate ones would be slow.
        if (PartMeshFactory.CreateHoles(ShownParts) is { } holes)
            PartsGroup.Children.Add(new MeshGeometryModel3D { Geometry = holes, Material = _hole, IsHitTestVisible = false });
        PartsGroup.Children.Add(new LineGeometryModel3D
        {
            Geometry = PartMeshFactory.CreateOutlines(ShownParts),
            Color = Color.FromRgb(60, 50, 40),
            Thickness = 1,
            IsHitTestVisible = false,
        });
    }

    private PhongMaterial MaterialFor(Part part)
    {
        if (part.Id == SelectedPart) return _selected;

        var (solid, clear) = part.Kind switch
        {
            PartKind.Door => (_door, _clearDoor),
            PartKind.Back => (_back, _clearBack),
            _ => (_board, _clearBoard),
        };
        return IsTransparent ? clear : solid;
    }

    private static PhongMaterial CreateMaterial(float r, float g, float b, float opacity = 1f) => new()
    {
        AmbientColor = new HelixToolkit.Maths.Color4(r, g, b, 1f),
        DiffuseColor = new HelixToolkit.Maths.Color4(r, g, b, opacity),
        SpecularColor = new HelixToolkit.Maths.Color4(0.05f, 0.05f, 0.05f, 1f),
    };
}
