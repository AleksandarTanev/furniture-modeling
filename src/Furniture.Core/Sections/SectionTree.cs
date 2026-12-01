using Furniture.Core.Cabinets;
using Furniture.Core.Parts;

namespace Furniture.Core.Sections;

/// <summary>Finds and changes sections. Nothing is modified; each change returns a new tree.</summary>
public static class SectionTree
{
    public const int MaxDepth = 12;
    public const int MaxSeparators = 500;

    public static Section WithShelves(int count) => SetCount(Space.New(), SplitDirection.Rows, count);

    public static Section? Find(Section root, SectionId id) =>
        root.Id == id ? root : Children(root).Select(c => Find(c.Section, id)).FirstOrDefault(s => s is not null);

    public static Split? FindParent(Section root, SectionId id) =>
        FindSplit(root, s => s.Children.Any(c => c.Section.Id == id));

    public static Split? FindOwner(Section root, PartId separator) =>
        FindSplit(root, s => s.Separators.Any(x => x.Id == separator));

    /// <summary>Number of splits inside one another.</summary>
    public static int Depth(Section section) =>
        section is Split split ? 1 + split.Children.Max(c => Depth(c.Section)) : 0;

    public static int CountSeparators(Section section) =>
        section is Split split ? split.Separators.Count + split.Children.Sum(c => CountSeparators(c.Section)) : 0;

    public static Section SetCount(Section root, SectionId id, SplitDirection direction, int count) =>
        Replace(root, id, s => SetCount(s, direction, count));

    public static Section SetSize(Section root, SectionId id, decimal? size)
    {
        var parent = FindParent(root, id) ?? throw NotFound();
        var children = new ValueList<SplitChild>(
            parent.Children.Select(c => c.Section.Id == id ? c with { Size = size } : c));
        if (children.All(c => c.Size is not null)) throw new CabinetCommandException(CabinetError.NoAutomaticSection);
        return Replace(root, parent.Id, _ => parent with { Children = children });
    }

    public static Section SetFixed(Section root, PartId separator, bool isFixed)
    {
        var owner = FindOwner(root, separator) ?? throw NotFound();
        return Replace(root, owner.Id, _ => owner with
        {
            Separators = new(owner.Separators.Select(s => s.Id == separator ? s with { IsFixed = isFixed } : s)),
        });
    }

    /// <summary>Joins the two spaces next to a separator. Keeps the divided one, or the first if both are divided.</summary>
    /// <remarks>
    /// The others stay in place: the joined space becomes automatic, and the other automatic spaces of the group get
    /// their current size as fixed size. If both joined spaces are fixed, nothing else has to change.
    /// </remarks>
    public static Section Remove(CabinetParameters parameters, PartId separator, WorkshopStandards standards)
    {
        var root = parameters.Interior;
        var owner = FindOwner(root, separator) ?? throw NotFound();
        var index = owner.Separators.ToList().FindIndex(s => s.Id == separator);
        var (first, second) = (owner.Children[index], owner.Children[index + 1]);
        var joined = new SplitChild(
            first.Section is Space && second.Section is Split ? second.Section : first.Section,
            first.Size + second.Size + standards.Board.Thickness);

        var children = owner.Children.ToList();
        if (joined.Size is null)
        {
            var layout = SectionLayout.For(parameters, standards);
            for (var i = 0; i < children.Count; i++)
            {
                if (children[i].Size is not null) continue;
                var area = layout.Sections.First(s => s.Section.Id == children[i].Section.Id).Area;
                var size = owner.Direction == SplitDirection.Columns ? area.Width : area.Height;

                // A fixed size must be in whole steps. The joined space takes the rest.
                children[i] = children[i] with { Size = Math.Floor(size / standards.SizeStep) * standards.SizeStep };
            }
        }

        children.RemoveAt(index + 1);
        children[index] = joined;
        var separators = owner.Separators.ToList();
        separators.RemoveAt(index);
        return Replace(root, owner.Id, _ => Create(owner, children, separators));
    }

    private static Section SetCount(Section section, SplitDirection direction, int count)
    {
        if (count < 0) throw new CabinetCommandException(CabinetError.InvalidCount);
        if (section is Split other && other.Direction != direction)
            return count == 0 ? section : throw new CabinetCommandException(CabinetError.AlreadyDivided);

        // Before anything is created, so that a huge number cannot exhaust the memory.
        if (count > MaxSeparators)
            throw new CabinetCommandException(
                direction == SplitDirection.Rows ? CabinetError.TooManyShelves : CabinetError.TooManyDividers);

        var split = section as Split;
        var current = split?.Separators.Count ?? 0;
        if (count == current) return section;

        split ??= new Split(section.Id, direction, new([new(Space.New())]), new([]));
        var children = split.Children.Take(count + 1).ToList();
        var separators = split.Separators.Take(count).ToList();
        while (separators.Count < count)
        {
            children.Add(new SplitChild(Space.New()));
            separators.Add(Separator.New());
        }

        return Create(split, children, separators);
    }

    /// <summary>Restores the rules of a split: no split with one child, and at least one automatic size.</summary>
    private static Section Create(Split split, List<SplitChild> children, List<Separator> separators)
    {
        if (children.Count == 1) return children[0].Section with { Id = split.Id };
        if (children.All(c => c.Size is not null)) children[^1] = children[^1] with { Size = null };
        return split with { Children = new(children), Separators = new(separators) };
    }

    private static Section Replace(Section root, SectionId id, Func<Section, Section> change)
    {
        if (Find(root, id) is null) throw NotFound();
        return ReplaceIn(root);

        Section ReplaceIn(Section section)
        {
            if (section.Id == id) return change(section);
            return section is Split split
                ? split with { Children = new(split.Children.Select(c => c with { Section = ReplaceIn(c.Section) })) }
                : section;
        }
    }

    private static Split? FindSplit(Section section, Func<Split, bool> predicate)
    {
        if (section is not Split split) return null;
        return predicate(split)
            ? split
            : split.Children.Select(c => FindSplit(c.Section, predicate)).FirstOrDefault(s => s is not null);
    }

    private static IEnumerable<SplitChild> Children(Section section) => (section as Split)?.Children ?? Enumerable.Empty<SplitChild>();

    private static CabinetCommandException NotFound() => new(CabinetError.SectionNotFound);
}

/// <summary>A command cannot be applied.</summary>
public sealed class CabinetCommandException(CabinetError error) : Exception($"Not possible: {error}")
{
    public CabinetError Error { get; } = error;
}
