namespace Furniture.Core.Parts;

public sealed record Material(string Name, decimal Thickness, bool HasGrain);

public sealed record EdgeBand(string Name, decimal Thickness);

/// <summary>Direction of the visible grain relative to the part.</summary>
public enum GrainDirection
{
    None,
    AlongLength,
    AlongWidth,
}
