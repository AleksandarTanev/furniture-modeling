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
    private const int HoleSegments = 20;

    /// <summary>The part with its grooves cut out. Holes are drawn separately.</summary>
    public static MeshGeometry3D CreateMesh(Part part)
    {
        var builder = new MeshBuilder();
        var cuts = part.Operations.OfType<Groove>().Select(g => OperationGeometry.Place(part, g)).ToList();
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

    /// <summary>The holes as cylinders, or null if there are none.</summary>
    public static MeshGeometry3D? CreateHoles(Part part)
    {
        var holes = part.Operations.OfType<Hole>().Concat(part.JointHoles).Select(h => OperationGeometry.Place(part, h)).ToList();
        if (holes.Count == 0) return null;

        var builder = new MeshBuilder();
        foreach (var hole in holes)
        {
            var direction = (hole.IsPositive ? 1 : -1) * (hole.Axis switch
            {
                Axis.X => Vector3.UnitX,
                Axis.Y => Vector3.UnitY,
                _ => Vector3.UnitZ,
            });
            var start = ToVector(hole.Start);
            var end = start + direction * ((float)hole.Depth + (hole.IsThrough ? HoleLift : 0f));
            builder.AddCylinder(start - direction * HoleLift, end, (float)hole.Diameter / 2, HoleSegments, true, true);
        }

        return builder.ToMeshGeometry3D();
    }

    public static LineGeometry3D CreateOutline(Part part)
    {
        var builder = new LineBuilder();
        foreach (var box in part.Operations.OfType<Groove>().Select(g => OperationGeometry.Place(part, g)).Prepend(part.Bounds))
        {
            var (center, size) = CenterAndSize(box);
            builder.AddBox(center, size.X, size.Y, size.Z);
        }

        return builder.ToLineGeometry3D();
    }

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
