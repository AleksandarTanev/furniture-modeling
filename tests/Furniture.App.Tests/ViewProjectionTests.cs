using System.Windows;
using System.Windows.Media.Media3D;
using Furniture.Core.Cabinets;
using Furniture.Core.Parts;
using Furniture.Rendering;
using Xunit;

namespace Furniture.App.Tests;

public class ViewProjectionTests
{
    private static readonly Size View = new(800, 600);

    private static readonly IReadOnlyList<Part> Parts =
        CabinetBuilder.Build(new(800m, 720m, 560m), WorkshopStandards.Default);

    private static readonly Part[] WithoutDoors = Parts.Where(p => p.Kind != PartKind.Door).ToArray();

    private static List<Point3D> Corners(IEnumerable<Part> parts) =>
        parts.SelectMany(Measurement.SnapPoints).Select(ViewProjection.ToPoint).ToList();

    private static ViewProjection Fit(ViewKind kind, IReadOnlyCollection<Part> parts, Size? view = null)
    {
        var (look, up) = ViewCamera.DirectionOf(kind);
        return new ViewProjection(
            ViewCamera.Fit(Corners(parts), look, up, kind != ViewKind.Perspective, view ?? View), view ?? View);
    }

    public static TheoryData<ViewKind, double, double> AllViews()
    {
        var data = new TheoryData<ViewKind, double, double>();
        foreach (var kind in Enum.GetValues<ViewKind>())
            foreach (var (w, h) in new[] { (800.0, 600.0), (300.0, 900.0), (1600.0, 250.0) })
                data.Add(kind, w, h);
        return data;
    }

    [Theory]
    [MemberData(nameof(AllViews))]
    public void Everything_fits_and_uses_the_space(ViewKind kind, double width, double height)
    {
        var projection = Fit(kind, Parts, new Size(width, height));
        var points = Corners(Parts).Select(p => projection.Project(p)!.Value).ToList();
        Assert.All(points, p => Assert.True(p.X >= 0 && p.X <= width && p.Y >= 0 && p.Y <= height, $"{p}"));
        var used = Math.Max(
            (points.Max(p => p.X) - points.Min(p => p.X)) / width, (points.Max(p => p.Y) - points.Min(p => p.Y)) / height);
        Assert.InRange(used, 0.6, 1.0);
    }

    // Where the right, the top and the front of the cabinet are in each view: -1 left or down, 1 right or up, 0 no change.
    [Theory]
    [InlineData(ViewKind.Front, 1, 0, 0, 1, 0, 0)]
    [InlineData(ViewKind.Back, -1, 0, 0, 1, 0, 0)]
    [InlineData(ViewKind.Left, 0, 0, 0, 1, 1, 0)]
    [InlineData(ViewKind.Right, 0, 0, 0, 1, -1, 0)]
    [InlineData(ViewKind.Top, 1, 0, 0, 0, 0, -1)]
    public void Standard_views_look_from_the_right_side(
        ViewKind kind, int rightX, int rightY, int topX, int topY, int frontX, int frontY)
    {
        var projection = Fit(kind, Parts);
        var origin = projection.Project(new(100, 100, 100))!.Value;
        (int, int) Direction(Point3D p)
        {
            var d = projection.Project(p)!.Value - origin;
            return (Math.Sign(Math.Round(d.X, 6)), -Math.Sign(Math.Round(d.Y, 6)));
        }

        Assert.Equal((rightX, rightY), Direction(new(200, 100, 100)));
        Assert.Equal((topX, topY), Direction(new(100, 100, 200)));
        Assert.Equal((frontX, frontY), Direction(new(100, 0, 100)));
    }

    [Fact]
    public void A_parallel_view_has_the_same_scale_everywhere()
    {
        var projection = Fit(ViewKind.Front, Parts);
        double Length(double y) =>
            (projection.Project(new(800, y, 0))!.Value - projection.Project(new(0, y, 0))!.Value).Length;
        Assert.Equal(Length(0), Length(560), 6);
    }

    [Fact]
    public void A_point_behind_the_camera_has_no_position()
    {
        var camera = new ViewCamera(new(0, 0, 0), new(0, 1, 0), new(0, 0, 1), false, 45);
        Assert.Null(new ViewProjection(camera, View).Project(new(0, -1, 0)));
        Assert.Equal(new Point(400, 300), new ViewProjection(camera, View).Project(new(0, 10, 0)));
    }

    [Fact]
    public void A_camera_that_looks_along_its_up_axis_shows_nothing()
    {
        var camera = new ViewCamera(new(0, 0, 0), new(0, 0, -1), new(0, 0, 1), true, 100);
        Assert.Null(new ViewProjection(camera, View).Project(new(1, 1, -10)));
    }

    [Fact]
    public void The_field_of_view_is_vertical()
    {
        var camera = new ViewCamera(new(0, 0, 0), new(0, 1, 0), new(0, 0, 1), false, 90);
        var edge = new ViewProjection(camera, View).Project(new(0, 100, 100))!.Value;
        Assert.Equal(400, edge.X, 6);
        Assert.Equal(0, edge.Y, 6);
    }

    [Fact]
    public void A_visible_corner_is_found_exactly()
    {
        var projection = Fit(ViewKind.Perspective, WithoutDoors);
        var mouse = projection.Project(new(0, 0, 720))!.Value + new Vector(4, 3);
        Assert.Equal(new Point3(0m, 0m, 720m), projection.FindSnapPoint(WithoutDoors, mouse, 12, seeThrough: false));
    }

    [Fact]
    public void Nothing_is_found_far_from_every_point()
    {
        var projection = Fit(ViewKind.Perspective, WithoutDoors);
        Assert.Null(projection.FindSnapPoint(WithoutDoors, new(2, 2), 12, seeThrough: true));
    }

    [Fact]
    public void A_corner_behind_a_part_is_found_only_when_seeing_through()
    {
        var projection = Fit(ViewKind.Perspective, WithoutDoors);
        var shelf = Parts.Single(p => p.Kind == PartKind.Shelf).Bounds;
        var hidden = new Point3(shelf.Min.X, shelf.Max.Y, shelf.Min.Z); // rear left bottom corner, behind the left side
        var mouse = projection.Project(ViewProjection.ToPoint(hidden))!.Value;
        Assert.NotEqual(hidden, projection.FindSnapPoint(WithoutDoors, mouse, 3, seeThrough: false));
        Assert.Equal(hidden, projection.FindSnapPoint(WithoutDoors, mouse, 3, seeThrough: true));
    }

    [Fact]
    public void Closed_doors_hide_the_shelf()
    {
        var front = Fit(ViewKind.Front, Parts);
        var shelf = Parts.Single(p => p.Kind == PartKind.Shelf).Bounds;
        var mouse = front.Project(ViewProjection.ToPoint(shelf.Min))!.Value;
        Assert.Null(front.FindSnapPoint(Parts, mouse, 4, seeThrough: false));
        Assert.NotNull(front.FindSnapPoint(WithoutDoors, mouse, 4, seeThrough: false));
    }

    [Fact]
    public void In_a_parallel_view_the_closest_of_many_points_wins()
    {
        var front = Fit(ViewKind.Front, WithoutDoors);
        var mouse = front.Project(new(0, 0, 0))!.Value;
        Assert.Equal(0m, front.FindSnapPoint(WithoutDoors, mouse, 2, seeThrough: true)!.Value.Y);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void Every_visible_corner_of_the_front_is_found(int index)
    {
        var points = new Point3[] { new(0m, 0m, 0m), new(800m, 0m, 720m), new(18m, 0m, 18m), new(19m, 20m, 369m), new(800m, 0m, 360m) };
        var projection = Fit(ViewKind.Front, WithoutDoors, new Size(1600, 1400));
        var mouse = projection.Project(ViewProjection.ToPoint(points[index]))!.Value;
        var found = projection.FindSnapPoint(WithoutDoors, mouse, 0.5, seeThrough: false)!.Value;
        Assert.Equal((points[index].X, points[index].Z), (found.X, found.Z));
    }
}
