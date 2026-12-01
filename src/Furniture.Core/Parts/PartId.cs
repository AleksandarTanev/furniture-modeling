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
    Door,
    Back,
}

/// <summary>
/// The place of a part in the cabinet. Shelves are indexed from the bottom, doors from the left.
/// A part is the same part after a recalculation if its slot still exists.
/// </summary>
public readonly record struct PartSlot(PartRole Role, int Index = 0);
