using Furniture.Core.Cabinets;
using Furniture.Core.Editing;
using Furniture.Core.Parts;

namespace Furniture.Storage;

/// <summary>Everything a project file stores. Standards are a copy, so later changes do not alter old projects.</summary>
public sealed record Project(
    CabinetParameters Cabinet,
    WorkshopStandards Standards,
    IReadOnlyDictionary<PartSlot, PartId> PartIds)
{
    public static Project From(CabinetDocument document) => new(
        document.Parameters,
        document.Standards,
        // Shelves and dividers keep their IDs in the interior of the cabinet, free panels with themselves.
        document.Parts.Where(p => p.Kind is not (PartKind.Shelf or PartKind.Divider or PartKind.Panel))
            .ToDictionary(p => p.Slot, p => p.Id));

    public CabinetDocument ToDocument() => new(Cabinet, Standards, PartIds);
}

/// <summary>Extra information in a recovery file.</summary>
public sealed record RecoveryInfo(string? OriginalPath, DateTimeOffset SavedAt);

public enum ProjectFileError
{
    Damaged,
    NewerVersion,
}

public sealed class ProjectFileException(ProjectFileError error, Exception? inner = null)
    : Exception($"Project file cannot be read: {error}", inner)
{
    public ProjectFileError Error { get; } = error;
}
