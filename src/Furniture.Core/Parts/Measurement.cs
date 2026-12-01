namespace Furniture.Core.Parts;

/// <summary>The exact distance between two points of the cabinet.</summary>
public readonly record struct Measurement(Point3 From, Point3 To)
{
    public decimal X => Math.Abs(To.X - From.X);

    public decimal Y => Math.Abs(To.Y - From.Y);

    public decimal Z => Math.Abs(To.Z - From.Z);

    /// <summary>Straight distance, rounded to a tenth. Exact if the points differ along one axis only.</summary>
    public decimal Distance
    {
        get
        {
            if (Y == 0 && Z == 0) return X;
            if (X == 0 && Z == 0) return Y;
            if (X == 0 && Y == 0) return Z;
            return Math.Round((decimal)Math.Sqrt((double)(X * X + Y * Y + Z * Z)), 1, MidpointRounding.AwayFromZero);
        }
    }

    public static bool IsCorner(Part part, Point3 point)
    {
        var (min, max) = (part.Bounds.Min, part.Bounds.Max);
        return (point.X == min.X || point.X == max.X) && (point.Y == min.Y || point.Y == max.Y)
            && (point.Z == min.Z || point.Z == max.Z);
    }

    /// <summary>The 8 corners and 12 edge centers of a part.</summary>
    public static IEnumerable<Point3> SnapPoints(Part part)
    {
        var (min, max) = (part.Bounds.Min, part.Bounds.Max);
        for (var x = 0; x <= 2; x++)
            for (var y = 0; y <= 2; y++)
                for (var z = 0; z <= 2; z++)
                {
                    var centers = (x == 1 ? 1 : 0) + (y == 1 ? 1 : 0) + (z == 1 ? 1 : 0);
                    if (centers <= 1) yield return new Point3(At(min.X, max.X, x), At(min.Y, max.Y, y), At(min.Z, max.Z, z));
                }

        static decimal At(decimal min, decimal max, int half) => min + (max - min) * half / 2;
    }
}
