using Furniture.Core.Cabinets;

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

public sealed record SetDoorCount(int Count) : ICabinetCommand
{
    public CabinetParameters Apply(CabinetParameters current, WorkshopStandards standards) => current with { DoorCount = Count };
}
