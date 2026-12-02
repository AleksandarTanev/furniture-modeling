namespace Furniture.Core.Cabinets;

/// <summary>Permanent ID of a furniture design in a project.</summary>
public readonly record struct DesignId(Guid Value)
{
    public static DesignId New() => new(Guid.NewGuid());
}

/// <summary>One piece of furniture that is designed once and can be placed in the room several times.</summary>
public sealed record Design(DesignId Id, string Name, CabinetParameters Parameters)
{
    public const int MaxNameLength = 60;
    public const int MaxDesigns = 200;

    public static bool IsName(string name) => name.Length is > 0 and <= MaxNameLength && name.Trim() == name;
}
