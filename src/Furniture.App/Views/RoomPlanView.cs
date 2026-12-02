using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Furniture.App.ViewModels;
using Furniture.Core.Rooms;
using Furniture.Output.Pdf;

namespace Furniture.App.Views;

/// <summary>
/// The room seen from above, fitted to the control: walls with their numbers and lengths, doors with their swing,
/// windows, and obstacles. Up on the screen is into the room from the first wall. A click on a wall selects it.
/// </summary>
public sealed class RoomPlanView : FrameworkElement
{
    private const double Pad = 40;

    public static readonly DependencyProperty RoomProperty = DependencyProperty.Register(
        nameof(Room), typeof(Room), typeof(RoomPlanView), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty SelectedWallProperty = DependencyProperty.Register(
        nameof(SelectedWall), typeof(RoomChoice), typeof(RoomPlanView), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty SelectedOpeningProperty = DependencyProperty.Register(
        nameof(SelectedOpening), typeof(RoomChoice), typeof(RoomPlanView), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty SelectedObstacleProperty = DependencyProperty.Register(
        nameof(SelectedObstacle), typeof(RoomChoice), typeof(RoomPlanView), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty PiecesProperty = DependencyProperty.Register(
        nameof(Pieces), typeof(IReadOnlyList<RoomPiece>), typeof(RoomPlanView), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty SelectedInstanceProperty = DependencyProperty.Register(
        nameof(SelectedInstance), typeof(RoomChoice), typeof(RoomPlanView), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty WarnedProperty = DependencyProperty.Register(
        nameof(Warned), typeof(IReadOnlySet<RoomItemId>), typeof(RoomPlanView), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    private static readonly Pen WarnedPen = Frozen(new Pen(new SolidColorBrush(Color.FromRgb(210, 30, 30)), 2.5));

    /// <summary>Snapping distance on the screen, as for free panels.</summary>
    public const double SnapPixels = 14;

    /// <summary>The piece being dragged, and where its middle was grabbed relative to the pointer, in mm.</summary>
    private (RoomItemId Id, double Dx, double Dy)? _drag;

    private static readonly Brush PieceBrush = Frozen(new SolidColorBrush(Color.FromArgb(230, 245, 238, 224)));
    private static readonly Pen PiecePen = Frozen(new Pen(new SolidColorBrush(Color.FromRgb(90, 70, 40)), 1));
    private static readonly Pen FrontPen = Frozen(new Pen(new SolidColorBrush(Color.FromRgb(90, 70, 40)), 3));
    private static readonly Pen SelectedPiecePen = Frozen(new Pen(new SolidColorBrush(Color.FromRgb(64, 140, 230)), 3));

    private static readonly Typeface Font = new(new FontFamily(DrawingFonts.Family), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
    private static readonly Brush WallBrush = Frozen(new SolidColorBrush(Color.FromRgb(120, 120, 120)));
    private static readonly Brush SelectedBrush = Frozen(new SolidColorBrush(Color.FromRgb(64, 140, 230)));
    private static readonly Brush ObstacleBrush = Frozen(new SolidColorBrush(Color.FromRgb(230, 140, 40)));
    private static readonly Pen Outline = Frozen(new Pen(new SolidColorBrush(Color.FromRgb(60, 60, 60)), 1));
    private static readonly Pen DoorPen = Frozen(new Pen(new SolidColorBrush(Color.FromRgb(120, 80, 40)), 1.5));
    private static readonly Pen WindowPen = Frozen(new Pen(new SolidColorBrush(Color.FromRgb(60, 130, 200)), 1.5));
    private static readonly Pen HighlightPen = Frozen(new Pen(new SolidColorBrush(Color.FromRgb(220, 30, 30)), 2.5));

    private (decimal MinX, decimal MinY, double Scale)? _fit;
    private RoomGeometry? _geometry;

    public Room? Room
    {
        get => (Room?)GetValue(RoomProperty);
        set => SetValue(RoomProperty, value);
    }

    public RoomChoice? SelectedWall
    {
        get => (RoomChoice?)GetValue(SelectedWallProperty);
        set => SetValue(SelectedWallProperty, value);
    }

    public RoomChoice? SelectedOpening
    {
        get => (RoomChoice?)GetValue(SelectedOpeningProperty);
        set => SetValue(SelectedOpeningProperty, value);
    }

    public RoomChoice? SelectedObstacle
    {
        get => (RoomChoice?)GetValue(SelectedObstacleProperty);
        set => SetValue(SelectedObstacleProperty, value);
    }

    /// <summary>The pieces of furniture, drawn by their footprint, with a thick line at the front.</summary>
    public IReadOnlyList<RoomPiece>? Pieces
    {
        get => (IReadOnlyList<RoomPiece>?)GetValue(PiecesProperty);
        set => SetValue(PiecesProperty, value);
    }

    public RoomChoice? SelectedInstance
    {
        get => (RoomChoice?)GetValue(SelectedInstanceProperty);
        set => SetValue(SelectedInstanceProperty, value);
    }

    /// <summary>Pieces that a warning is about, drawn with a red outline.</summary>
    public IReadOnlySet<RoomItemId>? Warned
    {
        get => (IReadOnlySet<RoomItemId>?)GetValue(WarnedProperty);
        set => SetValue(WarnedProperty, value);
    }

    /// <summary>Raised when a piece of furniture was clicked.</summary>
    public event Action<RoomItemId>? InstanceClicked;

    /// <summary>Raised when a piece is grabbed to drag it.</summary>
    public event Action<RoomItemId>? DragStarted;

    /// <summary>Raised while a piece is dragged: where its middle would be, and how far it may snap, in mm.</summary>
    public event Action<Point2, decimal>? Dragged;

    public event Action? DragEnded;

    /// <summary>The point of the plan under a point of the control.</summary>
    private (double X, double Y) ToPlan(Point p)
    {
        var (minX, minY, scale) = _fit!.Value;
        return ((p.X - Pad) / scale + (double)minX, (ActualHeight - Pad - p.Y) / scale + (double)minY);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_drag is not { } drag || _fit is null) return;
        var (x, y) = ToPlan(e.GetPosition(this));
        Dragged?.Invoke(new Point2((decimal)(x + drag.Dx), (decimal)(y + drag.Dy)), (decimal)(SnapPixels / _fit.Value.Scale));
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (_drag is null) return;
        _drag = null;
        ReleaseMouseCapture();
        DragEnded?.Invoke();
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        if (_drag is null) return;
        _drag = null;
        DragEnded?.Invoke();
    }

    /// <summary>Raised when a wall was clicked.</summary>
    public event Action<RoomItemId>? WallClicked;

    private static T Frozen<T>(T freezable) where T : Freezable
    {
        freezable.Freeze();
        return freezable;
    }

    private Point ToScreen(Point2 p)
    {
        var (minX, minY, scale) = _fit!.Value;
        return new Point(Pad + (double)(p.X - minX) * scale, ActualHeight - Pad - (double)(p.Y - minY) * scale);
    }

    private StreamGeometry Polygon(IEnumerable<Point2> corners)
    {
        var points = corners.Select(ToScreen).ToList();
        var geometry = new StreamGeometry();
        using (var context = geometry.Open())
        {
            context.BeginFigure(points[0], true, true);
            context.PolyLineTo(points.Skip(1).ToList(), true, true);
        }

        geometry.Freeze();
        return geometry;
    }

    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, ActualWidth, ActualHeight));
        _geometry = null;
        if (Room is not { } room || RoomValidator.Validate(room) is not null || ActualWidth < 2 * Pad || ActualHeight < 2 * Pad) return;

        var g = _geometry = RoomGeometry.Of(room);
        var all = g.Walls.SelectMany(w => new[] { w.Start, w.OuterStart }).ToList();
        var (minX, maxX, minY, maxY) = (all.Min(p => p.X), all.Max(p => p.X), all.Min(p => p.Y), all.Max(p => p.Y));
        var scale = Math.Min((ActualWidth - 2 * Pad) / (double)Math.Max(maxX - minX, 1m), (ActualHeight - 2 * Pad) / (double)Math.Max(maxY - minY, 1m));
        _fit = (minX, minY, scale);

        dc.DrawGeometry(new SolidColorBrush((Color)ColorConverter.ConvertFromString(room.Colors.Floor)), null, Polygon(g.Floor));

        foreach (var w in g.Walls)
            dc.DrawGeometry(w.Wall.Id == SelectedWall?.Id ? SelectedBrush : WallBrush, Outline, Polygon([w.Start, w.End, w.OuterEnd, w.OuterStart]));

        foreach (var o in room.Openings)
        {
            var w = g.Walls.First(x => x.Wall.Id == o.Wall);
            var t = w.Wall.Thickness;
            var (from, to) = (w.At(o.Offset), w.At(o.Offset + o.Width));
            dc.DrawGeometry(Brushes.White, null, Polygon([from, to, w.Along(w.Start, o.Offset + o.Width, -t), w.Along(w.Start, o.Offset, -t)]));
            if (o.Kind == OpeningKind.Window)
            {
                var (a, b) = (w.Along(w.Start, o.Offset, -t / 2), w.Along(w.Start, o.Offset + o.Width, -t / 2));
                dc.DrawLine(WindowPen, ToScreen(a), ToScreen(b));
                dc.DrawLine(WindowPen, ToScreen(from), ToScreen(to));
            }
            else
            {
                // The door hinges at the start of the opening and opens into the room.
                var open = w.Along(w.Start, o.Offset, o.Width);
                dc.DrawLine(DoorPen, ToScreen(from), ToScreen(open));
                var arc = new StreamGeometry();
                using (var context = arc.Open())
                {
                    context.BeginFigure(ToScreen(open), false, false);
                    var radius = (double)o.Width * scale;
                    context.ArcTo(ToScreen(to), new Size(radius, radius), 0, false, SweepDirection.Counterclockwise, true, false);
                }

                arc.Freeze();
                dc.DrawGeometry(null, DoorPen, arc);
            }

            if (o.Id == SelectedOpening?.Id)
                dc.DrawGeometry(null, HighlightPen, Polygon([from, to, w.Along(w.Start, o.Offset + o.Width, -t), w.Along(w.Start, o.Offset, -t)]));
        }

        foreach (var o in room.Obstacles)
            dc.DrawGeometry(ObstacleBrush, o.Id == SelectedObstacle?.Id ? HighlightPen : Outline, Polygon(g.BlockOf(o).Corners));

        // Pieces above everything else, so that one in front of a door can be seen. The first two corners are the front.
        foreach (var piece in Pieces ?? [])
        {
            var f = piece.Placed.Footprint;
            var selected = piece.Placed.Instance.Id == SelectedInstance?.Id;
            var warned = Warned?.Contains(piece.Placed.Instance.Id) == true;
            dc.DrawGeometry(PieceBrush, warned ? WarnedPen : selected ? SelectedPiecePen : PiecePen, Polygon(f));
            dc.DrawLine(FrontPen, ToScreen(f[0]), ToScreen(f[1]));
            var center = new Point2(f.Average(p => p.X), f.Average(p => p.Y));
            var name = new FormattedText(piece.Name, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Font, 11, Brushes.Black,
                VisualTreeHelper.GetDpi(this).PixelsPerDip);
            var at = ToScreen(center);
            dc.DrawText(name, new Point(at.X - name.Width / 2, at.Y - name.Height / 2));
        }

        // The number and length of each wall, a little inside the room.
        var dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        foreach (var w in g.Walls)
        {
            var middle = w.Along(w.Start, w.Length / 2, (decimal)(22 / scale));
            var text = new FormattedText($"{w.Number}: {MainViewModel.Format(w.Length)}", CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight, Font, 12, Brushes.Black, dpi);
            var at = ToScreen(middle);
            dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(200, 255, 255, 255)), null,
                new Rect(at.X - text.Width / 2 - 2, at.Y - text.Height / 2, text.Width + 4, text.Height));
            dc.DrawText(text, new Point(at.X - text.Width / 2, at.Y - text.Height / 2));
        }
    }

    /// <summary>The wall whose area contains the point, or the nearest inner face within 12 pixels.</summary>
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        if (_geometry is not { } g || _fit is null) return;
        var p = e.GetPosition(this);
        if ((Pieces ?? []).LastOrDefault(x => Polygon(x.Placed.Footprint).FillContains(p)) is { } piece)
        {
            InstanceClicked?.Invoke(piece.Placed.Instance.Id);

            // The piece follows the pointer from where it was grabbed.
            var f = piece.Placed.Footprint;
            var (x, y) = ToPlan(p);
            _drag = (piece.Placed.Instance.Id, (double)f.Average(c => c.X) - x, (double)f.Average(c => c.Y) - y);
            CaptureMouse();
            DragStarted?.Invoke(piece.Placed.Instance.Id);
            return;
        }

        var best = g.Walls.Select(w => (Wall: w, Distance: Distance(p, ToScreen(w.Start), ToScreen(w.End))))
            .OrderBy(x => x.Distance).First();
        var inside = g.Walls.FirstOrDefault(w => Polygon([w.Start, w.End, w.OuterEnd, w.OuterStart]).FillContains(p));
        if (inside is not null) WallClicked?.Invoke(inside.Wall.Id);
        else if (best.Distance <= 12) WallClicked?.Invoke(best.Wall.Wall.Id);
    }

    private static double Distance(Point p, Point a, Point b)
    {
        var ab = b - a;
        var t = ab.LengthSquared == 0 ? 0 : Math.Clamp(Vector.Multiply(p - a, ab) / ab.LengthSquared, 0, 1);
        return (p - (a + t * ab)).Length;
    }
}
