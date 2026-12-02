using System.Buffers.Binary;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using Furniture.Core.Fittings;
using HelixToolkit.Geometry;
using HelixToolkit.SharpDX;
using MeshGeometry3D = HelixToolkit.SharpDX.MeshGeometry3D;

namespace Furniture.Rendering;

/// <summary>The triangles of a model file, in the units of the file.</summary>
/// <param name="Positions">Three corners for each triangle.</param>
public sealed record ModelMesh(IReadOnlyList<Vector3> Positions)
{
    public int Triangles => Positions.Count / 3;
}

/// <summary>Reads the model files of manufacturers: STL (binary or text) and OBJ. Everything else in them is ignored.</summary>
public static class ModelMeshes
{
    /// <summary>More would make the view slow when a cabinet has hundreds of fittings.</summary>
    public const int MaxTriangles = 200_000;

    /// <summary>Larger numbers are a damaged file, in any unit.</summary>
    private const float MaxCoordinate = 1_000_000f;

    /// <exception cref="InvalidDataException">The file is damaged, empty or too large.</exception>
    public static ModelMesh Read(ModelData data, ModelFormat format)
    {
        var bytes = data.Span;
        var mesh = format == ModelFormat.Obj ? ReadObj(Text(bytes))
            : IsBinaryStl(bytes) ? ReadBinaryStl(bytes) : ReadTextStl(Text(bytes));
        if (mesh.Triangles == 0) throw new InvalidDataException("The model has no triangles.");
        return mesh;
    }

    /// <summary>The format of a file by its name, or null if it is not a model file.</summary>
    public static ModelFormat? FormatOf(string fileName) => Path.GetExtension(fileName).ToLowerInvariant() switch
    {
        ".stl" => ModelFormat.Stl,
        ".obj" => ModelFormat.Obj,
        _ => null,
    };

    private static string Text(ReadOnlySpan<byte> bytes) => Encoding.UTF8.GetString(bytes);

    /// <summary>A binary STL has 80 bytes of header, a count, and 50 bytes for each triangle. A text one may also start with "solid".</summary>
    private static bool IsBinaryStl(ReadOnlySpan<byte> bytes) =>
        bytes.Length >= 84 && 84L + 50L * BinaryPrimitives.ReadUInt32LittleEndian(bytes[80..]) == bytes.Length;

    private static ModelMesh ReadBinaryStl(ReadOnlySpan<byte> bytes)
    {
        var count = BinaryPrimitives.ReadUInt32LittleEndian(bytes[80..]);
        if (count > MaxTriangles) throw TooLarge();
        var positions = new List<Vector3>((int)count * 3);
        for (var i = 0; i < count; i++)
        {
            var triangle = bytes.Slice(84 + 50 * i + 12, 36);
            for (var corner = 0; corner < 3; corner++)
                positions.Add(Checked(new Vector3(
                    BinaryPrimitives.ReadSingleLittleEndian(triangle[(12 * corner)..]),
                    BinaryPrimitives.ReadSingleLittleEndian(triangle[(12 * corner + 4)..]),
                    BinaryPrimitives.ReadSingleLittleEndian(triangle[(12 * corner + 8)..]))));
        }

        return new ModelMesh(positions);
    }

    /// <summary>"vertex x y z" three times in each facet.</summary>
    private static ModelMesh ReadTextStl(string text)
    {
        var positions = new List<Vector3>();
        var corners = 0;
        foreach (var raw in text.Split('\n'))
        {
            var words = Words(raw);
            switch (words)
            {
                case ["vertex", var x, var y, var z]:
                    positions.Add(Point(x, y, z));
                    if (++corners > 3) throw new InvalidDataException("A facet has more than three corners.");
                    break;
                case ["endfacet", ..]:
                    if (corners != 3) throw new InvalidDataException("A facet does not have three corners.");
                    corners = 0;
                    break;
            }

            if (positions.Count > 3 * MaxTriangles) throw TooLarge();
        }

        if (corners != 0) throw new InvalidDataException("The last facet is not complete.");
        return new ModelMesh(positions);
    }

    /// <summary>Corners ("v x y z") and faces ("f a b c ..."), which are split into triangles around their first corner.</summary>
    private static ModelMesh ReadObj(string text)
    {
        var corners = new List<Vector3>();
        var positions = new List<Vector3>();
        foreach (var raw in text.Split('\n'))
        {
            var words = Words(raw);
            if (words is ["v", var x, var y, var z, ..]) corners.Add(Point(x, y, z));
            else if (words is ["f", .. var face])
            {
                if (face.Length < 3) throw new InvalidDataException("A face has fewer than three corners.");
                var indices = face.Select(f => Index(f, corners.Count)).ToList();
                for (var i = 1; i + 1 < indices.Count; i++)
                {
                    positions.Add(corners[indices[0]]);
                    positions.Add(corners[indices[i]]);
                    positions.Add(corners[indices[i + 1]]);
                }

                if (positions.Count > 3 * MaxTriangles) throw TooLarge();
            }
        }

        return new ModelMesh(positions);
    }

    /// <summary>"3", "3/1" or "3/1/2" is the third corner; "-1" is the last one so far.</summary>
    private static int Index(string word, int count)
    {
        var first = word.Split('/')[0];
        if (!int.TryParse(first, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var index) || index == 0)
            throw new InvalidDataException($"Not a corner: {word}");
        var zeroBased = index > 0 ? index - 1 : count + index;
        return zeroBased >= 0 && zeroBased < count ? zeroBased : throw new InvalidDataException($"No such corner: {word}");
    }

    private static string[] Words(string line) =>
        line.Split([' ', '\t', '\r'], StringSplitOptions.RemoveEmptyEntries) is var w && w.Length > 0 ? [w[0].ToLowerInvariant(), .. w[1..]] : [];

    private static Vector3 Point(string x, string y, string z) => Checked(new Vector3(Number(x), Number(y), Number(z)));

    private static float Number(string word) =>
        float.TryParse(word, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
            ? value : throw new InvalidDataException($"Not a number: {word}");

    private static Vector3 Checked(Vector3 v) =>
        float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z)
        && Math.Abs(v.X) <= MaxCoordinate && Math.Abs(v.Y) <= MaxCoordinate && Math.Abs(v.Z) <= MaxCoordinate
            ? v : throw new InvalidDataException("A corner is not a usable number.");

    private static InvalidDataException TooLarge() =>
        new($"The model has more than {MaxTriangles} triangles. Choose a simpler model.");

    /// <summary>The model for display: each triangle with its own normal, so that edges stay sharp.</summary>
    public static MeshGeometry3D ToGeometry(ModelMesh mesh)
    {
        var builder = new MeshBuilder(true, false, false);
        for (var i = 0; i + 2 < mesh.Positions.Count; i += 3)
        {
            var (a, b, c) = (mesh.Positions[i], mesh.Positions[i + 1], mesh.Positions[i + 2]);
            var normal = Vector3.Cross(b - a, c - a);
            normal = normal.LengthSquared() > 0f ? Vector3.Normalize(normal) : Vector3.UnitZ;
            var start = builder.Positions.Count;
            foreach (var p in new[] { a, b, c })
            {
                builder.Positions.Add(p);
                builder.Normals!.Add(normal);
            }

            builder.TriangleIndices.Add(start);
            builder.TriangleIndices.Add(start + 1);
            builder.TriangleIndices.Add(start + 2);
        }

        return builder.ToMeshGeometry3D();
    }

    /// <summary>
    /// Moves a point of the model file to where the fitting is, as <see cref="FittingModel.Place"/> does, for the GPU.
    /// System.Numerics multiplies a row vector by the matrix: the first three rows are where X, Y and Z of the file go.
    /// </summary>
    public static Matrix4x4 Placement(FittingModel model, FittingFrame frame)
    {
        var o = model.Place(frame, 0m, 0m, 0m);
        Vector3 Axis(decimal x, decimal y, decimal z)
        {
            var p = model.Place(frame, x, y, z);
            return new Vector3((float)(p.X - o.X), (float)(p.Y - o.Y), (float)(p.Z - o.Z));
        }

        var (ax, ay, az) = (Axis(1m, 0m, 0m), Axis(0m, 1m, 0m), Axis(0m, 0m, 1m));
        return new Matrix4x4(
            ax.X, ax.Y, ax.Z, 0f,
            ay.X, ay.Y, ay.Z, 0f,
            az.X, az.Y, az.Z, 0f,
            (float)o.X, (float)o.Y, (float)o.Z, 1f);
    }
}
