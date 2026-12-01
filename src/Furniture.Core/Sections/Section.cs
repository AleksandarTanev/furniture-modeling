using System.Collections;
using Furniture.Core.Parts;

namespace Furniture.Core.Sections;

/// <summary>Identifies a section while a project is open. Not stored in the project file.</summary>
public readonly record struct SectionId(Guid Value)
{
    public static SectionId New() => new(Guid.NewGuid());
}

public enum SplitDirection
{
    /// <summary>Side by side from the left, separated by dividers.</summary>
    Columns,

    /// <summary>One above another from the bottom, separated by shelves.</summary>
    Rows,
}

/// <summary>A part of the inside of a cabinet: an undivided space, or a split into smaller sections.</summary>
public abstract record Section(SectionId Id);

public sealed record Space(SectionId Id) : Section(Id)
{
    public static Space New() => new(SectionId.New());
}

/// <summary>Always has at least two children, and one separator between each two of them.</summary>
public sealed record Split(
    SectionId Id, SplitDirection Direction, ValueList<SplitChild> Children, ValueList<Separator> Separators)
    : Section(Id);

/// <param name="Section">The content.</param>
/// <param name="Size">Fixed size in the direction of the split, or null to share what is left equally.</param>
public sealed record SplitChild(Section Section, decimal? Size = null);

/// <summary>A shelf or divider. Its ID is the permanent ID of the part.</summary>
/// <param name="Id">The permanent part ID.</param>
/// <param name="IsFixed">A shelf that fills the opening. Without meaning for a divider.</param>
public sealed record Separator(PartId Id, bool IsFixed = false)
{
    public static Separator New() => new(PartId.New());
}

/// <summary>An immutable list that is equal to another list with equal items.</summary>
public sealed class ValueList<T>(IEnumerable<T> items) : IReadOnlyList<T>, IEquatable<ValueList<T>>
{
    private readonly T[] _items = items.ToArray();

    public static ValueList<T> Empty { get; } = new([]);

    public int Count => _items.Length;

    public T this[int index] => _items[index];

    public bool Equals(ValueList<T>? other) =>
        other is not null && (ReferenceEquals(this, other) || _items.AsSpan().SequenceEqual(other._items));

    public override bool Equals(object? obj) => Equals(obj as ValueList<T>);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        foreach (var item in _items) hash.Add(item);
        return hash.ToHashCode();
    }

    public IEnumerator<T> GetEnumerator() => ((IEnumerable<T>)_items).GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
