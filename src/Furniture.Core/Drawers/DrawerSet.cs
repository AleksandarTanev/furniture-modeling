using Furniture.Core.Sections;

namespace Furniture.Core.Drawers;

public enum DrawerFront
{
    /// <summary>In front of the body.</summary>
    Overlay,

    /// <summary>Inside the opening, flush with the front of the body.</summary>
    Inset,

    /// <summary>No front of its own, behind doors.</summary>
    Inner,
}

/// <summary>The drawers of one undivided section, above each other.</summary>
/// <param name="Section">The section.</param>
/// <param name="Count">Number of drawers.</param>
/// <param name="Front">What is in front of them.</param>
/// <param name="Heights">Heights of the fronts from the bottom, null for automatic. Empty if all are automatic.</param>
public sealed record DrawerSet(SectionId Section, int Count, DrawerFront Front, ValueList<decimal?> Heights)
{
    public const int MaxCount = 50;

    public static DrawerSet? Find(ValueList<DrawerSet> drawers, SectionId section) =>
        drawers.FirstOrDefault(d => d.Section == section);

    /// <summary>The same drawers with another number. The heights that remain stay, if one of them is still automatic.</summary>
    public DrawerSet WithCount(int count)
    {
        var heights = Heights.Count == 0 ? [] : Heights.Take(count).Concat(Enumerable.Repeat<decimal?>(null, Math.Max(0, count - Heights.Count))).ToList();
        if (heights.Count > 0 && heights.All(h => h is not null)) heights[^1] = null;
        return this with { Count = count, Heights = heights.All(h => h is null) ? ValueList<decimal?>.Empty : new(heights) };
    }
}
