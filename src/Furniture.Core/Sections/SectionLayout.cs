using Furniture.Core.Cabinets;

namespace Furniture.Core.Sections;

/// <summary>A rectangle seen from the front. X from the left, Z from the bottom of the body.</summary>
public readonly record struct Area(decimal X, decimal Z, decimal Width, decimal Height);

public sealed record PlacedSection(Section Section, Area Area);

/// <param name="Separator">The shelf or divider.</param>
/// <param name="Direction">Rows: a shelf. Columns: a divider.</param>
/// <param name="Area">The full opening it stands in, board thickness included.</param>
/// <param name="IsForcedFixed">A shelf that touches a divider must be fixed, whatever its setting.</param>
public sealed record PlacedSeparator(Separator Separator, SplitDirection Direction, Area Area, bool IsForcedFixed)
{
    public bool IsFixed => Separator.IsFixed || IsForcedFixed;
}

/// <summary>The sizes and positions of all sections.</summary>
public sealed class SectionLayout
{
    private readonly List<PlacedSection> _sections = [];
    private readonly List<PlacedSeparator> _separators = [];
    private readonly WorkshopStandards _standards;

    private SectionLayout(WorkshopStandards standards) => _standards = standards;

    public IReadOnlyList<PlacedSection> Sections => _sections;

    public IReadOnlyList<PlacedSeparator> Separators => _separators;

    /// <exception cref="CabinetCommandException">The sections do not fit.</exception>
    public static SectionLayout For(CabinetParameters p, WorkshopStandards s)
    {
        if (SectionTree.Depth(p.Interior) > SectionTree.MaxDepth)
            throw new CabinetCommandException(CabinetError.TooDeep);

        var t = s.Board.Thickness;
        var layout = new SectionLayout(s);
        layout.Place(p.Interior, new Area(t, t, p.Width - 2 * t, p.Height - 2 * t));
        return layout;
    }

    private void Place(Section section, Area area)
    {
        _sections.Add(new PlacedSection(section, area));
        if (section is not Split split) return;

        var columns = split.Direction == SplitDirection.Columns;
        var t = _standards.Board.Thickness;
        var sizes = Sizes(split, columns ? area.Width : area.Height);
        var position = columns ? area.X : area.Z;

        Area Slice(decimal start, decimal size) => columns
            ? area with { X = start, Width = size }
            : area with { Z = start, Height = size };

        for (var i = 0; i < sizes.Count; i++)
        {
            Place(split.Children[i].Section, Slice(position, sizes[i]));
            position += sizes[i];
            if (i == sizes.Count - 1) break;

            var touches = !columns
                && (TouchesDivider(split.Children[i].Section, top: true)
                    || TouchesDivider(split.Children[i + 1].Section, top: false));
            _separators.Add(new PlacedSeparator(split.Separators[i], split.Direction, Slice(position, t), touches));
            position += t;
        }
    }

    private List<decimal> Sizes(Split split, decimal total)
    {
        foreach (var size in split.Children.Select(c => c.Size).OfType<decimal>())
        {
            if (size <= 0) throw new CabinetCommandException(CabinetError.SectionSizeInvalid);
            if (size > _standards.MaxDimension) throw new CabinetCommandException(CabinetError.TooLarge);
            if (size % _standards.SizeStep != 0) throw new CabinetCommandException(CabinetError.TooPrecise);
        }

        var automatic = split.Children.Count(c => c.Size is null);
        if (automatic == 0) throw new CabinetCommandException(CabinetError.NoAutomaticSection);

        var fixedTotal = split.Children.Sum(c => c.Size ?? 0m);
        var left = total - split.Separators.Count * _standards.Board.Thickness - fixedTotal;
        var share = Math.Floor(left / automatic / _standards.SizeStep) * _standards.SizeStep;
        if (share <= 0)
        {
            throw new CabinetCommandException(
                fixedTotal > 0 ? CabinetError.FixedSizesTooLarge
                : split.Direction == SplitDirection.Rows ? CabinetError.TooManyShelves
                : CabinetError.TooManyDividers);
        }

        // The last automatic space takes what does not divide evenly, so that everything adds up exactly.
        var lastAutomatic = split.Children.ToList().FindLastIndex(c => c.Size is null);
        return split.Children
            .Select((c, i) => c.Size ?? (i == lastAutomatic ? left - share * (automatic - 1) : share))
            .ToList();
    }

    /// <summary>Whether a divider ends at the top or bottom of a section.</summary>
    private static bool TouchesDivider(Section section, bool top) => section switch
    {
        Split { Direction: SplitDirection.Columns } => true,
        Split split => TouchesDivider(split.Children[top ? ^1 : 0].Section, top),
        _ => false,
    };
}
