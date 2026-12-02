using Furniture.Core.Sections;

namespace Furniture.Core.Parts;

/// <summary>
/// Permanent identity of a part. It survives recalculation, undo and redo, and is never reused.
/// Unlike the part number, it does not change when other parts are added or removed.
/// </summary>
public readonly record struct PartId(Guid Value)
{
    public static PartId New() => new(Guid.NewGuid());
}

public enum PartRole
{
    LeftSide,
    RightSide,
    Bottom,
    Top,
    Shelf,
    Divider,
    Door,
    Back,
    Plinth,
    DrawerFront,
    DrawerLeft,
    DrawerRight,
    DrawerBoxFront,
    DrawerBoxBack,
    DrawerBottom,

    /// <summary>A free panel; its ID is stored with it, and the index is its place in the list.</summary>
    Panel,
}

/// <summary>
/// The place of a part in the cabinet. Doors are indexed from the left, in the section they belong to.
/// A part is the same part after a recalculation if its slot still exists. Shelves and dividers are
/// different: their ID is stored in their section, and their index only tells them apart.
/// </summary>
public readonly record struct PartSlot(PartRole Role, int Index = 0, SectionId? Section = null);
