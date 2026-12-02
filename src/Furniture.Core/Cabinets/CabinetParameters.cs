using Furniture.Core.Doors;
using Furniture.Core.Drawers;
using Furniture.Core.Panels;
using Furniture.Core.Parts;
using Furniture.Core.Sections;

namespace Furniture.Core.Cabinets;

/// <summary>Outer size of the body, without doors and back panel.</summary>
public sealed record CabinetParameters(
    decimal Width,
    decimal Height,
    decimal Depth,
    int DoorCount = 2)
{
    /// <summary>All doors. The doors of one section never overlap those of another.</summary>
    public ValueList<DoorSet> Doors { get; init; } =
        DoorCount == 0 ? ValueList<DoorSet>.Empty : new([new DoorSet(null, DoorCount)]);

    /// <summary>All drawers. Those with fronts are never behind doors.</summary>
    public ValueList<DrawerSet> Drawers { get; init; } = ValueList<DrawerSet>.Empty;

    /// <summary>Number of doors that share the whole front.</summary>
    public int DoorCount
    {
        get => DoorSet.Find(Doors, null)?.Count ?? 0;
        init => Doors = DoorSet.With(Doors, null, value);
    }

    /// <summary>The inside of the body. By default, one shelf as in section 5.3 of the design document.</summary>
    public Section Interior { get; init; } = SectionTree.WithShelves(1);

    /// <summary>Panels that the user placed. A panel can be attached to a part before it in this list, not after.</summary>
    public ValueList<FreePanel> FreePanels { get; init; } = ValueList<FreePanel>.Empty;

    /// <summary>What the user changed about single parts.</summary>
    public PartOverrides Overrides { get; init; } = PartOverrides.Empty;

    /// <summary>
    /// The measured room, or null. It is kept here for now so that it is saved and undone with the cabinet; it does not
    /// change the cabinet. Step 5.2 puts pieces of furniture into it.
    /// </summary>
    public Rooms.Room? Room { get; init; }
}
