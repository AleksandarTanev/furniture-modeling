using Furniture.Core.Cabinets;

namespace Furniture.Core.Editing;

/// <summary>A change to the cabinet. Commands compute the new state and never modify the old one.</summary>
public interface ICabinetCommand
{
    CabinetParameters Apply(CabinetParameters current);
}

public sealed record SetWidth(decimal Width) : ICabinetCommand
{
    public CabinetParameters Apply(CabinetParameters current) => current with { Width = Width };
}

public sealed record SetHeight(decimal Height) : ICabinetCommand
{
    public CabinetParameters Apply(CabinetParameters current) => current with { Height = Height };
}

public sealed record SetDepth(decimal Depth) : ICabinetCommand
{
    public CabinetParameters Apply(CabinetParameters current) => current with { Depth = Depth };
}

public sealed record SetShelfCount(int Count) : ICabinetCommand
{
    public CabinetParameters Apply(CabinetParameters current) => current with { ShelfCount = Count };
}

public sealed record SetDoorCount(int Count) : ICabinetCommand
{
    public CabinetParameters Apply(CabinetParameters current) => current with { DoorCount = Count };
}
