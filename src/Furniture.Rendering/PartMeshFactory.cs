using System.Numerics;
using Furniture.Core.Parts;
using HelixToolkit.Geometry;
using HelixToolkit.SharpDX;
using MeshGeometry3D = HelixToolkit.SharpDX.MeshGeometry3D;
using Axis = Furniture.Core.Parts.Axis;

namespace Furniture.Rendering;

/// <summary>Turns parts into display geometry. The only place that converts sizes to float.</summary>
public static class PartMeshFactory
{
    /// <summary>Lifts the mouth of a hole off the surface, so that the surface does not hide it.</summary>
    private const float HoleLift = 0.2f;
    private const int HoleSegments = 12;

    /// <summary>The part with its grooves cut out. Holes are drawn separately.</summary>
    public static MeshGeometry3D CreateMesh(Part part)
    {
        var builder = new MeshBuilder();
        var cuts = part.AllOperations.OfType<Groove>().Select(g => OperationGeometry.Place(part, g)).ToList();
        if (cuts.Count == 0)
        {
            var (center, size) = CenterAndSize(part.Bounds);
            builder.AddBox(center, size.X, size.Y, size.Z);
        }
        else
        {
            AddCells(builder, part.Bounds, cuts);
        }

        return builder.ToMeshGeometry3D();
    }

    public static MeshGeometry3D? CreateHoles(Part part) => CreateHoles([part]);

    /// <summary>All holes of several parts as one object, or null if there are none.</summary>
    /// <remarks>A cabinet can have thousands of holes, so the triangles are written directly.</remarks>
    public static MeshGeometry3D? CreateHoles(IEnumerable<Part> parts)
    {
        var builder = new MeshBuilder(true, false, false);
        foreach (var part in parts)
            foreach (var hole in part.AllOperations.OfType<Hole>())
                AddHole(builder, OperationGeometry.Place(part, hole));
        return builder.Positions.Count == 0 ? null : builder.ToMeshGeometry3D();
    }

    public static LineGeometry3D CreateOutline(Part part) => CreateOutlines([part]);

    /// <summary>The edges of several parts and their grooves as one object.</summary>
    public static LineGeometry3D CreateOutlines(IEnumerable<Part> parts)
    {
        var builder = new LineBuilder();
        foreach (var part in parts)
        {
            foreach (var box in part.AllOperations.OfType<Groove>().Select(g => OperationGeometry.Place(part, g)).Prepend(part.Bounds))
            {
                var (center, size) = CenterAndSize(box);
                builder.AddBox(center, size.X, size.Y, size.Z);
            }
        }

        return builder.ToLineGeometry3D();
    }

    /// <summary>A closed cylinder, a little longer than the hole at its mouth, and at its end if it goes through.</summary>
    private static void AddHole(MeshBuilder builder, PlacedHole hole)
    {
        var (direction, across, up) = hole.Axis switch
        {
            Axis.X => (Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ),
            Axis.Y => (Vector3.UnitY, Vector3.UnitZ, Vector3.UnitX),
            _ => (Vector3.UnitZ, Vector3.UnitX, Vector3.UnitY),
        };
        var low = ToVector(hole.Start);
        var high = low + direction * (hole.IsPositive ? (float)hole.Depth : -(float)hole.Depth);
        var (liftLow, liftHigh) = (HoleLift, hole.IsThrough ? HoleLift : 0f);
        if (!hole.IsPositive) (low, high, liftLow, liftHigh) = (high, low, liftHigh, liftLow);
        low -= direction * liftLow;
        high += direction * liftHigh;

        var first = builder.Positions.Count;
        builder.Positions.Add(low);
        builder.Normals!.Add(-direction);
        builder.Positions.Add(high);
        builder.Normals.Add(direction);
        var radius = (float)hole.Diameter / 2;
        foreach (var (cos, sin) in Circle)
        {
            var normal = across * cos + up * sin;
            builder.Positions.Add(low + normal * radius);
            builder.Normals.Add(normal);
            builder.Positions.Add(high + normal * radius);
            builder.Normals.Add(normal);
        }

        // Across, up and direction are right-handed, so the circle runs counterclockwise seen from the high end.
        for (var i = 0; i < HoleSegments; i++)
        {
            var (a, b) = (first + 2 + 2 * i, first + 2 + 2 * ((i + 1) % HoleSegments));
            Triangle(a, b, b + 1);
            Triangle(a, b + 1, a + 1);
            Triangle(first, b, a);
            Triangle(first + 1, a + 1, b + 1);
        }

        void Triangle(int x, int y, int z)
        {
            builder.TriangleIndices.Add(x);
            builder.TriangleIndices.Add(y);
            builder.TriangleIndices.Add(z);
        }
    }

    private static readonly (float Cos, float Sin)[] Circle = Enumerable.Range(0, HoleSegments)
        .Select(i => ((float)Math.Cos(2 * Math.PI * i / HoleSegments), (float)Math.Sin(2 * Math.PI * i / HoleSegments))).ToArray();

    /// <summary>Divides the part at every side of every groove, and draws the surface of the cells that remain.</summary>
    private static void AddCells(MeshBuilder builder, Box part, List<Box> cuts)
    {
        var xs = Steps(b => b.Min.X, b => b.Max.X);
        var ys = Steps(b => b.Min.Y, b => b.Max.Y);
        var zs = Steps(b => b.Min.Z, b => b.Max.Z);
        var solid = new bool[xs.Count - 1, ys.Count - 1, zs.Count - 1];
        for (var x = 0; x < xs.Count - 1; x++)
            for (var y = 0; y < ys.Count - 1; y++)
                for (var z = 0; z < zs.Count - 1; z++)
                {
                    var cell = new Box(new(xs[x], ys[y], zs[z]), new(xs[x + 1], ys[y + 1], zs[z + 1]));
                    solid[x, y, z] = !cuts.Any(c => c.Overlaps(cell));
                }

        for (var x = 0; x < xs.Count - 1; x++)
            for (var y = 0; y < ys.Count - 1; y++)
                for (var z = 0; z < zs.Count - 1; z++)
                {
                    if (!solid[x, y, z]) continue;

                    var faces = default(BoxFaces);
                    if (!IsSolid(x - 1, y, z)) faces |= BoxFaces.NegativeX;
                    if (!IsSolid(x + 1, y, z)) faces |= BoxFaces.PositiveX;
                    if (!IsSolid(x, y - 1, z)) faces |= BoxFaces.NegativeY;
                    if (!IsSolid(x, y + 1, z)) faces |= BoxFaces.PositiveY;
                    if (!IsSolid(x, y, z - 1)) faces |= BoxFaces.NegativeZ;
                    if (!IsSolid(x, y, z + 1)) faces |= BoxFaces.PositiveZ;
                    if (faces == default) continue;

                    var (center, size) = CenterAndSize(
                        new Box(new(xs[x], ys[y], zs[z]), new(xs[x + 1], ys[y + 1], zs[z + 1])));
                    builder.AddBox(center, size.X, size.Y, size.Z, faces);
                }

        bool IsSolid(int x, int y, int z) =>
            x >= 0 && y >= 0 && z >= 0 && x < xs.Count - 1 && y < ys.Count - 1 && z < zs.Count - 1 && solid[x, y, z];

        List<decimal> Steps(Func<Box, decimal> min, Func<Box, decimal> max) =>
            cuts.Append(part).SelectMany(b => new[] { min(b), max(b) }).Distinct().Order().ToList();
    }

    private static (Vector3 Center, Vector3 Size) CenterAndSize(Box box)
    {
        var min = ToVector(box.Min);
        var max = ToVector(box.Max);
        return ((min + max) / 2, max - min);
    }

    private static Vector3 ToVector(Point3 p) => new((float)p.X, (float)p.Y, (float)p.Z);
}
