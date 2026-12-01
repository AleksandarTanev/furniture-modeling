using System.Numerics;
using Furniture.Core.Fittings;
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

    /// <summary>Fittings are this much larger than their holes, so that the holes do not cover them.</summary>
    private const float FittingLift = 0.3f;

    private const float HighlightLift = 0.5f;
    private const float GrainLift = 0.5f;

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
    public static MeshGeometry3D? CreateHoles(IEnumerable<Part> parts, HolePurpose? purpose = null)
    {
        var builder = new MeshBuilder(true, false, false);
        foreach (var part in parts)
            foreach (var hole in part.AllOperations.OfType<Hole>().Where(h => purpose is null || h.Purpose == purpose))
                AddHole(builder, OperationGeometry.Place(part, hole));
        return builder.Positions.Count == 0 ? null : builder.ToMeshGeometry3D();
    }

    /// <summary>All fittings of one kind as one object, or null if there are none.</summary>
    public static MeshGeometry3D? CreateFittings(IEnumerable<FittingShape> shapes)
    {
        var builder = new MeshBuilder(true, false, false);
        foreach (var c in shapes.SelectMany(s => s.Cylinders))
            AddCylinder(builder, c.Axis, ToVector(c.From), ToVector(c.To), (float)c.Diameter / 2, FittingLift, FittingLift, FittingLift);
        return builder.Positions.Count == 0 ? null : builder.ToMeshGeometry3D();
    }

    /// <summary>The bands on the edges, as thick as they are and inside the finished size. Grooves cut through them.</summary>
    public static MeshGeometry3D? CreateBands(IEnumerable<Part> parts)
    {
        var builder = new MeshBuilder();
        foreach (var part in parts)
        {
            var cuts = part.AllOperations.OfType<Groove>().Select(g => OperationGeometry.Place(part, g)).ToList();
            foreach (var edge in Enum.GetValues<PartEdge>())
            {
                if (part.Banding[edge] is not { } band) continue;

                var axis = edge is PartEdge.Start or PartEdge.End ? part.Placement.LengthAxis : part.Placement.WidthAxis;
                var b = part.Bounds;
                var box = edge is PartEdge.End or PartEdge.Back
                    ? b with { Min = OperationGeometry.With(b.Min, axis, OperationGeometry.At(b.Max, axis) - band.Thickness) }
                    : b with { Max = OperationGeometry.With(b.Max, axis, OperationGeometry.At(b.Min, axis) + band.Thickness) };
                AddCells(builder, box, cuts.Where(c => c.Overlaps(box)).Select(c => Common(c, box)).ToList());
            }
        }

        return builder.Positions.Count == 0 ? null : builder.ToMeshGeometry3D();
    }

    /// <summary>An arrow with two heads on both large faces, along the grain, or null if no part has grain.</summary>
    public static LineGeometry3D? CreateGrain(IEnumerable<Part> parts)
    {
        var builder = new LineBuilder();
        var any = false;
        foreach (var part in parts.Where(p => p.Grain != GrainDirection.None))
        {
            any = true;
            var isLength = part.Grain == GrainDirection.AlongLength;
            var (along, across) = isLength
                ? (part.Placement.LengthAxis, part.Placement.WidthAxis) : (part.Placement.WidthAxis, part.Placement.LengthAxis);
            var (length, width) = isLength
                ? ((float)part.Size.Length, (float)part.Size.Width) : ((float)part.Size.Width, (float)part.Size.Length);
            var normal = OperationGeometry.FrameOf(part, PartFace.Low).Normal;
            var (center, size) = CenterAndSize(part.Bounds);
            var half = Unit(along) * (length * 0.3f);
            var head = Math.Min(Math.Min(length, width) * 0.15f, 40f);
            var away = Unit(normal) * (Vector3.Dot(size, Unit(normal)) / 2 + GrainLift);
            foreach (var middle in new[] { center - away, center + away })
            {
                builder.AddLine(middle - half, middle + half);
                foreach (var direction in new[] { 1f, -1f })
                {
                    var tip = middle + half * direction;
                    var back = tip - Unit(along) * (head * direction);
                    builder.AddLine(tip, back + Unit(across) * (head / 2));
                    builder.AddLine(tip, back - Unit(across) * (head / 2));
                }
            }
        }

        return any ? builder.ToLineGeometry3D() : null;
    }

    /// <summary>A hole or groove a little larger than it is, to make it stand out.</summary>
    public static MeshGeometry3D CreateHighlight(Part part, Operation operation)
    {
        var builder = new MeshBuilder(true, false, false);
        if (operation is Groove groove)
        {
            var (center, size) = CenterAndSize(OperationGeometry.Place(part, groove));
            builder.AddBox(center, size.X + 2 * HighlightLift, size.Y + 2 * HighlightLift, size.Z + 2 * HighlightLift);
        }
        else
        {
            var hole = OperationGeometry.Place(part, (Hole)operation);
            var start = ToVector(hole.Start);
            var end = start + Unit(hole.Axis) * (hole.IsPositive ? (float)hole.Depth : -(float)hole.Depth);
            var (low, high) = hole.IsPositive ? (start, end) : (end, start);
            AddCylinder(builder, hole.Axis, low, high, (float)hole.Diameter / 2, HighlightLift, HighlightLift, HighlightLift);
        }

        return builder.ToMeshGeometry3D();
    }

    private static Box Common(Box a, Box b) => new(
        new(Math.Max(a.Min.X, b.Min.X), Math.Max(a.Min.Y, b.Min.Y), Math.Max(a.Min.Z, b.Min.Z)),
        new(Math.Min(a.Max.X, b.Max.X), Math.Min(a.Max.Y, b.Max.Y), Math.Min(a.Max.Z, b.Max.Z)));

    private static Vector3 Unit(Axis axis) =>
        axis switch { Axis.X => Vector3.UnitX, Axis.Y => Vector3.UnitY, _ => Vector3.UnitZ };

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
        var low = ToVector(hole.Start);
        var high = low + Unit(hole.Axis) * (hole.IsPositive ? (float)hole.Depth : -(float)hole.Depth);
        var (liftLow, liftHigh) = (HoleLift, hole.IsThrough ? HoleLift : 0f);
        if (!hole.IsPositive) (low, high, liftLow, liftHigh) = (high, low, liftHigh, liftLow);
        AddCylinder(builder, hole.Axis, low, high, (float)hole.Diameter / 2, liftLow, liftHigh, 0f);
    }

    private static void AddCylinder(
        MeshBuilder builder, Axis axis, Vector3 low, Vector3 high, float radius, float liftLow, float liftHigh, float liftRadius)
    {
        var (direction, across, up) = axis switch
        {
            Axis.X => (Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ),
            Axis.Y => (Vector3.UnitY, Vector3.UnitZ, Vector3.UnitX),
            _ => (Vector3.UnitZ, Vector3.UnitX, Vector3.UnitY),
        };
        radius += liftRadius;
        low -= direction * liftLow;
        high += direction * liftHigh;

        var first = builder.Positions.Count;
        builder.Positions.Add(low);
        builder.Normals!.Add(-direction);
        builder.Positions.Add(high);
        builder.Normals.Add(direction);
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
