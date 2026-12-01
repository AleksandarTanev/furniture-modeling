using System.Text.Json;
using System.Text.Json.Serialization;
using Furniture.Core.Cabinets;
using Furniture.Core.Parts;

namespace Furniture.Storage;

/// <summary>
/// The JSON of a project. It has its own types, so renaming something in Core does not change the file format.
/// Increase CurrentVersion when the format changes, and keep reading the older versions.
/// </summary>
internal static class ProjectFormat
{
    public const int CurrentVersion = 1;

    /// <summary>Upper limits that keep a damaged file from exhausting memory or time.</summary>
    private const decimal MaxSize = 100_000m;
    private const int MaxParts = 20_000;

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        AllowDuplicateProperties = false,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };

    private sealed record FileDto(int FormatVersion, CabinetDto Cabinet, StandardsDto Standards, PartDto[] Parts);

    private sealed record CabinetDto(decimal Width, decimal Height, decimal Depth, int Shelves, int Doors);

    private sealed record MaterialDto(string Name, decimal Thickness, bool HasGrain);

    private sealed record BandDto(string Name, decimal Thickness);

    private sealed record StandardsDto(
        MaterialDto Board, MaterialDto BackPanel, BandDto Band, decimal BackMargin, decimal ShelfWidthClearance,
        decimal ShelfDepthReduction, decimal DoorMargin, decimal DoorGap, decimal PreMilling, decimal SizeStep,
        decimal MaxDimension);

    private sealed record PartDto(RoleDto Role, int Index, Guid Id);

    private enum RoleDto
    {
        LeftSide,
        RightSide,
        Bottom,
        Top,
        Shelf,
        Door,
        Back,
    }

    private sealed record RecoveryDto(string? OriginalPath, DateTimeOffset SavedAt);

    public static byte[] Serialize(Project project)
    {
        var c = project.Cabinet;
        var s = project.Standards;
        return JsonSerializer.SerializeToUtf8Bytes(new FileDto(
            CurrentVersion,
            new CabinetDto(c.Width, c.Height, c.Depth, c.ShelfCount, c.DoorCount),
            new StandardsDto(
                new MaterialDto(s.Board.Name, s.Board.Thickness, s.Board.HasGrain),
                new MaterialDto(s.BackPanel.Name, s.BackPanel.Thickness, s.BackPanel.HasGrain),
                new BandDto(s.Band.Name, s.Band.Thickness),
                s.BackMargin, s.ShelfWidthClearance, s.ShelfDepthReduction, s.DoorMargin, s.DoorGap,
                s.PreMilling, s.SizeStep, s.MaxDimension),
            project.PartIds
                .OrderBy(p => p.Key.Role).ThenBy(p => p.Key.Index)
                .Select(p => new PartDto(ToDto(p.Key.Role), p.Key.Index, p.Value.Value))
                .ToArray()), Options);
    }

    public static int ReadVersion(byte[] json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.GetProperty("formatVersion").GetInt32();
    }

    /// <summary>Throws on anything that does not describe a valid cabinet.</summary>
    public static Project Deserialize(byte[] json)
    {
        var file = JsonSerializer.Deserialize<FileDto>(json, Options) ?? throw Invalid("empty");
        var s = file.Standards;
        var cabinet = new CabinetParameters(
            file.Cabinet.Width, file.Cabinet.Height, file.Cabinet.Depth, file.Cabinet.Shelves, file.Cabinet.Doors);
        var standards = new WorkshopStandards
        {
            Board = new Material(s.Board.Name, s.Board.Thickness, s.Board.HasGrain),
            BackPanel = new Material(s.BackPanel.Name, s.BackPanel.Thickness, s.BackPanel.HasGrain),
            Band = new EdgeBand(s.Band.Name, s.Band.Thickness),
            BackMargin = s.BackMargin,
            ShelfWidthClearance = s.ShelfWidthClearance,
            ShelfDepthReduction = s.ShelfDepthReduction,
            DoorMargin = s.DoorMargin,
            DoorGap = s.DoorGap,
            PreMilling = s.PreMilling,
            SizeStep = s.SizeStep,
            MaxDimension = s.MaxDimension,
        };

        decimal[] positive = [s.Board.Thickness, s.BackPanel.Thickness, s.Band.Thickness, s.SizeStep, s.MaxDimension];
        decimal[] notNegative =
        [
            s.BackMargin, s.ShelfWidthClearance, s.ShelfDepthReduction, s.DoorMargin, s.DoorGap, s.PreMilling,
        ];
        if (positive.Any(v => v is <= 0 or > MaxSize) || notNegative.Any(v => v is < 0 or > MaxSize))
            throw Invalid("standards");

        // Checked before the cabinet is built, so that a wrong count cannot create millions of parts.
        if (file.Parts.Length > MaxParts || file.Parts.Length != 5L + cabinet.ShelfCount + cabinet.DoorCount)
            throw Invalid("part count");
        if (CabinetValidator.Validate(cabinet, standards) is not null) throw Invalid("cabinet");

        var ids = file.Parts.ToDictionary(p => new PartSlot(FromDto(p.Role), p.Index), p => new PartId(p.Id));
        if (ids.Values.Distinct().Count() != ids.Count || ids.ContainsValue(default)) throw Invalid("part ids");
        var slots = CabinetBuilder.Build(cabinet, standards).Select(p => p.Slot);
        if (!slots.All(ids.ContainsKey)) throw Invalid("part slots");

        return new Project(cabinet, standards, ids);
    }

    public static byte[] SerializeRecovery(RecoveryInfo info) =>
        JsonSerializer.SerializeToUtf8Bytes(new RecoveryDto(info.OriginalPath, info.SavedAt), Options);

    public static RecoveryInfo DeserializeRecovery(byte[] json)
    {
        var dto = JsonSerializer.Deserialize<RecoveryDto>(json, Options) ?? throw Invalid("recovery");
        return new RecoveryInfo(dto.OriginalPath, dto.SavedAt);
    }

    private static RoleDto ToDto(PartRole role) => role switch
    {
        PartRole.LeftSide => RoleDto.LeftSide,
        PartRole.RightSide => RoleDto.RightSide,
        PartRole.Bottom => RoleDto.Bottom,
        PartRole.Top => RoleDto.Top,
        PartRole.Shelf => RoleDto.Shelf,
        PartRole.Door => RoleDto.Door,
        PartRole.Back => RoleDto.Back,
        _ => throw new ArgumentOutOfRangeException(nameof(role)),
    };

    private static PartRole FromDto(RoleDto role) => role switch
    {
        RoleDto.LeftSide => PartRole.LeftSide,
        RoleDto.RightSide => PartRole.RightSide,
        RoleDto.Bottom => PartRole.Bottom,
        RoleDto.Top => PartRole.Top,
        RoleDto.Shelf => PartRole.Shelf,
        RoleDto.Door => PartRole.Door,
        RoleDto.Back => PartRole.Back,
        _ => throw new ArgumentOutOfRangeException(nameof(role)),
    };

    private static InvalidDataException Invalid(string what) => new($"Invalid project: {what}");
}
