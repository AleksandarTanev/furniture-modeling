using System.Text.Json.Nodes;
using Furniture.Core.Cabinets;
using Furniture.Core.Checks;
using Furniture.Core.Doors;
using Furniture.Core.Drawers;
using Furniture.Core.Editing;
using Furniture.Core.Fittings;
using Furniture.Core.Joints;
using Furniture.Core.Parts;
using Furniture.Core.Rooms;
using Furniture.Core.Sections;

namespace Furniture.Cli;

/// <summary>Describes a project, and finds sections and parts by their reference or ID.</summary>
public static class ProjectView
{
    /// <param name="brief">Only what is needed to check a design: the sections and the part list.</param>
    public static JsonObject Describe(CabinetDocument document, WorkshopStandards library, bool brief = false)
    {
        var (p, s) = (document.Parameters, document.Standards);
        var layout = SectionLayout.For(p, s);
        var result = new JsonObject
        {
            ["cabinet"] = new JsonObject
            {
                ["width"] = N(p.Width), ["height"] = N(p.Height), ["depth"] = N(p.Depth), ["doors"] = p.DoorCount, ["wholeFront"] = Doors(p, null),
            },
            ["outsideWithDoorsAndBack"] = Outside(document.Parts),
            ["inside"] = Section(p.Interior, "inside", null, layout, document),
            ["partList"] = Array(PartList.From(document.Parts, s).Select(Row)),
            ["totals"] = Totals(CutList.From(document.Parts, p, s)),
            ["jointWarnings"] = Array(JointBuilder.FindWarnings(document.Parts, CabinetBuilder.LooseShelves(p, s), s.Joints)
                .Select(w => JsonValue.Create(Messages.Of(w)))),
            ["warnings"] = Array(CabinetChecks.Find(document.Parts, s).Select(w => new JsonObject
            {
                ["kind"] = CommandReader.Camel(w.Kind.ToString()), ["part"] = RefOf(w.Part),
                ["other"] = w.Other is { } other ? RefOf(other) : null,
                ["operation"] = w.Operation is { } id ? id.Value.ToString() : null, ["message"] = Messages.Of(w, s),
            })),
            ["fittingNotices"] = Array(FittingBuilder.FindNotices(document.Parts, p, s)
                .Select(n => JsonValue.Create(Messages.Of(n)))),
            ["hardware"] = Array(FittingBuilder.Hardware(document.Parts, p, s).Select(h => new JsonObject
            {
                ["item"] = CommandReader.Camel(h.Kind.ToString()), ["quantity"] = h.Quantity, ["length"] = h.Length is { } length ? N(length) : null,
            })),
            ["legs"] = Array(FittingBuilder.Legs(p, s).Select(l => new JsonObject { ["x"] = N(l.X), ["y"] = N(l.Y) })),
            ["panels"] = Array(p.FreePanels.Select(x => Panel(x, document))),
            ["designs"] = Array(document.Designs.Select((d, i) => new JsonObject
            {
                ["design"] = i + 1, ["name"] = d.Name, ["current"] = d.Id == document.Design.Id,
                ["width"] = N(d.Parameters.Width), ["height"] = N(d.Parameters.Height), ["depth"] = N(d.Parameters.Depth),
                ["instances"] = document.Room?.Instances.Count(x => x.Design == d.Id) ?? 0,
            })),
            ["room"] = document.Room is { } room ? Room(room, document) : null,
        };
        if (brief) return result;

        var details = new JsonObject
        {
            ["parts"] = Array(document.Parts.Select(x => Part(x, document))),
            ["standards"] = new JsonObject
            {
                ["board"] = Material(s.Board), ["backPanel"] = Material(s.BackPanel),
                ["drawerBoard"] = Material(s.DrawerBoard), ["drawerBottom"] = Material(s.DrawerBottom), ["band"] = Band(s.Band),
                ["doorGap"] = N(s.DoorGap), ["doorMargin"] = N(s.DoorMargin),
                ["shelfWidthClearance"] = N(s.ShelfWidthClearance), ["shelfDepthReduction"] = N(s.ShelfDepthReduction),
                ["backMargin"] = N(s.BackMargin), ["preMilling"] = N(s.PreMilling), ["bandAllowance"] = N(s.BandAllowance),
                ["sheetLength"] = N(s.SheetLength), ["sheetWidth"] = N(s.SheetWidth), ["kerf"] = N(s.Kerf),
                ["sheetTrim"] = N(s.SheetTrim),
                ["joints"] = Joints(s.Joints),
                ["fittings"] = Fittings(s.Fittings),
                ["hinges"] = Hinges(s.Hinges),
                ["drawers"] = DrawerRules(s.Drawers),
            },
            ["materials"] = Array(Materials(s, library).Select(Material)),
            ["bands"] = Array(Bands(s, library).Select(Band)),
        };
        foreach (var (name, value) in details.ToList())
        {
            details.Remove(name);
            result[name] = value;
        }

        return result;
    }

    private static JsonObject Joints(JointStandards joints)
    {
        var result = new JsonObject
        {
            ["topBottom"] = CommandReader.Camel(joints.TopBottom.ToString()),
            ["shelf"] = CommandReader.Camel(joints.Shelf.ToString()),
            ["divider"] = CommandReader.Camel(joints.Divider.ToString()),
        };
        foreach (var field in JointStandards.Fields) result[field.Name] = N(field.Read(joints));
        return result;
    }

    private static JsonObject Fittings(FittingStandards fittings)
    {
        var result = new JsonObject
        {
            ["back"] = CommandReader.Camel(fittings.Back.ToString()),
            ["pins"] = CommandReader.Camel(fittings.Pins.ToString()),
            ["base"] = CommandReader.Camel(fittings.Base.ToString()),
        };
        foreach (var field in FittingStandards.Fields) result[field.Name] = N(field.Read(fittings));
        return result;
    }

    private static JsonObject Totals(CutList list) => new()
    {
        ["materials"] = Array(list.Materials.Select(m => new JsonObject
        {
            ["material"] = m.Material.Name, ["thickness"] = N(m.Material.Thickness), ["parts"] = m.Parts, ["areaM2"] = N(Math.Round(m.Area / 1_000_000m, 3)),
        })),
        ["bands"] = Array(list.Bands.Select(b => new JsonObject
        {
            ["band"] = b.Band.Name, ["edges"] = b.Edges, ["lengthM"] = N(Math.Round(b.Length / 1000m, 2)),
        })),
    };

    private static JsonObject Hinges(HingeStandards hinges)
    {
        var result = new JsonObject { ["type"] = CommandReader.Camel(hinges.Type.ToString()) };
        foreach (var field in HingeStandards.Fields) result[field.Name] = N(field.Read(hinges));
        return result;
    }

    private static JsonObject DrawerRules(DrawerStandards drawers)
    {
        var result = new JsonObject
        {
            ["slides"] = CommandReader.Camel(drawers.Type.ToString()), ["corners"] = CommandReader.Camel(drawers.Corners.ToString()),
        };
        foreach (var field in DrawerStandards.Fields) result[field.Name] = N(field.Read(drawers));
        return result;
    }

    private static JsonObject? Drawers(CabinetParameters p, SectionId section) =>
        DrawerSet.Find(p.Drawers, section) is { } drawers ? new JsonObject
        {
            ["count"] = drawers.Count, ["front"] = CommandReader.Camel(drawers.Front.ToString()),
            ["heights"] = Array(drawers.Heights.Select(h => h is { } height ? N(height) : null)),
        } : null;

    private static JsonObject? Doors(CabinetParameters p, SectionId? section) =>
        DoorSet.Find(p.Doors, section) is { } doors ? new JsonObject
        {
            ["count"] = doors.Count, ["mount"] = CommandReader.Camel(doors.Mount.ToString()),
            ["hinges"] = CommandReader.Camel(doors.Hinges.ToString()),
        } : null;

    private static JsonObject Outside(IReadOnlyList<Part> parts)
    {
        var bounds = parts.Select(x => x.Bounds).ToList();
        return new JsonObject
        {
            ["width"] = N(bounds.Max(b => b.Max.X) - bounds.Min(b => b.Min.X)),
            ["height"] = N(bounds.Max(b => b.Max.Z) - bounds.Min(b => b.Min.Z)),
            ["depth"] = N(bounds.Max(b => b.Max.Y) - bounds.Min(b => b.Min.Y)),
        };
    }

    public static IEnumerable<Material> Materials(WorkshopStandards s, WorkshopStandards library) =>
        s.Materials.Concat(library.Materials).Concat([s.Board, s.BackPanel, s.DrawerBoard, s.DrawerBottom]).Distinct();

    public static IEnumerable<EdgeBand> Bands(WorkshopStandards s, WorkshopStandards library) =>
        s.Bands.Concat(library.Bands).Append(s.Band).Distinct();

    private static JsonObject Panel(Core.Panels.FreePanel panel, CabinetDocument document)
    {
        var part = document.Parts.First(x => x.Id == panel.Id);
        JsonObject Anchor(Core.Panels.AxisAnchor a) => new()
        {
            ["to"] = a.Part is { } id ? RefOf(document.Parts.First(x => x.Id == id)) : "body",
            ["at"] = CommandReader.Camel(a.Target.ToString()), ["own"] = CommandReader.Camel(a.Own.ToString()), ["offset"] = N(a.Offset),
        };
        return new JsonObject
        {
            ["ref"] = RefOf(part), ["id"] = panel.Id.Value.ToString(), ["length"] = N(panel.Length), ["width"] = N(panel.Width),
            ["lies"] = CommandReader.Camel(panel.Orientation.ToString()), ["material"] = panel.Material.Name,
            ["movesWith"] = panel.X.Part is { } lead && panel.Y.Part == lead && panel.Z.Part == lead
                && document.Parameters.FreePanels.Any(x => x.Id == lead)
                ? RefOf(document.Parts.First(x => x.Id == lead)) : null,
            ["x"] = Anchor(panel.X), ["y"] = Anchor(panel.Y), ["z"] = Anchor(panel.Z),
            ["from"] = new JsonObject { ["x"] = N(part.Bounds.Min.X), ["y"] = N(part.Bounds.Min.Y), ["z"] = N(part.Bounds.Min.Z) },
            ["to"] = new JsonObject { ["x"] = N(part.Bounds.Max.X), ["y"] = N(part.Bounds.Max.Y), ["z"] = N(part.Bounds.Max.Z) },
        };
    }

    /// <summary>The short name of a part, such as leftSide, door:1 or shelf:2.</summary>
    public static string RefOf(Part part)
    {
        if (part.Drawer is { } drawer)
            return $"drawer:{drawer.Number}:{CommandReader.Camel(part.Slot.Role.ToString()["Drawer".Length..])}";

        var role = char.ToLowerInvariant(part.Slot.Role.ToString()[0]) + part.Slot.Role.ToString()[1..];
        return part.Slot.Role is PartRole.Shelf or PartRole.Divider or PartRole.Door or PartRole.Panel
            ? $"{role}:{part.Door?.Number ?? part.Slot.Index + 1}" : role;
    }

    /// <summary>A part by its ID, its ref, or a shelf or divider by its section and number: inside/1#2.</summary>
    public static PartId? FindPart(CabinetDocument document, string reference)
    {
        if (reference.Split('#') is [var path, var number])
        {
            return FindSection(document, path) is { } id
                && SectionTree.Find(document.Parameters.Interior, id) is Split split
                && int.TryParse(number, out var n) && n >= 1 && n <= split.Separators.Count
                ? split.Separators[n - 1].Id : null;
        }

        return document.Parts.Where(p => p.Id.Value.ToString() == reference || RefOf(p) == reference)
            .Select(p => (PartId?)p.Id).FirstOrDefault();
    }

    /// <summary>A section by its ID, or by its path: inside, inside/1, inside/1/2 and so on.</summary>
    public static SectionId? FindSection(CabinetDocument document, string reference)
    {
        var root = document.Parameters.Interior;
        if (Guid.TryParse(reference, out var id)) return SectionTree.Find(root, new SectionId(id))?.Id;

        var steps = reference.Split('/');
        if (steps[0] != "inside") return null;

        Section section = root;
        foreach (var step in steps.Skip(1))
        {
            if (section is not Split split || !int.TryParse(step, out var number)
                || number < 1 || number > split.Children.Count)
                return null;
            section = split.Children[number - 1].Section;
        }

        return section.Id;
    }

    private static JsonObject Section(
        Section section, string reference, decimal? fixedSize, SectionLayout layout, CabinetDocument document)
    {
        var area = layout.Sections.First(x => x.Section.Id == section.Id).Area;
        var result = new JsonObject
        {
            ["ref"] = reference,
            ["id"] = section.Id.Value.ToString(),
            ["kind"] = section switch
            {
                Split { Direction: SplitDirection.Columns } => "columns",
                Split => "rows",
                _ => "space",
            },
            ["width"] = N(area.Width), ["height"] = N(area.Height), ["x"] = N(area.X), ["z"] = N(area.Z),
            ["fixedSize"] = fixedSize is { } size ? N(size) : null,
        };
        if (section.Id != document.Parameters.Interior.Id) result["doors"] = Doors(document.Parameters, section.Id);
        if (section is Space) result["drawers"] = Drawers(document.Parameters, section.Id);
        if (section is not Split split) return result;

        result["children"] = Array(split.Children.Select((c, i) =>
            Section(c.Section, $"{reference}/{i + 1}", c.Size, layout, document)));
        result["boards"] = Array(split.Separators.Select((x, i) =>
        {
            var placed = layout.Separators.First(y => y.Separator.Id == x.Id);
            var board = new JsonObject
            {
                ["path"] = $"{reference}#{i + 1}", ["ref"] = RefOf(document.Parts.First(y => y.Id == x.Id)), ["id"] = x.Id.Value.ToString(),
            };
            if (split.Direction == SplitDirection.Rows)
            {
                board["fixed"] = placed.IsFixed;
                board["fixedBecauseADividerTouchesIt"] = placed.IsForcedFixed;
            }

            return board;
        }));
        return result;
    }

    private static JsonObject Part(Part part, CabinetDocument document)
    {
        var bands = new JsonObject();
        foreach (var edge in Enum.GetValues<PartEdge>())
            bands[part.SideOf(edge).ToString().ToLowerInvariant()] = part.Banding[edge]?.Name;
        var (min, max) = (part.Bounds.Min, part.Bounds.Max);
        return new JsonObject
        {
            ["ref"] = RefOf(part),
            ["id"] = part.Id.Value.ToString(),
            ["name"] = part.Name,
            ["finished"] = Size(part.Size),
            ["cut"] = Size(CutSizeCalculator.Calculate(part.Size, part.Banding, document.Standards.PreMilling)),
            ["material"] = Material(part.Material),
            ["grain"] = Grain(part.Grain),
            ["bands"] = bands,
            ["operations"] = Array(part.Operations.Select(o => Operation(part, o))),
            ["jointHoles"] = Array(part.JointHoles.Select(h =>
            {
                var hole = Operation(part, h);
                hole.Remove("id");
                hole.Remove("kind");
                return hole;
            })),
            ["calculated"] = Array(part.Calculated.Select(o =>
            {
                var operation = Operation(part, o);
                operation.Remove("id");
                return operation;
            })),
            ["from"] = new JsonObject { ["x"] = N(min.X), ["y"] = N(min.Y), ["z"] = N(min.Z) },
            ["to"] = new JsonObject { ["x"] = N(max.X), ["y"] = N(max.Y), ["z"] = N(max.Z) },
            ["changed"] = document.Parameters.Overrides[part.Id] != PartOverride.None,
        };
    }

    /// <summary>In the words of the commands that create it.</summary>
    private static JsonObject Operation(Part part, Operation operation)
    {
        var (uLow, uHigh, vLow, vHigh) = part.SidesAround(operation.Face);
        string Side(CabinetSide side) => side.ToString().ToLowerInvariant();
        JsonObject At(Measure m, CabinetSide low, CabinetSide high) =>
            new() { ["from"] = Side(m.FromEnd ? high : low), ["distance"] = N(m.Offset) };

        var result = new JsonObject { ["id"] = operation.Id.Value.ToString() };
        switch (operation)
        {
            case Hole h:
                result["kind"] = "hole";
                result["face"] = Side(part.SideOf(h.Face));
                result["at"] = Array([At(h.U, uLow, uHigh), At(h.V, vLow, vHigh)]);
                result["diameter"] = N(h.Diameter);
                result["depth"] = h.Depth is { } d ? N(d) : "through";
                var placed = OperationGeometry.Place(part, h);
                result["center"] = new JsonObject
                {
                    ["x"] = N(placed.Start.X), ["y"] = N(placed.Start.Y), ["z"] = N(placed.Start.Z),
                };
                break;
            case Groove g:
                var (low, high) = g.AlongU ? (vLow, vHigh) : (uLow, uHigh);
                var (endLow, endHigh) = g.AlongU ? (uLow, uHigh) : (vLow, vHigh);
                result["kind"] = OperationGeometry.IsRebate(part, g) ? "rebate" : "groove";
                result["face"] = Side(part.SideOf(g.Face));
                result["from"] = Side(g.Distance.FromEnd ? high : low);
                result["distance"] = N(g.Distance.Offset);
                result["width"] = N(g.Width);
                result["depth"] = N(g.Depth);
                result["stops"] = Array(new[] { (endLow, g.StopLow), (endHigh, g.StopHigh) }.Where(x => x.Item2 > 0m)
                    .Select(x => new JsonObject { ["from"] = Side(x.Item1), ["distance"] = N(x.Item2) }));
                break;
        }

        return result;
    }

    public static JsonObject Row(PartListRow row) => new()
    {
        ["number"] = row.Number,
        ["part"] = row.Name ?? KindName(row.Kind),
        ["quantity"] = row.Quantity,
        ["finished"] = Size(row.Finished),
        ["cut"] = Size(row.Cut),
        ["thickness"] = N(row.Material.Thickness),
        ["material"] = row.Material.Name,
        ["grain"] = Grain(row.Grain),
        ["bandsAtLengthEnds"] = Array(new[] { row.Banding.Start, row.Banding.End }.Select(b => JsonValue.Create(b?.Name))),
        ["bandsAtLongSides"] = Array(new[] { row.Banding.Front, row.Banding.Back }.Select(b => JsonValue.Create(b?.Name))),
    };

    public static string KindName(PartKind kind) => kind switch
    {
        PartKind.TopBottom => "Top / bottom",
        PartKind.DrawerFront => "Drawer front",
        PartKind.DrawerSide => "Drawer box side",
        PartKind.DrawerEnd => "Drawer box front / back",
        PartKind.DrawerBottom => "Drawer bottom",
        _ => kind.ToString(),
    };

    public static string Grain(GrainDirection grain) => grain switch
    {
        GrainDirection.AlongLength => "alongLength",
        GrainDirection.AlongWidth => "alongWidth",
        _ => "any",
    };

    /// <summary>471.0 becomes 471.</summary>
    /// <summary>Walls, openings and obstacles are numbered from 1 in their order.</summary>
    private static JsonObject Room(Room room, CabinetDocument document)
    {
        var designs = document.Designs.Select((d, i) => (d, i)).ToDictionary(x => x.d.Id, x => (Number: x.i + 1, x.d.Name));
        int InstanceNumber(RoomItemId id) => room.Instances.ToList().FindIndex(x => x.Id == id) + 1;
        var g = RoomGeometry.Of(room);
        var numbers = g.Walls.ToDictionary(w => w.Wall.Id, w => w.Number);
        static JsonObject P(Point2 p) => new() { ["x"] = N(p.X), ["y"] = N(p.Y) };
        return new JsonObject
        {
            ["height"] = N(room.Height),
            ["area"] = N(Math.Round(g.Area / 1_000_000m, 2)),
            ["wallColor"] = room.Colors.Walls, ["floorColor"] = room.Colors.Floor, ["ceilingColor"] = room.Colors.Ceiling,
            ["walls"] = Array(g.Walls.Select(w => new JsonObject
            {
                ["wall"] = w.Number, ["length"] = N(w.Length), ["angle"] = N(w.Angle), ["thickness"] = N(w.Wall.Thickness),
                ["start"] = P(w.Start), ["end"] = P(w.End),
            })),
            ["lastWallMeasured"] = N(g.MeasuredLastLength),
            ["lastWallDifference"] = N(g.LastWallDifference),
            ["openings"] = Array(room.Openings.Select((o, i) => new JsonObject
            {
                ["opening"] = i + 1, ["wall"] = numbers[o.Wall], ["kind"] = CommandReader.Camel(o.Kind.ToString()),
                ["offset"] = N(o.Offset), ["width"] = N(o.Width), ["height"] = N(o.Height), ["sill"] = N(o.Sill),
            })),
            ["obstacles"] = Array(room.Obstacles.Select((o, i) => new JsonObject
            {
                ["obstacle"] = i + 1, ["wall"] = numbers[o.Wall], ["kind"] = CommandReader.Camel(o.Kind.ToString()),
                ["offset"] = N(o.Offset), ["elevation"] = N(o.Elevation), ["width"] = N(o.Width), ["height"] = N(o.Height),
                ["depth"] = N(o.Depth),
            })),
            ["warnings"] = Array(RoomChecks.Find(room, g, room.Instances.Select(x => InstanceGeometry.Place(x, g, document.ExtentsOf(x.Design))).ToList())
                .Select(w => new JsonObject
                {
                    ["kind"] = CommandReader.Camel(w.Kind.ToString()),
                    ["instance"] = InstanceNumber(w.Instance),
                    ["other"] = w.Other is { } other ? InstanceNumber(other) : null,
                    ["obstacle"] = w.Obstacle is { } obstacle ? room.Obstacles.ToList().FindIndex(o => o.Id == obstacle) + 1 : null,
                    ["message"] = Messages.Of(w, i => InstanceNumber(i)),
                })),
            ["instances"] = Array(room.Instances.Select((x, i) =>
            {
                var placed = InstanceGeometry.Place(x, g, document.ExtentsOf(x.Design));
                var result = new JsonObject
                {
                    ["instance"] = i + 1, ["design"] = designs[x.Design].Number, ["designName"] = designs[x.Design].Name,
                    ["elevation"] = N(x.Elevation),
                };
                if (x.Placement is WallPlacement w)
                {
                    result["wall"] = numbers[w.Wall];
                    result["along"] = N(w.Along);
                    result["gap"] = N(w.Gap);
                }

                result["x"] = N(placed.Origin.X);
                result["y"] = N(placed.Origin.Y);
                result["angle"] = N(placed.Angle);
                result["footprint"] = Array(placed.Footprint.Select(p => P(p)));
                result["bottom"] = N(placed.Bottom);
                result["top"] = N(placed.Top);
                return result;
            })),
        };
    }

    internal static JsonNode N(decimal value) => JsonValue.Create(value / 1.0000000000000000000000000000m);

    private static JsonObject Size(PanelSize size) => new() { ["length"] = N(size.Length), ["width"] = N(size.Width) };

    private static JsonObject Material(Material m) =>
        new() { ["name"] = m.Name, ["thickness"] = N(m.Thickness), ["hasGrain"] = m.HasGrain };

    private static JsonObject Band(EdgeBand b) => new() { ["name"] = b.Name, ["thickness"] = N(b.Thickness) };

    private static JsonArray Array(IEnumerable<JsonNode?> items) => new(items.ToArray());
}
