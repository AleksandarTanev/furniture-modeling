namespace Furniture.Core.Cabinets;

/// <summary>Outer size of the body, without doors and back panel.</summary>
public sealed record CabinetParameters(
    decimal Width,
    decimal Height,
    decimal Depth,
    int ShelfCount = 1,
    int DoorCount = 2);
