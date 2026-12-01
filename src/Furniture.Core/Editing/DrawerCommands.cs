using Furniture.Core.Cabinets;
using Furniture.Core.Doors;
using Furniture.Core.Drawers;
using Furniture.Core.Parts;
using Furniture.Core.Sections;

namespace Furniture.Core.Editing;

/// <summary>Sets the number of drawers of an undivided section. Drawers with fronts replace the doors in front of them.</summary>
public sealed record SetDrawerCount(SectionId Section, int Count) : ICabinetCommand
{
    public CabinetParameters Apply(CabinetParameters current, WorkshopStandards standards)
    {
        if (SectionTree.Find(current.Interior, Section) is not { } section)
            throw new CabinetCommandException(CabinetError.SectionNotFound);
        if (Count == 0) return current with { Drawers = new(current.Drawers.Where(d => d.Section != Section)) };
        if (Count < 0) throw new CabinetCommandException(CabinetError.InvalidCount);
        if (Count > DrawerSet.MaxCount) throw new CabinetCommandException(CabinetError.TooManyDrawers);
        if (section is not Space) throw new CabinetCommandException(CabinetError.DrawersNeedSpace);

        return DrawerSet.Find(current.Drawers, Section) is { } old
            ? current with { Drawers = new(current.Drawers.Select(d => d == old ? d.WithCount(Count) : d)) }
            : WithoutDoors(current with
            {
                Drawers = new(current.Drawers.Append(new DrawerSet(Section, Count, DrawerFront.Overlay, ValueList<decimal?>.Empty))),
            }, Section);
    }

    /// <summary>A front and a door cannot be at the same place.</summary>
    internal static CabinetParameters WithoutDoors(CabinetParameters current, SectionId section) =>
        current with { Doors = new(current.Doors.Where(d => !DoorSet.Overlap(current.Interior, d.Section, section))) };
}

/// <summary>Changes the drawers of a section that has some.</summary>
public abstract record DrawerCommand(SectionId Section) : ICabinetCommand
{
    public CabinetParameters Apply(CabinetParameters current, WorkshopStandards standards)
    {
        var old = DrawerSet.Find(current.Drawers, Section) ?? throw new CabinetCommandException(CabinetError.NoDrawers);
        var changed = Change(old);
        var result = current with { Drawers = new(current.Drawers.Select(d => d == old ? changed : d)) };
        return changed.Front != DrawerFront.Inner ? SetDrawerCount.WithoutDoors(result, Section) : result;
    }

    protected abstract DrawerSet Change(DrawerSet drawers);
}

public sealed record SetDrawerFront(SectionId Section, DrawerFront Front) : DrawerCommand(Section)
{
    protected override DrawerSet Change(DrawerSet drawers) => drawers with { Front = Front };
}

/// <param name="Section">The section.</param>
/// <param name="Heights">One for every drawer, from the bottom. Null is automatic. Empty: all automatic.</param>
public sealed record SetDrawerHeights(SectionId Section, ValueList<decimal?> Heights) : DrawerCommand(Section)
{
    protected override DrawerSet Change(DrawerSet drawers)
    {
        var none = Heights.All(h => h is null);
        if (!none && Heights.Count != drawers.Count) throw new CabinetCommandException(CabinetError.DrawerHeights);
        return drawers with { Heights = none ? ValueList<decimal?>.Empty : Heights };
    }
}
