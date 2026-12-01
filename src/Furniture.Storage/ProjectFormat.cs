using System.Text.Json;
using System.Text.Json.Serialization;
using Furniture.Core.Cabinets;
using Furniture.Core.Parts;
using Furniture.Core.Sections;

namespace Furniture.Storage;

/// <summary>
/// The JSON of a project. It has its own types, so renaming something in Core does not change the file format.
/// Increase CurrentVersion when the format changes, and keep reading the older versions.
/// </summary>
internal static class ProjectFormat
{
    public const int CurrentVersion = 2;

    /// <summary>Upper limits that keep a damaged file from exhausting memory or time.</summary>
    private const decimal MaxSize = 100_000m;
    private const int MaxParts = 20_000;

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        MaxDepth = 64,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        AllowDuplicateProperties = false,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };

    private sealed record FileDto(int FormatVersion, CabinetDto Cabinet, StandardsDto Standards, PartDto[] Parts);

    private sealed record CabinetDto(decimal Width, decimal Height, decimal Depth, SectionDto Interior, int Doors);

    /// <summary>A space has neither children nor separators. Size is null for automatic.</summary>
    private sealed record SectionDto(
        decimal? Size = null, DirectionDto? Direction = null, SectionDto[]? Children = null,
        SeparatorDto[]? Separators = null);

    private sealed record SeparatorDto(Guid Id, bool Fixed);

    private enum DirectionDto
    {
        Columns,
        Rows,
    }

    // Version 1 had only equal, loose shelves over the full width. Their IDs were in the part list.
    private sealed record FileDto1(int FormatVersion, CabinetDto1 Cabinet, StandardsDto Standards, PartDto[] Parts);

    private sealed record CabinetDto1(decimal Width, decimal Height, decimal Depth, int Shelves, int Doors);

    private sealed record MaterialDto(string Name, decimal Thickness, bool HasGrain);

    private sealed record BandDto(string Name, decimal Thickness);

    private sealed record StandardsDto(
        MaterialDto Board, MaterialDto BackPanel, BandDto Band, decimal BackMargin, decimal ShelfWidthClearance,
        decimal ShelfDepthReduction, decimal DoorMargin, decimal DoorGap, decimal PreMilling, decimal SizeStep,
        decimal MaxDimension);

    private sealed record PartDto(RoleDto Role, int Index, Guid Id);

    /// <summary>Shelf appears only in version 1. Later, shelves and dividers are in the interior.</summary>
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

    private sealed record RecoveryDto(DateTimeOffset SavedAt, string? OriginalPath = null);

    public static byte[] Serialize(Project project)
    {
        var c = project.Cabinet;
        var s = project.Standards;
        return JsonSerializer.SerializeToUtf8Bytes(new FileDto(
            CurrentVersion,
            new CabinetDto(c.Width, c.Height, c.Depth, ToDto(c.Interior, null), c.DoorCount),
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
        var file = ReadVersion(json) == 1
            ? Upgrade(JsonSerializer.Deserialize<FileDto1>(json, Options) ?? throw Invalid("empty"))
            : JsonSerializer.Deserialize<FileDto>(json, Options) ?? throw Invalid("empty");
        var s = file.Standards;
        var cabinet = new CabinetParameters(
            file.Cabinet.Width, file.Cabinet.Height, file.Cabinet.Depth, file.Cabinet.Doors)
        {
            Interior = FromDto(file.Cabinet.Interior),
        };
        if (file.Cabinet.Interior.Size is not null) throw Invalid("interior size");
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
        if (file.Parts.Length > MaxParts || file.Parts.Length != 5L + cabinet.DoorCount)
            throw Invalid("part count");
        if (CabinetValidator.Validate(cabinet, standards) is not null) throw Invalid("cabinet");

        var ids = file.Parts.ToDictionary(p => new PartSlot(FromDto(p.Role), p.Index), p => new PartId(p.Id));
        var parts = CabinetBuilder.Build(
            cabinet, standards, slot => ids.TryGetValue(slot, out var id) ? id : throw Invalid("part slots"));
        if (parts.Any(p => p.Id == default) || parts.Select(p => p.Id).Distinct().Count() != parts.Count)
            throw Invalid("part ids");

        return new Project(cabinet, standards, ids);
    }

    private static FileDto Upgrade(FileDto1 old)
    {
        if (old.Parts.Length > MaxParts || old.Parts.Length != 5L + old.Cabinet.Shelves + old.Cabinet.Doors)
            throw Invalid("part count");
        var shelves = old.Parts.Where(p => p.Role == RoleDto.Shelf).OrderBy(p => p.Index).ToArray();
        if (shelves.Length != old.Cabinet.Shelves || shelves.Where((p, i) => p.Index != i).Any())
            throw Invalid("shelves");

        var space = new SectionDto(null, null, null, null);
        var interior = shelves.Length == 0
            ? space
            : new SectionDto(null, DirectionDto.Rows, Enumerable.Repeat(space, shelves.Length + 1).ToArray(),
                shelves.Select(p => new SeparatorDto(p.Id, false)).ToArray());
        return new FileDto(
            CurrentVersion,
            new CabinetDto(old.Cabinet.Width, old.Cabinet.Height, old.Cabinet.Depth, interior, old.Cabinet.Doors),
            old.Standards,
            old.Parts.Where(p => p.Role != RoleDto.Shelf).ToArray());
    }

    private static SectionDto ToDto(Section section, decimal? size) => section is Split split
        ? new SectionDto(
            size,
            split.Direction == SplitDirection.Columns ? DirectionDto.Columns : DirectionDto.Rows,
            split.Children.Select(c => ToDto(c.Section, c.Size)).ToArray(),
            split.Separators.Select(x => new SeparatorDto(x.Id.Value, x.IsFixed)).ToArray())
        : new SectionDto(size, null, null, null);

    private static Section FromDto(SectionDto dto)
    {
        if (dto is { Direction: null, Children: null, Separators: null }) return Space.New();
        if (dto.Direction is not { } direction || dto.Children is null || dto.Separators is null
            || dto.Children.Length < 2 || dto.Separators.Length != dto.Children.Length - 1
            || dto.Separators.Length > SectionTree.MaxSeparators
            || dto.Children.Contains(null) || dto.Separators.Contains(null))
            throw Invalid("section");

        return new Split(
            SectionId.New(),
            direction == DirectionDto.Columns ? SplitDirection.Columns : SplitDirection.Rows,
            new(dto.Children.Select(c => new SplitChild(FromDto(c), c.Size))),
            new(dto.Separators.Select(x => new Separator(new PartId(x.Id), x.Fixed))));
    }

    public static byte[] SerializeRecovery(RecoveryInfo info) =>
        JsonSerializer.SerializeToUtf8Bytes(new RecoveryDto(info.SavedAt, info.OriginalPath), Options);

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
        RoleDto.Door => PartRole.Door,
        RoleDto.Back => PartRole.Back,
        _ => throw Invalid("role"),
    };

    private static InvalidDataException Invalid(string what) => new($"Invalid project: {what}");
}
