using System.Numerics;
using Furniture.Core.Rooms;
using HelixToolkit.Geometry;
using HelixToolkit.SharpDX;
using MeshGeometry3D = HelixToolkit.SharpDX.MeshGeometry3D;

namespace Furniture.Rendering;

/// <summary>Turns a room into display geometry: the floor, the walls with their openings, and the obstacles.</summary>
public static class RoomMeshFactory
{
    /// <summary>The floor, at height 0. The corners go counterclockwise, so the floor faces up.</summary>
    public static MeshGeometry3D CreateFloor(RoomGeometry room)
    {
        var corners = room.Floor.Select(p => new Vector2((float)p.X, (float)p.Y)).ToList();
        var builder = new MeshBuilder(true, false, false);
        foreach (var p in corners)
        {
            builder.Positions.Add(new Vector3(p, 0f));
            builder.Normals!.Add(Vector3.UnitZ);
        }

        foreach (var (a, b, c) in Triangulate(corners))
        {
            builder.TriangleIndices.Add(a);
            builder.TriangleIndices.Add(b);
            builder.TriangleIndices.Add(c);
        }

        return builder.ToMeshGeometry3D();
    }

    /// <summary>Blocks of wall or obstacles, each a four-cornered area of the plan raised from its bottom to its top.</summary>
    public static MeshGeometry3D? CreateBlocks(IEnumerable<RoomBlock> blocks)
    {
        var builder = new MeshBuilder(true, false, false);
        foreach (var block in blocks)
        {
            var corners = block.Corners.Select(p => new Vector2((float)p.X, (float)p.Y)).ToList();
            if (SignedArea(corners) < 0f) corners.Reverse();
            var (bottom, top) = ((float)block.Bottom, (float)block.Top);

            Face(corners.Select(c => new Vector3(c, top)).ToList(), Vector3.UnitZ);
            Face(corners.Select(c => new Vector3(c, bottom)).Reverse().ToList(), -Vector3.UnitZ);
            for (var i = 0; i < corners.Count; i++)
            {
                var (a, b) = (corners[i], corners[(i + 1) % corners.Count]);
                var side = b - a;
                if (side.LengthSquared() == 0f) continue;
                var normal = Vector3.Normalize(new Vector3(side.Y, -side.X, 0f));
                Face([new(a, bottom), new(b, bottom), new(b, top), new(a, top)], normal);
            }
        }

        return builder.Positions.Count == 0 ? null : builder.ToMeshGeometry3D();

        // A convex face, as a fan of triangles.
        void Face(IReadOnlyList<Vector3> points, Vector3 normal)
        {
            var start = builder.Positions.Count;
            foreach (var p in points)
            {
                builder.Positions.Add(p);
                builder.Normals!.Add(normal);
            }

            for (var i = 1; i + 1 < points.Count; i++)
            {
                builder.TriangleIndices.Add(start);
                builder.TriangleIndices.Add(start + i);
                builder.TriangleIndices.Add(start + i + 1);
            }
        }
    }

    private static float SignedArea(IReadOnlyList<Vector2> p)
    {
        var sum = 0f;
        for (var i = 0; i < p.Count; i++) sum += p[i].X * p[(i + 1) % p.Count].Y - p[(i + 1) % p.Count].X * p[i].Y;
        return sum / 2f;
    }

    /// <summary>
    /// Triangles of a simple polygon whose corners go counterclockwise, by cutting off ears: a corner that turns left
    /// and has no other corner inside its triangle.
    /// </summary>
    public static IReadOnlyList<(int A, int B, int C)> Triangulate(IReadOnlyList<Vector2> polygon)
    {
        var left = Enumerable.Range(0, polygon.Count).ToList();
        var triangles = new List<(int, int, int)>();
        var guard = 0;
        while (left.Count > 3 && guard++ < polygon.Count * polygon.Count)
        {
            for (var i = 0; i < left.Count; i++)
            {
                var (a, b, c) = (left[(i + left.Count - 1) % left.Count], left[i], left[(i + 1) % left.Count]);
                if (Cross(polygon[a], polygon[b], polygon[c]) <= 0f) continue;
                if (left.Any(j => j != a && j != b && j != c && Inside(polygon[j], polygon[a], polygon[b], polygon[c]))) continue;
                triangles.Add((a, b, c));
                left.RemoveAt(i);
                break;
            }
        }

        if (left.Count == 3) triangles.Add((left[0], left[1], left[2]));
        return triangles;
    }

    private static float Cross(Vector2 a, Vector2 b, Vector2 c) => (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);

    private static bool Inside(Vector2 p, Vector2 a, Vector2 b, Vector2 c) =>
        Cross(a, b, p) >= 0f && Cross(b, c, p) >= 0f && Cross(c, a, p) >= 0f;
}
