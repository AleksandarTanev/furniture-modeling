using System.Windows;
using System.Windows.Media.Media3D;
using Furniture.Core.Parts;

namespace Furniture.Rendering;

public enum ViewKind
{
    Perspective,
    Front,
    Back,
    Left,
    Right,
    Top,
}

/// <summary>A camera. Scale is the vertical field of view in degrees, as in Helix, or the visible width of a parallel view.</summary>
public sealed record ViewCamera(Point3D Position, Vector3D Look, Vector3D Up, bool IsParallel, double Scale)
{
    public const double FieldOfView = 45;

    /// <summary>The direction and up vector of a standard view.</summary>
    public static (Vector3D Look, Vector3D Up) DirectionOf(ViewKind kind) => kind switch
    {
        ViewKind.Front => (new(0, 1, 0), new(0, 0, 1)),
        ViewKind.Back => (new(0, -1, 0), new(0, 0, 1)),
        ViewKind.Left => (new(1, 0, 0), new(0, 0, 1)),
        ViewKind.Right => (new(-1, 0, 0), new(0, 0, 1)),
        ViewKind.Top => (new(0, 0, -1), new(0, 1, 0)),
        _ => (new(1600, 2280, -900), new(0, 0, 1)),
    };

    /// <summary>A camera that shows all points, with a margin.</summary>
    public static ViewCamera Fit(
        IReadOnlyCollection<Point3D> points, Vector3D look, Vector3D up, bool isParallel, Size view)
    {
        const double Margin = 1.15;
        var (forward, right, top) = Axes(look, up);
        var center = new Point3D(
            (points.Min(p => p.X) + points.Max(p => p.X)) / 2,
            (points.Min(p => p.Y) + points.Max(p => p.Y)) / 2,
            (points.Min(p => p.Z) + points.Max(p => p.Z)) / 2);
        var aspect = view.Width / view.Height;
        var radius = Math.Max(1, points.Max(p => (p - center).Length));

        if (isParallel)
        {
            var width = 2 * points.Max(p => Math.Abs(Vector3D.DotProduct(p - center, right)));
            var height = 2 * points.Max(p => Math.Abs(Vector3D.DotProduct(p - center, top)));
            var scale = Math.Max(1, Math.Max(width, height * aspect) * Margin);
            var away = radius * 2 + 100;
            return new ViewCamera(center - forward * away, forward * away, up, true, scale);
        }

        // Far enough that every point is inside both the horizontal and the vertical angle.
        var vertical = Math.Tan(FieldOfView * Math.PI / 360) / Margin;
        var horizontal = vertical * aspect;
        var distance = points.Max(p => Math.Max(
            Math.Abs(Vector3D.DotProduct(p - center, right)) / horizontal,
            Math.Abs(Vector3D.DotProduct(p - center, top)) / vertical) - Vector3D.DotProduct(p - center, forward));
        distance = Math.Max(distance, radius + 20);
        return new ViewCamera(center - forward * distance, forward * distance, up, false, FieldOfView);
    }

    internal static (Vector3D Forward, Vector3D Right, Vector3D Top) Axes(Vector3D look, Vector3D up)
    {
        look.Normalize();
        var right = Vector3D.CrossProduct(look, up);
        right.Normalize();
        return (look, right, Vector3D.CrossProduct(right, look));
    }
}

/// <summary>Calculates where points of the cabinet are on the screen.</summary>
public sealed class ViewProjection(ViewCamera camera, Size view)
{
    /// <summary>A point counts as hidden only if a part is in front of it by more than this.</summary>
    private const double Tolerance = 0.5;

    /// <summary>
    /// An edge center must be this many pixels closer than a corner. On a thin board they are so close together that
    /// the corner would be hard to reach otherwise.
    /// </summary>
    private const double CenterHandicap = 6;

    private readonly (Vector3D Forward, Vector3D Right, Vector3D Top) _axes = ViewCamera.Axes(camera.Look, camera.Up);

    /// <summary>The position in the view, or null if the point is behind the camera.</summary>
    public Point? Project(Point3D point)
    {
        var offset = point - camera.Position;
        var depth = Vector3D.DotProduct(offset, _axes.Forward);
        if (!(depth > 0) || double.IsNaN(_axes.Right.X)) return null;

        var pixels = camera.IsParallel
            ? view.Width / camera.Scale
            : view.Height / (2 * depth * Math.Tan(camera.Scale * Math.PI / 360));
        return new Point(
            view.Width / 2 + Vector3D.DotProduct(offset, _axes.Right) * pixels,
            view.Height / 2 - Vector3D.DotProduct(offset, _axes.Top) * pixels);
    }

    /// <summary>The line through a position of the view: every point on it is seen at that position.</summary>
    public (Point3D Start, Vector3D Direction) RayAt(Point position)
    {
        var (x, y) = (position.X - view.Width / 2, view.Height / 2 - position.Y);
        if (camera.IsParallel)
        {
            var unit = camera.Scale / view.Width;
            return (camera.Position + _axes.Right * (x * unit) + _axes.Top * (y * unit), _axes.Forward);
        }

        var k = 2 * Math.Tan(camera.Scale * Math.PI / 360) / view.Height;
        return (camera.Position, _axes.Forward + _axes.Right * (x * k) + _axes.Top * (y * k));
    }

    /// <summary>How many millimeters one pixel is, at a point of the cabinet.</summary>
    public double MillimetersPerPixel(Point3D at) => camera.IsParallel
        ? camera.Scale / view.Width
        : Vector3D.DotProduct(at - camera.Position, _axes.Forward) * 2 * Math.Tan(camera.Scale * Math.PI / 360) / view.Height;

    /// <summary>
    /// Where the line through a position of the view meets the plane through a point, across an axis; null if it runs
    /// along the plane.
    /// </summary>
    public Point3D? OnPlane(Point position, Point3D through, Furniture.Core.Parts.Axis across)
    {
        var (start, direction) = RayAt(position);
        double Of(Vector3D v) => across switch { Furniture.Core.Parts.Axis.X => v.X, Furniture.Core.Parts.Axis.Y => v.Y, _ => v.Z };
        var along = Of(direction);
        if (Math.Abs(along) < 1e-9) return null;
        var t = (Of((Vector3D)through) - Of((Vector3D)start)) / along;
        return start + direction * t;
    }

    /// <summary>The closest corner or edge center within a distance of the mouse, or null.</summary>
    /// <param name="parts">The parts that are shown.</param>
    /// <param name="seeThrough">Whether points behind other parts can be found.</param>
    public Point3? FindSnapPoint(IReadOnlyCollection<Part> parts, Point mouse, double radius, bool seeThrough)
    {
        var candidates = parts
            .SelectMany(part => Measurement.SnapPoints(part).Select(p => (Point: p, IsCorner: Measurement.IsCorner(part, p))))
            .GroupBy(c => c.Point)
            .Select(g => (Point: g.Key, IsCorner: g.Any(c => c.IsCorner), Position: ToPoint(g.Key)))
            .Select(c => (c.Point, c.Position, Screen: Project(c.Position), Handicap: c.IsCorner ? 0 : CenterHandicap))
            .Where(c => c.Screen is { } screen && (screen - mouse).Length <= radius)
            // In a parallel view many points are at the same place. The closest to the viewer wins.
            .OrderBy(c => Math.Round((c.Screen!.Value - mouse).Length + c.Handicap))
            .ThenBy(c => Vector3D.DotProduct(c.Position - camera.Position, _axes.Forward));

        foreach (var candidate in candidates)
            if (seeThrough || !IsHidden(candidate.Position, parts)) return candidate.Point;
        return null;
    }

    public static Point3D ToPoint(Point3 p) => new((double)p.X, (double)p.Y, (double)p.Z);

    private bool IsHidden(Point3D point, IReadOnlyCollection<Part> parts)
    {
        var start = camera.IsParallel
            ? point - _axes.Forward * Vector3D.DotProduct(point - camera.Position, _axes.Forward)
            : camera.Position;
        return parts.Any(p => Crosses(start, point, p.Bounds));
    }

    /// <summary>Whether the line goes through the inside of a box, which is a little smaller than the part.</summary>
    private static bool Crosses(Point3D from, Point3D to, Box box)
    {
        var (enter, leave) = (0.0, 1.0);
        return Clip(from.X, to.X, box.Min.X, box.Max.X) && Clip(from.Y, to.Y, box.Min.Y, box.Max.Y)
            && Clip(from.Z, to.Z, box.Min.Z, box.Max.Z) && leave - enter > 1e-9;

        bool Clip(double a, double b, decimal min, decimal max)
        {
            var (low, high) = ((double)min + Tolerance, (double)max - Tolerance);
            if (Math.Abs(b - a) < 1e-12) return a > low && a < high;

            var (t1, t2) = ((low - a) / (b - a), (high - a) / (b - a));
            enter = Math.Max(enter, Math.Min(t1, t2));
            leave = Math.Min(leave, Math.Max(t1, t2));
            return enter < leave;
        }
    }
}
