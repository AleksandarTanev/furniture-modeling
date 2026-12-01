using Furniture.Core.Cabinets;
using Furniture.Core.Doors;
using Furniture.Core.Drawers;
using Furniture.Core.Sections;

namespace Furniture.Core.Editing;

/// <summary>A change to the cabinet. Commands compute the new state and never modify the old one.</summary>
public interface ICabinetCommand
{
    /// <exception cref="Sections.CabinetCommandException">The command is not possible.</exception>
    CabinetParameters Apply(CabinetParameters current, WorkshopStandards standards);
}

/// <summary>Replaces the standards of the project. The whole cabinet is recalculated.</summary>
public sealed record SetStandards(WorkshopStandards Standards);

public sealed record SetWidth(decimal Width) : ICabinetCommand
{
    public CabinetParameters Apply(CabinetParameters current, WorkshopStandards standards) => current with { Width = Width };
}

public sealed record SetHeight(decimal Height) : ICabinetCommand
{
    public CabinetParameters Apply(CabinetParameters current, WorkshopStandards standards) => current with { Height = Height };
}

public sealed record SetDepth(decimal Depth) : ICabinetCommand
{
    public CabinetParameters Apply(CabinetParameters current, WorkshopStandards standards) => current with { Depth = Depth };
}

/// <summary>Sets the number of doors of a section. They replace the doors of the sections around it and inside it.</summary>
/// <param name="Count">Number of doors.</param>
/// <param name="Section">The section, or null for the whole front.</param>
public sealed record SetDoorCount(int Count, SectionId? Section = null) : ICabinetCommand
{
    public CabinetParameters Apply(CabinetParameters current, WorkshopStandards standards)
    {
        var key = KeyOf(current, Section);
        var others = Count == 0 ? current.Doors : new(current.Doors.Where(d =>
            d.Section == key || !DoorSet.Overlap(current.Interior, d.Section, key)));

        // Drawers behind doors have no fronts.
        var drawers = Count == 0 ? current.Drawers : new(current.Drawers.Select(d =>
            DoorSet.Overlap(current.Interior, d.Section, key) ? d with { Front = DrawerFront.Inner } : d));
        return current with { Doors = DoorSet.With(others, key, Count), Drawers = drawers };
    }

    /// <summary>The whole inside is the whole front.</summary>
    internal static SectionId? KeyOf(CabinetParameters current, SectionId? section)
    {
        if (section is not { } id || id == current.Interior.Id) return null;
        return SectionTree.Find(current.Interior, id) is null
            ? throw new CabinetCommandException(CabinetError.SectionNotFound) : id;
    }
}

/// <summary>Changes the doors of a section that has doors of its own.</summary>
public abstract record DoorCommand(SectionId? Section) : ICabinetCommand
{
    public CabinetParameters Apply(CabinetParameters current, WorkshopStandards standards)
    {
        var old = DoorSet.Find(current.Doors, SetDoorCount.KeyOf(current, Section))
            ?? throw new CabinetCommandException(CabinetError.NoDoors);
        return current with { Doors = new(current.Doors.Select(d => d == old ? Change(d) : d)) };
    }

    protected abstract DoorSet Change(DoorSet doors);
}

public sealed record SetDoorMount(SectionId? Section, DoorMount Mount) : DoorCommand(Section)
{
    protected override DoorSet Change(DoorSet doors) => doors with { Mount = Mount };
}

/// <summary>Where the hinges of a single door are.</summary>
public sealed record SetDoorHinges(SectionId? Section, DoorSide Hinges) : DoorCommand(Section)
{
    protected override DoorSet Change(DoorSet doors) => doors with { Hinges = Hinges };
}
