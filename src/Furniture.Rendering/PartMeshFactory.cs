using System.Numerics;
using Furniture.Core.Parts;
using HelixToolkit.Geometry;
using HelixToolkit.SharpDX;
using MeshGeometry3D = HelixToolkit.SharpDX.MeshGeometry3D;

namespace Furniture.Rendering;

/// <summary>Turns parts into display geometry. The only place that converts sizes to float.</summary>
public static class PartMeshFactory
{
    public static MeshGeometry3D CreateMesh(Part part)
    {
        var (center, size) = CenterAndSize(part);
        var builder = new MeshBuilder();
        builder.AddBox(center, size.X, size.Y, size.Z);
        return builder.ToMeshGeometry3D();
    }

    public static LineGeometry3D CreateOutline(Part part)
    {
        var (center, size) = CenterAndSize(part);
        var builder = new LineBuilder();
        builder.AddBox(center, size.X, size.Y, size.Z);
        return builder.ToLineGeometry3D();
    }

    private static (Vector3 Center, Vector3 Size) CenterAndSize(Part part)
    {
        var min = ToVector(part.Bounds.Min);
        var max = ToVector(part.Bounds.Max);
        return ((min + max) / 2, max - min);
    }

    private static Vector3 ToVector(Point3 p) => new((float)p.X, (float)p.Y, (float)p.Z);
}
