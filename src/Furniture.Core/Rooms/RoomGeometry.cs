namespace Furniture.Core.Rooms;

/// <summary>A wall as it lies in the plan. Start and end are on the inner face.</summary>
/// <param name="Length">Of the inner face. For the last wall it is calculated, so that the room closes.</param>
/// <param name="Angle">The corner at the start, inside the room, in degrees.</param>
/// <param name="OuterStart">The outer corner at the start, where the outer faces of the two walls meet.</param>
public sealed record PlacedWall(
    Wall Wall, int Number, Point2 Start, Point2 End, decimal Length, decimal Angle, Point2 OuterStart, Point2 OuterEnd)
{
    /// <summary>The point on the inner face at a distance from the start.</summary>
    public Point2 At(decimal distance) => Along(Start, distance, 0m);

    /// <summary>A point at a distance from the start, and a distance into the room (negative: into the wall).</summary>
    public Point2 Along(Point2 from, decimal distance, decimal inward)
    {
        if (Length == 0m) return from;
        var (ux, uy) = ((End.X - Start.X) / Length, (End.Y - Start.Y) / Length);
        return new Point2(RoomGeometry.Round(from.X + ux * distance - uy * inward), RoomGeometry.Round(from.Y + uy * distance + ux * inward));
    }
}

/// <summary>A straight block of wall or an obstacle: a four-cornered area of the plan from a bottom to a top height.</summary>
/// <param name="Corners">In order around the area.</param>
public sealed record RoomBlock(IReadOnlyList<Point2> Corners, decimal Bottom, decimal Top);

/// <summary>Where the walls of a room are. Calculated from the measurements, never stored.</summary>
/// <param name="Walls">In the order of the room.</param>
/// <param name="MeasuredLastLength">What was measured for the last wall, to compare with the calculated one.</param>
public sealed record RoomGeometry(IReadOnlyList<PlacedWall> Walls, decimal MeasuredLastLength)
{
    public const decimal Precision = 0.01m;

    /// <summary>The corners of the floor, counterclockwise.</summary>
    public IReadOnlyList<Point2> Floor => Walls.Select(w => w.Start).ToList();

    /// <summary>Calculated minus measured length of the last wall.</summary>
    public decimal LastWallDifference => Walls[^1].Length - MeasuredLastLength;

    public static decimal Round(decimal value) => Math.Round(value / Precision) * Precision;

    private static decimal Round(double value) => Round((decimal)value);

    /// <summary>
    /// The first wall starts at 0, 0 along X. Each next wall turns left by 180° minus the corner at its start. The last
    /// wall goes back to the start, so its length and both of its corners are calculated.
    /// </summary>
    public static RoomGeometry Of(Room room)
    {
        var walls = room.Walls;
        var corners = new List<Point2> { new(0m, 0m) };
        var direction = 0.0;
        for (var i = 0; i + 1 < walls.Count; i++)
        {
            if (i > 0) direction += 180.0 - (double)walls[i].Angle;
            var radians = direction * Math.PI / 180.0;
            var from = corners[^1];
            corners.Add(new Point2(
                Round((double)from.X + (double)walls[i].Length * Math.Cos(radians)),
                Round((double)from.Y + (double)walls[i].Length * Math.Sin(radians))));
        }

        var n = walls.Count;
        var outer = Enumerable.Range(0, n).Select(i => OuterCorner(corners, walls, i)).ToList();
        var placed = new List<PlacedWall>();
        for (var i = 0; i < n; i++)
        {
            var (start, end) = (corners[i], corners[(i + 1) % n]);
            var length = Round((decimal)Distance(start, end));
            var angle = i is 0 || i == n - 1 ? Corner(corners[(i + n - 1) % n], start, end) : walls[i].Angle;
            placed.Add(new PlacedWall(walls[i], i + 1, start, end, length, angle, outer[i], outer[(i + 1) % n]));
        }

        return new RoomGeometry(placed, walls[^1].Length);
    }

    private static double Distance(Point2 a, Point2 b) => Math.Sqrt(Square((double)(b.X - a.X)) + Square((double)(b.Y - a.Y)));

    private static double Square(double v) => v * v;

    /// <summary>The corner at b, inside the room, between a to b and b to c.</summary>
    private static decimal Corner(Point2 a, Point2 b, Point2 c)
    {
        var incoming = Math.Atan2((double)(b.Y - a.Y), (double)(b.X - a.X));
        var outgoing = Math.Atan2((double)(c.Y - b.Y), (double)(c.X - b.X));
        var turn = (outgoing - incoming) * 180.0 / Math.PI;
        while (turn <= -180.0) turn += 360.0;
        while (turn > 180.0) turn -= 360.0;
        return Round((decimal)(180.0 - turn));
    }

    /// <summary>Where the outer faces of the wall before corner i and the wall after it meet.</summary>
    private static Point2 OuterCorner(List<Point2> corners, IReadOnlyList<Wall> walls, int i)
    {
        var n = corners.Count;
        var (a, b, c) = (corners[(i + n - 1) % n], corners[i], corners[(i + 1) % n]);
        var (t1, t2) = ((double)walls[(i + n - 1) % n].Thickness, (double)walls[i].Thickness);

        // Outward is to the right of a wall: (dy, -dx).
        var (d1x, d1y) = Unit(a, b);
        var (d2x, d2y) = Unit(b, c);
        var (p1x, p1y) = ((double)b.X + d1y * t1, (double)b.Y - d1x * t1);
        var (p2x, p2y) = ((double)b.X + d2y * t2, (double)b.Y - d2x * t2);
        var cross = d1x * d2y - d1y * d2x;

        // Straight on, or nearly: the outer faces do not meet in one point.
        if (Math.Abs(cross) < 1e-9) return new Point2(Round(p2x), Round(p2y));
        var s = ((p2x - p1x) * d2y - (p2y - p1y) * d2x) / cross;
        return new Point2(Round(p1x + d1x * s), Round(p1y + d1y * s));
    }

    private static (double X, double Y) Unit(Point2 a, Point2 b)
    {
        var (dx, dy) = ((double)(b.X - a.X), (double)(b.Y - a.Y));
        var length = Math.Sqrt(dx * dx + dy * dy);
        return length == 0 ? (1, 0) : (dx / length, dy / length);
    }

    /// <summary>Twice the area of the floor, positive if the walls go counterclockwise.</summary>
    public decimal SignedArea2
    {
        get
        {
            var f = Floor;
            var sum = 0m;
            for (var i = 0; i < f.Count; i++)
            {
                var (p, q) = (f[i], f[(i + 1) % f.Count]);
                sum += p.X * q.Y - q.X * p.Y;
            }

            return sum;
        }
    }

    /// <summary>The floor area in mm².</summary>
    public decimal Area => SignedArea2 / 2m;

    /// <summary>True if no two walls cross or lie on each other.</summary>
    public bool IsSimple
    {
        get
        {
            var n = Walls.Count;
            for (var i = 0; i < n; i++)
                for (var j = i + 1; j < n; j++)
                {
                    var adjacent = j == i + 1 || (i == 0 && j == n - 1);
                    if (adjacent ? Overlap(Walls[i], Walls[j]) : Cross(Walls[i], Walls[j])) return false;
                }

            return true;
        }
    }

    /// <summary>Two walls that meet at a corner fold back onto each other.</summary>
    private static bool Overlap(PlacedWall a, PlacedWall b) =>
        (a.End == b.Start ? b.Angle : a.Angle) is var corner && (corner <= 0m || corner >= 360m);

    private static bool Cross(PlacedWall a, PlacedWall b)
    {
        static double Side(Point2 p, Point2 q, Point2 r) =>
            (double)(q.X - p.X) * (double)(r.Y - p.Y) - (double)(q.Y - p.Y) * (double)(r.X - p.X);
        static bool On(Point2 p, Point2 q, Point2 r) =>
            Math.Min(p.X, q.X) <= r.X && r.X <= Math.Max(p.X, q.X) && Math.Min(p.Y, q.Y) <= r.Y && r.Y <= Math.Max(p.Y, q.Y);

        var (d1, d2) = (Side(b.Start, b.End, a.Start), Side(b.Start, b.End, a.End));
        var (d3, d4) = (Side(a.Start, a.End, b.Start), Side(a.Start, a.End, b.End));
        if (((d1 > 0 && d2 < 0) || (d1 < 0 && d2 > 0)) && ((d3 > 0 && d4 < 0) || (d3 < 0 && d4 > 0))) return true;
        return (d1 == 0 && On(b.Start, b.End, a.Start)) || (d2 == 0 && On(b.Start, b.End, a.End))
            || (d3 == 0 && On(a.Start, a.End, b.Start)) || (d4 == 0 && On(a.Start, a.End, b.End));
    }

    /// <summary>
    /// The walls as blocks for drawing: each wall is cut where its doors and windows are, with the wall below and above
    /// each opening. The blocks at the ends of a wall reach the outer corners.
    /// </summary>
    public IReadOnlyList<RoomBlock> WallBlocks(Room room)
    {
        var blocks = new List<RoomBlock>();
        foreach (var w in Walls)
        {
            var openings = room.Openings.Where(o => o.Wall == w.Wall.Id).OrderBy(o => o.Offset).ToList();
            var t = 0m;
            foreach (var o in openings)
            {
                if (o.Offset > t) blocks.Add(Piece(w, t, o.Offset, 0m, room.Height));
                if (o.Sill > 0m) blocks.Add(Piece(w, o.Offset, o.Offset + o.Width, 0m, o.Sill));
                if (o.Sill + o.Height < room.Height) blocks.Add(Piece(w, o.Offset, o.Offset + o.Width, o.Sill + o.Height, room.Height));
                t = Math.Max(t, o.Offset + o.Width);
            }

            if (t < w.Length) blocks.Add(Piece(w, t, w.Length, 0m, room.Height));
        }

        return blocks;
    }

    private static RoomBlock Piece(PlacedWall w, decimal from, decimal to, decimal bottom, decimal top)
    {
        var thickness = w.Wall.Thickness;
        var outerFrom = from == 0m ? w.OuterStart : w.Along(w.Start, from, -thickness);
        var outerTo = to == w.Length ? w.OuterEnd : w.Along(w.Start, to, -thickness);
        return new RoomBlock([w.At(from), w.At(to), outerTo, outerFrom], bottom, top);
    }

    /// <summary>An obstacle as a block: on the inner face, coming out into the room.</summary>
    public RoomBlock BlockOf(Obstacle o)
    {
        var w = Walls.First(x => x.Wall.Id == o.Wall);
        return new RoomBlock(
        [
            w.At(o.Offset), w.At(o.Offset + o.Width),
            w.Along(w.Start, o.Offset + o.Width, o.Depth), w.Along(w.Start, o.Offset, o.Depth),
        ], o.Elevation, o.Elevation + o.Height);
    }
}
