using Furniture.Core.Sections;

namespace Furniture.Core.Doors;

public enum DoorMount
{
    /// <summary>In front of the body.</summary>
    Overlay,

    /// <summary>Inside the opening, flush with the front of the body.</summary>
    Inset,
}

public enum DoorSide
{
    Left,
    Right,
}

/// <summary>The doors of one section.</summary>
/// <param name="Section">The section, or null for the whole front.</param>
/// <param name="Count">Number of doors next to each other.</param>
/// <param name="Mount">Overlay or inset.</param>
/// <param name="Hinges">Where the hinges of a single door are. With more doors, the outer ones open outwards.</param>
public sealed record DoorSet(
    SectionId? Section, int Count, DoorMount Mount = DoorMount.Overlay, DoorSide Hinges = DoorSide.Left)
{
    public static DoorSet? Find(ValueList<DoorSet> doors, SectionId? section) =>
        doors.FirstOrDefault(d => d.Section == section);

    /// <summary>The same doors with another number in one section. The rest of that section stays.</summary>
    public static ValueList<DoorSet> With(ValueList<DoorSet> doors, SectionId? section, int count)
    {
        if (count == 0) return new(doors.Where(d => d.Section != section));
        return Find(doors, section) is { } old
            ? new(doors.Select(d => d == old ? d with { Count = count } : d))
            : new(doors.Append(new DoorSet(section, count)));
    }

    /// <summary>Whether two sections are the same, or one is inside the other. Null is the whole front.</summary>
    public static bool Overlap(Section interior, SectionId? a, SectionId? b) =>
        a is not { } x || b is not { } y || Contains(interior, x, y) || Contains(interior, y, x);

    private static bool Contains(Section interior, SectionId outer, SectionId inner) =>
        SectionTree.Find(interior, outer) is { } section && SectionTree.Find(section, inner) is not null;
}
