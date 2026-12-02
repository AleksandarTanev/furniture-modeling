using Furniture.Core.Rooms;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using Furniture.Core.Cabinets;
using Furniture.Core.Doors;
using Furniture.Core.Drawers;
using Furniture.Core.Editing;
using Furniture.Core.Fittings;
using Furniture.Core.Joints;
using Furniture.Core.Panels;
using Furniture.Core.Parts;
using Furniture.Core.Sections;
using Furniture.Storage;
using Xunit;

namespace Furniture.Storage.Tests;

public sealed class TempFolder : IDisposable
{
    public string Path { get; } = Directory.CreateTempSubdirectory("furniture-test-").FullName;

    public string File(string name) => System.IO.Path.Combine(Path, name);

    public void Dispose() => Directory.Delete(Path, recursive: true);
}

public sealed class ProjectStoreTests : IDisposable
{
    private readonly TempFolder _folder = new();

    private string FilePath => _folder.File("a.furn");

    public void Dispose() => _folder.Dispose();

    /// <summary>Every value differs from the default, so a field that is not saved is noticed.</summary>
    private static CabinetDocument Unusual() => new(
        new CabinetParameters(801.5m, 722.3m, 563m, DoorCount: 4) { Interior = SectionTree.WithShelves(3) },
        new WorkshopStandards
        {
            Board = new Material("Дъб \"18.5\"", 18.5m, HasGrain: false),
            BackPanel = new Material("Гръб", 3.5m, HasGrain: true),
            Band = new EdgeBand("ABS", 0.4m),
            BackMargin = 2.5m,
            ShelfWidthClearance = 1m,
            ShelfDepthReduction = 25m,
            DoorMargin = 1.5m,
            DoorGap = 4m,
            PreMilling = 0.3m,
            SizeStep = 0.05m,
            MaxDimension = 4000m,
            Materials = new([new Material("M", 18.5m, HasGrain: true)]),
            Bands = new([new EdgeBand("B", 0.7m)]),
            Joints = JointStandards.Fields.Select((f, i) => (f, i)).Aggregate(
                new JointStandards { TopBottom = JointType.Cam, Shelf = JointType.Dowel, Divider = JointType.Confirmat },
                (s, x) => x.f.Write(s, x.f.Read(s) + 0.01m * (x.i + 1))),
            Fittings = FittingStandards.Fields.Select((f, i) => (f, i)).Where(x => x.f.Name != "pinExtra").Aggregate(
                new FittingStandards { Back = BackType.Groove, Pins = PinMode.Around, Base = BaseType.SidesToFloor, PinExtra = 3m },
                (s, x) => x.f.Write(s, x.f.Read(s) + 0.01m * (x.i + 1))),
            Hinges = HingeStandards.Fields.Select((f, i) => (f, i)).Aggregate(
                new HingeStandards { Type = HingeType.Cup }, (s, x) => x.f.Write(s, x.f.Read(s) + 0.01m * (x.i + 1))),
            DrawerBoard = new Material("Бреза", 15.5m, HasGrain: true),
            DrawerBottom = new Material("Фазер", 5.5m, HasGrain: true),
            Drawers = DrawerStandards.Fields.Select((f, i) => (f, i)).Aggregate(
                new DrawerStandards { Type = SlideType.Side, Corners = BoxCorners.Dowels }, (s, x) => x.f.Write(s, x.f.Read(s) + 0.01m * (x.i + 1))),
            SheetLength = 2440.5m,
            BandAllowance = 25.5m,
            Kerf = 3.2m,
            SheetTrim = 12.5m,
            SheetWidth = 1220.5m,
        });

    /// <summary>A file of format version 8. It must stay readable forever; never edit it.</summary>
    private const string Version8 = """
        {
          "formatVersion": 8,
          "cabinet": {
            "width": 800, "height": 720, "depth": 560,
            "interior": {
              "direction": "columns",
              "children": [{ "id": "00000000-0000-0000-0000-0000000000a1" }, { "id": "00000000-0000-0000-0000-0000000000a2" }],
              "separators": [{ "id": "00000000-0000-0000-0000-0000000000b1", "fixed": false }],
              "id": "00000000-0000-0000-0000-0000000000a0"
            },
            "doors": 0,
            "changes": [],
            "sectionDoors": [
              { "section": "00000000-0000-0000-0000-0000000000a1", "count": 1, "mount": "inset", "hinges": "right" },
              { "section": "00000000-0000-0000-0000-0000000000a2", "count": 2, "mount": "overlay", "hinges": "left" }
            ]
          },
          "standards": {
            "board": { "name": "B", "thickness": 18, "hasGrain": true },
            "backPanel": { "name": "K", "thickness": 3, "hasGrain": false },
            "band": { "name": "E", "thickness": 1 },
            "backMargin": 2, "shelfWidthClearance": 2, "shelfDepthReduction": 20, "doorMargin": 2, "doorGap": 3,
            "preMilling": 0, "sizeStep": 0.1, "maxDimension": 5000, "materials": [], "bands": [],
            "joints": {
              "topBottom": "none", "shelf": "none", "divider": "none",
              "measurements": {
                "jointFront": 40, "jointBack": 41, "jointMaxSpacing": 310, "jointOppositeShift": 17, "dowelDiameter": 8,
                "dowelFaceDepth": 11, "dowelEdgeDepth": 21, "confirmatFaceDiameter": 7, "confirmatEdgeDiameter": 5,
                "confirmatEdgeDepth": 41, "camDiameter": 15, "camDepth": 13.5, "camDistance": 34, "camEdgeDiameter": 8,
                "camBoltDiameter": 5, "camBoltDepth": 12.5, "camDowelOffset": 33
              }
            },
            "fittings": {
              "back": "overlay", "pins": "none", "base": "none",
              "measurements": {
                "backDepth": 9, "backClearance": 1.5, "backGrooveDistance": 11, "backGrooveWidth": 4.5, "pinDiameter": 5,
                "pinDepth": 11, "pinFront": 38, "pinBack": 39, "pinSpacing": 32, "pinOffset": 3, "pinEndDistance": 61,
                "pinExtra": 3, "pinRowStart": 65, "baseHeight": 120, "plinthSetback": 51, "plinthGap": 4, "legInset": 52,
                "legMaxSpacing": 810, "legDiameter": 40
              }
            },
            "hinges": {
              "type": "cup",
              "measurements": {
                "doorInsetGap": 2.5, "hingeCupDiameter": 34, "hingeCupDepth": 12, "hingeCupDistance": 4, "hingeScrewDiameter": 7,
                "hingeScrewDepth": 10, "hingeScrewSpacing": 46, "hingeScrewOffset": 9, "hingePlateDiameter": 4,
                "hingePlateDepth": 11, "hingePlateFront": 36, "hingePlateSpacing": 31, "hingeEnd": 90, "hingeMaxSpacing": 600,
                "hingeClearance": 30
              }
            }
          },
          "parts": [
            { "role": "leftSide", "index": 0, "id": "00000000-0000-0000-0000-000000000001" },
            { "role": "rightSide", "index": 0, "id": "00000000-0000-0000-0000-000000000002" },
            { "role": "bottom", "index": 0, "id": "00000000-0000-0000-0000-000000000003" },
            { "role": "top", "index": 0, "id": "00000000-0000-0000-0000-000000000004" },
            { "role": "door", "index": 0, "id": "00000000-0000-0000-0000-000000000005", "section": "00000000-0000-0000-0000-0000000000a1" },
            { "role": "door", "index": 0, "id": "00000000-0000-0000-0000-000000000006", "section": "00000000-0000-0000-0000-0000000000a2" },
            { "role": "door", "index": 1, "id": "00000000-0000-0000-0000-000000000007", "section": "00000000-0000-0000-0000-0000000000a2" },
            { "role": "back", "index": 0, "id": "00000000-0000-0000-0000-000000000008" }
          ]
        }
        """;

    /// <summary>A file of format version 9. It must stay readable forever; never edit it.</summary>
    private static readonly string Version9 = Version8
        .Replace("\"formatVersion\": 8", "\"formatVersion\": 9")
        .Replace("{ \"section\": \"00000000-0000-0000-0000-0000000000a2\", \"count\": 2, \"mount\": \"overlay\", \"hinges\": \"left\" }", "")
        .Replace("\"hinges\": \"right\" },", "\"hinges\": \"right\" }")
        .Replace("\"changes\": [],", """
            "changes": [],
            "drawers": [
              { "section": "00000000-0000-0000-0000-0000000000a2", "count": 2, "front": "overlay", "heights": [null, 200] },
              { "section": "00000000-0000-0000-0000-0000000000a1", "count": 1, "front": "inner", "heights": [] }
            ],
            """)
        .Replace("\"hinges\": {", """
            "drawerBoard": { "name": "D", "thickness": 15, "hasGrain": true },
            "drawerBottom": { "name": "U", "thickness": 6, "hasGrain": false },
            "drawers": {
              "slides": "side",
              "measurements": {
                "drawerBelow": 16, "drawerAbove": 26, "drawerInnerSetback": 31, "drawerGrooveDistance": 11, "drawerGrooveDepth": 7,
                "drawerGrooveExtra": 0.3, "drawerBottomClearance": 1.5, "slideWidth": 12.7, "slideHeight": 38, "slideFront": 2,
                "slideBackGap": 6, "slideMinLength": 300, "slideLengthStep": 25, "slideMaxLength": 500, "slideFirstHole": 35,
                "slideBoxFirstHole": 46, "slideHoleSpacing": 192, "slideHoleDiameter": 3.5, "slideHoleDepth": 7,
                "frontScrewDistance": 51, "frontScrewDiameter": 4.5, "frontPilotDiameter": 2, "frontPilotDepth": 9
              }
            },
            "hinges": {
            """)
        .Replace("{ \"role\": \"door\", \"index\": 0, \"id\": \"00000000-0000-0000-0000-000000000006\", \"section\": \"00000000-0000-0000-0000-0000000000a2\" },", DrawerParts("a2", 0, 6) + DrawerParts("a2", 1, 6) + DrawerParts("a1", 0, 5))
        .Replace("{ \"role\": \"door\", \"index\": 1, \"id\": \"00000000-0000-0000-0000-000000000007\", \"section\": \"00000000-0000-0000-0000-0000000000a2\" },", "");

    private static string DrawerParts(string section, int index, int count) => string.Concat(
        new[] { "drawerLeft", "drawerRight", "drawerBoxFront", "drawerBoxBack", "drawerBottom", "drawerFront" }.Take(count).Select((role, i) =>
            $"{{ \"role\": \"{role}\", \"index\": {index}, \"id\": \"00000000-0000-0000-0000-0000000{section}{index}d{i}\", \"section\": \"00000000-0000-0000-0000-0000000000{section}\" }},\n"));

    /// <summary>A file of format version 10. It must stay readable forever; never edit it.</summary>
    private static readonly string Version10 = Version9
        .Replace("\"formatVersion\": 9", "\"formatVersion\": 10")
        .Replace("\"maxDimension\": 5000,", "\"maxDimension\": 5000, \"sheetLength\": 2500, \"sheetWidth\": 1250,")
        .Replace("\"slides\": \"side\",", "\"slides\": \"side\", \"corners\": \"dowels\",")
        .Replace("\"frontPilotDepth\": 9", "\"frontPilotDepth\": 9, \"cornerDowelEnd\": 31, \"cornerDowelMaxSpacing\": 140");

    /// <summary>A file of format version 11. It must stay readable forever; never edit it.</summary>
    private static readonly string Version11 = Version10
        .Replace("\"formatVersion\": 10", "\"formatVersion\": 11")
        .Replace("\"sheetLength\": 2500,", "\"sheetLength\": 2500, \"bandAllowance\": 30,");

    /// <summary>A file of format version 12, with a free panel. It must stay readable forever; never edit it.</summary>
    private static readonly string Version12 = Version11
        .Replace("\"formatVersion\": 11", "\"formatVersion\": 12")
        .Replace("\"changes\": [],", """
            "panels": [
              {
                "id": "00000000-0000-0000-0000-0000000000f1", "length": 400, "width": 250.5, "orientation": "upright",
                "material": { "name": "B", "thickness": 18, "hasGrain": true },
                "x": { "target": "high", "own": "low", "offset": 100, "part": "00000000-0000-0000-0000-000000000001" },
                "y": { "target": "low", "own": "low", "offset": 20 },
                "z": { "target": "high", "own": "low", "offset": 0, "part": "00000000-0000-0000-0000-000000000003" }
              }
            ],
            "changes": [],
            """);

    /// <summary>A file of format version 13. It must stay readable forever; never edit it.</summary>
    private static readonly string Version13 = Version12
        .Replace("\"formatVersion\": 12", "\"formatVersion\": 13")
        .Replace("\"sheetLength\": 2500,", "\"sheetLength\": 2500, \"kerf\": 3.2, \"sheetTrim\": 15,");

    /// <summary>A file of format version 14, with a room. It must stay readable forever; never edit it.</summary>
    private static readonly string Version14 = Version13
        .Replace("\"formatVersion\": 13", "\"formatVersion\": 14")
        .Replace("\"changes\": [],", """
            "room": {
              "height": 2600,
              "walls": [
                { "id": "00000000-0000-0000-0000-0000000000a1", "length": 4200, "angle": 90, "thickness": 100 },
                { "id": "00000000-0000-0000-0000-0000000000a2", "length": 3100, "angle": 90, "thickness": 100 },
                { "id": "00000000-0000-0000-0000-0000000000a3", "length": 4200, "angle": 90, "thickness": 120.5 },
                { "id": "00000000-0000-0000-0000-0000000000a4", "length": 3110, "angle": 90, "thickness": 100 }
              ],
              "openings": [
                { "id": "00000000-0000-0000-0000-0000000000b1", "wall": "00000000-0000-0000-0000-0000000000a1", "kind": "door",
                  "offset": 500, "width": 900, "height": 2000, "sill": 0 }
              ],
              "obstacles": [
                { "id": "00000000-0000-0000-0000-0000000000c1", "wall": "00000000-0000-0000-0000-0000000000a2", "kind": "radiator",
                  "offset": 300, "elevation": 150, "width": 1000, "height": 600, "depth": 100 }
              ],
              "colors": { "walls": "#F2EFE9", "floor": "#C8A97E", "ceiling": "#FFFFFF" }
            },
            "changes": [],
            """);

    /// <summary>A file of format version 15: named designs, and the room with instances. It must stay readable forever; never edit it.</summary>
    private static readonly string Version15 = Version13
        .Replace("\"formatVersion\": 13,", """
            "formatVersion": 15,
            "design": "00000000-0000-0000-0000-0000000000d1",
            "name": "Kitchen base",
            "otherDesigns": [],
            "room": {
              "height": 2600,
              "walls": [
                { "id": "00000000-0000-0000-0000-0000000000a1", "length": 4200, "angle": 90, "thickness": 100 },
                { "id": "00000000-0000-0000-0000-0000000000a2", "length": 3100, "angle": 90, "thickness": 100 },
                { "id": "00000000-0000-0000-0000-0000000000a3", "length": 4200, "angle": 90, "thickness": 100 },
                { "id": "00000000-0000-0000-0000-0000000000a4", "length": 3100, "angle": 90, "thickness": 100 }
              ],
              "openings": [],
              "obstacles": [],
              "colors": { "walls": "#F2EFE9", "floor": "#C8A97E", "ceiling": "#FFFFFF" },
              "instances": [
                { "id": "00000000-0000-0000-0000-0000000000e1", "design": "00000000-0000-0000-0000-0000000000d1", "elevation": 0,
                  "wall": "00000000-0000-0000-0000-0000000000a1", "along": 1000, "gap": 5 },
                { "id": "00000000-0000-0000-0000-0000000000e2", "design": "00000000-0000-0000-0000-0000000000d1", "elevation": 1400,
                  "x": 2000, "y": 1500.5, "angle": 90 }
              ]
            },
            """);

    [Fact]
    public void Version_15_files_stay_readable()
    {
        WriteRaw(Version15);
        var project = ProjectStore.Load(FilePath);
        var design = Assert.Single(project.Designs).Design;
        Assert.Equal((new DesignId(new Guid("00000000-0000-0000-0000-0000000000d1")), "Kitchen base"), (design.Id, design.Name));
        var instances = project.Room!.Instances;
        Assert.Equal(new WallPlacement(project.Room.Walls[0].Id, 1000m, 5m), instances[0].Placement);
        Assert.Equal((new FreePlacement(2000m, 1500.5m, 90m), 1400m), (instances[1].Placement, instances[1].Elevation));
        SaveAndCheckIdentical(project.ToDocument());

        // An instance of a design that does not exist, half of each placement, and a room in the cabinet are refused.
        WriteRaw(Version15.Replace("\"design\": \"00000000-0000-0000-0000-0000000000d1\", \"elevation\": 1400", "\"design\": \"00000000-0000-0000-0000-0000000000d9\", \"elevation\": 1400"));
        Assert.Equal(ProjectFileError.Damaged, Assert.Throws<ProjectFileException>(() => ProjectStore.Load(FilePath)).Error);
        WriteRaw(Version15.Replace("\"along\": 1000, \"gap\": 5", "\"along\": 1000, \"gap\": 5, \"x\": 3"));
        Assert.Equal(ProjectFileError.Damaged, Assert.Throws<ProjectFileException>(() => ProjectStore.Load(FilePath)).Error);
        WriteRaw(Version15.Replace("\"name\": \"Kitchen base\",", ""));
        Assert.Equal(ProjectFileError.Damaged, Assert.Throws<ProjectFileException>(() => ProjectStore.Load(FilePath)).Error);
    }

    [Fact]
    public void Several_designs_are_saved_with_their_own_parts()
    {
        var document = new CabinetDocument(new CabinetParameters(800m, 720m, 560m), WorkshopStandards.Default);
        Assert.Null(document.AddDesign(new Design(DesignId.New(), "Wardrobe", new CabinetParameters(1000m, 2200m, 580m))));
        Assert.Null(document.Execute(new SetShelfCount(4)));
        Assert.Null(document.CopyDesign(document.Designs[0].Id, DesignId.New(), "Copy"));
        Assert.Null(document.Execute(new CreateRoom(4000m, 3000m, 2600m, 100m)));
        Assert.Null(document.Execute(new AddInstance(new FurnitureInstance(RoomItemId.New(), document.Designs[1].Id,
            new WallPlacement(document.Room!.Walls[2].Id, 300m, 0m), 0m))));
        SaveAndCheckIdentical(document);
        Assert.Equal(["Cabinet 1", "Wardrobe", "Copy"], ProjectStore.Load(FilePath).Designs.Select(d => d.Design.Name));
    }

    [Fact]
    public void Version_14_files_stay_readable()
    {
        WriteRaw(Version14);
        var project = ProjectStore.Load(FilePath);
        var room = project.Room!;
        Assert.Equal((2600m, 4, 120.5m, 3110m), (room.Height, room.Walls.Count, room.Walls[2].Thickness, room.Walls[3].Length));
        Assert.Equal((OpeningKind.Door, 900m), (room.Openings[0].Kind, room.Openings[0].Width));
        Assert.Equal((ObstacleKind.Radiator, room.Walls[1].Id), (room.Obstacles[0].Kind, room.Obstacles[0].Wall));
        SaveAndCheckIdentical(project.ToDocument());

        // A door wider than its wall, an unknown wall, and a room in an older version are refused.
        WriteRaw(Version14.Replace("\"width\": 900", "\"width\": 3901"));
        Assert.Equal(ProjectFileError.Damaged, Assert.Throws<ProjectFileException>(() => ProjectStore.Load(FilePath)).Error);
        WriteRaw(Version14.Replace("\"wall\": \"00000000-0000-0000-0000-0000000000a2\"", "\"wall\": \"00000000-0000-0000-0000-0000000000a9\""));
        Assert.Equal(ProjectFileError.Damaged, Assert.Throws<ProjectFileException>(() => ProjectStore.Load(FilePath)).Error);
        WriteRaw(Version14.Replace("\"formatVersion\": 14", "\"formatVersion\": 13"));
        Assert.Equal(ProjectFileError.Damaged, Assert.Throws<ProjectFileException>(() => ProjectStore.Load(FilePath)).Error);
        WriteRaw(Version13);
        Assert.Null(ProjectStore.Load(FilePath).Room);
    }

    [Fact]
    public void Version_13_files_stay_readable()
    {
        WriteRaw(Version13);
        var project = ProjectStore.Load(FilePath);
        Assert.Equal((3.2m, 15m), (project.Standards.Kerf, project.Standards.SheetTrim));
        SaveAndCheckIdentical(project.ToDocument());
        WriteRaw(Version13.Replace("\"kerf\": 3.2,", ""));
        Assert.Equal(ProjectFileError.Damaged, Assert.Throws<ProjectFileException>(() => ProjectStore.Load(FilePath)).Error);
        WriteRaw(Version13.Replace("\"sheetTrim\": 15,", "\"sheetTrim\": 1000,"));
        Assert.Equal(ProjectFileError.Damaged, Assert.Throws<ProjectFileException>(() => ProjectStore.Load(FilePath)).Error);

        // Older files get the examples.
        WriteRaw(Version12);
        project = ProjectStore.Load(FilePath);
        Assert.Equal((4m, 10m), (project.Standards.Kerf, project.Standards.SheetTrim));
    }

    [Fact]
    public void Version_12_files_stay_readable()
    {
        WriteRaw(Version12);
        var project = ProjectStore.Load(FilePath);
        var panel = Assert.Single(project.Cabinet.FreePanels);
        Assert.Equal((400m, 250.5m, PanelOrientation.Upright), (panel.Length, panel.Width, panel.Orientation));
        Assert.Equal(new AxisAnchor(new PartId(new Guid("00000000-0000-0000-0000-000000000001")), AnchorPoint.High, AnchorPoint.Low, 100m),
            panel.X);
        Assert.Equal(AxisAnchor.Body(20m), panel.Y);

        // Left side 0-18, so 118; the bottom ends at 18 above the floor of the body.
        var part = project.ToDocument().Parts.Single(p => p.Id == panel.Id);
        Assert.Equal(new Point3(118m, 20m, 18m), part.Bounds.Min);
        SaveAndCheckIdentical(project.ToDocument());

        WriteRaw(Version12.Replace("\"panels\": [", "\"other\": ["));
        Assert.Equal(ProjectFileError.Damaged, Assert.Throws<ProjectFileException>(() => ProjectStore.Load(FilePath)).Error);
        WriteRaw(Version12.Replace("\"part\": \"00000000-0000-0000-0000-000000000003\"", "\"part\": \"00000000-0000-0000-0000-000000000099\""));
        Assert.Equal(ProjectFileError.Damaged, Assert.Throws<ProjectFileException>(() => ProjectStore.Load(FilePath)).Error);
        WriteRaw(Version11);
        Assert.Empty(ProjectStore.Load(FilePath).Cabinet.FreePanels);
    }

    [Fact]
    public void Version_11_files_stay_readable()
    {
        WriteRaw(Version11);
        Assert.Equal(30m, ProjectStore.Load(FilePath).Standards.BandAllowance);
        SaveAndCheckIdentical(ProjectStore.Load(FilePath).ToDocument());
        WriteRaw(Version11.Replace("\"bandAllowance\": 30,", ""));
        Assert.Equal(ProjectFileError.Damaged, Assert.Throws<ProjectFileException>(() => ProjectStore.Load(FilePath)).Error);
        WriteRaw(Version10);
        Assert.Equal(0m, ProjectStore.Load(FilePath).Standards.BandAllowance);
    }

    [Fact]
    public void Version_10_files_stay_readable()
    {
        WriteRaw(Version10);
        var project = ProjectStore.Load(FilePath);
        Assert.Equal((2500m, 1250m), (project.Standards.SheetLength, project.Standards.SheetWidth));
        Assert.Equal((BoxCorners.Dowels, 31m, 140m),
            (project.Standards.Drawers.Corners, project.Standards.Drawers.CornerDowelEnd, project.Standards.Drawers.CornerDowelMaxSpacing));
        SaveAndCheckIdentical(project.ToDocument());
    }

    [Theory]
    [InlineData("\"sheetLength\": 2500, ", "")]
    [InlineData("\"sheetWidth\": 1250,", "")]
    [InlineData("\"sheetWidth\": 1250,", "\"sheetWidth\": 0,")]
    [InlineData("\"corners\": \"dowels\",", "")]
    [InlineData("\"corners\": \"dowels\",", "\"corners\": \"screws\",")]
    [InlineData(", \"cornerDowelEnd\": 31", "")]
    public void Invalid_sheets_and_corners_are_rejected(string find, string replace)
    {
        Assert.Contains(find, Version10);
        WriteRaw(Version10.Replace(find, replace));
        Assert.Equal(ProjectFileError.Damaged, Assert.Throws<ProjectFileException>(() => ProjectStore.Load(FilePath)).Error);
    }

    [Fact]
    public void Older_files_have_the_example_sheet_and_no_corner_dowels()
    {
        foreach (var file in new[] { Version1, Version5, Version8, Version9 })
        {
            WriteRaw(file);
            var project = ProjectStore.Load(FilePath);
            Assert.Equal((2800m, 2070m, BoxCorners.None), (project.Standards.SheetLength, project.Standards.SheetWidth, project.Standards.Drawers.Corners));
        }
    }

    [Fact]
    public void Version_9_files_stay_readable()
    {
        WriteRaw(Version9);
        var project = ProjectStore.Load(FilePath);
        var sections = ((Split)project.Cabinet.Interior).Children.Select(c => c.Section.Id).ToList();
        Assert.Equal([new DrawerSet(sections[1], 2, DrawerFront.Overlay, new([null, 200m])),
            new DrawerSet(sections[0], 1, DrawerFront.Inner, ValueList<decimal?>.Empty)], project.Cabinet.Drawers);
        Assert.Equal((new Material("D", 15m, true), new Material("U", 6m, false)), (project.Standards.DrawerBoard, project.Standards.DrawerBottom));
        Assert.Equal(new DrawerStandards
        {
            Type = SlideType.Side, Below = 16m, Above = 26m, InnerSetback = 31m, GrooveDistance = 11m, GrooveDepth = 7m, GrooveExtra = 0.3m,
            BottomClearance = 1.5m, SlideWidth = 12.7m, SlideHeight = 38m, SlideFront = 2m, SlideBackGap = 6m, SlideMinLength = 300m,
            SlideLengthStep = 25m, SlideMaxLength = 500m, SlideFirstHole = 35m, SlideBoxFirstHole = 46m, SlideHoleSpacing = 192m,
            SlideHoleDiameter = 3.5m, SlideHoleDepth = 7m, FrontScrewDistance = 51m, FrontScrewDiameter = 4.5m, FrontPilotDiameter = 2m,
            FrontPilotDepth = 9m,
        }, project.Standards.Drawers);
        Assert.Equal("00000000-0000-0000-0000-0000000a21d5", project.ToDocument().Parts
            .Single(p => p.Slot == new PartSlot(PartRole.DrawerFront, 1, sections[1])).Id.Value.ToString());
        SaveAndCheckIdentical(project.ToDocument());
        Assert.Equal(project.Cabinet.Drawers, ProjectStore.Load(FilePath).Cabinet.Drawers);
    }

    [Theory]
    [InlineData("\"front\": \"overlay\"", "\"front\": \"none\"")]
    [InlineData("\"front\": \"inner\"", "\"front\": \"overlay\"")]
    [InlineData("\"count\": 2", "\"count\": 0")]
    [InlineData("\"count\": 2", "\"count\": 3")]
    [InlineData("\"count\": 2", "\"count\": -2")]
    [InlineData("[null, 200]", "[200, 200]")]
    [InlineData("[null, 200]", "[null, null]")]
    [InlineData("[null, 200]", "[null]")]
    [InlineData("[null, 200]", "null")]
    [InlineData("\"section\": \"00000000-0000-0000-0000-0000000000a2\", \"count\"", "\"section\": \"00000000-0000-0000-0000-0000000000a0\", \"count\"")]
    [InlineData("\"section\": \"00000000-0000-0000-0000-0000000000a2\", \"count\"", "\"section\": \"00000000-0000-0000-0000-0000000000a9\", \"count\"")]
    [InlineData("\"slides\": \"side\"", "\"slides\": \"magnet\"")]
    [InlineData("\"frontPilotDepth\": 9", "\"frontPilotDepth2\": 9")]
    [InlineData("\"slideWidth\": 12.7, ", "")]
    [InlineData("\"drawerBoard\"", "\"other\"")]
    [InlineData("\"drawerBottom\": {", "\"other\": {")]
    [InlineData("\"drawers\": {", "\"other\": {")]
    [InlineData("\"drawers\": [", "\"other\": [")]
    [InlineData("\"role\": \"drawerLeft\"", "\"role\": \"drawerSide\"")]
    public void Invalid_drawers_are_rejected(string find, string replace)
    {
        Assert.Contains(find, Version9);
        WriteRaw(Version9.Replace(find, replace));
        Assert.Equal(ProjectFileError.Damaged, Assert.Throws<ProjectFileException>(() => ProjectStore.Load(FilePath)).Error);
    }

    [Fact]
    public void Older_files_have_no_drawers()
    {
        foreach (var file in new[] { Version1, Version2, Version3, Version4, Version5, Version6, Version7, Version8 })
        {
            WriteRaw(file);
            var project = ProjectStore.Load(FilePath);
            Assert.Equal(new DrawerStandards(), project.Standards.Drawers);
            Assert.Empty(project.Cabinet.Drawers);
            Assert.Equal((16m, 8m), (project.Standards.DrawerBoard.Thickness, project.Standards.DrawerBottom.Thickness));
        }
    }

    [Fact]
    public void Version_8_files_stay_readable()
    {
        WriteRaw(Version8);
        var project = ProjectStore.Load(FilePath);
        var sections = ((Split)project.Cabinet.Interior).Children.Select(c => c.Section.Id).ToList();
        Assert.Equal([new DoorSet(sections[0], 1, DoorMount.Inset, DoorSide.Right), new DoorSet(sections[1], 2)], project.Cabinet.Doors);
        Assert.Equal(new HingeStandards
        {
            Type = HingeType.Cup, InsetGap = 2.5m, CupDiameter = 34m, CupDepth = 12m, CupDistance = 4m, ScrewDiameter = 7m,
            ScrewDepth = 10m, ScrewSpacing = 46m, ScrewOffset = 9m, PlateDiameter = 4m, PlateDepth = 11m, PlateFront = 36m,
            PlateSpacing = 31m, End = 90m, MaxSpacing = 600m, Clearance = 30m,
        }, project.Standards.Hinges);
        Assert.Equal(40m, project.Standards.Fittings.LegDiameter);
        Assert.Equal(["05", "06", "07"], project.ToDocument().Parts.Where(p => p.Kind == PartKind.Door).Select(p => p.Id.Value.ToString()[^2..]));
        SaveAndCheckIdentical(project.ToDocument());
    }

    [Theory]
    [InlineData("\"mount\": \"inset\"", "\"mount\": \"outset\"")]
    [InlineData("\"count\": 2", "\"count\": 0")]
    [InlineData("\"count\": 2", "\"count\": -1")]
    [InlineData("\"count\": 2", "\"count\": 3")]
    [InlineData("\"count\": 2", "\"count\": 2147483647")]
    [InlineData("\"doors\": 0", "\"doors\": 1")]
    [InlineData("\"section\": \"00000000-0000-0000-0000-0000000000a2\", \"count\"", "\"section\": \"00000000-0000-0000-0000-0000000000a1\", \"count\"")]
    [InlineData("\"section\": \"00000000-0000-0000-0000-0000000000a2\", \"count\"", "\"section\": \"00000000-0000-0000-0000-0000000000a0\", \"count\"")]
    [InlineData("\"section\": \"00000000-0000-0000-0000-0000000000a2\", \"count\"", "\"section\": \"00000000-0000-0000-0000-0000000000a9\", \"count\"")]
    [InlineData("000000000007\", \"section\": \"00000000-0000-0000-0000-0000000000a2\"", "000000000007\", \"section\": \"00000000-0000-0000-0000-0000000000a1\"")]
    [InlineData(", \"legDiameter\": 40", "")]
    [InlineData("\"hingeClearance\": 30", "\"hingeClearance2\": 30")]
    [InlineData("\"hingeEnd\": 90, ", "")]
    [InlineData("\"type\": \"cup\"", "\"type\": \"magnet\"")]
    [InlineData("\"hinges\": {", "\"other\": {")]
    [InlineData("\"sectionDoors\"", "\"other\"")]
    [InlineData("\"hingeCupDepth\": 12", "\"hingeCupDepth\": 19")]
    public void Invalid_doors_are_rejected(string find, string replace)
    {
        Assert.Contains(find, Version8);
        WriteRaw(Version8.Replace(find, replace));
        Assert.Equal(ProjectFileError.Damaged, Assert.Throws<ProjectFileException>(() => ProjectStore.Load(FilePath)).Error);
    }

    [Fact]
    public void Older_files_have_no_hinges_and_their_doors_share_the_whole_front()
    {
        foreach (var file in new[] { Version1, Version2, Version3, Version4, Version5, Version6, Version7 })
        {
            WriteRaw(file);
            var project = ProjectStore.Load(FilePath);
            Assert.Equal(new HingeStandards(), project.Standards.Hinges);
            Assert.Equal(30m, project.Standards.Fittings.LegDiameter);
            Assert.All(project.Cabinet.Doors, d => Assert.Equal(new DoorSet(null, d.Count), d));
        }
    }

    [Fact]
    public void Doors_of_the_whole_front_keep_their_choices()
    {
        var document = Simple();
        Assert.Null(document.Execute(new SetDoorCount(1)));
        Assert.Null(document.Execute(new SetDoorMount(null, DoorMount.Inset)));
        Assert.Null(document.Execute(new SetDoorHinges(null, DoorSide.Right)));
        SaveAndCheckIdentical(document);
        Assert.Equal(document.Parameters.Doors, ProjectStore.Load(FilePath).Cabinet.Doors);
    }

    private static CabinetDocument Simple() => new(new(800m, 720m, 560m), WorkshopStandards.Default);

    private void SaveAndCheckIdentical(CabinetDocument document)
    {
        ProjectStore.Save(FilePath, Project.From(document));
        var opened = ProjectStore.Load(FilePath).ToDocument();
        Assert.Null(opened.Select(document.Design.Id));
        Assert.Equal(document.Designs, opened.Designs);
        Assert.Equal(document.Room, opened.Room);
        foreach (var design in document.Designs) Assert.Equal(document.PartsOf(design.Id), opened.PartsOf(design.Id));
        Assert.Equal((document.Parameters.Width, document.Parameters.Height, document.Parameters.Depth),
            (opened.Parameters.Width, opened.Parameters.Height, opened.Parameters.Depth));
        Assert.Equal(document.Parameters.Interior, opened.Parameters.Interior); // includes section IDs
        Assert.Equal(document.Standards, opened.Standards);
        Assert.Equal(document.Parts, opened.Parts); // includes IDs, numbers and positions
    }

    /// <summary>A file of format version 4. It must stay readable forever; never edit it.</summary>
    private static readonly string Version4 = Version3
        .Replace("\"formatVersion\": 3", "\"formatVersion\": 4")
        .Replace("\"interior\": {}", """
            "interior": {
              "id": "00000000-0000-0000-0000-0000000000a1", "direction": "rows",
              "children": [
                { "id": "00000000-0000-0000-0000-0000000000a2", "size": 300 },
                { "id": "00000000-0000-0000-0000-0000000000a3" }
              ],
              "separators": [{ "id": "00000000-0000-0000-0000-000000000009", "fixed": false }]
            }
            """);

    [Fact]
    public void Version_4_files_stay_readable()
    {
        WriteRaw(Version4);
        var root = Assert.IsType<Split>(ProjectStore.Load(FilePath).Cabinet.Interior);
        Assert.Equal(["a1", "a2", "a3"], new[] { root.Id, root.Children[0].Section.Id, root.Children[1].Section.Id }
            .Select(id => id.Value.ToString()[^2..]));
    }

    [Theory]
    [InlineData("0000000000a3", "0000000000a2")]
    [InlineData("0000000000a3", "000000000000")]
    [InlineData("\"id\": \"00000000-0000-0000-0000-0000000000a1\", ", "")]
    [InlineData("{ \"id\": \"00000000-0000-0000-0000-0000000000a3\" }", "{}")]
    public void Invalid_section_ids_are_rejected(string find, string replace)
    {
        Assert.Contains(find, Version4);
        WriteRaw(Version4.Replace(find, replace));
        Assert.Equal(ProjectFileError.Damaged,
            Assert.Throws<ProjectFileException>(() => ProjectStore.Load(FilePath)).Error);
    }

    /// <summary>A file of format version 5. It must stay readable forever; never edit it.</summary>
    private static readonly string Version5 = Version4
        .Replace("\"formatVersion\": 4", "\"formatVersion\": 5")
        .Replace("\"name\": \"Window side\",", """
            "name": "Window side",
            "operations": [
              { "id": "00000000-0000-0000-0000-0000000000b1", "kind": "hole", "face": "high",
                "u": { "offset": 100, "fromEnd": false }, "v": { "offset": 37, "fromEnd": true }, "diameter": 5, "depth": 12 },
              { "id": "00000000-0000-0000-0000-0000000000b2", "kind": "hole", "face": "low",
                "u": { "offset": 50, "fromEnd": true }, "v": { "offset": 40, "fromEnd": false }, "diameter": 8, "through": true },
              { "id": "00000000-0000-0000-0000-0000000000b3", "kind": "groove", "face": "high", "alongU": true,
                "distance": { "offset": 10, "fromEnd": true }, "width": 4, "depth": 8, "stopLow": 5, "stopHigh": 6 }
            ],
            """);

    [Fact]
    public void Version_5_files_stay_readable()
    {
        WriteRaw(Version5);
        static OperationId Id(string end) => new(new Guid("00000000-0000-0000-0000-0000000000" + end));
        Assert.Equal(
            [
                new Hole(Id("b1"), PartFace.High, new(100m), new(37m, true), 5m, 12m),
                new Hole(Id("b2"), PartFace.Low, new(50m, true), new(40m), 8m, null),
                new Groove(Id("b3"), PartFace.High, true, new(10m, true), 4m, 8m, 5m, 6m),
            ], ProjectStore.Load(FilePath).ToDocument().Parts[0].Operations);
    }

    [Theory]
    [InlineData("0000000000b2", "0000000000b1")]
    [InlineData("0000000000b2", "000000000000")]
    [InlineData("\"kind\": \"groove\"", "\"kind\": \"hole\"")]
    [InlineData("\"kind\": \"groove\"", "\"kind\": \"cut\"")]
    [InlineData("\"face\": \"low\"", "\"face\": \"inside\"")]
    [InlineData("\"diameter\": 5, ", "")]
    [InlineData("\"diameter\": 5", "\"diameter\": 0")]
    [InlineData("\"diameter\": 5", "\"diameter\": 5, \"width\": 3")]
    [InlineData("\"depth\": 12", "\"depth\": 18.5")]
    [InlineData("\"depth\": 12", "\"depth\": 12, \"through\": true")]
    [InlineData(", \"through\": true", "")]
    [InlineData("\"through\": true", "\"through\": false")]
    [InlineData("\"offset\": 100", "\"offset\": 719")]
    [InlineData("\"offset\": 100", "\"offset\": -1")]
    [InlineData("\"stopLow\": 5", "\"stopLow\": 715")]
    [InlineData("\"width\": 4", "\"width\": 551")]
    public void Invalid_operations_are_rejected(string find, string replace)
    {
        Assert.Contains(find, Version5);
        WriteRaw(Version5.Replace(find, replace));
        Assert.Equal(ProjectFileError.Damaged,
            Assert.Throws<ProjectFileException>(() => ProjectStore.Load(FilePath)).Error);
    }

    /// <summary>A file of format version 6. It must stay readable forever; never edit it.</summary>
    private static readonly string Version6 = Version5
        .Replace("\"formatVersion\": 5", "\"formatVersion\": 6")
        .Replace("\"maxDimension\": 5000,", """
            "maxDimension": 5000,
            "joints": {
              "topBottom": "camAndDowel", "shelf": "dowel", "divider": "confirmat",
              "measurements": {
                "jointFront": 40, "jointBack": 41, "jointMaxSpacing": 310, "jointOppositeShift": 17, "dowelDiameter": 8,
                "dowelFaceDepth": 11, "dowelEdgeDepth": 21, "confirmatFaceDiameter": 7, "confirmatEdgeDiameter": 5,
                "confirmatEdgeDepth": 41, "camDiameter": 15, "camDepth": 13.5, "camDistance": 34, "camEdgeDiameter": 8,
                "camBoltDiameter": 5, "camBoltDepth": 12.5, "camDowelOffset": 33
              }
            },
            """);

    [Fact]
    public void Version_6_files_stay_readable()
    {
        WriteRaw(Version6);
        var project = ProjectStore.Load(FilePath);
        Assert.Equal(new JointStandards
        {
            TopBottom = JointType.CamAndDowel, Shelf = JointType.Dowel, Divider = JointType.Confirmat, Front = 40m, Back = 41m,
            MaxSpacing = 310m, OppositeShift = 17m, DowelDiameter = 8m, DowelFaceDepth = 11m, DowelEdgeDepth = 21m,
            ConfirmatFaceDiameter = 7m, ConfirmatEdgeDiameter = 5m, ConfirmatEdgeDepth = 41m, CamDiameter = 15m, CamDepth = 13.5m,
            CamDistance = 34m, CamEdgeDiameter = 8m, CamBoltDiameter = 5m, CamBoltDepth = 12.5m, CamDowelOffset = 33m,
        }, project.Standards.Joints);
        Assert.NotEmpty(project.ToDocument().Parts[0].JointHoles);
    }

    [Theory]
    [InlineData("\"camDowelOffset\": 33", "\"camDowelOffset\": -1")]
    [InlineData("\"camDowelOffset\": 33", "\"camDowel\": 33")]
    [InlineData(", \"camDowelOffset\": 33", "")]
    [InlineData("\"camDowelOffset\": 33", "\"camDowelOffset\": 33, \"x\": 1")]
    [InlineData("\"shelf\": \"dowel\"", "\"shelf\": \"glue\"")]
    [InlineData("\"camDepth\": 13.5", "\"camDepth\": 18.5")]
    [InlineData("\"joints\"", "\"other\"")]
    public void Invalid_joints_are_rejected(string find, string replace)
    {
        Assert.Contains(find, Version6);
        WriteRaw(Version6.Replace(find, replace));
        Assert.Equal(ProjectFileError.Damaged,
            Assert.Throws<ProjectFileException>(() => ProjectStore.Load(FilePath)).Error);
    }

    /// <summary>A file of format version 7. It must stay readable forever; never edit it.</summary>
    private static readonly string Version7 = Version6
        .Replace("\"formatVersion\": 6", "\"formatVersion\": 7")
        .Replace("\"topBottom\": \"camAndDowel\"", "\"topBottom\": \"dowel\"")
        .Replace("\"maxDimension\": 5000,", """
            "maxDimension": 5000,
            "fittings": {
              "back": "groove", "pins": "row", "base": "legsAndPlinth",
              "measurements": {
                "backDepth": 9, "backClearance": 1.5, "backGrooveDistance": 11, "backGrooveWidth": 4.5, "pinDiameter": 5,
                "pinDepth": 11, "pinFront": 38, "pinBack": 39, "pinSpacing": 32, "pinOffset": 3, "pinEndDistance": 61,
                "pinExtra": 3, "pinRowStart": 65, "baseHeight": 120, "plinthSetback": 51, "plinthGap": 4, "legInset": 52,
                "legMaxSpacing": 810
              }
            },
            """)
        .Replace("{ \"role\": \"back\",", "{ \"role\": \"plinth\", \"index\": 0, \"id\": \"00000000-0000-0000-0000-0000000000c1\" },\n{ \"role\": \"back\",");

    [Fact]
    public void Version_7_files_stay_readable()
    {
        WriteRaw(Version7);
        var project = ProjectStore.Load(FilePath);
        Assert.Equal(new FittingStandards
        {
            Back = BackType.Groove, Pins = PinMode.Row, Base = BaseType.LegsAndPlinth, BackDepth = 9m, BackClearance = 1.5m,
            BackGrooveDistance = 11m, BackGrooveWidth = 4.5m, PinDiameter = 5m, PinDepth = 11m, PinFront = 38m, PinBack = 39m,
            PinSpacing = 32m, PinOffset = 3m, PinEndDistance = 61m, PinExtra = 3m, PinRowStart = 65m, BaseHeight = 120m,
            PlinthSetback = 51m, PlinthGap = 4m, LegInset = 52m, LegMaxSpacing = 810m,
        }, project.Standards.Fittings);
        Assert.Equal("c1", project.ToDocument().Parts.Single(p => p.Kind == PartKind.Plinth).Id.Value.ToString()[^2..]);
    }

    [Theory]
    [InlineData("\"pinExtra\": 3", "\"pinExtra\": 1.5")]
    [InlineData("\"pinExtra\": 3, ", "")]
    [InlineData("\"pins\": \"row\"", "\"pins\": \"column\"")]
    [InlineData("\"base\": \"legsAndPlinth\"", "\"base\": \"legs\"")]
    [InlineData("\"role\": \"plinth\"", "\"role\": \"door\"")]
    [InlineData("\"fittings\"", "\"other\"")]
    [InlineData("\"backGrooveWidth\": 4.5", "\"backGrooveWidth\": 2")]
    public void Invalid_fittings_are_rejected(string find, string replace)
    {
        Assert.Contains(find, Version7);
        WriteRaw(Version7.Replace(find, replace));
        Assert.Equal(ProjectFileError.Damaged,
            Assert.Throws<ProjectFileException>(() => ProjectStore.Load(FilePath)).Error);
    }

    [Fact]
    public void A_file_of_version_7_without_fittings_is_rejected()
    {
        // Without the fittings there would be no plinth either, so the parts alone do not give it away.
        WriteRaw(Version6.Replace("\"formatVersion\": 6", "\"formatVersion\": 7"));
        Assert.Equal(ProjectFileError.Damaged,
            Assert.Throws<ProjectFileException>(() => ProjectStore.Load(FilePath)).Error);
    }

    [Fact]
    public void Older_files_have_no_fittings()
    {
        foreach (var file in new[] { Version1, Version2, Version3, Version4, Version5, Version6 })
        {
            WriteRaw(file);
            var project = ProjectStore.Load(FilePath);
            Assert.Equal(new FittingStandards(), project.Standards.Fittings);
            Assert.All(project.ToDocument().Parts, p => Assert.Empty(p.Calculated));
        }
    }

    [Fact]
    public void Older_files_have_no_joints()
    {
        foreach (var file in new[] { Version1, Version2, Version3, Version4, Version5 })
        {
            WriteRaw(file);
            Assert.All(ProjectStore.Load(FilePath).ToDocument().Parts, p => Assert.Empty(p.JointHoles));
        }
    }

    [Fact]
    public void Sections_of_older_files_get_ids_that_stay()
    {
        WriteRaw(Version2);
        var project = ProjectStore.Load(FilePath);
        ProjectStore.Save(FilePath, project);
        Assert.Equal(project.Cabinet.Interior, ProjectStore.Load(FilePath).Cabinet.Interior);
    }

    [Fact]
    public void Changes_of_single_parts_are_identical()
    {
        var document = Simple();
        var ids = document.Parts.Select(p => p.Id).ToList();
        ICabinetCommand[] commands =
        [
            new SetPartName(ids[0], "Страница \"A\""),
            new SetPartMaterial(ids[1], new Material("Oak", 18m, HasGrain: true)),
            new SetPartGrain(ids[1], GrainDirection.AlongWidth),
            new SetPartGrain(ids[2], GrainDirection.None),
            new SetPartBand(ids[3], PartEdge.Start, new BandChoice(new EdgeBand("2 mm", 2m))),
            new SetPartBand(ids[3], PartEdge.End, new BandChoice(new EdgeBand("0.4 mm", 0.4m))),
            new SetPartBand(ids[3], PartEdge.Front, new BandChoice(null)),
            new SetPartBand(ids[4], PartEdge.Back, new BandChoice(new EdgeBand("3 mm", 3m))),
            new SetOperation(ids[0], new Hole(OperationId.New(), PartFace.High, new(100.25m), new(37m, true), 5m, 12.5m)),
            new SetOperation(ids[0], new Hole(OperationId.New(), PartFace.Low, new(50m, true), new(37m), 8m, null)),
            new SetOperation(ids[0], new Hole(OperationId.New(), PartFace.Start, new(50m), new(9m), 8m, 30m)),
            new SetOperation(ids[0], new Hole(OperationId.New(), PartFace.End, new(50m), new(9m), 8m, 30m)),
            new SetOperation(ids[0], new Hole(OperationId.New(), PartFace.Front, new(50m), new(9m), 8m, 30m)),
            new SetOperation(ids[0], new Hole(OperationId.New(), PartFace.Back, new(50m), new(9m), 8m, 30m)),
            new SetOperation(ids[2], new Groove(OperationId.New(), PartFace.High, true, new(10m, true), 4m, 8m, 1m, 2m)),
            new SetOperation(ids[2], new Groove(OperationId.New(), PartFace.Low, false, new(0m), 10m, 7.5m)),
        ];
        Assert.All(commands, c => Assert.Null(document.Execute(c)));
        SaveAndCheckIdentical(document);
        Assert.Equal(document.Parameters.Overrides, ProjectStore.Load(FilePath).Cabinet.Overrides);
    }

    /// <summary>A file of format version 3. It must stay readable forever; never edit it.</summary>
    private const string Version3 = """
        {
          "formatVersion": 3,
          "cabinet": {
            "width": 800, "height": 720, "depth": 560, "interior": {}, "doors": 0,
            "changes": [
              {
                "part": "00000000-0000-0000-0000-000000000001",
                "name": "Window side",
                "material": { "name": "Oak 18", "thickness": 18, "hasGrain": true },
                "grain": "alongWidth",
                "front": {},
                "back": { "band": { "name": "Band 2", "thickness": 2 } }
              }
            ]
          },
          "standards": {
            "board": { "name": "Board 18", "thickness": 18, "hasGrain": true },
            "backPanel": { "name": "Back 3", "thickness": 3, "hasGrain": false },
            "band": { "name": "Band 1", "thickness": 1 },
            "backMargin": 2, "shelfWidthClearance": 2, "shelfDepthReduction": 20, "doorMargin": 2, "doorGap": 3,
            "preMilling": 0, "sizeStep": 0.1, "maxDimension": 5000,
            "materials": [{ "name": "White 18", "thickness": 18, "hasGrain": false }],
            "bands": [{ "name": "Band 0.4", "thickness": 0.4 }]
          },
          "parts": [
            { "role": "leftSide", "index": 0, "id": "00000000-0000-0000-0000-000000000001" },
            { "role": "rightSide", "index": 0, "id": "00000000-0000-0000-0000-000000000002" },
            { "role": "bottom", "index": 0, "id": "00000000-0000-0000-0000-000000000003" },
            { "role": "top", "index": 0, "id": "00000000-0000-0000-0000-000000000004" },
            { "role": "back", "index": 0, "id": "00000000-0000-0000-0000-000000000007" }
          ]
        }
        """;

    [Fact]
    public void Version_3_files_stay_readable()
    {
        WriteRaw(Version3);
        var project = ProjectStore.Load(FilePath);
        var side = project.ToDocument().Parts[0];
        Assert.Equal(("Window side", "Oak 18", GrainDirection.AlongWidth), (side.Name, side.Material.Name, side.Grain));
        Assert.Equal(new EdgeBanding(Back: new EdgeBand("Band 2", 2m)), side.Banding);
        Assert.Equal("White 18", Assert.Single(project.Standards.Materials).Name);
        Assert.Equal("Band 0.4", Assert.Single(project.Standards.Bands).Name);
    }

    [Theory]
    [InlineData("\"part\": \"00000000-0000-0000-0000-000000000001\"", "\"part\": \"00000000-0000-0000-0000-000000000009\"")]
    [InlineData("\"Oak 18\", \"thickness\": 18", "\"Oak 18\", \"thickness\": 16")]
    [InlineData("\"Band 2\", \"thickness\": 2", "\"Band 2\", \"thickness\": 600")]
    [InlineData("\"Band 2\", \"thickness\": 2", "\"Band 2\", \"thickness\": -2")]
    [InlineData("\"Band 0.4\", \"thickness\": 0.4", "\"Band 0.4\", \"thickness\": 0")]
    [InlineData("\"alongWidth\"", "\"around\"")]
    [InlineData("\"name\": \"Window side\"", "\"name\": \"\"")]
    [InlineData("\"name\": \"Window side\"", "\"name\": \" x\"")]
    [InlineData("[{ \"name\": \"White 18\", \"thickness\": 18, \"hasGrain\": false }]", "[null]")]
    [InlineData("[{ \"name\": \"White 18\", \"thickness\": 18, \"hasGrain\": false }]", "null")]
    public void Invalid_changes_are_rejected(string find, string replace)
    {
        Assert.Contains(find, Version3);
        WriteRaw(Version3.Replace(find, replace));
        Assert.Equal(ProjectFileError.Damaged,
            Assert.Throws<ProjectFileException>(() => ProjectStore.Load(FilePath)).Error);
    }

    [Fact]
    public void A_bookcase_is_identical()
    {
        var document = new CabinetDocument(new(1000m, 2000m, 300m, 0), WorkshopStandards.Default);
        var root = document.Parameters.Interior.Id;
        Assert.Null(document.Execute(new SetDividerCount(
            ((Split)document.Parameters.Interior).Children[0].Section.Id, 2)));
        Assert.Null(document.Execute(new SetSectionSize(
            ((Split)document.Parameters.Interior).Children[1].Section.Id, 612.5m)));
        Assert.Null(document.Execute(new SetShelfCount(2, root)));
        Assert.Null(document.Execute(new SetShelfFixed(
            ((Split)document.Parameters.Interior).Separators[1].Id, true)));
        SaveAndCheckIdentical(document);
    }

    [Fact]
    public void A_reopened_project_is_identical() => SaveAndCheckIdentical(Unusual());

    [Fact]
    public void A_project_without_shelves_and_doors_is_identical() =>
        SaveAndCheckIdentical(new(new(800m, 720m, 560m, 0) { Interior = SectionTree.WithShelves(0) }, WorkshopStandards.Default));

    [Fact]
    public void Ids_continue_after_opening()
    {
        ProjectStore.Save(FilePath, Project.From(Unusual()));
        var opened = ProjectStore.Load(FilePath).ToDocument();
        var before = opened.Parts.ToDictionary(p => p.Slot, p => p.Id);
        Assert.Null(opened.Execute(new SetWidth(900m)));
        Assert.Equal(before, opened.Parts.ToDictionary(p => p.Slot, p => p.Id));
        Assert.True(opened.CanUndo);
    }

    [Fact]
    public void An_opened_project_has_no_history()
    {
        ProjectStore.Save(FilePath, Project.From(Simple()));
        Assert.False(ProjectStore.Load(FilePath).ToDocument().CanUndo);
    }

    [Fact]
    public void The_result_does_not_depend_on_the_language_of_windows()
    {
        var old = Thread.CurrentThread.CurrentCulture;
        try
        {
            Thread.CurrentThread.CurrentCulture = new("bg-BG");
            SaveAndCheckIdentical(Unusual());
            ProjectStore.Save(FilePath, Project.From(Unusual()));
            Thread.CurrentThread.CurrentCulture = new("en-US");
            Assert.Equal(801.5m, ProjectStore.Load(FilePath).Cabinet.Width);
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = old;
        }
    }

    [Fact]
    public void Saving_replaces_the_old_file_and_leaves_nothing_else()
    {
        ProjectStore.Save(FilePath, Project.From(Simple()));
        ProjectStore.Save(FilePath, Project.From(Unusual()));
        Assert.Equal(801.5m, ProjectStore.Load(FilePath).Cabinet.Width);
        Assert.Equal([FilePath], Directory.GetFiles(_folder.Path));
    }

    [Fact]
    public void A_failed_save_leaves_the_old_file_and_no_temporary_file()
    {
        ProjectStore.Save(FilePath, Project.From(Simple()));
        using (new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.Read))
            Assert.ThrowsAny<Exception>(() => ProjectStore.Save(FilePath, Project.From(Unusual())));
        Assert.Equal(800m, ProjectStore.Load(FilePath).Cabinet.Width);
        Assert.Equal([FilePath], Directory.GetFiles(_folder.Path));
    }

    [Fact]
    public void A_read_only_file_is_not_replaced()
    {
        ProjectStore.Save(FilePath, Project.From(Simple()));
        File.SetAttributes(FilePath, FileAttributes.ReadOnly);
        try
        {
            Assert.Throws<UnauthorizedAccessException>(() => ProjectStore.Save(FilePath, Project.From(Unusual())));
            Assert.Equal(800m, ProjectStore.Load(FilePath).Cabinet.Width);
        }
        finally
        {
            File.SetAttributes(FilePath, FileAttributes.Normal);
        }
    }

    [Fact]
    public void Any_changed_byte_gives_the_same_project_or_an_error()
    {
        var document = Simple();
        ProjectStore.Save(FilePath, Project.From(document));
        var original = File.ReadAllBytes(FilePath);
        var rejected = 0;
        for (var i = 0; i < original.Length; i++)
        {
            var bytes = (byte[])original.Clone();
            bytes[i] ^= 0x04;
            File.WriteAllBytes(FilePath, bytes);
            try
            {
                Assert.Equal(document.Parts, ProjectStore.Load(FilePath).ToDocument().Parts);
            }
            catch (ProjectFileException)
            {
                rejected++;
            }
        }

        Assert.True(rejected > original.Length / 2);
    }

    [Fact]
    public void Any_truncated_file_is_reported_as_damaged()
    {
        ProjectStore.Save(FilePath, Project.From(Simple()));
        var original = File.ReadAllBytes(FilePath);
        for (var length = 0; length < original.Length; length += 7)
        {
            File.WriteAllBytes(FilePath, original[..length]);
            Assert.Equal(ProjectFileError.Damaged,
                Assert.Throws<ProjectFileException>(() => ProjectStore.Load(FilePath)).Error);
        }
    }

    [Fact]
    public void A_missing_file_is_an_access_error() =>
        Assert.ThrowsAny<IOException>(() => ProjectStore.Load(_folder.File("missing.furn")));

    /// <summary>A file of format version 1. It must stay readable forever; never edit it.</summary>
    private const string Version1 = """
        {
          "formatVersion": 1,
          "cabinet": { "width": 800, "height": 720, "depth": 560, "shelves": 1, "doors": 1 },
          "standards": {
            "board": { "name": "Board 18", "thickness": 18, "hasGrain": true },
            "backPanel": { "name": "Back 3", "thickness": 3, "hasGrain": false },
            "band": { "name": "Band 1", "thickness": 1 },
            "backMargin": 2, "shelfWidthClearance": 2, "shelfDepthReduction": 20, "doorMargin": 2, "doorGap": 3,
            "preMilling": 0, "sizeStep": 0.1, "maxDimension": 5000
          },
          "parts": [
            { "role": "leftSide", "index": 0, "id": "00000000-0000-0000-0000-000000000001" },
            { "role": "rightSide", "index": 0, "id": "00000000-0000-0000-0000-000000000002" },
            { "role": "bottom", "index": 0, "id": "00000000-0000-0000-0000-000000000003" },
            { "role": "top", "index": 0, "id": "00000000-0000-0000-0000-000000000004" },
            { "role": "shelf", "index": 0, "id": "00000000-0000-0000-0000-000000000005" },
            { "role": "door", "index": 0, "id": "00000000-0000-0000-0000-000000000006" },
            { "role": "back", "index": 0, "id": "00000000-0000-0000-0000-000000000007" }
          ]
        }
        """;

    private void WriteRaw(string json)
    {
        var bytes = Encoding.UTF8.GetBytes(json);
        using var zip = new ZipArchive(File.Create(FilePath), ZipArchiveMode.Create);
        using (var s = zip.CreateEntry("project.json").Open()) s.Write(bytes);
        using (var s = zip.CreateEntry("project.sha256").Open()) s.Write(SHA256.HashData(bytes));
    }

    [Fact]
    public void Version_1_files_stay_readable()
    {
        WriteRaw(Version1);
        var project = ProjectStore.Load(FilePath);
        Assert.Equal((800m, 720m, 560m, 1),
            (project.Cabinet.Width, project.Cabinet.Height, project.Cabinet.Depth, project.Cabinet.DoorCount));
        Assert.Equal(WorkshopStandards.Default, project.Standards);
        var shelf = Assert.Single(project.ToDocument().Parts, p => p.Kind == PartKind.Shelf);
        Assert.Equal(new PartId(new Guid("00000000-0000-0000-0000-000000000005")), shelf.Id);
        Assert.Equal(new Point3(19m, 20m, 351m), shelf.Bounds.Min); // the same place as in version 1
    }

    [Fact]
    public void Shelves_of_version_1_keep_their_order()
    {
        string Shelf(int index, int id) =>
            $"{{ \"role\": \"shelf\", \"index\": {index}, \"id\": \"00000000-0000-0000-0000-00000000000{id}\" }}";
        WriteRaw(Version1.Replace("\"shelves\": 1", "\"shelves\": 3")
            .Replace(Shelf(0, 5), $"{Shelf(1, 9)}, {Shelf(0, 5)}, {Shelf(2, 8)}"));
        var shelves = ProjectStore.Load(FilePath).ToDocument().Parts
            .Where(p => p.Kind == PartKind.Shelf).OrderBy(p => p.Bounds.Min.Z);
        Assert.Equal(["05", "09", "08"], shelves.Select(p => p.Id.Value.ToString()[^2..]));
    }

    /// <summary>A file of format version 2. It must stay readable forever; never edit it.</summary>
    private const string Version2 = """
        {
          "formatVersion": 2,
          "cabinet": {
            "width": 1000, "height": 2000, "depth": 300, "doors": 0,
            "interior": {
              "direction": "columns",
              "children": [
                {},
                {
                  "direction": "rows",
                  "children": [{ "size": 400 }, {}],
                  "separators": [{ "id": "00000000-0000-0000-0000-000000000009", "fixed": true }]
                }
              ],
              "separators": [{ "id": "00000000-0000-0000-0000-000000000008", "fixed": false }]
            }
          },
          "standards": {
            "board": { "name": "Board 18", "thickness": 18, "hasGrain": true },
            "backPanel": { "name": "Back 3", "thickness": 3, "hasGrain": false },
            "band": { "name": "Band 1", "thickness": 1 },
            "backMargin": 2, "shelfWidthClearance": 2, "shelfDepthReduction": 20, "doorMargin": 2, "doorGap": 3,
            "preMilling": 0, "sizeStep": 0.1, "maxDimension": 5000
          },
          "parts": [
            { "role": "leftSide", "index": 0, "id": "00000000-0000-0000-0000-000000000001" },
            { "role": "rightSide", "index": 0, "id": "00000000-0000-0000-0000-000000000002" },
            { "role": "bottom", "index": 0, "id": "00000000-0000-0000-0000-000000000003" },
            { "role": "top", "index": 0, "id": "00000000-0000-0000-0000-000000000004" },
            { "role": "back", "index": 0, "id": "00000000-0000-0000-0000-000000000007" }
          ]
        }
        """;

    [Fact]
    public void Version_2_files_stay_readable()
    {
        WriteRaw(Version2);
        var parts = ProjectStore.Load(FilePath).ToDocument().Parts;
        var divider = Assert.Single(parts, p => p.Kind == PartKind.Divider);
        var shelf = Assert.Single(parts, p => p.Kind == PartKind.Shelf);
        Assert.Equal(new Guid("00000000-0000-0000-0000-000000000008"), divider.Id.Value);
        Assert.Equal(new Guid("00000000-0000-0000-0000-000000000009"), shelf.Id.Value);
        Assert.Equal(new PanelSize(473m, 300m), shelf.Size); // (964 - 18) / 2, fixed
        Assert.Equal(new Point3(509m, 0m, 418m), shelf.Bounds.Min);
    }

    [Theory]
    [InlineData("\"size\": 400", "\"size\": 4000")]
    [InlineData("\"size\": 400", "\"size\": -1")]
    [InlineData("[{ \"size\": 400 }, {}]", "[{ \"size\": 400 }]")]
    [InlineData("[{ \"size\": 400 }, {}]", "[{ \"size\": 400 }, null]")]
    [InlineData("[{ \"size\": 400 }, {}]", "[{ \"size\": 400 }, { \"size\": 1546 }]")]
    [InlineData("[{ \"size\": 400 }, {}]", "[{}, {}, {}]")]
    [InlineData("\"direction\": \"rows\",", "")]
    [InlineData("\"rows\"", "\"circles\"")]
    [InlineData("000000000009", "000000000008")]
    [InlineData("000000000009", "000000000001")]
    [InlineData("000000000009", "000000000000")]
    [InlineData("\"interior\": {", "\"interior\": { \"size\": 5,")]
    [InlineData("\"role\": \"back\"", "\"role\": \"shelf\"")]
    [InlineData("\"doors\": 0", "\"doors\": 1")]
    public void Invalid_sections_are_rejected(string find, string replace)
    {
        Assert.Contains(find, Version2);
        WriteRaw(Version2.Replace(find, replace));
        Assert.Equal(ProjectFileError.Damaged,
            Assert.Throws<ProjectFileException>(() => ProjectStore.Load(FilePath)).Error);
    }

    [Fact]
    public void Extremely_deep_sections_are_rejected()
    {
        var deep = "{}";
        for (var i = 0; i < 5000; i++)
            deep = "{\"direction\":\"rows\",\"children\":[{}," + deep + "],\"separators\":[]}";
        WriteRaw(Version2.Replace("[{ \"size\": 400 }, {}]", "[{ \"size\": 400 }, " + deep + "]"));
        Assert.Equal(ProjectFileError.Damaged,
            Assert.Throws<ProjectFileException>(() => ProjectStore.Load(FilePath)).Error);
    }

    [Fact]
    public void The_deepest_allowed_structure_can_be_saved()
    {
        var document = new CabinetDocument(
            new(5000m, 5000m, 300m, 0) { Interior = SectionTree.WithShelves(0) }, WorkshopStandards.Default);
        var target = document.Parameters.Interior.Id;
        for (var i = 0; i < SectionTree.MaxDepth; i++)
        {
            ICabinetCommand command = i % 2 == 0 ? new SetShelfCount(1, target) : new SetDividerCount(target, 1);
            Assert.Null(document.Execute(command));
            target = ((Split)SectionTree.Find(document.Parameters.Interior, target)!).Children[0].Section.Id;
        }

        SaveAndCheckIdentical(document);
    }

    [Theory]
    [InlineData("\"formatVersion\": 1", "\"formatVersion\": 16", ProjectFileError.NewerVersion)]
    [InlineData("\"formatVersion\": 1", "\"formatVersion\": 0", ProjectFileError.Damaged)]
    [InlineData("\"width\": 800", "\"width\": 10", ProjectFileError.Damaged)]
    [InlineData("\"width\": 800", "\"width\": 1e28", ProjectFileError.Damaged)]
    [InlineData("\"width\": 800,", "", ProjectFileError.Damaged)]
    [InlineData("\"shelves\": 1", "\"shelves\": 2", ProjectFileError.Damaged)]
    [InlineData("\"doors\": 1", "\"doors\": 0", ProjectFileError.Damaged)] // an ID without a part
    [InlineData("\"shelves\": 1", "\"shelves\": 2147483647", ProjectFileError.Damaged)]
    [InlineData("\"shelves\": 1", "\"shelves\": -1", ProjectFileError.Damaged)]
    [InlineData("\"sizeStep\": 0.1", "\"sizeStep\": 0", ProjectFileError.Damaged)]
    [InlineData("\"doorGap\": 3", "\"doorGap\": -3", ProjectFileError.Damaged)]
    [InlineData("\"doorGap\": 3", "\"doorGap\": null", ProjectFileError.Damaged)]
    [InlineData("\"name\": \"Back 3\"", "\"name\": null", ProjectFileError.Damaged)]
    [InlineData("\"role\": \"door\"", "\"role\": \"window\"", ProjectFileError.Damaged)]
    [InlineData("\"role\": \"door\"", "\"role\": \"shelf\"", ProjectFileError.Damaged)]
    [InlineData("\"role\": \"door\", \"index\": 0", "\"role\": \"door\", \"index\": 1", ProjectFileError.Damaged)]
    [InlineData("000000000007", "000000000006", ProjectFileError.Damaged)]
    [InlineData("000000000007", "000000000000", ProjectFileError.Damaged)]
    [InlineData("{", "[", ProjectFileError.Damaged)]
    public void Invalid_content_is_rejected(string find, string replace, ProjectFileError expected)
    {
        Assert.Contains(find, Version1);
        WriteRaw(Version1.Replace(find, replace));
        Assert.Equal(expected, Assert.Throws<ProjectFileException>(() => ProjectStore.Load(FilePath)).Error);
    }
}
