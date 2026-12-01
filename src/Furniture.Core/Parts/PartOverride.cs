using System.Collections;
using Furniture.Core.Sections;

namespace Furniture.Core.Parts;

public enum PartEdge
{
    Start,
    End,
    Front,
    Back,
}

/// <summary>Where an edge is, seen from the front of the cabinet.</summary>
public enum CabinetSide
{
    Left,
    Right,
    Bottom,
    Top,
    Front,
    Back,
}

/// <summary>A chosen band, or a choice of no band. No choice at all is a null reference.</summary>
public sealed record BandChoice(EdgeBand? Band);

/// <summary>What the user changed about one part. Null means the default of the cabinet.</summary>
public sealed record PartOverride(
    string? Name = null,
    Material? Material = null,
    GrainDirection? Grain = null,
    BandChoice? Start = null,
    BandChoice? End = null,
    BandChoice? Front = null,
    BandChoice? Back = null)
{
    public const int MaxNameLength = 60;

    public static PartOverride None { get; } = new();

    /// <summary>What the user drilled or milled into the part.</summary>
    public ValueList<Operation> Operations { get; init; } = ValueList<Operation>.Empty;

    public PartOverride WithBand(PartEdge edge, BandChoice? band) => edge switch
    {
        PartEdge.Start => this with { Start = band },
        PartEdge.End => this with { End = band },
        PartEdge.Front => this with { Front = band },
        _ => this with { Back = band },
    };

    /// <summary>The thickness of the part does not change, so another thickness must be refused before.</summary>
    public Part ApplyTo(Part part)
    {
        var material = Material ?? part.Material;
        var grain = Grain ?? (part.Grain == GrainDirection.None ? GrainDirection.AlongLength : part.Grain);
        return part with
        {
            Name = Name,
            Operations = Operations,
            Material = material,
            Grain = material.HasGrain ? grain : GrainDirection.None,
            Banding = new EdgeBanding(
                Start is null ? part.Banding.Start : Start.Band,
                End is null ? part.Banding.End : End.Band,
                Front is null ? part.Banding.Front : Front.Band,
                Back is null ? part.Banding.Back : Back.Band),
        };
    }
}

/// <summary>The changed parts of a cabinet. Immutable, and equal to another with equal content.</summary>
public sealed class PartOverrides : IReadOnlyCollection<KeyValuePair<PartId, PartOverride>>, IEquatable<PartOverrides>
{
    private readonly Dictionary<PartId, PartOverride> _items;

    public PartOverrides(IEnumerable<KeyValuePair<PartId, PartOverride>> items) =>
        _items = items.Where(i => i.Value != PartOverride.None).ToDictionary();

    public static PartOverrides Empty { get; } = new([]);

    public int Count => _items.Count;

    public PartOverride this[PartId id] => _items.GetValueOrDefault(id, PartOverride.None);

    public PartOverrides With(PartId id, PartOverride value) =>
        new(_items.Where(i => i.Key != id).Append(new(id, value)));

    /// <summary>Without the changes of parts that no longer exist.</summary>
    public PartOverrides Only(IEnumerable<Part> parts)
    {
        var ids = parts.Select(p => p.Id).ToHashSet();
        return _items.Keys.All(ids.Contains) ? this : new(_items.Where(i => ids.Contains(i.Key)));
    }

    public bool Equals(PartOverrides? other) =>
        other is not null && (ReferenceEquals(this, other)
            || (_items.Count == other._items.Count && _items.All(i => other[i.Key] == i.Value)));

    public override bool Equals(object? obj) => Equals(obj as PartOverrides);

    public override int GetHashCode() => _items.Aggregate(0, (hash, i) => hash ^ HashCode.Combine(i.Key, i.Value));

    public IEnumerator<KeyValuePair<PartId, PartOverride>> GetEnumerator() => _items.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
