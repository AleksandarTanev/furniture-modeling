using Furniture.Core.Cabinets;
using Furniture.Core.Editing;
using Furniture.Core.Parts;
using Furniture.Core.Rooms;

namespace Furniture.Storage;

/// <summary>A design as a file stores it: its parameters and the IDs of its parts.</summary>
public sealed record DesignData(Design Design, IReadOnlyDictionary<PartSlot, PartId> PartIds);

/// <summary>
/// Everything a project file stores: its designs, the standards they share, and the room. Standards are a copy, so later
/// changes do not alter old projects.
/// </summary>
public sealed record Project(IReadOnlyList<DesignData> Designs, WorkshopStandards Standards, Room? Room = null)
{
    /// <summary>A project with one design, as files before version 15 had.</summary>
    public Project(CabinetParameters cabinet, WorkshopStandards standards, IReadOnlyDictionary<PartSlot, PartId> partIds)
        : this([new DesignData(new Design(DesignId.New(), CabinetDocument.DefaultName, cabinet), partIds)], standards)
    {
    }

    /// <summary>The first design.</summary>
    public CabinetParameters Cabinet => Designs[0].Design.Parameters;

    /// <summary>The part IDs of the first design.</summary>
    public IReadOnlyDictionary<PartSlot, PartId> PartIds => Designs[0].PartIds;

    public static Project From(CabinetDocument document) => new(
        document.Designs.Select(d => new DesignData(d,
            // Shelves and dividers keep their IDs in the interior of the cabinet, free panels with themselves.
            document.PartsOf(d.Id).Where(p => p.Kind is not (PartKind.Shelf or PartKind.Divider or PartKind.Panel))
                .ToDictionary(p => p.Slot, p => p.Id))).ToList(),
        document.Standards,
        document.Room);

    public CabinetDocument ToDocument() =>
        new(Designs.Select(d => (d.Design, (IReadOnlyDictionary<PartSlot, PartId>?)d.PartIds)).ToList(), Standards, Room);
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
