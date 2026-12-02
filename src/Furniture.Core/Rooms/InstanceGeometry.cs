using Furniture.Core.Parts;

namespace Furniture.Core.Rooms;

/// <summary>Where an instance stands. Its own axes are those of the cabinet: X width, Y depth to the back, Z up.</summary>
/// <param name="Origin">Where the front left bottom corner of the body is in the room.</param>
/// <param name="Angle">How far the cabinet is turned counterclockwise, in degrees.</param>
/// <param name="Footprint">The four corners of the area it takes on the plan, doors and back included.</param>
/// <param name="Bottom">Its lowest point above the floor, base included.</param>
/// <param name="Top">Its highest point above the floor.</param>
public sealed record PlacedInstance(
    FurnitureInstance Instance, Point3 Origin, decimal Angle, IReadOnlyList<Point2> Footprint, decimal Bottom, decimal Top)
{
    /// <summary>Where a point of the cabinet is in the room.</summary>
    public Point3 ToRoom(Point3 p)
    {
        var (cos, sin) = InstanceGeometry.CosSin(Angle);
        return new Point3(
            RoomGeometry.Round(Origin.X + p.X * cos - p.Y * sin),
            RoomGeometry.Round(Origin.Y + p.X * sin + p.Y * cos),
            Origin.Z + p.Z);
    }
}

public static class InstanceGeometry
{
    /// <summary>The space all parts take, in the coordinates of the cabinet.</summary>
    public static Box Extents(IReadOnlyList<Part> parts) => new(
        new Point3(parts.Min(p => p.Bounds.Min.X), parts.Min(p => p.Bounds.Min.Y), parts.Min(p => p.Bounds.Min.Z)),
        new Point3(parts.Max(p => p.Bounds.Max.X), parts.Max(p => p.Bounds.Max.Y), parts.Max(p => p.Bounds.Max.Z)));

    /// <summary>Exact for multiples of 90°, so that pieces against square walls stay on whole millimeters.</summary>
    public static (decimal Cos, decimal Sin) CosSin(decimal degrees)
    {
        var d = ((degrees % 360m) + 360m) % 360m;
        if (d == 0m) return (1m, 0m);
        if (d == 90m) return (0m, 1m);
        if (d == 180m) return (-1m, 0m);
        if (d == 270m) return (0m, -1m);
        var radians = (double)d * Math.PI / 180.0;
        return ((decimal)Math.Cos(radians), (decimal)Math.Sin(radians));
    }

    /// <param name="extents">The space the parts of its design take.</param>
    public static PlacedInstance Place(FurnitureInstance instance, RoomGeometry room, Box extents)
    {
        var (min, max) = (extents.Min, extents.Max);
        decimal angle;
        Point2 origin;
        switch (instance.Placement)
        {
            case WallPlacement w:
            {
                // Turned so that its front looks into the room and its back to the wall; its right side, seen from the
                // front, is at the start of the wall. See docs/room.md.
                var wall = room.Walls.First(x => x.Wall.Id == w.Wall);
                var direction = Math.Atan2((double)(wall.End.Y - wall.Start.Y), (double)(wall.End.X - wall.Start.X)) * 180.0 / Math.PI;
                angle = Normalize(RoomGeometry.Round((decimal)direction) + 180m);
                var start = wall.At(w.Along);
                var (cos, sin) = CosSin(angle);

                // The corner at max X and max Y lies on the wall at Along, Gap away from it.
                var corner = wall.Along(start, 0m, w.Gap);
                origin = new Point2(
                    RoomGeometry.Round(corner.X - (max.X * cos - max.Y * sin)),
                    RoomGeometry.Round(corner.Y - (max.X * sin + max.Y * cos)));
                break;
            }

            case FreePlacement f:
                angle = f.Angle;
                origin = new Point2(f.X, f.Y);
                break;

            default:
                throw new ArgumentException("Unknown placement.", nameof(instance));
        }

        var placed = new PlacedInstance(instance, new Point3(origin.X, origin.Y, instance.Elevation - min.Z), angle, [], 0m, 0m);
        var footprint = new[] { (min.X, min.Y), (max.X, min.Y), (max.X, max.Y), (min.X, max.Y) }
            .Select(c => placed.ToRoom(new Point3(c.Item1, c.Item2, 0m))).Select(p => new Point2(p.X, p.Y)).ToList();
        return placed with { Footprint = footprint, Bottom = instance.Elevation, Top = instance.Elevation + max.Z - min.Z };
    }

    private static decimal Normalize(decimal degrees) => ((degrees % 360m) + 360m) % 360m;
}
