using System.Text.Json;
using Furniture.Core.Cabinets;
using Furniture.Core.Sections;
using Furniture.Core.Doors;
using Furniture.Core.Drawers;
using Furniture.Core.Editing;
using Furniture.Core.Fittings;
using Furniture.Core.Joints;
using Furniture.Core.Panels;
using Furniture.Core.Parts;
using Furniture.Core.Rooms;

namespace Furniture.Cli;

/// <summary>Something the caller did wrong, with a message that tells how to do it right.</summary>
public sealed class ToolException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;

    /// <summary>The number of the command that failed, from 1.</summary>
    public int? Command { get; init; }
}

/// <summary>Executes the commands of a JSON list on a document, one after another.</summary>
public sealed class CommandReader(CabinetDocument document, WorkshopStandards library)
{
    public const int MaxCommands = 1000;

    private static readonly string[] Names =
    [
        "setWidth", "setHeight", "setDepth", "setDoors", "setDoorMount", "setDoorHinges", "setDrawers", "setDrawerFront", "setDrawerHeights", "setShelves", "setDividers", "setSectionSize", "setShelfFixed",
        "removeBoard", "setPartName", "setPartMaterial", "setPartGrain", "setPartBand", "resetPart",
        "addHole", "addGroove", "removeOperation", "setJoint", "setBack", "setPins", "setBase", "setHinges", "setSlides", "setDrawerCorners", "setBoard", "setBackPanel", "setDrawerBoard", "setDrawerBottom", "setBand", "setStandard",
        "addPanel", "setPanel", "removePanel", "copyPanel", "mirrorPanel", "joinPanel", "leavePanel",
        "createRoom", "removeRoom", "setRoom", "setWall", "splitWall", "removeWall", "addOpening", "setOpening", "removeOpening",
        "addObstacle", "setObstacle", "removeObstacle",
        "addDesign", "useDesign", "renameDesign", "removeDesign", "copyDesign", "addInstance", "setInstance", "removeInstance", "makeUnique",
    ];

    private JsonElement _command;
    private readonly HashSet<string> _used = [];

    /// <summary>Reads a list, or an object with a list named "commands". Returns the number of commands.</summary>
    /// <exception cref="ToolException">A command is wrong or not possible. The document is then not usable.</exception>
    public int Execute(string json)
    {
        using var parsed = Parse(json);
        var list = parsed.RootElement;
        if (list.ValueKind == JsonValueKind.Object)
        {
            if (!list.TryGetProperty("commands", out var inner) || list.EnumerateObject().Count() != 1)
                throw new ToolException("badInput", "Expected a list of commands, or an object with only \"commands\".");
            list = inner;
        }

        if (list.ValueKind != JsonValueKind.Array)
            throw new ToolException("badInput", "Expected a list of commands: [{\"do\": \"setWidth\", \"value\": 900}]");
        if (list.GetArrayLength() > MaxCommands)
            throw new ToolException("badInput", $"At most {MaxCommands} commands are possible at once.");

        var number = 0;
        foreach (var command in list.EnumerateArray())
        {
            number++;
            try
            {
                ExecuteOne(command);
            }
            catch (ToolException e)
            {
                throw new ToolException(e.Code, e.Message) { Command = number };
            }
        }

        return number;
    }

    private static JsonDocument Parse(string json)
    {
        try
        {
            return JsonDocument.Parse(json, new JsonDocumentOptions { AllowDuplicateProperties = false });
        }
        catch (JsonException e)
        {
            throw new ToolException("badInput", "The commands are not valid JSON: " + e.Message);
        }
    }

    private void ExecuteOne(JsonElement command)
    {
        if (command.ValueKind != JsonValueKind.Object)
            throw new ToolException("badInput", "A command must be an object, such as {\"do\": \"setWidth\", \"value\": 900}.");

        _command = command;
        _used.Clear();
        var error = Run(Text("do"));
        if (error is { } e) throw new ToolException(Camel(e.ToString()), Messages.Of(e, document.Standards));
    }

    private CabinetError? Run(string name)
    {
        var s = document.Standards;
        return name switch
        {
            "setWidth" => Do(new SetWidth(Number("value"))),
            "setHeight" => Do(new SetHeight(Number("value"))),
            "setDepth" => Do(new SetDepth(Number("value"))),
            "setDoors" => Do(new SetDoorCount(Count("value"), OptionalSection())),
            "setDoorMount" => Do(new SetDoorMount(OptionalSection(), Choice<DoorMount>())),
            "setDoorHinges" => Do(new SetDoorHinges(OptionalSection(), Choice<DoorSide>())),
            "setDrawers" => Do(new SetDrawerCount(Section(), Count("value"))),
            "setDrawerFront" => Do(new SetDrawerFront(Section(), Choice<DrawerFront>())),
            "setDrawerHeights" => Do(new SetDrawerHeights(Section(), Heights())),
            "setDrawerCorners" => Do(s with { Drawers = s.Drawers with { Corners = Choice<BoxCorners>() } }),
            "setSlides" => Do(s with { Drawers = s.Drawers with { Type = Choice<SlideType>() } }),
            "setDrawerBoard" => Do(s with { DrawerBoard = Material("value") }),
            "setDrawerBottom" => Do(s with { DrawerBottom = Material("value") }),
            "setHinges" => Do(s with { Hinges = s.Hinges with { Type = Choice<HingeType>() } }),
            "setShelves" => Do(new SetShelfCount(Count("value"), Section())),
            "setDividers" => Do(new SetDividerCount(Section(), Count("value"))),
            "setSectionSize" => Do(new SetSectionSize(Section(), IsNull("value") ? null : Number("value"))),
            "setShelfFixed" => Do(new SetShelfFixed(Board(PartRole.Shelf), Flag("value"))),
            "removeBoard" => Do(new RemoveSeparator(Board(PartRole.Shelf, PartRole.Divider))),
            "setPartName" => Do(new SetPartName(Part().Id, IsNull("value") ? null : Text("value"))),
            "setPartMaterial" => Do(new SetPartMaterial(Part().Id, IsNull("value") ? null : Material("value"))),
            "setPartGrain" => Do(new SetPartGrain(Part().Id, Grain())),
            "setPartBand" => SetPartBand(),
            "addHole" => AddHole(),
            "addGroove" => AddGroove(),
            "removeOperation" => RemoveOperation(),
            "resetPart" => Do(new ResetPart(Part().Id)),
            "setBoard" => Do(s with { Board = Material("value") }),
            "setBackPanel" => Do(s with { BackPanel = Material("value") }),
            "setBand" => Do(s with { Band = Band() }),
            "setStandard" => SetStandard(),
            "setJoint" => SetJoint(),
            "setBack" => Do(s with { Fittings = s.Fittings with { Back = Choice<BackType>() } }),
            "setPins" => Do(s with { Fittings = s.Fittings with { Pins = Choice<PinMode>() } }),
            "setBase" => Do(s with { Fittings = s.Fittings with { Base = Choice<BaseType>() } }),
            "addPanel" => AddPanel(),
            "setPanel" => SetPanel(),
            "removePanel" => Do(new RemoveFreePanel(Panel().Id)),
            "copyPanel" => Do(new CopyFreePanels(Panel().Id, Named<Axis>("along"), Number("distance"),
                Peek("count") is null ? 1 : Count("count"))),
            "mirrorPanel" => Do(new MirrorFreePanels(Panel().Id, document.Parts)),
            "joinPanel" => JoinPanel(),
            "leavePanel" => Do(new LeavePanelGroup(Panel().Id, document.Parts)),
            "createRoom" => Do(new CreateRoom(Number("width"), Number("depth"),
                Peek("height") is null ? 2600m : Number("height"), Peek("thickness") is null ? 100m : Number("thickness"))),
            "removeRoom" => Do(new RemoveRoom()),
            "setRoom" => SetRoom(),
            "setWall" => SetWall(),
            "splitWall" => Do(new InsertWall(Wall("wall").Id, RoomItemId.New())),
            "removeWall" => Do(new RemoveWall(Wall("wall").Id)),
            "addOpening" => AddOpening(),
            "setOpening" => SetOpening(),
            "removeOpening" => Do(new RemoveOpening(Opening().Id)),
            "addObstacle" => AddObstacle(),
            "setObstacle" => SetObstacle(),
            "removeObstacle" => Do(new RemoveObstacle(Obstacle().Id)),
            "addDesign" => AddDesign(),
            "useDesign" => Then(DesignField("design").Id, document.Select),
            "renameDesign" => Then(Text("value"), name => document.RenameDesign(document.Design.Id, name)),
            "removeDesign" => Then(DesignField("design").Id, document.RemoveDesign),
            "copyDesign" => Then(Text("name"), name => document.CopyDesign(document.Design.Id, DesignId.New(), name)),
            "addInstance" => AddInstance(),
            "setInstance" => SetInstance(),
            "removeInstance" => Do(new RemoveInstance(Instance().Id)),
            "makeUnique" => MakeUnique(),
            _ => throw new ToolException("unknownCommand",
                $"There is no command \"{name}\". The commands are: {string.Join(", ", Names)}."),
        };
    }

    private Room Room => document.Room
        ?? throw new ToolException("noRoom", "There is no room yet. Create one with createRoom.");

    /// <summary>A wall by its number, from 1, in the order around the room.</summary>
    private Wall Wall(string field)
    {
        var number = Count(field);
        var walls = Room.Walls;
        return number >= 1 && number <= walls.Count ? walls[number - 1]
            : throw new ToolException("roomItemNotFound", $"There is no wall {number}. The walls are 1 to {walls.Count}.");
    }

    private Opening Opening()
    {
        var number = Count("opening");
        var list = Room.Openings;
        return number >= 1 && number <= list.Count ? list[number - 1]
            : throw new ToolException("roomItemNotFound", $"There is no opening {number}. \"show\" lists them under room.openings.");
    }

    private Obstacle Obstacle()
    {
        var number = Count("obstacle");
        var list = Room.Obstacles;
        return number >= 1 && number <= list.Count ? list[number - 1]
            : throw new ToolException("roomItemNotFound", $"There is no obstacle {number}. \"show\" lists them under room.obstacles.");
    }

    private decimal Or(string field, decimal current) => Peek(field) is null ? current : Number(field);

    private string Color(string field, string current)
    {
        if (Peek(field) is null) return current;
        var text = Text(field);
        return RoomValidator.IsColor(text) ? text.ToUpperInvariant()
            : throw new ToolException("badValue", $"\"{field}\" must be a color such as \"#F2EFE9\".");
    }

    /// <summary>Runs the action with a value that was read before the fields are checked.</summary>
    private CabinetError? Then<T>(T value, Func<T, CabinetError?> action)
    {
        CheckUnused();
        return action(value);
    }

    /// <summary>A design by its number from 1, or its name.</summary>
    private Design DesignField(string field)
    {
        var value = Get(field);
        var designs = document.Designs;
        if (value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number))
            return number >= 1 && number <= designs.Count ? designs[number - 1]
                : throw new ToolException("designNotFound", $"There is no design {number}. The designs are 1 to {designs.Count}.");
        if (value.ValueKind == JsonValueKind.String)
        {
            var name = value.GetString()!;
            return designs.FirstOrDefault(d => d.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
                ?? throw new ToolException("designNotFound", $"There is no design \"{name}\". \"show\" lists them under \"designs\".");
        }

        throw new ToolException("badValue", $"\"{field}\" must be the number or the name of a design.");
    }

    /// <summary>800 × 720 × 560 by default, or a template; it becomes the current design.</summary>
    private CabinetError? AddDesign()
    {
        var name = Text("name");
        CabinetParameters parameters;
        if (Peek("template") is not null)
        {
            var id = Text("template");
            var template = Core.Templates.CabinetTemplate.All.FirstOrDefault(t => t.Id == id)
                ?? throw new ToolException("badValue", "The template must be one of: " + string.Join(", ", Core.Templates.CabinetTemplate.All.Select(t => t.Id)) + ".");
            try
            {
                parameters = template.Create(document.Standards);
            }
            catch (CabinetCommandException e)
            {
                CheckUnused();
                return e.Error;
            }
        }
        else
        {
            parameters = new CabinetParameters(Or("width", 800m), Or("height", 720m), Or("depth", 560m));
        }

        CheckUnused();
        return document.AddDesign(new Design(DesignId.New(), name, parameters));
    }

    private FurnitureInstance Instance()
    {
        var number = Count("instance");
        var list = Room.Instances;
        return number >= 1 && number <= list.Count ? list[number - 1]
            : throw new ToolException("roomItemNotFound", $"There is no instance {number}. \"show\" lists them under room.instances.");
    }

    /// <summary>Against a wall with wall, along and gap, or free with x, y and angle.</summary>
    private InstancePlacement? Placement(InstancePlacement? current)
    {
        var againstWall = Peek("wall") is not null;
        var free = Peek("x") is not null || Peek("y") is not null || Peek("angle") is not null;
        if (againstWall && free) throw new ToolException("badValue", "Give either wall, along and gap, or x, y and angle, not both.");
        if (againstWall)
        {
            var old = current as WallPlacement;
            return new WallPlacement(Wall("wall").Id, Peek("along") is null && old is not null ? old.Along : Number("along"), Or("gap", old?.Gap ?? 0m));
        }

        if (free)
        {
            var old = current as FreePlacement;
            return new FreePlacement(old is null ? Number("x") : Or("x", old.X), old is null ? Number("y") : Or("y", old.Y), Or("angle", old?.Angle ?? 0m));
        }

        if (current is WallPlacement w && (Peek("along") is not null || Peek("gap") is not null))
            return w with { Along = Or("along", w.Along), Gap = Or("gap", w.Gap) };
        return current;
    }

    /// <summary>The current design by default.</summary>
    private CabinetError? AddInstance()
    {
        var design = Peek("design") is null ? document.Design : DesignField("design");
        var placement = Placement(null)
            ?? throw new ToolException("missingField", "Give wall and along (against a wall), or x and y (free).");
        return Do(new AddInstance(new FurnitureInstance(RoomItemId.New(), design.Id, placement, Or("elevation", 0m))));
    }

    private CabinetError? SetInstance()
    {
        var instance = Instance();
        var design = Peek("design") is null ? instance.Design : DesignField("design").Id;
        return Do(new SetInstance(instance with
        {
            Design = design, Placement = Placement(instance.Placement)!, Elevation = Or("elevation", instance.Elevation),
        }));
    }

    /// <summary>The instance gets a copy of its design, which becomes the current one.</summary>
    private CabinetError? MakeUnique()
    {
        var instance = Instance();
        var name = Text("name");
        CheckUnused();
        return document.CopyDesign(instance.Design, DesignId.New(), name, instance.Id);
    }

    /// <summary>Changes only what is given.</summary>
    private CabinetError? SetRoom()
    {
        var room = Room;
        var colors = new RoomColors(Color("wallColor", room.Colors.Walls), Color("floorColor", room.Colors.Floor),
            Color("ceilingColor", room.Colors.Ceiling));
        var height = Or("height", room.Height);
        CheckUnused();
        var error = colors == room.Colors ? null : document.Execute(new SetRoomColors(colors));
        return error ?? (height == room.Height ? null : document.Execute(new SetRoomHeight(height)));
    }

    private CabinetError? SetWall()
    {
        var wall = Wall("wall");
        return Do(new SetWall(wall.Id, Or("length", wall.Length), Or("angle", wall.Angle), Or("thickness", wall.Thickness)));
    }

    /// <summary>A door has no sill by default.</summary>
    private CabinetError? AddOpening()
    {
        var wall = Wall("wall");
        return Do(new AddOpening(new Opening(RoomItemId.New(), wall.Id, Named<OpeningKind>("kind"), Number("offset"),
            Number("width"), Number("height"), Or("sill", 0m))));
    }

    private CabinetError? SetOpening()
    {
        var o = Opening();
        return Do(new SetOpening(o with
        {
            Wall = Peek("wall") is null ? o.Wall : Wall("wall").Id,
            Kind = Peek("kind") is null ? o.Kind : Named<OpeningKind>("kind"),
            Offset = Or("offset", o.Offset), Width = Or("width", o.Width), Height = Or("height", o.Height), Sill = Or("sill", o.Sill),
        }));
    }

    private CabinetError? AddObstacle()
    {
        var wall = Wall("wall");
        return Do(new AddObstacle(new Obstacle(RoomItemId.New(), wall.Id, Named<ObstacleKind>("kind"), Number("offset"),
            Number("elevation"), Number("width"), Number("height"), Number("depth"))));
    }

    private CabinetError? SetObstacle()
    {
        var o = Obstacle();
        return Do(new SetObstacle(o with
        {
            Wall = Peek("wall") is null ? o.Wall : Wall("wall").Id,
            Kind = Peek("kind") is null ? o.Kind : Named<ObstacleKind>("kind"),
            Offset = Or("offset", o.Offset), Elevation = Or("elevation", o.Elevation), Width = Or("width", o.Width),
            Height = Or("height", o.Height), Depth = Or("depth", o.Depth),
        }));
    }

    /// <summary>By default lying, of the normal board, centered across the body, at its front, on the bottom.</summary>
    private CabinetError? AddPanel()
    {
        var bottom = document.Parts.First(p => p.Slot.Role == PartRole.Bottom);
        var panel = new FreePanel(PartId.New(), Number("length"), Number("width"),
            Peek("lies") is null ? PanelOrientation.Lying : Named<PanelOrientation>("lies"),
            Peek("material") is null ? document.Standards.Board : Material("material"),
            Anchor("x") ?? new AxisAnchor(null, AnchorPoint.Center, AnchorPoint.Center, 0m),
            Anchor("y") ?? AxisAnchor.Body(0m),
            Anchor("z") ?? new AxisAnchor(bottom.Id, AnchorPoint.High, AnchorPoint.Low, 0m));
        return Do(new SetFreePanel(panel));
    }

    /// <summary>Changes only what is given.</summary>
    private CabinetError? SetPanel()
    {
        var panel = Panel();
        panel = panel with
        {
            Length = Peek("length") is null ? panel.Length : Number("length"),
            Width = Peek("width") is null ? panel.Width : Number("width"),
            Orientation = Peek("lies") is null ? panel.Orientation : Named<PanelOrientation>("lies"),
            Material = Peek("material") is null ? panel.Material : Material("material"),
            X = Anchor("x") ?? panel.X,
            Y = Anchor("y") ?? panel.Y,
            Z = Anchor("z") ?? panel.Z,
        };
        return Do(new SetFreePanel(panel));
    }

    private CabinetError? JoinPanel()
    {
        var panel = Panel().Id;
        var reference = Text("with");
        var lead = ProjectView.FindPart(document, reference) is { } id && document.Parameters.FreePanels.Any(x => x.Id == id)
            ? id : throw new ToolException("partNotFound", $"\"{reference}\" is not a free panel. Use panel:1, panel:2 and so on.");
        return Do(new JoinPanelGroup(panel, lead, document.Parts));
    }

    private FreePanel Panel()
    {
        var part = Part();
        return document.Parameters.FreePanels.FirstOrDefault(x => x.Id == part.Id)
            ?? throw new ToolException("badValue", $"{ProjectView.RefOf(part)} is not a free panel. Free panels are panel:1, panel:2 and so on.");
    }

    /// <summary>{"to": part or missing for the body, "at": low|center|high, "own": low|center|high, "offset": mm}.</summary>
    private AxisAnchor? Anchor(string field)
    {
        if (Peek(field) is null) return null;
        var value = Get(field);
        if (value.ValueKind != JsonValueKind.Object)
            throw new ToolException("badValue", $"The field \"{field}\" must be an object such as {{\"to\": \"bottom\", \"at\": \"high\", \"own\": \"low\", \"offset\": 0}}.");

        PartId? to = null;
        var (at, own, offset) = (AnchorPoint.Low, AnchorPoint.Low, 0m);
        foreach (var property in value.EnumerateObject())
        {
            switch (property.Name, property.Value.ValueKind)
            {
                case ("to", JsonValueKind.Null):
                    break;
                case ("to", JsonValueKind.String):
                    var reference = property.Value.GetString()!;
                    to = ProjectView.FindPart(document, reference) ?? throw new ToolException("partNotFound",
                        $"There is no part \"{reference}\" to attach the panel to. Leave out \"to\" for the body.");
                    break;
                case ("at", JsonValueKind.String):
                    at = Named<AnchorPoint>(property.Value.GetString()!, $"{field}.at");
                    break;
                case ("own", JsonValueKind.String):
                    own = Named<AnchorPoint>(property.Value.GetString()!, $"{field}.own");
                    break;
                case ("offset", JsonValueKind.Number) when property.Value.TryGetDecimal(out var number) && Math.Abs(number) <= 1_000_000m:
                    offset = number;
                    break;
                default:
                    throw new ToolException("badValue",
                        $"\"{field}\" can have \"to\" (a part), \"at\" and \"own\" (low, center or high) and \"offset\" (a number), not \"{property.Name}\" like this.");
            }
        }

        return new AxisAnchor(to, at, own, offset);
    }

    private T Named<T>(string field) where T : struct, Enum => Named<T>(Text(field), field);

    private static T Named<T>(string text, string field) where T : struct, Enum
    {
        foreach (var value in Enum.GetValues<T>())
            if (Camel(value.ToString()) == text) return value;
        throw new ToolException("badValue",
            $"\"{field}\" must be one of: " + string.Join(", ", Enum.GetValues<T>().Select(v => Camel(v.ToString()))) + ".");
    }

    private CabinetError? Do(ICabinetCommand command)
    {
        CheckUnused();
        return document.Execute(command);
    }

    private CabinetError? Do(IRoomCommand command)
    {
        CheckUnused();
        return document.Execute(command);
    }

    private CabinetError? Do(WorkshopStandards standards)
    {
        CheckUnused();
        return document.Execute(new SetStandards(standards));
    }

    private CabinetError? SetPartBand()
    {
        var part = Part();
        var side = Text("side");
        var edges = Enum.GetValues<PartEdge>();
        var matches = edges.Where(e => part.SideOf(e).ToString().ToLowerInvariant() == side).ToList();
        if (matches.Count == 0)
            throw new ToolException("badValue", $"{ProjectView.RefOf(part)} has no edge \"{side}\". Its edges are: "
                + string.Join(", ", edges.Select(e => part.SideOf(e).ToString().ToLowerInvariant())) + ".");

        var choice = IsNull("value") ? null
            : Peek("value") is { ValueKind: JsonValueKind.String } v && v.GetString() == "none" ? new BandChoice(null)
            : new BandChoice(Band());
        return Do(new SetPartBand(part.Id, matches[0], choice));
    }

    private CabinetError? AddHole()
    {
        var part = Part();
        var face = Face(part);
        var (u, v) = ((Measure?)null, (Measure?)null);
        foreach (var (side, distance) in Distances("at"))
        {
            var (isU, isHigh) = Direction(part, face, side);
            if (isU ? u is not null : v is not null)
                throw new ToolException("badValue", "\"at\" needs two sides that meet, such as front and bottom.");
            if (isU) u = new Measure(distance, isHigh);
            else v = new Measure(distance, isHigh);
        }

        if (u is null || v is null)
            throw new ToolException("badValue", "\"at\" needs two distances, from two sides of the face that meet.");

        decimal? depth = Get("depth") is { ValueKind: JsonValueKind.String } text && text.GetString() == "through"
            ? null : Number("depth");
        return Do(new SetOperation(part.Id, new Hole(OperationId.New(), face, u.Value, v.Value, Number("diameter"), depth)));
    }

    private CabinetError? AddGroove()
    {
        var part = Part();
        var face = Face(part);
        var (isU, isHigh) = Direction(part, face, Side("from", Text("from")));
        var (low, high) = (0m, 0m);
        if (Peek("stops") is not null)
        {
            foreach (var (side, distance) in Distances("stops"))
            {
                var (stopIsU, stopIsHigh) = Direction(part, face, side);
                if (stopIsU == isU)
                    throw new ToolException("badValue", "\"stops\" must name the sides that the groove runs to.");
                if (stopIsHigh) high = distance;
                else low = distance;
            }
        }

        // A groove that is measured along the first direction runs along the second.
        return Do(new SetOperation(part.Id, new Groove(OperationId.New(), face, !isU, new Measure(Number("distance"), isHigh),
            Number("width"), Number("depth"), low, high)));
    }

    private CabinetError? RemoveOperation()
    {
        var part = Part();
        var id = Text("operation");
        var operation = part.Operations.FirstOrDefault(o => o.Id.Value.ToString() == id)
            ?? throw new ToolException("operationNotFound", $"{ProjectView.RefOf(part)} has no hole or groove with this ID. "
                + "\"show\" lists them.");
        return Do(new RemoveOperation(part.Id, operation.Id));
    }

    private PartFace Face(Part part)
    {
        var side = Side("face", Text("face"));
        return part.FaceAt(side);
    }

    private static CabinetSide Side(string field, string text) =>
        Enum.GetValues<CabinetSide>().Cast<CabinetSide?>()
            .FirstOrDefault(s => s!.Value.ToString().ToLowerInvariant() == text)
        ?? throw new ToolException("badValue", $"The field \"{field}\" must be left, right, bottom, top, front or back.");

    /// <summary>Whether a side limits the first direction of a face, and at which end.</summary>
    private static (bool IsU, bool IsHigh) Direction(Part part, PartFace face, CabinetSide side)
    {
        var (uLow, uHigh, vLow, vHigh) = part.SidesAround(face);
        return side == uLow ? (true, false) : side == uHigh ? (true, true)
            : side == vLow ? (false, false) : side == vHigh ? (false, true)
            : throw new ToolException("badValue", $"On this face, positions are measured from: "
                + string.Join(", ", new[] { uLow, uHigh, vLow, vHigh }.Select(s => s.ToString().ToLowerInvariant())) + ".");
    }

    /// <summary>A list such as [{"from": "front", "distance": 37}].</summary>
    private List<(CabinetSide Side, decimal Distance)> Distances(string field)
    {
        var list = Get(field);
        var result = new List<(CabinetSide, decimal)>();
        if (list.ValueKind == JsonValueKind.Array && list.GetArrayLength() <= 2)
        {
            foreach (var item in list.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object || item.EnumerateObject().Count() != 2
                    || !item.TryGetProperty("from", out var from) || from.ValueKind != JsonValueKind.String
                    || !item.TryGetProperty("distance", out var d) || d.ValueKind != JsonValueKind.Number
                    || !d.TryGetDecimal(out var distance) || Math.Abs(distance) > 1_000_000m)
                    throw Wrong();
                result.Add((Side("from", from.GetString()!), distance));
            }

            return result;
        }

        throw Wrong();

        ToolException Wrong() => new("badValue",
            $"The field \"{field}\" must be a list of up to two items such as {{\"from\": \"front\", \"distance\": 37}}.");
    }

    private CabinetError? SetStandard()
    {
        var s = document.Standards;
        var name = Text("name");
        var value = Number("value");
        return Do(name switch
        {
            "doorGap" => s with { DoorGap = value },
            "doorMargin" => s with { DoorMargin = value },
            "shelfWidthClearance" => s with { ShelfWidthClearance = value },
            "shelfDepthReduction" => s with { ShelfDepthReduction = value },
            "backMargin" => s with { BackMargin = value },
            "preMilling" => s with { PreMilling = value },
            "sheetLength" => s with { SheetLength = value },
            "bandAllowance" => s with { BandAllowance = value },
            "sheetWidth" => s with { SheetWidth = value },
            "kerf" => s with { Kerf = value },
            "sheetTrim" => s with { SheetTrim = value },
            _ when JointStandards.Fields.FirstOrDefault(f => f.Name == name) is { } field =>
                s with { Joints = field.Write(s.Joints, value) },
            _ when FittingStandards.Fields.FirstOrDefault(f => f.Name == name) is { } field =>
                s with { Fittings = field.Write(s.Fittings, value) },
            _ when HingeStandards.Fields.FirstOrDefault(f => f.Name == name) is { } field =>
                s with { Hinges = field.Write(s.Hinges, value) },
            _ when DrawerStandards.Fields.FirstOrDefault(f => f.Name == name) is { } field =>
                s with { Drawers = field.Write(s.Drawers, value) },
            _ => throw new ToolException("badValue", $"There is no standard \"{name}\". The standards are: "
                + "doorGap, doorMargin, shelfWidthClearance, shelfDepthReduction, backMargin, preMilling, bandAllowance, sheetLength, sheetWidth, "
                + string.Join(", ", JointStandards.Fields.Select(f => f.Name).Concat(FittingStandards.Fields.Select(f => f.Name))
                    .Concat(HingeStandards.Fields.Select(f => f.Name)).Concat(DrawerStandards.Fields.Select(f => f.Name))) + "."),
        });
    }

    private T Choice<T>() where T : struct, Enum
    {
        var text = Text("value");
        foreach (var value in Enum.GetValues<T>())
            if (Camel(value.ToString()) == text) return value;
        throw new ToolException("badValue",
            "The value must be one of: " + string.Join(", ", Enum.GetValues<T>().Select(v => Camel(v.ToString()))) + ".");
    }

    private CabinetError? SetJoint()
    {
        var s = document.Standards;
        var where = Text("for");
        var text = Text("value");
        var type = Enum.GetValues<JointType>().Cast<JointType?>().FirstOrDefault(t => Camel(t!.Value.ToString()) == text)
            ?? throw new ToolException("badValue", "The joint must be none, dowel, confirmat, cam or camAndDowel.");
        return Do(s with
        {
            Joints = where switch
            {
                "topBottom" => s.Joints with { TopBottom = type },
                "shelf" => s.Joints with { Shelf = type },
                "divider" => s.Joints with { Divider = type },
                _ => throw new ToolException("badValue", "The field \"for\" must be topBottom, shelf or divider."),
            },
        });
    }

    /// <summary>A list of numbers and nulls.</summary>
    private Core.Sections.ValueList<decimal?> Heights()
    {
        var list = Get("value");
        if (list.ValueKind != JsonValueKind.Array || list.GetArrayLength() > DrawerSet.MaxCount) throw Wrong();

        return new(list.EnumerateArray().Select(item => item.ValueKind switch
        {
            JsonValueKind.Null => (decimal?)null,
            JsonValueKind.Number when item.TryGetDecimal(out var number) && Math.Abs(number) <= 1_000_000m => number,
            _ => throw Wrong(),
        }));

        static ToolException Wrong() => new("badValue",
            "The value must be a list with one height for every drawer from the bottom, null for automatic: [null, null, 140].");
    }

    private Core.Sections.SectionId? OptionalSection() => Peek("section") is null ? null : Section();

    private Core.Sections.SectionId Section()
    {
        var reference = Text("section");
        return ProjectView.FindSection(document, reference)
            ?? throw new ToolException("sectionNotFound", $"There is no section \"{reference}\". Use an ID, or a path such as "
                + "\"inside\" or \"inside/2/1\": the numbers count columns from the left and rows from the bottom, from 1.");
    }

    private Part Part()
    {
        var reference = Text("part");
        return ProjectView.FindPart(document, reference) is { } id
            ? document.Parts.First(p => p.Id == id)
            : throw new ToolException("partNotFound", $"There is no part \"{reference}\". Use an ID, a board of a section such as \"inside/1#2\", or one of: "
                + string.Join(", ", document.Parts.Select(ProjectView.RefOf)) + ".");
    }

    private PartId Board(params PartRole[] roles)
    {
        var part = Part();
        return roles.Contains(part.Slot.Role) ? part.Id
            : throw new ToolException("badValue", $"{ProjectView.RefOf(part)} cannot be used here. Expected a "
                + string.Join(" or ", roles.Select(r => r.ToString().ToLowerInvariant())) + ".");
    }

    private Material Material(string field)
    {
        var name = Text(field);
        var all = ProjectView.Materials(document.Standards, library).ToList();
        var found = all.Where(m => m.Name == name).ToList();
        if (Peek("thickness") is not null)
        {
            var thickness = Number("thickness");
            found = found.Where(m => m.Thickness == thickness).ToList();
        }

        return found.Count switch
        {
            1 => found[0],
            0 => throw new ToolException("materialNotFound",
                $"There is no such material \"{name}\". The materials are: "
                + string.Join(", ", all.Select(m => $"\"{m.Name}\" ({Messages.Format(m.Thickness)} mm)")) + "."),
            _ => throw new ToolException("badValue",
                $"There are several materials \"{name}\". Add \"thickness\" to choose one."),
        };
    }

    private EdgeBand Band()
    {
        var name = Text("value");
        var all = ProjectView.Bands(document.Standards, library).ToList();
        var found = all.Where(b => b.Name == name).ToList();
        return found.Count switch
        {
            1 => found[0],
            0 => throw new ToolException("bandNotFound", $"There is no band \"{name}\". The bands are: "
                + string.Join(", ", all.Select(b => $"\"{b.Name}\"")) + "."),
            _ => throw new ToolException("badValue",
                $"There are several bands \"{name}\" of different thickness. Rename one in the library."),
        };
    }

    private GrainDirection? Grain()
    {
        if (IsNull("value")) return null;
        return Text("value") switch
        {
            "alongLength" => GrainDirection.AlongLength,
            "alongWidth" => GrainDirection.AlongWidth,
            "any" => GrainDirection.None,
            _ => throw new ToolException("badValue", "The grain must be alongLength, alongWidth, any or null."),
        };
    }

    private JsonElement? Peek(string field) => _command.TryGetProperty(field, out var value) ? value : null;

    private JsonElement Get(string field)
    {
        _used.Add(field);
        return Peek(field) ?? throw new ToolException("missingField", $"The field \"{field}\" is missing.");
    }

    private bool IsNull(string field) => Get(field).ValueKind == JsonValueKind.Null;

    private string Text(string field) => Get(field) is { ValueKind: JsonValueKind.String } value
        ? value.GetString()!
        : throw new ToolException("badValue", $"The field \"{field}\" must be a text.");

    private bool Flag(string field) => Get(field).ValueKind switch
    {
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        _ => throw new ToolException("badValue", $"The field \"{field}\" must be true or false."),
    };

    private decimal Number(string field) => Get(field) is { ValueKind: JsonValueKind.Number } value
        && value.TryGetDecimal(out var number) && Math.Abs(number) <= 1_000_000m
        ? number
        : throw new ToolException("badValue", $"The field \"{field}\" must be a number in mm, such as 900 or 396.5.");

    private int Count(string field) => Get(field) is { ValueKind: JsonValueKind.Number } value
        && value.TryGetInt32(out var number)
        ? number
        : throw new ToolException("badValue", $"The field \"{field}\" must be a whole number.");

    /// <summary>A field that is not known is an error, because a typing mistake would otherwise be ignored.</summary>
    private void CheckUnused()
    {
        if (_command.EnumerateObject().Select(p => p.Name).FirstOrDefault(n => !_used.Contains(n)) is { } unknown)
            throw new ToolException("unknownField", $"This command has no field \"{unknown}\".");
    }

    public static string Camel(string name) => char.ToLowerInvariant(name[0]) + name[1..];
}
