using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using System.Windows.Shapes;
using Furniture.App.ViewModels;
using Furniture.Core.Fittings;
using Furniture.Core.Parts;
using Furniture.Rendering;
using HelixToolkit.SharpDX;
using HelixToolkit.Wpf.SharpDX;
using Axis = Furniture.Core.Parts.Axis;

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
        new PropertyMetadata(false, (d, _) => ((CabinetView)d).ShowIsolated()));

    public static readonly DependencyProperty FittingsProperty = DependencyProperty.Register(
        nameof(Fittings), typeof(IReadOnlyList<FittingShape>), typeof(CabinetView),
        new PropertyMetadata(null, (d, _) => ((CabinetView)d).RebuildFittings()));

    public static readonly DependencyProperty ModelsProperty = DependencyProperty.Register(
        nameof(Models), typeof(IReadOnlyList<FittingModel>), typeof(CabinetView),
        new PropertyMetadata(null, (d, _) => ((CabinetView)d).RebuildFittings()));

    public static readonly DependencyProperty MarksProperty = DependencyProperty.Register(
        nameof(Marks), typeof(ViewMarks), typeof(CabinetView),
        new PropertyMetadata(ViewMarks.Default, (d, _) => ((CabinetView)d).Rebuild()));

    public static readonly DependencyProperty SelectedOperationProperty = DependencyProperty.Register(
        nameof(SelectedOperation), typeof(OperationId?), typeof(CabinetView),
        new PropertyMetadata(null, (d, _) => ((CabinetView)d).ShowHighlight()));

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

    /// <summary>A click this far beside a hole, in millimeters, still selects it.</summary>
    private const decimal HoleTolerance = 1m;

    private readonly DefaultEffectsManager _effects = new();
    private readonly PhongMaterial _board = CreateMaterial(0.80f, 0.66f, 0.48f);
    private readonly PhongMaterial _door = CreateMaterial(0.88f, 0.86f, 0.82f);
    private readonly PhongMaterial _back = CreateMaterial(0.62f, 0.55f, 0.46f);

    private readonly PhongMaterial _clearBoard = CreateMaterial(0.80f, 0.66f, 0.48f, 0.3f);
    private readonly PhongMaterial _clearDoor = CreateMaterial(0.88f, 0.86f, 0.82f, 0.25f);
    private readonly PhongMaterial _clearBack = CreateMaterial(0.62f, 0.55f, 0.46f, 0.3f);
    private readonly Dictionary<HolePurpose, PhongMaterial> _holes =
        Enum.GetValues<HolePurpose>().ToDictionary(p => p, p => CreateMaterial(MarkColors.Of(p)));
    private readonly Dictionary<HardwareKind, PhongMaterial> _fittings =
        Enum.GetValues<HardwareKind>().ToDictionary(k => k, k => CreateMaterial(MarkColors.Of(k)));
    private readonly PhongMaterial _band = CreateMaterial(MarkColors.Band);
    private readonly PhongMaterial _highlight = CreateMaterial(MarkColors.Highlight);
    private readonly PhongMaterial _selected = CreateMaterial(0.25f, 0.55f, 0.90f);
    private readonly Dictionary<MeshGeometryModel3D, Part> _models = [];
    private Point? _pressed;

    /// <summary>The panel being dragged: where it was grabbed, its corner then, and the axis across the drag.</summary>
    private (Point3D Grab, Point3 Origin, Axis Across)? _drag;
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
        Viewport.MouseMove += (_, e) =>
        {
            if (_drag is not null) Drag(e.GetPosition(Viewport));
            else ShowSnapPoint(e.GetPosition(Viewport));
        };
        Viewport.MouseLeave += (_, _) => ShowSnapPoint(null);
        Viewport.PreviewMouseLeftButtonDown += OnMouseDown;
        Viewport.PreviewMouseLeftButtonUp += OnMouseUp;
    }

    public IReadOnlyList<Part>? Parts
    {
        get => (IReadOnlyList<Part>?)GetValue(PartsProperty);
        set => SetValue(PartsProperty, value);
    }

    /// <summary>Raised when the selected free panel is grabbed with the mouse.</summary>
    public event Action<PartId>? PanelDragStarted;

    /// <summary>
    /// Raised while a panel is dragged: where its corner with the smallest coordinates would be, the axes it moves along,
    /// and how far, in millimeters, it may snap.
    /// </summary>
    public event Action<Point3, IReadOnlyList<Axis>, decimal>? PanelDragged;

    public event Action? PanelDragEnded;

    /// <summary>Raised when a part was clicked, or null when nothing was hit.</summary>
    public event Action<PartId?>? PartClicked;

    /// <summary>Raised when a hole or groove was clicked.</summary>
    public event Action<PartId, OperationId>? OperationClicked;

    public IReadOnlyList<FittingShape>? Fittings
    {
        get => (IReadOnlyList<FittingShape>?)GetValue(FittingsProperty);
        set => SetValue(FittingsProperty, value);
    }

    /// <summary>Models of manufacturers, drawn instead of the simple shapes of their kind of fitting.</summary>
    public IReadOnlyList<FittingModel>? Models
    {
        get => (IReadOnlyList<FittingModel>?)GetValue(ModelsProperty);
        set => SetValue(ModelsProperty, value);
    }

    public ViewMarks Marks
    {
        get => (ViewMarks)GetValue(MarksProperty);
        set => SetValue(MarksProperty, value);
    }

    /// <summary>The hole or groove of the selected part that stands out.</summary>
    public OperationId? SelectedOperation
    {
        get => (OperationId?)GetValue(SelectedOperationProperty);
        set => SetValue(SelectedOperationProperty, value);
    }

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

    /// <summary>A fitting is shown as long as one of its parts is. A single part shows its empty holes instead.</summary>
    internal IReadOnlyList<FittingShape> ShownFittings => IsIsolated ? [] : (Fittings ?? [])
        .Where(f => Marks.Shows(f.Kind) && f.Parts.Any(id => HiddenParts?.Contains(id) != true)).ToList();

    /// <summary>The selected hole or groove and its part, if both are shown.</summary>
    internal (Part Part, Operation Operation)? Highlighted =>
        SelectedOperation is { } id && ShownParts.FirstOrDefault(p => p.Id == SelectedPart) is { } part
        && part.AllOperations.FirstOrDefault(o => o.Id == id) is { } operation && Marks.Shows(operation)
            ? (part, operation) : null;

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
            .Concat(ShownFittings.SelectMany(f => f.Cylinders).SelectMany(c => new[] { c.From, c.To }))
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
        // The mark is also seen if the hole itself is behind a part.
        if (Highlighted is { } shown)
            DrawPoint(projection, CenterOf(shown.Part, shown.Operation), new SolidColorBrush(MarkColors.Highlight));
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

    private static Point3 CenterOf(Part part, Operation operation)
    {
        if (operation is Hole hole) return OperationGeometry.Place(part, hole).Start;

        var b = OperationGeometry.Place(part, (Groove)operation);
        return new Point3((b.Min.X + b.Max.X) / 2, (b.Min.Y + b.Max.Y) / 2, (b.Min.Z + b.Max.Z) / 2);
    }

    /// <summary>Pressing on the selected free panel grabs it; anything else may become a click.</summary>
    private void OnMouseDown(object sender, MouseButtonEventArgs e)
    {
        var position = e.GetPosition(Viewport);
        _pressed = position;
        if (!BeginDrag(position)) return;
        Viewport.CaptureMouse();
        e.Handled = true;
    }

    /// <summary>Grabs the selected free panel if it is the nearest part at a position of the viewport.</summary>
    internal bool BeginDrag(Point position)
    {
        if (IsMeasuring || SelectedPart is not { } selected
            || Viewport.Camera is not HelixToolkit.Wpf.SharpDX.ProjectionCamera camera) return false;

        // The nearest part under the mouse must be the selected panel.
        var hit = Viewport.FindHits(position).OrderBy(h => h.Distance)
            .FirstOrDefault(h => h.ModelHit is MeshGeometryModel3D m && _models.ContainsKey(m));
        if (hit?.ModelHit is not MeshGeometryModel3D model || _models[model] is not { Kind: PartKind.Panel } part
            || part.Id != selected)
            return false;

        BeginDrag(part, new Point3D(hit.PointHit.X, hit.PointHit.Y, hit.PointHit.Z));
        return true;
    }

    /// <summary>Grabs a free panel at a point of its surface.</summary>
    internal void BeginDrag(Part part, Point3D grab)
    {
        if (Viewport.Camera is not HelixToolkit.Wpf.SharpDX.ProjectionCamera camera) return;

        // The panel moves in the plane that faces the camera most.
        var look = camera.LookDirection;
        var across = Math.Abs(look.X) >= Math.Max(Math.Abs(look.Y), Math.Abs(look.Z)) ? Axis.X
            : Math.Abs(look.Y) >= Math.Abs(look.Z) ? Axis.Y : Axis.Z;
        _drag = (grab, part.Bounds.Min, across);
        PanelDragStarted?.Invoke(part.Id);
    }

    internal void Drag(Point position)
    {
        if (_drag is not { } drag || CreateProjection() is not { } projection
            || projection.OnPlane(position, drag.Grab, drag.Across) is not { } at)
            return;

        var moved = at - drag.Grab;
        var axes = new[] { Axis.X, Axis.Y, Axis.Z }.Where(a => a != drag.Across).ToList();
        decimal Along(Axis axis, double delta) =>
            OperationGeometry.At(drag.Origin, axis) + (axis == drag.Across ? 0m : (decimal)delta);
        var origin = new Point3(Along(Axis.X, moved.X), Along(Axis.Y, moved.Y), Along(Axis.Z, moved.Z));
        var tolerance = (decimal)(SnapRadius * projection.MillimetersPerPixel(drag.Grab));
        PanelDragged?.Invoke(origin, axes, Math.Round(tolerance, 1));
    }

    internal void EndDrag()
    {
        _drag = null;
        Viewport.ReleaseMouseCapture();
        PanelDragEnded?.Invoke();
    }

    private void OnMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (_drag is not null)
        {
            EndDrag();
            _pressed = null;
            return;
        }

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

        foreach (var result in Viewport.FindHits(position).OrderBy(h => h.Distance))
        {
            if (result.ModelHit is not MeshGeometryModel3D model || !_models.TryGetValue(model, out var part)) continue;

            var p = result.PointHit;
            var point = new Point3((decimal)p.X, (decimal)p.Y, (decimal)p.Z);
            if (OperationGeometry.FindAt(part, point, HoleTolerance, Marks.Shows) is { } operation)
                OperationClicked?.Invoke(part.Id, operation.Id);
            else
                PartClicked?.Invoke(part.Id);
            return;
        }

        PartClicked?.Invoke(null);
    }

    private void ShowSelection()
    {
        foreach (var (model, part) in _models)
        {
            model.Material = MaterialFor(part);
            model.IsTransparent = IsTransparent && part.Id != SelectedPart;
        }

        ShowHighlight();
    }

    private void ShowIsolated()
    {
        RebuildFittings();
        DrawOverlay();
    }

    private void ShowHighlight()
    {
        Clear(HighlightGroup);
        if (Highlighted is { } shown)
            HighlightGroup.Children.Add(Mesh(PartMeshFactory.CreateHighlight(shown.Part, shown.Operation), _highlight));
        DrawOverlay();
    }

    private void RebuildFittings()
    {
        Clear(FittingsGroup);
        foreach (var kind in ShownFittings.GroupBy(f => f.Kind))
        {
            // A model is drawn once for each frame, by the graphics card. A model that cannot be read keeps the simple shape.
            if (Models?.FirstOrDefault(m => m.Kind == kind.Key) is { } model && GeometryOf(model) is { } geometry)
                FittingsGroup.Children.Add(new InstancingMeshGeometryModel3D
                {
                    Geometry = geometry,
                    Material = _fittings[kind.Key],
                    Instances = kind.SelectMany(f => f.Frames).Select(f => ModelMeshes.Placement(model, f)).ToList(),
                    CullMode = SharpDX.Direct3D11.CullMode.None,
                    IsHitTestVisible = false,
                });
            else if (PartMeshFactory.CreateFittings(kind) is { } mesh)
                FittingsGroup.Children.Add(Mesh(mesh, _fittings[kind.Key]));
        }
    }

    /// <summary>Read models, by the hash of their file. Null for a file that cannot be read.</summary>
    private readonly Dictionary<string, HelixToolkit.SharpDX.MeshGeometry3D?> _modelGeometry = [];

    private HelixToolkit.SharpDX.MeshGeometry3D? GeometryOf(FittingModel model)
    {
        if (_modelGeometry.TryGetValue(model.Data.Hash, out var geometry)) return geometry;
        try
        {
            geometry = ModelMeshes.ToGeometry(ModelMeshes.Read(model.Data, model.Format));
        }
        catch (System.IO.InvalidDataException)
        {
            geometry = null;
        }

        return _modelGeometry[model.Data.Hash] = geometry;
    }

    private static MeshGeometryModel3D Mesh(HelixToolkit.SharpDX.MeshGeometry3D geometry, PhongMaterial material) =>
        new() { Geometry = geometry, Material = material, IsHitTestVisible = false };

    private static void Clear(GroupModel3D group)
    {
        foreach (var model in group.Children.ToList())
        {
            group.Children.Remove(model);
            model.Dispose();
        }
    }

    private void Rebuild()
    {
        _models.Clear();
        Clear(PartsGroup);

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

        // One object for all holes of a purpose and one for all edges. Thousands of separate ones would be slow.
        foreach (var (purpose, material) in _holes)
            if (!Marks.HiddenPurposes.Contains(purpose) && PartMeshFactory.CreateHoles(ShownParts, purpose) is { } holes)
                PartsGroup.Children.Add(Mesh(holes, material));

        if (Marks.ShowBands && PartMeshFactory.CreateBands(ShownParts) is { } bands)
        {
            // In front of the surface of the part, but behind the outline.
            var model = Mesh(bands, _band);
            model.DepthBias = 50;
            PartsGroup.Children.Add(model);
        }

        if (Marks.ShowGrain && PartMeshFactory.CreateGrain(ShownParts) is { } grain)
            PartsGroup.Children.Add(new LineGeometryModel3D
            {
                Geometry = grain, Color = MarkColors.Grain, Thickness = 1.5, IsHitTestVisible = false,
            });

        PartsGroup.Children.Add(new LineGeometryModel3D
        {
            Geometry = PartMeshFactory.CreateOutlines(ShownParts),
            Color = Color.FromRgb(60, 50, 40),
            Thickness = 1,
            IsHitTestVisible = false,
        });
        RebuildFittings();
        ShowHighlight();
    }

    private PhongMaterial MaterialFor(Part part)
    {
        if (part.Id == SelectedPart) return _selected;

        var (solid, clear) = part.Kind switch
        {
            PartKind.Door or PartKind.DrawerFront => (_door, _clearDoor),
            PartKind.Back => (_back, _clearBack),
            _ => (_board, _clearBoard),
        };
        return IsTransparent ? clear : solid;
    }

    /// <summary>The color of a mark. It shines by itself, so that it is the same on faces that get no light.</summary>
    private static PhongMaterial CreateMaterial(Color c)
    {
        var material = CreateMaterial(c.R / 400f, c.G / 400f, c.B / 400f);
        material.EmissiveColor = new HelixToolkit.Maths.Color4(c.R / 400f, c.G / 400f, c.B / 400f, 1f);
        return material;
    }

    private static PhongMaterial CreateMaterial(float r, float g, float b, float opacity = 1f) => new()
    {
        AmbientColor = new HelixToolkit.Maths.Color4(r, g, b, 1f),
        DiffuseColor = new HelixToolkit.Maths.Color4(r, g, b, opacity),
        SpecularColor = new HelixToolkit.Maths.Color4(0.05f, 0.05f, 0.05f, 1f),
    };
}
