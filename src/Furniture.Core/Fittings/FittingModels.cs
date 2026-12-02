using System.Security.Cryptography;
using Furniture.Core.Parts;

namespace Furniture.Core.Fittings;

/// <summary>An axis of the cabinet and which way along it.</summary>
public readonly record struct Direction(Axis Axis, bool Positive)
{
    public static Direction PlusX { get; } = new(Axis.X, true);

    public static Direction PlusY { get; } = new(Axis.Y, true);

    public static Direction PlusZ { get; } = new(Axis.Z, true);

    /// <summary>The other way along the same axis. A method, because a property of the same type would make ToString endless.</summary>
    public Direction Reverse() => this with { Positive = !Positive };

    /// <summary>As a vector of -1, 0 and 1.</summary>
    public (int X, int Y, int Z) Vector
    {
        get
        {
            var s = Positive ? 1 : -1;
            return Axis switch { Axis.X => (s, 0, 0), Axis.Y => (0, s, 0), _ => (0, 0, s) };
        }
    }

    /// <summary>The cross product, for directions at right angles.</summary>
    public Direction Cross(Direction other)
    {
        var (a, b) = (Vector, other.Vector);
        var (x, y, z) = (a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
        if (x != 0) return new(Axis.X, x > 0);
        if (y != 0) return new(Axis.Y, y > 0);
        if (z != 0) return new(Axis.Z, z > 0);
        throw new ArgumentException("The directions are parallel.", nameof(other));
    }
}

/// <summary>
/// Where a fitting is and how it is turned: the model of a manufacturer is drawn with its own X, Y and Z along these
/// directions, from the origin. Each kind of fitting has its own meaning of the directions (see docs/fitting-models.md).
/// </summary>
/// <param name="Mirrored">The directions are left-handed: a model is drawn as its mirror image, such as a right slide.</param>
public sealed record FittingFrame(Point3 Origin, Direction X, Direction Y, Direction Z)
{
    public bool Mirrored => X.Cross(Y) != Z;

    /// <summary>A frame with Z and X given, and Y so that the model is not mirrored.</summary>
    public static FittingFrame Turned(Point3 origin, Direction x, Direction z) => new(origin, x, z.Cross(x), z);

    /// <summary>A frame for something round: only Z matters.</summary>
    public static FittingFrame Along(Point3 origin, Direction z)
    {
        var x = z.Axis == Axis.X ? Direction.PlusY : Direction.PlusX;
        return Turned(origin, x, z);
    }
}

public enum ModelFormat
{
    Stl,
    Obj,
}

/// <summary>The unit that the numbers of a model file are in.</summary>
public enum ModelUnit
{
    Millimeter,
    Centimeter,
    Meter,
    Inch,
}

/// <summary>The bytes of a model file. Two are equal if their contents are.</summary>
public sealed class ModelData : IEquatable<ModelData>
{
    private readonly byte[] _bytes;

    public ModelData(byte[] bytes)
    {
        _bytes = (byte[])bytes.Clone();
        Hash = Convert.ToHexString(SHA256.HashData(_bytes));
    }

    public string Hash { get; }

    public int Length => _bytes.Length;

    public ReadOnlySpan<byte> Span => _bytes;

    public byte[] ToArray() => (byte[])_bytes.Clone();

    public bool Equals(ModelData? other) => other is not null && Hash == other.Hash;

    public override bool Equals(object? obj) => Equals(obj as ModelData);

    public override int GetHashCode() => Hash.GetHashCode(StringComparison.Ordinal);
}

/// <summary>
/// The model of a manufacturer for one kind of fitting, and how it lies in the frame of the fitting: first scaled to
/// millimeters, then turned in quarter turns about its X, then Y, then Z axis, then moved by the offset.
/// Only for display: nothing is calculated from it.
/// </summary>
/// <param name="Name">The name of the file it was loaded from.</param>
public sealed record FittingModel(HardwareKind Kind, string Name, ModelFormat Format, ModelData Data)
{
    public const int MaxBytes = 32 * 1024 * 1024;
    public const decimal MaxOffset = 1000m;

    public ModelUnit Unit { get; init; }

    /// <summary>Quarter turns, from 0 to 3, counterclockwise when the axis points at the viewer.</summary>
    public int TurnX { get; init; }

    public int TurnY { get; init; }

    public int TurnZ { get; init; }

    /// <summary>In millimeters, along the X, Y and Z of the fitting.</summary>
    public Point3 Offset { get; init; }

    public bool IsValid =>
        Name.Length is > 0 and <= 260 && Data.Length is > 0 and <= MaxBytes
        && TurnX is >= 0 and <= 3 && TurnY is >= 0 and <= 3 && TurnZ is >= 0 and <= 3
        && IsOffset(Offset.X) && IsOffset(Offset.Y) && IsOffset(Offset.Z)
        && Enum.IsDefined(Unit) && Enum.IsDefined(Format) && Enum.IsDefined(Kind);

    private static bool IsOffset(decimal v) => Math.Abs(v) <= MaxOffset && v * 100m % 1m == 0m;

    public decimal Scale => Unit switch
    {
        ModelUnit.Centimeter => 10m,
        ModelUnit.Meter => 1000m,
        ModelUnit.Inch => 25.4m,
        _ => 1m,
    };

    /// <summary>Where a point of the model file is in the cabinet, for a fitting with this frame.</summary>
    public Point3 Place(FittingFrame frame, decimal x, decimal y, decimal z)
    {
        (x, y, z) = (x * Scale, y * Scale, z * Scale);
        for (var i = 0; i < TurnX; i++) (y, z) = (-z, y);
        for (var i = 0; i < TurnY; i++) (x, z) = (z, -x);
        for (var i = 0; i < TurnZ; i++) (x, y) = (-y, x);
        (x, y, z) = (x + Offset.X, y + Offset.Y, z + Offset.Z);

        var o = frame.Origin;
        var (ax, ay, az) = (frame.X.Vector, frame.Y.Vector, frame.Z.Vector);
        return new Point3(
            o.X + x * ax.X + y * ay.X + z * az.X,
            o.Y + x * ax.Y + y * ay.Y + z * az.Y,
            o.Z + x * ax.Z + y * ay.Z + z * az.Z);
    }
}
