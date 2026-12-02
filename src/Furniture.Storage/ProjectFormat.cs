using System.Text.Json;
using System.Text.Json.Serialization;
using Furniture.Core.Cabinets;
using Furniture.Core.Doors;
using Furniture.Core.Editing;
using Furniture.Core.Drawers;
using Furniture.Core.Fittings;
using Furniture.Core.Joints;
using Furniture.Core.Panels;
using Furniture.Core.Parts;
using Furniture.Core.Rooms;
using Furniture.Core.Sections;

namespace Furniture.Storage;

/// <summary>
/// The JSON of a project. It has its own types, so renaming something in Core does not change the file format.
/// Increase CurrentVersion when the format changes, and keep reading the older versions.
/// </summary>
internal static class ProjectFormat
{
    public const int CurrentVersion = 15;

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

    /// <summary>The first design is in Cabinet and Parts, as before version 15; the others follow it.</summary>
    private sealed record FileDto(
        int FormatVersion, CabinetDto Cabinet, StandardsDto Standards, PartDto[] Parts, Guid? Design = null, string? Name = null,
        DesignDto[]? OtherDesigns = null, RoomDto? Room = null);

    /// <summary>Since version 15.</summary>
    private sealed record DesignDto(Guid Id, string Name, CabinetDto Cabinet, PartDto[] Parts);

    /// <summary>Since version 15. Against a wall with Wall, Along and Gap; else free with X, Y and Angle.</summary>
    private sealed record InstanceDto(
        Guid Id, Guid Design, decimal Elevation, Guid? Wall = null, decimal? Along = null, decimal? Gap = null,
        decimal? X = null, decimal? Y = null, decimal? Angle = null);

    private sealed record CabinetDto(
        decimal Width, decimal Height, decimal Depth, SectionDto Interior, int Doors, OverrideDto[] Changes,
        DoorMountDto? DoorMount = null, DoorSideDto? DoorHinges = null, DoorsDto[]? SectionDoors = null,
        DrawersDto[]? Drawers = null, PanelDto[]? Panels = null, RoomDto? Room = null);

    /// <summary>The measured room. Since version 14, and only if there is one.</summary>
    private sealed record RoomDto(
        decimal Height, WallDto[] Walls, OpeningDto[] Openings, ObstacleDto[] Obstacles, ColorsDto Colors, InstanceDto[]? Instances = null);

    private sealed record WallDto(Guid Id, decimal Length, decimal Angle, decimal Thickness);

    private sealed record OpeningDto(Guid Id, Guid Wall, OpeningKindDto Kind, decimal Offset, decimal Width, decimal Height, decimal Sill);

    private sealed record ObstacleDto(
        Guid Id, Guid Wall, ObstacleKindDto Kind, decimal Offset, decimal Elevation, decimal Width, decimal Height, decimal Depth);

    private sealed record ColorsDto(string Walls, string Floor, string Ceiling);

    private enum OpeningKindDto
    {
        Door,
        Window,
    }

    private enum ObstacleKindDto
    {
        Socket,
        Switch,
        Pipe,
        Radiator,
        Other,
    }

    private static RoomDto ToDto(Room r) => new(
        r.Height,
        r.Walls.Select(w => new WallDto(w.Id.Value, w.Length, w.Angle, w.Thickness)).ToArray(),
        r.Openings.Select(o => new OpeningDto(o.Id.Value, o.Wall.Value, Enum.Parse<OpeningKindDto>(o.Kind.ToString()),
            o.Offset, o.Width, o.Height, o.Sill)).ToArray(),
        r.Obstacles.Select(o => new ObstacleDto(o.Id.Value, o.Wall.Value, Enum.Parse<ObstacleKindDto>(o.Kind.ToString()),
            o.Offset, o.Elevation, o.Width, o.Height, o.Depth)).ToArray(),
        new ColorsDto(r.Colors.Walls, r.Colors.Floor, r.Colors.Ceiling),
        r.Instances.Select(i => i.Placement switch
        {
            WallPlacement w => new InstanceDto(i.Id.Value, i.Design.Value, i.Elevation, w.Wall.Value, w.Along, w.Gap),
            FreePlacement f => new InstanceDto(i.Id.Value, i.Design.Value, i.Elevation, X: f.X, Y: f.Y, Angle: f.Angle),
            _ => throw new ArgumentException("Unknown placement."),
        }).ToArray());

    private static FurnitureInstance FromDto(InstanceDto i)
    {
        var free = i.X is not null || i.Y is not null || i.Angle is not null;
        InstancePlacement placement = (i.Wall, i.Along, i.Gap, free) switch
        {
            ({ } wall, { } along, { } gap, false) => new WallPlacement(new RoomItemId(wall), along, gap),
            (null, null, null, true) when i.X is { } x && i.Y is { } y && i.Angle is { } angle => new FreePlacement(x, y, angle),
            _ => throw Invalid("instance"),
        };
        return new FurnitureInstance(new RoomItemId(i.Id), new DesignId(i.Design), placement, i.Elevation);
    }

    private static Room FromDto(RoomDto r) => new Room(
        new(Limited(r.Walls).Select(w => new Wall(new RoomItemId(w.Id), w.Length, w.Angle, w.Thickness))), r.Height)
    {
        Openings = new(Limited(r.Openings).Select(o => new Opening(new RoomItemId(o.Id), new RoomItemId(o.Wall),
            Enum.Parse<OpeningKind>(o.Kind.ToString()), o.Offset, o.Width, o.Height, o.Sill))),
        Obstacles = new(Limited(r.Obstacles).Select(o => new Obstacle(new RoomItemId(o.Id), new RoomItemId(o.Wall),
            Enum.Parse<ObstacleKind>(o.Kind.ToString()), o.Offset, o.Elevation, o.Width, o.Height, o.Depth))),
        Colors = new RoomColors(r.Colors.Walls, r.Colors.Floor, r.Colors.Ceiling),
        Instances = new(Limited(r.Instances ?? []).Select(FromDto)),
    };

    /// <summary>A free panel. Since version 12.</summary>
    private sealed record PanelDto(
        Guid Id, decimal Length, decimal Width, OrientationDto Orientation, MaterialDto Material, AnchorDto X, AnchorDto Y,
        AnchorDto Z);

    /// <summary>Part is missing for the body.</summary>
    private sealed record AnchorDto(AnchorPointDto Target, AnchorPointDto Own, decimal Offset, Guid? Part = null);

    private enum OrientationDto
    {
        Lying,
        Upright,
        Facing,
    }

    private enum AnchorPointDto
    {
        Low,
        Center,
        High,
    }

    /// <summary>The drawers of a section. Since version 9. A null height is automatic.</summary>
    private sealed record DrawersDto(Guid Section, int Count, DrawerFrontDto Front, decimal?[] Heights);

    private enum DrawerFrontDto
    {
        Overlay,
        Inset,
        Inner,
    }

    /// <summary>The doors of a section. Since version 8. Before, all doors shared the whole front.</summary>
    private sealed record DoorsDto(Guid Section, int Count, DoorMountDto Mount, DoorSideDto Hinges);

    private enum DoorMountDto
    {
        Overlay,
        Inset,
    }

    private enum DoorSideDto
    {
        Left,
        Right,
    }

    /// <summary>What the user changed about one part. Missing values mean the default.</summary>
    private sealed record OverrideDto(
        Guid Part, string? Name = null, MaterialDto? Material = null, GrainDto? Grain = null,
        BandChoiceDto? Start = null, BandChoiceDto? End = null, BandChoiceDto? Front = null, BandChoiceDto? Back = null,
        OperationDto[]? Operations = null);

    /// <summary>A hole or a groove. Since version 5. Only the values of its kind are there.</summary>
    private sealed record OperationDto(
        Guid Id, OperationKindDto Kind, FaceDto Face, MeasureDto? U = null, MeasureDto? V = null, decimal? Diameter = null,
        decimal? Depth = null, bool? Through = null, bool? AlongU = null, MeasureDto? Distance = null,
        decimal? Width = null, decimal? StopLow = null, decimal? StopHigh = null);

    private sealed record MeasureDto(decimal Offset, bool FromEnd);

    private enum OperationKindDto
    {
        Hole,
        Groove,
    }

    private enum FaceDto
    {
        Low,
        High,
        Start,
        End,
        Front,
        Back,
    }

    /// <summary>A missing band is a choice of no band.</summary>
    private sealed record BandChoiceDto(BandDto? Band = null);

    private enum GrainDto
    {
        None,
        AlongLength,
        AlongWidth,
    }

    // Version 2 had no changes of single parts, and no materials and bands to choose from.
    private sealed record FileDto2(int FormatVersion, CabinetDto2 Cabinet, StandardsDto2 Standards, PartDto[] Parts);

    private sealed record CabinetDto2(decimal Width, decimal Height, decimal Depth, SectionDto Interior, int Doors);

    /// <summary>
    /// A space has neither children nor separators. Size is null for automatic. Before version 4 there was no ID.
    /// </summary>
    private sealed record SectionDto(
        decimal? Size = null, DirectionDto? Direction = null, SectionDto[]? Children = null,
        SeparatorDto[]? Separators = null, Guid? Id = null);

    private sealed record SeparatorDto(Guid Id, bool Fixed);

    private enum DirectionDto
    {
        Columns,
        Rows,
    }

    // Version 1 had only equal, loose shelves over the full width. Their IDs were in the part list.
    private sealed record FileDto1(int FormatVersion, CabinetDto1 Cabinet, StandardsDto2 Standards, PartDto[] Parts);

    private sealed record CabinetDto1(decimal Width, decimal Height, decimal Depth, int Shelves, int Doors);

    private sealed record MaterialDto(string Name, decimal Thickness, bool HasGrain);

    private sealed record BandDto(string Name, decimal Thickness);

    private sealed record StandardsDto(
        MaterialDto Board, MaterialDto BackPanel, BandDto Band, decimal BackMargin, decimal ShelfWidthClearance,
        decimal ShelfDepthReduction, decimal DoorMargin, decimal DoorGap, decimal PreMilling, decimal SizeStep,
        decimal MaxDimension, MaterialDto[] Materials, BandDto[] Bands, JointsDto? Joints = null,
        FittingsDto? Fittings = null, HingesDto? Hinges = null,
        MaterialDto? DrawerBoard = null, MaterialDto? DrawerBottom = null, DrawerRulesDto? Drawers = null,
        decimal? SheetLength = null, decimal? SheetWidth = null, decimal? BandAllowance = null,
        decimal? Kerf = null, decimal? SheetTrim = null);

    /// <summary>Since version 9. The measurements by name; all of them must be there.</summary>
    private sealed record DrawerRulesDto(SlideTypeDto Slides, Dictionary<string, decimal> Measurements, BoxCornersDto? Corners = null);

    /// <summary>Since version 10.</summary>
    private enum BoxCornersDto
    {
        None,
        Dowels,
    }

    private enum SlideTypeDto
    {
        None,
        Side,
    }

    /// <summary>Since version 8. The measurements by name; all of them must be there.</summary>
    private sealed record HingesDto(HingeTypeDto Type, Dictionary<string, decimal> Measurements);

    private enum HingeTypeDto
    {
        None,
        Cup,
    }

    /// <summary>Since version 7. The measurements by name; all of them must be there.</summary>
    private sealed record FittingsDto(
        BackTypeDto Back, PinModeDto Pins, BaseTypeDto Base, Dictionary<string, decimal> Measurements);

    private enum BackTypeDto
    {
        Overlay,
        Rebate,
        Groove,
    }

    private enum PinModeDto
    {
        None,
        Around,
        Row,
    }

    private enum BaseTypeDto
    {
        None,
        Legs,
        LegsAndPlinth,
        SidesToFloor,
    }

    /// <summary>Since version 6. The measurements by name; all of them must be there.</summary>
    private sealed record JointsDto(
        JointTypeDto TopBottom, JointTypeDto Shelf, JointTypeDto Divider, Dictionary<string, decimal> Measurements);

    private enum JointTypeDto
    {
        None,
        Dowel,
        Confirmat,
        Cam,
        CamAndDowel,
    }

    private sealed record StandardsDto2(
        MaterialDto Board, MaterialDto BackPanel, BandDto Band, decimal BackMargin, decimal ShelfWidthClearance,
        decimal ShelfDepthReduction, decimal DoorMargin, decimal DoorGap, decimal PreMilling, decimal SizeStep,
        decimal MaxDimension);

    /// <summary>The section is that of a drawer, or of a door that does not belong to the whole front.</summary>
    private sealed record PartDto(RoleDto Role, int Index, Guid Id, Guid? Section = null);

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
        Plinth,
        DrawerFront,
        DrawerLeft,
        DrawerRight,
        DrawerBoxFront,
        DrawerBoxBack,
        DrawerBottom,
    }

    private sealed record RecoveryDto(DateTimeOffset SavedAt, string? OriginalPath = null);

    public static byte[] Serialize(Project project)
    {
        var first = project.Designs[0];
        return JsonSerializer.SerializeToUtf8Bytes(new FileDto(
            CurrentVersion, ToDto(first.Design.Parameters), ToDto(project.Standards), ToDto(first.PartIds), first.Design.Id.Value,
            first.Design.Name,
            project.Designs.Skip(1).Select(d => new DesignDto(d.Design.Id.Value, d.Design.Name, ToDto(d.Design.Parameters), ToDto(d.PartIds)))
                .ToArray(),
            project.Room is { } room ? ToDto(room) : null), Options);
    }

    private static CabinetDto ToDto(CabinetParameters c) =>
        new(c.Width, c.Height, c.Depth, ToDto(c.Interior, null), c.DoorCount,
            c.Overrides.OrderBy(o => o.Key.Value).Select(o => ToDto(o.Key, o.Value)).ToArray(),
            DoorSet.Find(c.Doors, null) is { } w ? ToDto(w.Mount) : null, DoorSet.Find(c.Doors, null) is { } x ? ToDto(x.Hinges) : null,
            c.Doors.Where(d => d.Section is not null)
                .Select(d => new DoorsDto(d.Section!.Value.Value, d.Count, ToDto(d.Mount), ToDto(d.Hinges))).ToArray(),
            c.Drawers.Select(d => new DrawersDto(d.Section.Value, d.Count, Enum.Parse<DrawerFrontDto>(d.Front.ToString()),
                d.Heights.ToArray())).ToArray(),
            c.FreePanels.Select(ToDto).ToArray());

    private static PartDto[] ToDto(IReadOnlyDictionary<PartSlot, PartId> ids) => ids
        .OrderBy(p => p.Key.Role).ThenBy(p => p.Key.Section?.Value).ThenBy(p => p.Key.Index)
        .Select(p => new PartDto(ToDto(p.Key.Role), p.Key.Index, p.Value.Value, p.Key.Section?.Value))
        .ToArray();

    public static int ReadVersion(byte[] json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.GetProperty("formatVersion").GetInt32();
    }

    /// <summary>Throws on anything that does not describe a valid cabinet.</summary>
    public static Project Deserialize(byte[] json)
    {
        var file = ReadVersion(json) switch
        {
            1 => Upgrade(Upgrade(Read<FileDto1>(json))),
            2 => Upgrade(Read<FileDto2>(json)),
            _ => Read<FileDto>(json),
        };
        var version = ReadVersion(json);
        var standards = FromDto(file.Standards);
        if (version >= 6 && file.Standards.Joints is null) throw Invalid("joints");
        if (version >= 7 && file.Standards.Fittings is null) throw Invalid("fittings");
        if (version >= 8 && (file.Standards.Hinges is null || file.Cabinet.SectionDoors is null
            || file.Standards.Fittings!.Measurements.Count != FittingStandards.Fields.Count))
            throw Invalid("doors");

        if (version >= 9 && (file.Cabinet.Drawers is null || file.Standards.Drawers is null
            || file.Standards.DrawerBoard is null || file.Standards.DrawerBottom is null))
            throw Invalid("drawers");

        if (version >= 10 && (file.Standards.SheetLength is null || file.Standards.SheetWidth is null
            || file.Standards.Drawers!.Corners is null))
            throw Invalid("sheets");

        if (version >= 11 && file.Standards.BandAllowance is null) throw Invalid("band allowance");
        if (version >= 12 && file.Cabinet.Panels is null) throw Invalid("panels");
        if (version >= 13 && (file.Standards.Kerf is null || file.Standards.SheetTrim is null)) throw Invalid("kerf");
        if (version < 14 && file.Cabinet.Room is not null) throw Invalid("room");
        if (version < 15 && (file.Room is not null || file.Cabinet.Room?.Instances is not null)) throw Invalid("room");
        if (version >= 15 && (file.Design is null || file.Name is null || file.OtherDesigns is null || file.Cabinet.Room is not null))
            throw Invalid("designs");
        if (Limited(file.OtherDesigns ?? []).Length + 1 > Design.MaxDesigns) throw Invalid("designs");

        var designs = new List<DesignData>();
        var (cabinet, ids) = ReadDesign(file.Cabinet, file.Parts, standards, version);
        designs.Add(new DesignData(new Design(file.Design is { } id ? new DesignId(id) : DesignId.New(), file.Name ?? CabinetDocument.DefaultName, cabinet), ids));
        foreach (var d in file.OtherDesigns ?? [])
        {
            var (parameters, partIds) = ReadDesign(d.Cabinet, d.Parts, standards, version);
            designs.Add(new DesignData(new Design(new DesignId(d.Id), d.Name, parameters), partIds));
        }

        if (designs.Select(d => d.Design.Id).Distinct().Count() != designs.Count || designs.Any(d => !Design.IsName(d.Design.Name))
            || designs.Select(d => d.Design.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() != designs.Count)
            throw Invalid("designs");
        var allIds = designs.SelectMany(d => d.PartIds.Values).ToList();
        if (allIds.Distinct().Count() != allIds.Count) throw Invalid("part ids");

        // Version 14 had the room in the cabinet.
        var room = (file.Room ?? file.Cabinet.Room) is { } r ? FromDto(r) : null;
        if (room is not null && RoomValidator.Validate(room, designs.Select(d => d.Design.Id).ToList()) is not null) throw Invalid("room");
        return new Project(designs, standards, room);
    }

    private static (CabinetParameters Cabinet, IReadOnlyDictionary<PartSlot, PartId> Ids) ReadDesign(
        CabinetDto c, PartDto[] partDtos, WorkshopStandards standards, int version)
    {
        if (version >= 8 && c.SectionDoors is null) throw Invalid("doors");
        if (version >= 9 && c.Drawers is null) throw Invalid("drawers");
        if (version >= 12 && c.Panels is null) throw Invalid("panels");
        var sectionIds = version < 4 ? null : new HashSet<Guid>();
        var cabinet = new CabinetParameters(c.Width, c.Height, c.Depth)
        {
            Doors = ReadDoors(c),
            Drawers = ReadDrawers(c),
            Interior = FromDto(c.Interior, sectionIds),
            Overrides = ReadChanges(c.Changes),
            FreePanels = new(Limited(c.Panels ?? []).Select(FromDto)),
        };
        if (c.Interior.Size is not null) throw Invalid("interior size");

        // Checked before the cabinet is built, so that a wrong count cannot create millions of parts.
        if (partDtos.Length > MaxParts || partDtos.Length != 5L + cabinet.Doors.Sum(d => (long)d.Count)
            + cabinet.Drawers.Sum(d => (long)d.Count * (d.Front == DrawerFront.Inner ? 5 : 6)) + (standards.Fittings.HasPlinth ? 1 : 0))
            throw Invalid("part count");
        if (CabinetValidator.Validate(cabinet, standards) is not null) throw Invalid("cabinet");

        var ids = partDtos.ToDictionary(p => new PartSlot(FromDto(p.Role), p.Index, p.Section is { } id ? new SectionId(id) : null), p => new PartId(p.Id));
        var parts = CabinetBuilder.Build(
            cabinet, standards, slot => ids.TryGetValue(slot, out var part) ? part : throw Invalid("part slots"));
        if (parts.Any(p => p.Id == default) || parts.Select(p => p.Id).Distinct().Count() != parts.Count)
            throw Invalid("part ids");

        if (cabinet.Overrides.Only(parts).Count != c.Changes.Length) throw Invalid("changes");

        return (cabinet, ids);
    }

    private static ValueList<DoorSet> ReadDoors(CabinetDto c)
    {
        var sets = new List<DoorSet>();
        if (c.Doors != 0) sets.Add(new DoorSet(null, c.Doors, FromDto(c.DoorMount ?? DoorMountDto.Overlay), FromDto(c.DoorHinges ?? DoorSideDto.Left)));
        sets.AddRange(Limited(c.SectionDoors ?? []).Select(d =>
            new DoorSet(new SectionId(d.Section), d.Count, FromDto(d.Mount), FromDto(d.Hinges))));

        // The whole inside is the whole front, and no doors are not stored.
        return sets.All(d => d.Count != 0 && (d.Section is null || d.Section.Value.Value != c.Interior.Id)) ? new(sets) : throw Invalid("doors");
    }

    private static ValueList<DrawerSet> ReadDrawers(CabinetDto c) => new(Limited(c.Drawers ?? []).Select(d => new DrawerSet(
        new SectionId(d.Section), d.Count, Enum.Parse<DrawerFront>(d.Front.ToString()),
        d.Heights.Length <= DrawerSet.MaxCount ? new(d.Heights) : throw Invalid("drawer heights"))));

    private static PanelDto ToDto(FreePanel p) => new(
        p.Id.Value, p.Length, p.Width, Enum.Parse<OrientationDto>(p.Orientation.ToString()), ToDto(p.Material),
        ToDto(p.X), ToDto(p.Y), ToDto(p.Z));

    private static AnchorDto ToDto(AxisAnchor a) => new(
        Enum.Parse<AnchorPointDto>(a.Target.ToString()), Enum.Parse<AnchorPointDto>(a.Own.ToString()), a.Offset, a.Part?.Value);

    private static FreePanel FromDto(PanelDto p) => p.Id == default || p.X is null || p.Y is null || p.Z is null
        ? throw Invalid("panel")
        : new(new PartId(p.Id), Thickness(p.Length), Thickness(p.Width), Enum.Parse<PanelOrientation>(p.Orientation.ToString()),
            FromDto(p.Material ?? throw Invalid("panel material")), FromDto(p.X), FromDto(p.Y), FromDto(p.Z));

    private static AxisAnchor FromDto(AnchorDto a) => new(
        a.Part is { } id ? (id == default ? throw Invalid("anchor") : new PartId(id)) : null,
        Enum.Parse<AnchorPoint>(a.Target.ToString()), Enum.Parse<AnchorPoint>(a.Own.ToString()),
        Math.Abs(a.Offset) <= MaxSize ? a.Offset : throw Invalid("anchor offset"));

    private static DoorMountDto ToDto(DoorMount mount) => Enum.Parse<DoorMountDto>(mount.ToString());

    private static DoorMount FromDto(DoorMountDto mount) => Enum.Parse<DoorMount>(mount.ToString());

    private static DoorSideDto ToDto(DoorSide side) => Enum.Parse<DoorSideDto>(side.ToString());

    private static DoorSide FromDto(DoorSideDto side) => Enum.Parse<DoorSide>(side.ToString());

    private static T Read<T>(byte[] json) => JsonSerializer.Deserialize<T>(json, Options) ?? throw Invalid("empty");

    private static T[] Limited<T>(T[] items) =>
        items.Length <= MaxParts && !items.Contains(default) ? items : throw Invalid("list");

    private static PartOverrides ReadChanges(OverrideDto[] changes) =>
        new(Limited(changes).ToDictionary(c => new PartId(c.Part), FromDto));

    public static string SerializeStandards(WorkshopStandards s) => JsonSerializer.Serialize(ToDto(s), Options);

    public static WorkshopStandards DeserializeStandards(string json) =>
        FromDto(JsonSerializer.Deserialize<StandardsDto>(json, Options) ?? throw Invalid("empty"));

    private static StandardsDto ToDto(WorkshopStandards s) => new StandardsDto(
            ToDto(s.Board), ToDto(s.BackPanel), ToDto(s.Band),
            s.BackMargin, s.ShelfWidthClearance, s.ShelfDepthReduction, s.DoorMargin, s.DoorGap,
            s.PreMilling, s.SizeStep, s.MaxDimension,
            s.Materials.Select(ToDto).ToArray(), s.Bands.Select(ToDto).ToArray(),
            new JointsDto(ToDto(s.Joints.TopBottom), ToDto(s.Joints.Shelf), ToDto(s.Joints.Divider),
                JointStandards.Fields.ToDictionary(f => f.Name, f => f.Read(s.Joints))),
            new FittingsDto(
                Enum.Parse<BackTypeDto>(s.Fittings.Back.ToString()), Enum.Parse<PinModeDto>(s.Fittings.Pins.ToString()),
                Enum.Parse<BaseTypeDto>(s.Fittings.Base.ToString()),
                FittingStandards.Fields.ToDictionary(f => f.Name, f => f.Read(s.Fittings))),
            new HingesDto(Enum.Parse<HingeTypeDto>(s.Hinges.Type.ToString()),
                HingeStandards.Fields.ToDictionary(f => f.Name, f => f.Read(s.Hinges))),
            ToDto(s.DrawerBoard), ToDto(s.DrawerBottom),
            new DrawerRulesDto(Enum.Parse<SlideTypeDto>(s.Drawers.Type.ToString()),
                DrawerStandards.Fields.ToDictionary(f => f.Name, f => f.Read(s.Drawers)), Enum.Parse<BoxCornersDto>(s.Drawers.Corners.ToString())),
            s.SheetLength, s.SheetWidth, s.BandAllowance, s.Kerf, s.SheetTrim);

    private static DrawerStandards FromDto(DrawerRulesDto? dto)
    {
        if (dto is null) return new DrawerStandards();

        // Version 9 had no dowels in the corners of the box.
        var fields = DrawerStandards.Fields.Where(f => dto.Corners is not null || !f.Name.StartsWith("cornerDowel")).ToList();
        if (dto.Measurements.Count != fields.Count) throw Invalid("drawers");

        var start = new DrawerStandards
        {
            Type = Enum.Parse<SlideType>(dto.Slides.ToString()),
            Corners = Enum.Parse<BoxCorners>((dto.Corners ?? BoxCornersDto.None).ToString()),
        };
        return fields.Aggregate(start,
            (current, field) => dto.Measurements.TryGetValue(field.Name, out var value)
                ? field.Write(current, value) : throw Invalid("drawers"));
    }

    private static HingeStandards FromDto(HingesDto? dto)
    {
        if (dto is null) return new HingeStandards();
        if (dto.Measurements.Count != HingeStandards.Fields.Count) throw Invalid("hinges");

        return HingeStandards.Fields.Aggregate(new HingeStandards { Type = Enum.Parse<HingeType>(dto.Type.ToString()) },
            (current, field) => dto.Measurements.TryGetValue(field.Name, out var value)
                ? field.Write(current, value) : throw Invalid("hinges"));
    }

    private static FittingStandards FromDto(FittingsDto? dto)
    {
        if (dto is null) return new FittingStandards();

        // Version 7 had no diameter of the legs.
        var fields = FittingStandards.Fields.Where(f => f.Name != "legDiameter" || dto.Measurements.ContainsKey(f.Name)).ToList();
        if (dto.Measurements.Count != fields.Count) throw Invalid("fittings");

        var fittings = new FittingStandards
        {
            Back = Enum.Parse<BackType>(dto.Back.ToString()),
            Pins = Enum.Parse<PinMode>(dto.Pins.ToString()),
            Base = Enum.Parse<BaseType>(dto.Base.ToString()),
        };
        return fields.Aggregate(fittings, (current, field) =>
            dto.Measurements.TryGetValue(field.Name, out var value) ? field.Write(current, value) : throw Invalid("fittings"));
    }

    private static JointTypeDto ToDto(JointType type) => Enum.Parse<JointTypeDto>(type.ToString());

    private static JointType FromDto(JointTypeDto type) => Enum.Parse<JointType>(type.ToString());

    /// <summary>Files of older versions have no joints, so their cabinets do not change.</summary>
    private static JointStandards FromDto(JointsDto? dto)
    {
        if (dto is null) return new JointStandards();
        if (dto.Measurements.Count != JointStandards.Fields.Count) throw Invalid("joints");

        var joints = new JointStandards
        {
            TopBottom = FromDto(dto.TopBottom), Shelf = FromDto(dto.Shelf), Divider = FromDto(dto.Divider),
        };
        return JointStandards.Fields.Aggregate(joints, (current, field) =>
            dto.Measurements.TryGetValue(field.Name, out var value) ? field.Write(current, value) : throw Invalid("joints"));
    }

    private static WorkshopStandards FromDto(StandardsDto s)
    {
        var standards = new WorkshopStandards
        {
            Board = FromDto(s.Board),
            BackPanel = FromDto(s.BackPanel),
            Band = FromDto(s.Band),
            Materials = new(Limited(s.Materials).Select(FromDto)),
            Bands = new(Limited(s.Bands).Select(FromDto)),
            BackMargin = s.BackMargin,
            ShelfWidthClearance = s.ShelfWidthClearance,
            ShelfDepthReduction = s.ShelfDepthReduction,
            DoorMargin = s.DoorMargin,
            DoorGap = s.DoorGap,
            PreMilling = s.PreMilling,
            SizeStep = s.SizeStep,
            MaxDimension = s.MaxDimension,
            Joints = FromDto(s.Joints),
            Fittings = FromDto(s.Fittings),
            Hinges = FromDto(s.Hinges),
            Drawers = FromDto(s.Drawers),
            SheetLength = s.SheetLength ?? WorkshopStandards.Default.SheetLength,
            SheetWidth = s.SheetWidth ?? WorkshopStandards.Default.SheetWidth,
            BandAllowance = s.BandAllowance ?? 0m,
            Kerf = s.Kerf ?? WorkshopStandards.Default.Kerf,
            SheetTrim = s.SheetTrim ?? WorkshopStandards.Default.SheetTrim,
            DrawerBoard = s.DrawerBoard is { } board ? FromDto(board) : WorkshopStandards.Default.DrawerBoard,
            DrawerBottom = s.DrawerBottom is { } bottom ? FromDto(bottom) : WorkshopStandards.Default.DrawerBottom,
        };
        return StandardsValidator.IsValid(standards) ? standards : throw Invalid("standards");
    }

    private static FileDto Upgrade(FileDto2 old)
    {
        var (c, s, examples) = (old.Cabinet, old.Standards, WorkshopStandards.Default);
        return new FileDto(
            CurrentVersion,
            new CabinetDto(c.Width, c.Height, c.Depth, c.Interior, c.Doors, []),
            new StandardsDto(
                s.Board, s.BackPanel, s.Band, s.BackMargin, s.ShelfWidthClearance, s.ShelfDepthReduction, s.DoorMargin,
                s.DoorGap, s.PreMilling, s.SizeStep, s.MaxDimension,
                new[] { s.Board, s.BackPanel }.Concat(examples.Materials.Select(ToDto)).Distinct().ToArray(),
                new[] { s.Band }.Concat(examples.Bands.Select(ToDto)).Distinct().ToArray()),
            old.Parts);
    }

    private static MaterialDto ToDto(Material m) => new(m.Name, m.Thickness, m.HasGrain);

    private static BandDto ToDto(EdgeBand b) => new(b.Name, b.Thickness);

    private static Material FromDto(MaterialDto m) => new(m.Name, Thickness(m.Thickness), m.HasGrain);

    private static EdgeBand FromDto(BandDto b) => new(b.Name, Thickness(b.Thickness));

    private static decimal Thickness(decimal value) => value is > 0 and <= MaxSize ? value : throw Invalid("thickness");

    private static OverrideDto ToDto(PartId part, PartOverride o)
    {
        return new OverrideDto(
            part.Value, o.Name, o.Material is null ? null : ToDto(o.Material), o.Grain switch
            {
                null => null,
                GrainDirection.None => GrainDto.None,
                GrainDirection.AlongLength => GrainDto.AlongLength,
                _ => GrainDto.AlongWidth,
            }, Choice(o.Start), Choice(o.End), Choice(o.Front), Choice(o.Back),
            o.Operations.Count == 0 ? null : o.Operations.Select(ToDto).ToArray());

        BandChoiceDto? Choice(BandChoice? c) =>
            c is null ? null : new BandChoiceDto(c.Band is null ? null : ToDto(c.Band));
    }

    private static OperationDto ToDto(Operation operation) => operation switch
    {
        Hole h => new(h.Id.Value, OperationKindDto.Hole, ToDto(h.Face), ToDto(h.U), ToDto(h.V), h.Diameter, h.Depth,
            h.Depth is null ? true : null),
        Groove g => new(g.Id.Value, OperationKindDto.Groove, ToDto(g.Face), AlongU: g.AlongU, Distance: ToDto(g.Distance),
            Width: g.Width, Depth: g.Depth, StopLow: g.StopLow, StopHigh: g.StopHigh),
        _ => throw new ArgumentOutOfRangeException(nameof(operation)),
    };

    private static MeasureDto ToDto(Measure m) => new(m.Offset, m.FromEnd);

    private static Measure FromDto(MeasureDto m) => new(m.Offset, m.FromEnd);

    private static FaceDto ToDto(PartFace face) => Enum.Parse<FaceDto>(face.ToString());

    private static ValueList<Operation> ReadOperations(OperationDto[] operations)
    {
        if (operations.Length > OperationGeometry.MaxPerPart || operations.Contains(null)) throw Invalid("operations");

        var result = new ValueList<Operation>(operations.Select(FromDto));
        return result.Select(o => o.Id).Distinct().Count() == result.Count && result.All(o => o.Id != default)
            ? result : throw Invalid("operation ids");
    }

    /// <summary>Whether it fits into the part is checked when the cabinet is built.</summary>
    private static Operation FromDto(OperationDto o)
    {
        var (id, face) = (new OperationId(o.Id), Enum.Parse<PartFace>(o.Face.ToString()));
        return o switch
        {
            { Kind: OperationKindDto.Hole, U: { } u, V: { } v, Diameter: { } diameter, AlongU: null, Distance: null,
                Width: null, StopLow: null, StopHigh: null } when (o.Depth is null) == (o.Through == true) =>
                new Hole(id, face, FromDto(u), FromDto(v), diameter, o.Depth),
            { Kind: OperationKindDto.Groove, U: null, V: null, Diameter: null, Through: null, AlongU: { } along,
                Distance: { } distance, Width: { } width, Depth: { } depth, StopLow: { } low, StopHigh: { } high } =>
                new Groove(id, face, along, FromDto(distance), width, depth, low, high),
            _ => throw Invalid("operation"),
        };
    }

    private static PartOverride FromDto(OverrideDto o)
    {
        if (o.Name is not null && (o.Name.Trim() != o.Name || o.Name.Length is 0 or > PartOverride.MaxNameLength))
            throw Invalid("name");
        return new PartOverride(
            o.Name, o.Material is null ? null : FromDto(o.Material), o.Grain switch
            {
                null => null,
                GrainDto.None => GrainDirection.None,
                GrainDto.AlongLength => GrainDirection.AlongLength,
                _ => GrainDirection.AlongWidth,
            }, Choice(o.Start), Choice(o.End), Choice(o.Front), Choice(o.Back))
        {
            Operations = ReadOperations(o.Operations ?? []),
        };

        BandChoice? Choice(BandChoiceDto? c) =>
            c is null ? null : new BandChoice(c.Band is null ? null : FromDto(c.Band));
    }

    private static FileDto2 Upgrade(FileDto1 old)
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
        return new FileDto2(
            2,
            new CabinetDto2(old.Cabinet.Width, old.Cabinet.Height, old.Cabinet.Depth, interior, old.Cabinet.Doors),
            old.Standards,
            old.Parts.Where(p => p.Role != RoleDto.Shelf).ToArray());
    }

    private static SectionDto ToDto(Section section, decimal? size) => section is Split split
        ? new SectionDto(
            size,
            split.Direction == SplitDirection.Columns ? DirectionDto.Columns : DirectionDto.Rows,
            split.Children.Select(c => ToDto(c.Section, c.Size)).ToArray(),
            split.Separators.Select(x => new SeparatorDto(x.Id.Value, x.IsFixed)).ToArray(),
            section.Id.Value)
        : new SectionDto(size, Id: section.Id.Value);

    /// <param name="ids">The IDs so far, or null for files of a version without IDs, which get new ones.</param>
    private static Section FromDto(SectionDto dto, HashSet<Guid>? ids)
    {
        var id = SectionId.New();
        if (ids is not null)
        {
            if (dto.Id is not { } stored || stored == default || !ids.Add(stored)) throw Invalid("section id");
            id = new SectionId(stored);
        }

        if (dto is { Direction: null, Children: null, Separators: null }) return new Space(id);
        if (dto.Direction is not { } direction || dto.Children is null || dto.Separators is null
            || dto.Children.Length < 2 || dto.Separators.Length != dto.Children.Length - 1
            || dto.Separators.Length > SectionTree.MaxSeparators
            || dto.Children.Contains(null) || dto.Separators.Contains(null))
            throw Invalid("section");

        return new Split(
            id,
            direction == DirectionDto.Columns ? SplitDirection.Columns : SplitDirection.Rows,
            new(dto.Children.Select(c => new SplitChild(FromDto(c, ids), c.Size))),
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
        PartRole.Plinth => RoleDto.Plinth,
        PartRole.DrawerFront => RoleDto.DrawerFront,
        PartRole.DrawerLeft => RoleDto.DrawerLeft,
        PartRole.DrawerRight => RoleDto.DrawerRight,
        PartRole.DrawerBoxFront => RoleDto.DrawerBoxFront,
        PartRole.DrawerBoxBack => RoleDto.DrawerBoxBack,
        PartRole.DrawerBottom => RoleDto.DrawerBottom,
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
        RoleDto.Plinth => PartRole.Plinth,
        RoleDto.DrawerFront => PartRole.DrawerFront,
        RoleDto.DrawerLeft => PartRole.DrawerLeft,
        RoleDto.DrawerRight => PartRole.DrawerRight,
        RoleDto.DrawerBoxFront => PartRole.DrawerBoxFront,
        RoleDto.DrawerBoxBack => PartRole.DrawerBoxBack,
        RoleDto.DrawerBottom => PartRole.DrawerBottom,
        _ => throw Invalid("role"),
    };

    private static InvalidDataException Invalid(string what) => new($"Invalid project: {what}");
}
