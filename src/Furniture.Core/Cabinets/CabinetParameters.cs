using Furniture.Core.Sections;

namespace Furniture.Core.Cabinets;

/// <summary>Outer size of the body, without doors and back panel.</summary>
public sealed record CabinetParameters(
    decimal Width,
    decimal Height,
    decimal Depth,
    int DoorCount = 2)
{
    /// <summary>The inside of the body. By default, one shelf as in section 5.3 of the design document.</summary>
    public Section Interior { get; init; } = SectionTree.WithShelves(1);
}
