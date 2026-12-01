using Furniture.Core.Cabinets;
using Furniture.Core.Parts;
using Xunit;

namespace Furniture.Core.Tests;

public class MeasurementTests
{
    private static readonly IReadOnlyList<Part> Parts =
        CabinetBuilder.Build(new(800m, 720m, 560m), WorkshopStandards.Default);

    [Fact]
    public void A_distance_along_one_axis_is_exact()
    {
        var m = new Measurement(new(19m, 20m, 18m), new(19m, 20m, 351m));
        Assert.Equal((0m, 0m, 333m, 333m), (m.X, m.Y, m.Z, m.Distance));
        Assert.Equal(0.05m, new Measurement(new(0m, 0m, 0m), new(0m, 0.05m, 0m)).Distance);
    }

    [Fact]
    public void A_diagonal_is_rounded_to_a_tenth()
    {
        // sqrt(764^2 + 684^2) = sqrt(1051552) = 1025.452...
        var m = new Measurement(new(18m, 0m, 18m), new(782m, 0m, 702m));
        Assert.Equal((764m, 0m, 684m, 1025.5m), (m.X, m.Y, m.Z, m.Distance));
    }

    [Fact]
    public void The_direction_does_not_matter()
    {
        var (a, b) = (new Point3(1m, 2m, 3m), new Point3(10m, 7m, 1m));
        Assert.Equal(new Measurement(a, b).Distance, new Measurement(b, a).Distance);
        Assert.Equal((9m, 5m, 2m), (new Measurement(b, a).X, new Measurement(b, a).Y, new Measurement(b, a).Z));
    }

    [Fact]
    public void A_part_has_8_corners_and_12_edge_centers()
    {
        var door = Parts.First(p => p.Kind == PartKind.Door);
        var points = Measurement.SnapPoints(door).ToList();
        Assert.Equal(20, points.Distinct().Count());
        Assert.Equal(8, points.Count(p => Measurement.IsCorner(door, p)));
        Assert.Contains(new Point3(2m, -18m, 2m), points);      // corner
        Assert.Contains(new Point3(398.5m, 0m, 718m), points);  // opposite corner
        Assert.Contains(new Point3(200.25m, 0m, 718m), points); // center of the top edge
        Assert.DoesNotContain(new Point3(200.25m, 0m, 360m), points); // center of a face
    }
}
