using System.Buffers.Binary;
using System.IO;
using System.Numerics;
using System.Text;
using Furniture.Core.Fittings;
using Furniture.Core.Parts;
using Xunit;

namespace Furniture.Rendering.Tests;

public class ModelMeshTests
{
    private static ModelData Text(string text) => new(Encoding.UTF8.GetBytes(text));

    /// <summary>A binary STL with the given triangles, written by hand: header, count, then normal and corners.</summary>
    private static ModelData Binary(params Vector3[][] triangles)
    {
        var bytes = new byte[84 + 50 * triangles.Length];
        Encoding.ASCII.GetBytes("solid looks like text but is binary").CopyTo(bytes, 0);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(80), (uint)triangles.Length);
        for (var i = 0; i < triangles.Length; i++)
            for (var c = 0; c < 3; c++)
            {
                var at = 84 + 50 * i + 12 + 12 * c;
                BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(at), triangles[i][c].X);
                BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(at + 4), triangles[i][c].Y);
                BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(at + 8), triangles[i][c].Z);
            }

        return new ModelData(bytes);
    }

    [Fact]
    public void A_binary_stl_is_read_even_if_its_header_starts_with_solid()
    {
        var mesh = ModelMeshes.Read(Binary([new Vector3(0f, 0f, 0f), new Vector3(1f, 0f, 0f), new Vector3(0f, 2.5f, 0f)]), ModelFormat.Stl);
        Assert.Equal([new Vector3(0f, 0f, 0f), new Vector3(1f, 0f, 0f), new Vector3(0f, 2.5f, 0f)], mesh.Positions);
    }

    [Fact]
    public void A_text_stl_is_read()
    {
        var mesh = ModelMeshes.Read(Text("""
            solid hinge
              facet normal 0 0 1
                outer loop
                  vertex 0 0 0
                  vertex 1.5 0 0
                  VERTEX 0 1e1 0
                endloop
              endfacet
            endsolid hinge
            """), ModelFormat.Stl);
        Assert.Equal([new Vector3(0f, 0f, 0f), new Vector3(1.5f, 0f, 0f), new Vector3(0f, 10f, 0f)], mesh.Positions);
    }

    // A square is two triangles around its first corner. "-1" is the last corner so far.
    [Fact]
    public void An_obj_face_is_split_into_triangles()
    {
        var mesh = ModelMeshes.Read(Text("""
            # a square
            o square
            v 0 0 0
            v 1 0 0
            v 1 1 0
            v 0 1 0
            vn 0 0 1
            f 1/1/1 2/2/1 3//1 -1
            """), ModelFormat.Obj);
        Assert.Equal(2, mesh.Triangles);
        Assert.Equal([new(0f, 0f, 0f), new(1f, 0f, 0f), new(1f, 1f, 0f), new(0f, 0f, 0f), new(1f, 1f, 0f), new Vector3(0f, 1f, 0f)],
            mesh.Positions);
    }

    [Theory]
    [InlineData("", ModelFormat.Stl)]
    [InlineData("solid x\nfacet\nvertex 0 0 0\nvertex 1 0 0\nendfacet\nendsolid", ModelFormat.Stl)]
    [InlineData("solid x\nfacet\nvertex 0 0 a\nvertex 1 0 0\nvertex 1 1 0\nendfacet", ModelFormat.Stl)]
    [InlineData("solid x\nfacet\nvertex 0 0 NaN\nvertex 1 0 0\nvertex 1 1 0\nendfacet", ModelFormat.Stl)]
    [InlineData("v 0 0 0\nv 1 0 0\nf 1 2 3", ModelFormat.Obj)]
    [InlineData("v 0 0 0\nv 1 0 0\nv 1 1 0\nf 1 2", ModelFormat.Obj)]
    [InlineData("v 0 0 0\nv 1 0 0\nv 1 1 0\nf 0 1 2", ModelFormat.Obj)]
    [InlineData("v 0 0 0\nv 1 0 0\nv 2e7 1 0\nf 1 2 3", ModelFormat.Obj)]
    [InlineData("v 0 0 0", ModelFormat.Obj)]
    public void A_damaged_or_empty_file_is_refused(string text, ModelFormat format) =>
        Assert.Throws<InvalidDataException>(() => ModelMeshes.Read(Text(text), format));

    [Fact]
    public void A_model_with_too_many_triangles_is_refused()
    {
        var triangle = new[] { new Vector3(0f, 0f, 0f), new Vector3(1f, 0f, 0f), new Vector3(0f, 1f, 0f) };
        var data = Binary(Enumerable.Repeat(triangle, ModelMeshes.MaxTriangles + 1).ToArray());
        Assert.Throws<InvalidDataException>(() => ModelMeshes.Read(data, ModelFormat.Stl));
    }

    [Theory]
    [InlineData("Hinge.STL", ModelFormat.Stl)]
    [InlineData("leg.obj", ModelFormat.Obj)]
    [InlineData("hinge.step", null)]
    public void The_format_is_known_by_the_name(string name, ModelFormat? format) => Assert.Equal(format, ModelMeshes.FormatOf(name));

    /// <summary>The matrix for the GPU moves points exactly as the model of Core does.</summary>
    [Fact]
    public void The_placement_matrix_agrees_with_the_model()
    {
        var model = new FittingModel(HardwareKind.HingeFull, "h.stl", ModelFormat.Stl, new ModelData([1]))
        {
            Unit = ModelUnit.Centimeter, TurnX = 1, TurnY = 3, TurnZ = 2, Offset = new(1.5m, -2m, 3m),
        };
        var frames = new[]
        {
            new FittingFrame(new(10m, 20m, 30m), Direction.PlusX, Direction.PlusY, Direction.PlusZ),
            FittingFrame.Turned(new(-5m, 0m, 700m), new(Axis.X, false), new(Axis.Y, false)),
            new FittingFrame(new(782m, 50m, 300m), Direction.PlusX, Direction.PlusZ, Direction.PlusY),
        };
        foreach (var frame in frames)
            foreach (var (x, y, z) in new[] { (0m, 0m, 0m), (1m, 2m, 3m), (-4.5m, 0.5m, 7m) })
            {
                var expected = model.Place(frame, x, y, z);
                var actual = Vector3.Transform(new Vector3((float)x, (float)y, (float)z), ModelMeshes.Placement(model, frame));
                Assert.Equal((float)expected.X, actual.X, 3);
                Assert.Equal((float)expected.Y, actual.Y, 3);
                Assert.Equal((float)expected.Z, actual.Z, 3);
            }
    }

    [Fact]
    public void Each_triangle_gets_its_own_normal()
    {
        var geometry = ModelMeshes.ToGeometry(new ModelMesh([new(0f, 0f, 0f), new(1f, 0f, 0f), new(0f, 1f, 0f)]));
        Assert.Equal(3, geometry.Positions!.Count);
        Assert.All(geometry.Normals!, n => Assert.Equal(Vector3.UnitZ, n));
    }
}
