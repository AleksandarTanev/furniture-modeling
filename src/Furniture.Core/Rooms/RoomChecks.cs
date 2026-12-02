using Furniture.Core.Parts;

namespace Furniture.Core.Rooms;

public enum RoomWarningKind
{
    /// <summary>Two pieces take the same space.</summary>
    PiecesOverlap,

    /// <summary>A piece reaches into or through a wall, or stands outside the room.</summary>
    PieceInWall,

    /// <summary>A piece takes the space of an obstacle.</summary>
    PieceMeetsObstacle,
}

/// <param name="Other">The other piece, if two are involved.</param>
/// <param name="Obstacle">The obstacle, if one is involved.</param>
public sealed record RoomWarning(RoomWarningKind Kind, RoomItemId Instance, RoomItemId? Other = null, RoomItemId? Obstacle = null);

/// <summary>
/// Finds pieces of furniture that collide. Nothing is refused: a piece may stand where it does not fit, and the warning
/// says so. Touching is not colliding: overlaps of less than half a millimeter do not count.
/// </summary>
public static class RoomChecks
{
    public const double Tolerance = 0.5;

    public static IReadOnlyList<RoomWarning> Find(Room room, RoomGeometry geometry, IReadOnlyList<PlacedInstance> pieces)
    {
        var warnings = new List<RoomWarning>();
        for (var i = 0; i < pieces.Count; i++)
            for (var j = i + 1; j < pieces.Count; j++)
                if (Heights(pieces[i].Bottom, pieces[i].Top, pieces[j].Bottom, pieces[j].Top)
                    && Overlap(pieces[i].Footprint, pieces[j].Footprint))
                    warnings.Add(new(RoomWarningKind.PiecesOverlap, pieces[i].Instance.Id, pieces[j].Instance.Id));

        foreach (var piece in pieces)
        {
            if (!Inside(piece.Footprint, geometry)) warnings.Add(new(RoomWarningKind.PieceInWall, piece.Instance.Id));
            foreach (var obstacle in room.Obstacles)
            {
                var block = geometry.BlockOf(obstacle);
                if (Heights(piece.Bottom, piece.Top, block.Bottom, block.Top) && Overlap(piece.Footprint, block.Corners))
                    warnings.Add(new(RoomWarningKind.PieceMeetsObstacle, piece.Instance.Id, Obstacle: obstacle.Id));
            }
        }

        return warnings;
    }

    private static bool Heights(decimal bottomA, decimal topA, decimal bottomB, decimal topB) =>
        (double)Math.Min(topA, topB) - (double)Math.Max(bottomA, bottomB) > Tolerance;

    /// <summary>Convex areas overlap if no edge of either separates them by more than the tolerance (separating axes).</summary>
    public static bool Overlap(IReadOnlyList<Point2> a, IReadOnlyList<Point2> b)
    {
        foreach (var polygon in new[] { a, b })
            for (var i = 0; i < polygon.Count; i++)
            {
                var (p, q) = (polygon[i], polygon[(i + 1) % polygon.Count]);
                var (nx, ny) = ((double)(q.Y - p.Y), -(double)(q.X - p.X));
                var length = Math.Sqrt(nx * nx + ny * ny);
                if (length == 0) continue;
                (nx, ny) = (nx / length, ny / length);
                var (minA, maxA) = Project(a, nx, ny);
                var (minB, maxB) = Project(b, nx, ny);
                if (Math.Min(maxA, maxB) - Math.Max(minA, minB) <= Tolerance) return false;
            }

        return true;
    }

    private static (double Min, double Max) Project(IReadOnlyList<Point2> polygon, double nx, double ny)
    {
        var values = polygon.Select(p => (double)p.X * nx + (double)p.Y * ny).ToList();
        return (values.Min(), values.Max());
    }

    /// <summary>
    /// The footprint is on the floor: every corner inside the room or on a wall, and no wall passes through it, which a
    /// piece across the inner corner of an L-shaped room would have.
    /// </summary>
    public static bool Inside(IReadOnlyList<Point2> footprint, RoomGeometry room)
    {
        var floor = room.Floor;
        if (footprint.Any(p => !InsideOrOn(p, floor))) return false;
        return !room.Walls.Any(w => Crosses(footprint, w.Start, w.End));
    }

    /// <summary>
    /// The wall runs through the inside of the convex footprint: the part of it within the footprint has its middle more
    /// than the tolerance inside. A wall that only touches an edge, as behind a piece against it, does not.
    /// </summary>
    private static bool Crosses(IReadOnlyList<Point2> footprint, Point2 a, Point2 b)
    {
        var p = footprint.Select(x => ((double)x.X, (double)x.Y)).ToList();
        var area = 0.0;
        for (var i = 0; i < p.Count; i++) area += p[i].Item1 * p[(i + 1) % p.Count].Item2 - p[(i + 1) % p.Count].Item1 * p[i].Item2;
        var sign = area >= 0 ? 1.0 : -1.0;

        // Distance inside the edge i, positive inside.
        double Inside(int i, double x, double y)
        {
            var (x1, y1) = p[i];
            var (x2, y2) = p[(i + 1) % p.Count];
            var length = Math.Sqrt((x2 - x1) * (x2 - x1) + (y2 - y1) * (y2 - y1));
            return length == 0 ? double.MaxValue : sign * ((x2 - x1) * (y - y1) - (y2 - y1) * (x - x1)) / length;
        }

        var (ax, ay, bx, by) = ((double)a.X, (double)a.Y, (double)b.X, (double)b.Y);
        var (t0, t1) = (0.0, 1.0);
        for (var i = 0; i < p.Count; i++)
        {
            var (da, db) = (Inside(i, ax, ay), Inside(i, bx, by));
            if (da < 0 && db < 0) return false;
            if (da < 0) t0 = Math.Max(t0, da / (da - db));
            else if (db < 0) t1 = Math.Min(t1, da / (da - db));
        }

        if (t0 >= t1) return false;
        var t = (t0 + t1) / 2;
        var (mx, my) = (ax + t * (bx - ax), ay + t * (by - ay));
        return Enumerable.Range(0, p.Count).All(i => Inside(i, mx, my) > Tolerance);
    }

    private static bool InsideOrOn(Point2 p, IReadOnlyList<Point2> polygon)
    {
        var (x, y) = ((double)p.X, (double)p.Y);
        var inside = false;
        for (int i = 0, j = polygon.Count - 1; i < polygon.Count; j = i++)
        {
            var (xi, yi, xj, yj) = ((double)polygon[i].X, (double)polygon[i].Y, (double)polygon[j].X, (double)polygon[j].Y);
            if (DistanceToSegment(x, y, xi, yi, xj, yj) <= Tolerance) return true;
            if ((yi > y) != (yj > y) && x < (xj - xi) * (y - yi) / (yj - yi) + xi) inside = !inside;
        }

        return inside;
    }

    private static double DistanceToSegment(double x, double y, double ax, double ay, double bx, double by)
    {
        var (dx, dy) = (bx - ax, by - ay);
        var lengthSquared = dx * dx + dy * dy;
        var t = lengthSquared == 0 ? 0 : Math.Clamp(((x - ax) * dx + (y - ay) * dy) / lengthSquared, 0, 1);
        var (px, py) = (ax + t * dx - x, ay + t * dy - y);
        return Math.Sqrt(px * px + py * py);
    }
}

/// <summary>Where a dragged piece goes: onto a wall near it, next to the pieces on that wall, or free.</summary>
public static class RoomSnapping
{
    /// <summary>
    /// The placement of a piece whose middle is dragged to a point of the plan. If its back is within the tolerance of a
    /// wall, it stands against that wall, turned to the room, and its sides snap to the ends of the wall and to the sides
    /// of the other pieces against it. Otherwise it stands free, turned as it was. Distances are rounded to whole mm.
    /// </summary>
    /// <param name="others">The other pieces, with the space their designs take.</param>
    /// <param name="tolerance">How far, in mm, it snaps.</param>
    public static InstancePlacement Drag(
        RoomGeometry room, PlacedInstance moving, Box extents, Point2 middle, decimal tolerance,
        IReadOnlyList<(PlacedInstance Piece, Box Extents)> others)
    {
        var width = extents.Max.X - extents.Min.X;
        var depth = extents.Max.Y - extents.Min.Y;
        var (cx, cy) = ((double)middle.X, (double)middle.Y);

        (PlacedWall Wall, double Along, double Miss)? best = null;
        foreach (var w in room.Walls)
        {
            if (w.Length == 0m) continue;
            var (ux, uy) = ((double)(w.End.X - w.Start.X) / (double)w.Length, (double)(w.End.Y - w.Start.Y) / (double)w.Length);
            var (rx, ry) = (cx - (double)w.Start.X, cy - (double)w.Start.Y);
            var t = rx * ux + ry * uy;
            var inward = -rx * uy + ry * ux;
            var miss = Math.Abs(inward - (double)depth / 2);
            if (inward <= 0 || miss > (double)tolerance) continue;
            if (t < -(double)(width / 2 + tolerance) || t > (double)(w.Length + width / 2 + tolerance)) continue;
            if (best is null || miss < best.Value.Miss) best = (w, t, miss);
        }

        if (best is { } b)
        {
            // Against the wall its right side, seen from the front, is at the start: the middle is half a width further.
            var along = (decimal)b.Along - width / 2;
            var candidates = new List<decimal> { 0m, b.Wall.Length - width };
            foreach (var (piece, e) in others)
                if (piece.Instance.Placement is WallPlacement p && p.Wall == b.Wall.Wall.Id)
                {
                    candidates.Add(p.Along + (e.Max.X - e.Min.X));
                    candidates.Add(p.Along - width);
                }

            var snapped = candidates.Where(c => Math.Abs(c - along) <= tolerance).OrderBy(c => Math.Abs(c - along)).Cast<decimal?>().FirstOrDefault();
            return new WallPlacement(b.Wall.Wall.Id, Math.Round(snapped ?? along, MidpointRounding.AwayFromZero), 0m);
        }

        // Free: the middle of the extents goes to the point, the angle stays.
        var (cos, sin) = InstanceGeometry.CosSin(moving.Angle);
        var (mx, my) = ((extents.Min.X + extents.Max.X) / 2, (extents.Min.Y + extents.Max.Y) / 2);
        return new FreePlacement(Math.Round(middle.X - (mx * cos - my * sin), MidpointRounding.AwayFromZero),
            Math.Round(middle.Y - (mx * sin + my * cos), MidpointRounding.AwayFromZero),
            moving.Angle);
    }
}
