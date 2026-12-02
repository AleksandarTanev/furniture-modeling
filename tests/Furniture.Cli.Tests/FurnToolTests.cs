using System.Text.Json.Nodes;
using Furniture.Core.Cabinets;
using Furniture.Core.Fittings;
using Furniture.Core.Joints;
using Furniture.Core.Parts;
using Furniture.Storage;
using Xunit;

namespace Furniture.Cli.Tests;

public sealed class FurnToolTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("furniture-test-").FullName;
    private readonly MemoryLibraryStore _library = new();
    private readonly ProjectLocks _locks;

    public FurnToolTests() => _locks = new ProjectLocks(Path.Combine(_folder, "locks"));

    private string FilePath => Path.Combine(_folder, "a.furn");

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private (int Code, string Text) Run(string input, params string[] args)
    {
        var output = new StringWriter();
        var code = new FurnTool(output, new StringReader(input), _library, _locks).Run(args);
        return (code, output.ToString());
    }

    private JsonNode Ok(string input, params string[] args)
    {
        var (code, text) = Run(input, args);
        Assert.True(code == 0, text);
        var json = JsonNode.Parse(text)!;
        Assert.True((bool)json["ok"]!);
        return json;
    }

    private JsonNode Fails(string input, params string[] args)
    {
        var (code, text) = Run(input, args);
        var json = JsonNode.Parse(text)!;
        Assert.Equal(1, code);
        Assert.False((bool)json["ok"]!);
        return json["error"]!;
    }

    private JsonNode Apply(string commands) => Ok(commands, "apply", FilePath, "-")["project"]!;

    private void New() => Ok("", "new", FilePath);

    private JsonNode Show() => Ok("", "show", FilePath)["project"]!;

    private static string[] Rows(JsonNode project) => project["partList"]!.AsArray().Select(r =>
        $"{r!["part"]} {r["quantity"]}x {r["finished"]!["length"]}x{r["finished"]!["width"]} cut {r["cut"]!["length"]}x{r["cut"]!["width"]}").ToArray();

    private static JsonNode Part(JsonNode project, string reference) =>
        project["parts"]!.AsArray().Single(p => (string)p!["ref"]! == reference)!;

    private const string Bookcase = """
        [
          {"do": "setDoors", "value": 0},
          {"do": "setWidth", "value": 1000}, {"do": "setHeight", "value": 2000}, {"do": "setDepth", "value": 300},
          {"do": "setShelves", "section": "inside", "value": 0},
          {"do": "setDividers", "section": "inside", "value": 1},
          {"do": "setShelves", "section": "inside/1", "value": 4},
          {"do": "setShelves", "section": "inside/2", "value": 2},
          {"do": "setSectionSize", "section": "inside/2/1", "value": 400}
        ]
        """;

    [Fact]
    public void A_new_project_is_the_cabinet_of_section_5_3()
    {
        New();
        Assert.Equal(
            [
                "Side 2x 720x560 cut 720x559", "Top / bottom 2x 764x560 cut 764x559", "Shelf 1x 762x540 cut 762x539",
                "Door 2x 716x396.5 cut 714x394.5", "Back 1x 796x716 cut 796x716",
            ], Rows(Show()));
    }

    [Fact]
    public void The_bookcase_of_step_1_4_matches_the_hand_calculation()
    {
        New();
        var project = Apply(Bookcase);
        Assert.Contains("Shelf 6x 471x280 cut 471x279", Rows(project));
        Assert.Contains("Divider 1x 1964x300 cut 1964x299", Rows(project));
        Assert.Equal(418m, (decimal)Part(project, "shelf:5")["from"]!["z"]!);
        Assert.Equal(1200m, (decimal)Part(project, "shelf:6")["from"]!["z"]!);
        Assert.Equal(Rows(project), Rows(Show()));
        Assert.Equal(Show().ToJsonString(), project.ToJsonString());
    }

    [Fact]
    public void Try_shows_the_result_and_saves_nothing()
    {
        New();
        var before = File.ReadAllBytes(FilePath);
        var result = Ok(Bookcase, "apply", FilePath, "-", "--try");
        Assert.False((bool)result["saved"]!);
        Assert.Contains("Shelf 6x 471x280 cut 471x279", Rows(result["project"]!));
        Assert.Equal(before, File.ReadAllBytes(FilePath));
    }

    [Fact]
    public void Commands_can_be_read_from_a_file_and_from_an_object()
    {
        New();
        var commands = Path.Combine(_folder, "c.json");
        File.WriteAllText(commands, """{"commands": [{"do": "setWidth", "value": 900.5}]}""");
        var result = Ok("", "apply", FilePath, commands);
        Assert.Equal((1, true), ((int)result["commands"]!, (bool)result["saved"]!));
        Assert.Equal(900.5m, (decimal)Show()["cabinet"]!["width"]!);
    }

    [Fact]
    public void An_error_changes_nothing_and_names_the_command()
    {
        New();
        var before = File.ReadAllBytes(FilePath);
        var error = Fails("""[{"do": "setWidth", "value": 900}, {"do": "setHeight", "value": 5}]""", "apply", FilePath, "-");
        Assert.Equal(("heightTooSmall", 2), ((string)error["code"]!, (int)error["command"]!));
        Assert.Equal(before, File.ReadAllBytes(FilePath));
    }

    [Fact]
    public void Commands_without_effect_are_not_saved()
    {
        New();
        var before = File.ReadAllBytes(FilePath);
        Assert.False((bool)Ok("[]", "apply", FilePath, "-")["saved"]!);
        Assert.False((bool)Ok("""[{"do": "setWidth", "value": 800}]""", "apply", FilePath, "-")["saved"]!);
        Assert.Equal(before, File.ReadAllBytes(FilePath));
    }

    [Theory]
    [InlineData("""{"do": "setWidth", "value": 900}""", "badInput")]
    [InlineData("""x""", "badInput")]
    [InlineData("""[1]""", "badInput")]
    [InlineData("""[{"do": "setWidth", "do": "setWidth", "value": 900}]""", "badInput")]
    [InlineData("""[{}]""", "missingField")]
    [InlineData("""[{"do": "paint"}]""", "unknownCommand")]
    [InlineData("""[{"do": "setWidth"}]""", "missingField")]
    [InlineData("""[{"do": "setWidth", "value": "900"}]""", "badValue")]
    [InlineData("""[{"do": "setWidth", "value": 1e300}]""", "badValue")]
    [InlineData("""[{"do": "setWidth", "value": null}]""", "badValue")]
    [InlineData("""[{"do": "setWidth", "value": 900, "unit": "cm"}]""", "unknownField")]
    [InlineData("""[{"do": "setWidth", "value": 900.55}]""", "tooPrecise")]
    [InlineData("""[{"do": "setDoors", "value": 1.5}]""", "badValue")]
    [InlineData("""[{"do": "setDoors", "value": -1}]""", "invalidCount")]
    [InlineData("""[{"do": "setShelves", "value": 1}]""", "missingField")]
    [InlineData("""[{"do": "setShelves", "section": "inside/3", "value": 1}]""", "sectionNotFound")]
    [InlineData("""[{"do": "setShelves", "section": "outside", "value": 1}]""", "sectionNotFound")]
    [InlineData("""[{"do": "setShelves", "section": "inside/0", "value": 1}]""", "sectionNotFound")]
    [InlineData("""[{"do": "setShelves", "section": "inside", "value": 2147483647}]""", "tooManyShelves")]
    [InlineData("""[{"do": "setDividers", "section": "inside", "value": 1}]""", "alreadyDivided")]
    [InlineData("""[{"do": "setSectionSize", "section": "inside", "value": 100}]""", "sectionNotFound")]
    [InlineData("""[{"do": "setShelfFixed", "part": "door:1", "value": true}]""", "badValue")]
    [InlineData("""[{"do": "setShelfFixed", "part": "shelf:1", "value": 1}]""", "badValue")]
    [InlineData("""[{"do": "removeBoard", "part": "leftSide"}]""", "badValue")]
    [InlineData("""[{"do": "removeBoard", "part": "shelf:2"}]""", "partNotFound")]
    [InlineData("""[{"do": "setPartMaterial", "part": "leftSide", "value": "Gold"}]""", "materialNotFound")]
    [InlineData("""[{"do": "setPartMaterial", "part": "leftSide", "value": "White 3"}]""", "materialThickness")]
    [InlineData("""[{"do": "setPartGrain", "part": "leftSide", "value": "up"}]""", "badValue")]
    [InlineData("""[{"do": "setPartBand", "part": "leftSide", "side": "left", "value": "Band 2"}]""", "badValue")]
    [InlineData("""[{"do": "setPartBand", "part": "leftSide", "side": "front", "value": "Gold"}]""", "bandNotFound")]
    [InlineData("""[{"do": "addHole", "part": "leftSide", "face": "inner", "at": [], "diameter": 5, "depth": 12}]""", "badValue")]
    [InlineData("""[{"do": "addHole", "part": "leftSide", "face": "right", "at": [], "diameter": 5, "depth": 12}]""", "badValue")]
    [InlineData("""[{"do": "addHole", "part": "leftSide", "face": "right", "at": [{"from": "front", "distance": 37}], "diameter": 5, "depth": 12}]""", "badValue")]
    [InlineData("""[{"do": "addHole", "part": "leftSide", "face": "right", "at": [{"from": "front", "distance": 37}, {"from": "back", "distance": 1}], "diameter": 5, "depth": 12}]""", "badValue")]
    [InlineData("""[{"do": "addHole", "part": "leftSide", "face": "right", "at": [{"from": "front", "distance": 37}, {"from": "left", "distance": 1}], "diameter": 5, "depth": 12}]""", "badValue")]
    [InlineData("""[{"do": "addHole", "part": "leftSide", "face": "right", "at": [{"from": "front", "distance": 37, "x": 1}, {"from": "top", "distance": 9}], "diameter": 5, "depth": 12}]""", "badValue")]
    [InlineData("""[{"do": "addHole", "part": "leftSide", "face": "right", "at": [{"from": "front", "distance": 37}, {"from": "top", "distance": 100}], "diameter": 5, "depth": "deep"}]""", "badValue")]
    [InlineData("""[{"do": "addHole", "part": "leftSide", "face": "right", "at": [{"from": "front", "distance": 37}, {"from": "top", "distance": 100}], "diameter": 5, "depth": 19}]""", "operationDoesNotFit")]
    [InlineData("""[{"do": "addHole", "part": "leftSide", "face": "right", "at": [{"from": "front", "distance": 37}, {"from": "top", "distance": 100}], "diameter": 0, "depth": 12}]""", "operationInvalid")]
    [InlineData("""[{"do": "addGroove", "part": "leftSide", "face": "front", "from": "left", "distance": 1, "width": 4, "depth": 8}]""", "operationInvalid")]
    [InlineData("""[{"do": "addGroove", "part": "leftSide", "face": "right", "from": "back", "distance": 10, "width": 4, "depth": 8, "stops": [{"from": "front", "distance": 5}]}]""", "badValue")]
    [InlineData("""[{"do": "removeOperation", "part": "leftSide", "operation": "x"}]""", "operationNotFound")]
    [InlineData("""[{"do": "setBack", "value": "glued"}]""", "badValue")]
    [InlineData("""[{"do": "setPins", "value": "Row"}]""", "badValue")]
    [InlineData("""[{"do": "setBase", "value": 1}]""", "badValue")]
    [InlineData("""[{"do": "setStandard", "name": "pinExtra", "value": 1.5}]""", "standardInvalid")]
    [InlineData("""[{"do": "setBack", "value": "groove"}, {"do": "setStandard", "name": "backGrooveWidth", "value": 2}]""", "backDoesNotFit")]
    [InlineData("""[{"do": "setPins", "value": "around"}, {"do": "setStandard", "name": "pinDepth", "value": 20}]""", "pinsDoNotFit")]
    [InlineData("""[{"do": "setBase", "value": "sidesToFloor"}, {"do": "setStandard", "name": "plinthGap", "value": 100}]""", "plinthDoesNotFit")]
    [InlineData("""[{"do": "setJoint", "for": "door", "value": "dowel"}]""", "badValue")]
    [InlineData("""[{"do": "setJoint", "for": "shelf", "value": "glue"}]""", "badValue")]
    [InlineData("""[{"do": "setJoint", "for": "topBottom", "value": "dowel"}, {"do": "setStandard", "name": "dowelFaceDepth", "value": 18.5}]""", "jointDoesNotFit")]
    [InlineData("""[{"do": "setStandard", "name": "camDepth", "value": 0}]""", "standardInvalid")]
    [InlineData("""[{"do": "setStandard", "name": "gap", "value": 1}]""", "badValue")]
    [InlineData("""[{"do": "setStandard", "name": "doorGap", "value": -1}]""", "standardInvalid")]
    public void Wrong_commands_are_explained_and_change_nothing(string commands, string code)
    {
        New();
        var before = File.ReadAllBytes(FilePath);
        var error = Fails(commands, "apply", FilePath, "-");
        Assert.Equal(code, (string)error["code"]!);
        Assert.NotEqual("", (string)error["message"]!);
        Assert.Equal(before, File.ReadAllBytes(FilePath));
    }

    [Fact]
    public void Every_command_works()
    {
        New();
        var project = Apply("""
            [
              {"do": "setWidth", "value": 900}, {"do": "setHeight", "value": 800}, {"do": "setDepth", "value": 500},
              {"do": "setDoors", "value": 3},
              {"do": "setShelves", "section": "inside", "value": 2},
              {"do": "setDividers", "section": "inside/3", "value": 1},
              {"do": "setSectionSize", "section": "inside/1", "value": 200},
              {"do": "setShelfFixed", "part": "shelf:1", "value": true},
              {"do": "setPartName", "part": "leftSide", "value": "Window side"},
              {"do": "setPartMaterial", "part": "leftSide", "value": "Oak 18"},
              {"do": "setPartGrain", "part": "leftSide", "value": "alongWidth"},
              {"do": "setPartBand", "part": "leftSide", "side": "back", "value": "Band 2"},
              {"do": "setPartBand", "part": "leftSide", "side": "front", "value": "none"},
              {"do": "setPartMaterial", "part": "door:2", "value": "White 18", "thickness": 18},
              {"do": "setPartName", "part": "door:1", "value": "x"}, {"do": "resetPart", "part": "door:1"},
              {"do": "setBand", "value": "Band 0.4"}, {"do": "setBackPanel", "value": "White 3"},
              {"do": "setStandard", "name": "doorGap", "value": 4}, {"do": "setStandard", "name": "doorMargin", "value": 1},
              {"do": "setStandard", "name": "shelfWidthClearance", "value": 3},
              {"do": "setStandard", "name": "shelfDepthReduction", "value": 30},
              {"do": "setStandard", "name": "backMargin", "value": 5}, {"do": "setStandard", "name": "preMilling", "value": 0.2}
            ]
            """);
        var side = Part(project, "leftSide");
        Assert.Equal(("Window side", "Oak 18", "alongWidth"),
            ((string)side["name"]!, (string)side["material"]!["name"]!, (string)side["grain"]!));
        Assert.Equal(("Band 2", null), ((string?)side["bands"]!["back"], (string?)side["bands"]!["front"]));
        Assert.Equal((500m, 498.2m), ((decimal)side["finished"]!["width"]!, (decimal)side["cut"]!["width"]!)); // 500 - 2 + 0.2
        Assert.Equal(864m, (decimal)Part(project, "shelf:1")["finished"]!["length"]!); // fixed: 900 - 36
        Assert.Equal("White 18", (string)Part(project, "door:2")["material"]!["name"]!);
        Assert.Null((string?)Part(project, "door:1")["name"]);
        Assert.Equal(296.6m, (decimal)Part(project, "door:1")["finished"]!["width"]!); // (900 - 2 - 8) / 3 = 296.66
        Assert.Equal((890m, 790m), ((decimal)Part(project, "back")["finished"]!["length"]!, (decimal)Part(project, "back")["finished"]!["width"]!));
        Assert.Equal(200m, (decimal)project["inside"]!["children"]![0]!["height"]!);
        Assert.True((bool)project["inside"]!["boards"]![1]!["fixedBecauseADividerTouchesIt"]!);
        Assert.Equal(Show().ToJsonString(), project.ToJsonString());

        Assert.DoesNotContain("shelf:2", Apply("""[{"do": "removeBoard", "part": "shelf:2"}]""")["parts"]!.AsArray()
            .Select(p => (string)p!["ref"]!));
        Assert.Contains("Top / bottom 2x 894x500", string.Join(";", Rows(Apply(
            """[{"do": "setShelves", "section": "inside", "value": 0}, {"do": "setDividers", "section": "inside", "value": 0}, {"do": "resetPart", "part": "leftSide"}, {"do": "setPartMaterial", "part": "door:2", "value": null}, {"do": "setBoard", "value": "White 3"}]"""))));
    }

    [Fact]
    public void Ids_work_like_refs_and_stay()
    {
        New();
        var before = Show();
        var (section, shelf) = ((string)before["inside"]!["children"]![1]!["id"]!, (string)Part(before, "shelf:1")["id"]!);
        var after = Apply($$"""[{"do": "setDividers", "section": "{{section}}", "value": 1}, {"do": "setPartName", "part": "{{shelf}}", "value": "Middle"}]""");
        Assert.Equal("columns", (string)after["inside"]!["children"]![1]!["kind"]!);
        Assert.Equal((section, "Middle"), ((string)after["inside"]!["children"]![1]!["id"]!, (string)Part(after, "shelf:1")["name"]!));
        Assert.Equal(shelf, (string)Part(Show(), "shelf:1")["id"]!);
    }

    [Fact]
    public void A_null_value_returns_to_the_default()
    {
        New();
        var before = Show().ToJsonString();
        Apply("""[{"do": "setPartName", "part": "top", "value": "x"}, {"do": "setPartMaterial", "part": "top", "value": "Oak 18"}, {"do": "setPartGrain", "part": "top", "value": "any"}, {"do": "setPartBand", "part": "top", "side": "back", "value": "Band 2"}, {"do": "setSectionSize", "section": "inside/1", "value": 100}]""");
        var after = Apply("""[{"do": "setPartName", "part": "top", "value": null}, {"do": "setPartMaterial", "part": "top", "value": null}, {"do": "setPartGrain", "part": "top", "value": null}, {"do": "setPartBand", "part": "top", "side": "back", "value": null}, {"do": "setSectionSize", "section": "inside/1", "value": null}]""");
        Assert.Equal(before, after.ToJsonString());
    }

    [Fact]
    public void Materials_of_the_library_can_be_used()
    {
        New();
        _library.Save(WorkshopStandards.Default with { Materials = new([new Material("Egger", 18m, true), new Material("Egger", 25m, true)]) }, 0);
        Assert.Contains(Show()["materials"]!.AsArray(), m => (string)m!["name"]! == "Egger");
        Assert.Equal("badValue", (string)Fails("""[{"do": "setBoard", "value": "Egger"}]""", "apply", FilePath, "-")["code"]!);
        Assert.Equal(25m, (decimal)Apply("""[{"do": "setBoard", "value": "Egger", "thickness": 25}]""")["standards"]!["board"]!["thickness"]!);
    }

    [Fact]
    public void New_projects_use_the_library()
    {
        _library.Save(WorkshopStandards.Default with { DoorGap = 9m }, 0);
        New();
        Assert.Equal(9m, (decimal)Show()["standards"]!["doorGap"]!);
    }

    [Fact]
    public void New_never_replaces_a_file()
    {
        File.WriteAllText(FilePath, "mine");
        Assert.Equal("fileExists", (string)Fails("", "new", FilePath)["code"]!);
        Assert.Equal("mine", File.ReadAllText(FilePath));
        Assert.Equal("badName", (string)Fails("", "new", Path.Combine(_folder, "a.txt"))["code"]!);
    }

    [Fact]
    public void A_project_that_is_open_elsewhere_is_not_changed_but_can_be_shown()
    {
        New();
        var before = File.ReadAllBytes(FilePath);
        using (_locks.TryLock(FilePath))
        {
            Assert.Equal("projectOpen", (string)Fails(Bookcase, "apply", FilePath, "-")["code"]!);
            Assert.Equal("projectOpen", (string)Fails(Bookcase, "apply", FilePath, "-", "--try")["code"]!);
            Assert.Equal("projectOpen", (string)Fails("", "new", FilePath)["code"]!);
            Show();
        }

        Assert.Equal(before, File.ReadAllBytes(FilePath));
        Apply(Bookcase);
    }

    [Fact]
    public void A_board_can_be_named_by_its_section_in_the_list_that_creates_it()
    {
        New();
        var project = Apply("""
            [
              {"do": "setShelves", "section": "inside", "value": 1},
              {"do": "setDividers", "section": "inside/1", "value": 2},
              {"do": "setShelves", "section": "inside/1/1", "value": 3},
              {"do": "setShelves", "section": "inside/1/3", "value": 1},
              {"do": "setShelfFixed", "part": "inside/1/3#1", "value": true},
              {"do": "setPartName", "part": "inside/1#2", "value": "Right divider"}
            ]
            """);
        var board = project["inside"]!["children"]![0]!["children"]![2]!["boards"]![0]!;
        Assert.Equal(("inside/1/3#1", true), ((string)board["path"]!, (bool)board["fixed"]!));
        Assert.Equal("Right divider", (string)Part(project, "divider:2")["name"]!);
    }

    [Theory]
    [InlineData("inside#0")]
    [InlineData("inside#2")]
    [InlineData("inside#x")]
    [InlineData("inside/1#1")]
    [InlineData("inside/9#1")]
    [InlineData("inside#1#1")]
    public void A_board_that_does_not_exist_is_explained(string part)
    {
        New();
        Assert.Equal("partNotFound", (string)Fails(
            $$"""[{"do": "removeBoard", "part": "{{part}}"}]""", "apply", FilePath, "-")["code"]!);
    }

    [Fact]
    public void Holes_and_grooves_can_be_added_shown_and_removed()
    {
        New();
        var project = Apply("""
            [
              {"do": "addHole", "part": "leftSide", "face": "right", "diameter": 5, "depth": 12,
               "at": [{"from": "front", "distance": 37}, {"from": "bottom", "distance": 100}]},
              {"do": "addHole", "part": "leftSide", "face": "top", "diameter": 8, "depth": "through",
               "at": [{"from": "right", "distance": 9}, {"from": "back", "distance": 50}]},
              {"do": "addGroove", "part": "leftSide", "face": "right", "from": "back", "distance": 10, "width": 4, "depth": 8,
               "stops": [{"from": "bottom", "distance": 20}]},
              {"do": "addGroove", "part": "bottom", "face": "top", "from": "back", "distance": 0, "width": 10, "depth": 8}
            ]
            """);
        var operations = Part(project, "leftSide")["operations"]!.AsArray();
        Assert.Equal((18m, 37m, 100m), Center(operations[0]!));
        Assert.Equal((9m, 510m, 720m), Center(operations[1]!));
        Assert.Equal("through", (string)operations[1]!["depth"]!);
        Assert.Equal(("groove", "back", 10m, "bottom", 20m), ((string)operations[2]!["kind"]!, (string)operations[2]!["from"]!,
            (decimal)operations[2]!["distance"]!, (string)operations[2]!["stops"]![0]!["from"]!, (decimal)operations[2]!["stops"]![0]!["distance"]!));
        Assert.Equal("rebate", (string)Part(project, "bottom")["operations"]![0]!["kind"]!);
        Assert.Equal(Show().ToJsonString(), project.ToJsonString());

        // What "show" prints can be used as a command again.
        var copy = operations[0]!.DeepClone().AsObject();
        foreach (var name in new[] { "id", "kind", "center" }) copy.Remove(name);
        copy["do"] = "addHole";
        copy["part"] = "divider:1";
        project = Apply("""[{"do": "setShelves", "section": "inside", "value": 0}, {"do": "setDividers", "section": "inside", "value": 1}]""");
        project = Apply(new JsonArray(copy).ToJsonString());
        Assert.Equal((409m, 37m, 118m), Center(Part(project, "divider:1")["operations"]![0]!)); // x 391-409, from z 18

        var id = (string)operations[2]!["id"]!;
        project = Apply($$"""[{"do": "removeOperation", "part": "leftSide", "operation": "{{id}}"}]""");
        Assert.Equal(2, Part(project, "leftSide")["operations"]!.AsArray().Count);

        static (decimal, decimal, decimal) Center(JsonNode o) =>
            ((decimal)o["center"]!["x"]!, (decimal)o["center"]!["y"]!, (decimal)o["center"]!["z"]!);
    }

    [Fact]
    public void Joints_can_be_chosen_and_shown()
    {
        New();
        Assert.Empty(Part(Show(), "leftSide")["jointHoles"]!.AsArray());
        var project = Apply("""
            [
              {"do": "setJoint", "for": "topBottom", "value": "dowel"}, {"do": "setStandard", "name": "jointFront", "value": 50},
              {"do": "setShelves", "section": "inside", "value": 0}, {"do": "setDividers", "section": "inside", "value": 1},
              {"do": "setShelves", "section": "inside/1", "value": 1}, {"do": "setShelves", "section": "inside/2", "value": 1},
              {"do": "setShelfFixed", "part": "inside/1#1", "value": true}, {"do": "setShelfFixed", "part": "inside/2#1", "value": true},
              {"do": "setJoint", "for": "shelf", "value": "confirmat"}
            ]
            """);
        var hole = Part(project, "leftSide")["jointHoles"]!.AsArray()[0]!;
        Assert.Equal((18m, 50m, 9m, 8m), ((decimal)hole["center"]!["x"]!, (decimal)hole["center"]!["y"]!,
            (decimal)hole["center"]!["z"]!, (decimal)hole["diameter"]!));
        Assert.Equal("confirmat", (string)project["standards"]!["joints"]!["shelf"]!);
        Assert.Equal(2, project["jointWarnings"]!.AsArray().Count);
        Assert.Contains(project["jointWarnings"]!.AsArray(), w => ((string)w!).Contains("dowels instead of screws"));
    }

    [Fact]
    public void Back_pins_and_base_can_be_chosen_and_shown()
    {
        New();
        var project = Apply("""
            [
              {"do": "setBack", "value": "groove"}, {"do": "setPins", "value": "row"}, {"do": "setBase", "value": "legsAndPlinth"},
              {"do": "setStandard", "name": "baseHeight", "value": 120}, {"do": "setPartName", "part": "plinth", "value": "Kick"}
            ]
            """);
        Assert.Contains("Back 1x 778x698 cut 778x698", Rows(project));
        Assert.Contains("Kick 1x 800x120 cut 800x120", Rows(project));
        Assert.Equal("groove", (string)Part(project, "bottom")["calculated"]![0]!["kind"]!);
        Assert.Equal(37, Part(project, "leftSide")["calculated"]!.AsArray().Count); // the groove and 36 holes
        Assert.Contains("shelf:1 will sit 3.5 mm higher than drawn", (string)project["fittingNotices"]![0]!);
        Assert.Equal(["shelfPin 4", "leg 4"], project["hardware"]!.AsArray().Select(h => $"{h!["item"]} {h["quantity"]}"));
        Assert.Equal((4, 840m), (project["legs"]!.AsArray().Count, (decimal)project["outsideWithDoorsAndBack"]!["height"]!));
        Assert.Equal(Show().ToJsonString(), project.ToJsonString());
    }

    [Fact]
    public void Removing_a_board_keeps_the_others_in_place()
    {
        New();
        var before = Apply(Bookcase);
        var after = Apply("""[{"do": "removeBoard", "part": "inside/1#2"}]""");
        Assert.Equal((decimal)Part(before, "shelf:3")["from"]!["z"]!, (decimal)Part(after, "shelf:2")["from"]!["z"]!);
        Assert.Equal((decimal)Part(before, "shelf:1")["from"]!["z"]!, (decimal)Part(after, "shelf:1")["from"]!["z"]!);
    }

    [Fact]
    public void The_brief_output_has_the_same_content_but_less_of_it()
    {
        New();
        var (full, brief) = (Run("", "show", FilePath).Text, Run("", "show", FilePath, "--brief").Text);
        Assert.True(brief.Length * 3 < full.Length, $"{brief.Length} {full.Length}");
        var (a, b) = (Show(), JsonNode.Parse(brief)!["project"]!);
        foreach (var name in new[] { "cabinet", "outsideWithDoorsAndBack", "inside", "partList", "warnings", "totals", "panels" })
            Assert.Equal(a[name]!.ToJsonString(), b[name]!.ToJsonString());
        Assert.Equal(13, b.AsObject().Count);

        var result = Ok(Bookcase, "apply", FilePath, "-", "--brief", "--try");
        Assert.Equal((false, 13), ((bool)result["saved"]!, result["project"]!.AsObject().Count));
        Assert.Equal(2, Run("[]", "apply", FilePath, "-", "--try", "--try").Code);
    }

    [Fact]
    public void The_total_size_includes_doors_and_back()
    {
        New();
        var outside = Show()["outsideWithDoorsAndBack"]!;
        Assert.Equal((800m, 720m, 581m), ((decimal)outside["width"]!, (decimal)outside["height"]!, (decimal)outside["depth"]!));
    }

    [Fact]
    public void A_field_of_an_earlier_command_is_unknown_in_the_next()
    {
        New();
        Assert.Equal("unknownField", (string)Fails(
            """[{"do": "setShelves", "section": "inside", "value": 2}, {"do": "setWidth", "section": "inside", "value": 900}]""",
            "apply", FilePath, "-")["code"]!);
    }

    private sealed class Interfering(Action action) : ILibraryStore
    {
        public Library Load()
        {
            action();
            return new(WorkshopStandards.Default, 0);
        }

        public Library Save(WorkshopStandards standards, long expectedVersion) => throw new InvalidOperationException();

        public Library SaveModels(IReadOnlyList<Furniture.Core.Fittings.FittingModel> models, long expectedVersion) =>
            throw new InvalidOperationException();
    }

    [Fact]
    public void A_file_that_changes_meanwhile_is_not_overwritten()
    {
        New();
        var other = File.ReadAllBytes(FilePath);
        Apply("""[{"do": "setWidth", "value": 900}]""");
        var output = new StringWriter();
        var tool = new FurnTool(output, new StringReader("""[{"do": "setHeight", "value": 900}]"""),
            new Interfering(() => File.WriteAllBytes(FilePath, other)), _locks);
        Assert.Equal(1, tool.Run(["apply", FilePath, "-"]));
        Assert.Contains("fileChanged", output.ToString());
        Assert.Equal(other, File.ReadAllBytes(FilePath));
    }

    [Fact]
    public void Nothing_stays_locked()
    {
        New();
        Fails("x", "apply", FilePath, "-");
        Apply(Bookcase);
        Assert.Empty(Directory.GetFiles(Path.Combine(_folder, "locks")));
    }

    [Theory]
    [InlineData("show")]
    [InlineData("export")]
    [InlineData("apply")]
    public void A_missing_or_damaged_project_is_explained(string verb)
    {
        string[] Args(string file) => verb switch
        {
            "show" => ["show", file], "export" => ["export", file, "--format", "csv"], _ => ["apply", file, "-"],
        };
        Assert.Equal("fileNotFound", (string)Fails("[]", Args(FilePath))["code"]!);
        File.WriteAllText(FilePath, "x");
        Assert.Equal("damaged", (string)Fails("[]", Args(FilePath))["code"]!);
    }

    [Fact]
    public void A_missing_file_with_commands_is_explained()
    {
        New();
        Assert.Equal("commandsNotFound", (string)Fails("", "apply", FilePath, Path.Combine(_folder, "no.json"))["code"]!);
    }

    [Theory]
    [InlineData("paint")]
    [InlineData("new")]
    [InlineData("show a b")]
    [InlineData("apply a.furn c.json --force")]
    [InlineData("export a.furn --format pdf")]
    public void Wrong_usage_is_reported(string args)
    {
        var (code, text) = Run("", args.Split(' '));
        Assert.Equal((2, "usage"), (code, (string)JsonNode.Parse(text)!["error"]!["code"]!));
    }

    [Fact]
    public void The_part_list_can_be_exported()
    {
        New();
        Apply("""[{"do": "setPartName", "part": "leftSide", "value": "A, \"B\""}, {"do": "setPartName", "part": "back", "value": "=1+1"}]""");
        var text = Run("", "export", FilePath, "--format", "csv").Text;
        var lines = text.Split("\r\n");
        Assert.Equal(["Cut list", "Number,Part,Quantity,Material,Thickness,FinishedLength,FinishedWidth,CutLength,CutWidth,Grain,BandEnd1,BandEnd2,BandSide1,BandSide2"],
            lines[..2]);
        Assert.Equal("1,\"A, \"\"B\"\"\",1,Board 18,18,720,560,720,559,alongLength,,,Band 1,", lines[2]);
        Assert.Contains("5,Door,2,Board 18,18,716,396.5,714,394.5,alongLength,Band 1,Band 1,Band 1,Band 1", lines);
        Assert.StartsWith("6,'=1+1,1,Back 3,3,796,716", lines[7]);
        Assert.Contains("\r\n\r\nMaterials\r\nMaterial,Thickness,Parts,AreaM2\r\nBoard 18,18,7,2.633\r\nBack 3,3,1,0.57\r\n", text);
        Assert.Contains("\r\n\r\nBands\r\nBand,Thickness,Edges,LengthM\r\nBand 1,1,13,8.18\r\n", text);
        Assert.Equal(6, Ok("", "export", FilePath, "--format", "json")["partList"]!.AsArray().Count);
    }

    [Fact]
    public void The_cut_list_can_be_exported_to_excel()
    {
        New();
        var target = Path.Combine(_folder, "list.xlsx");
        Assert.Equal(target, (string)Ok("", "export", FilePath, "--format", "xlsx", target)["file"]!);
        using (var zip = System.IO.Compression.ZipFile.OpenRead(target)) Assert.Equal(4, zip.Entries.Count(e => e.FullName.StartsWith("xl/worksheets/")));
        Assert.Equal("fileExists", (string)Fails("", "export", FilePath, "--format", "xlsx", target)["code"]!);
        Assert.Equal("badName", (string)Fails("", "export", FilePath, "--format", "xlsx", Path.Combine(_folder, "list.csv"))["code"]!);
    }

    [Fact]
    public void Part_drawings_are_written_as_pdf()
    {
        New();
        var target = Path.Combine(_folder, "drawings.pdf");
        var result = Ok("", "drawings", FilePath, target);
        Assert.Equal((target, 5, 7), ((string)result["file"]!, (int)result["partDrawings"]!, (int)result["pages"]!));
        Assert.Equal(2, (int)Ok("", "drawings", FilePath, Path.Combine(_folder, "cabinet.pdf"), "--only", "cabinet")["pages"]!);
        Assert.Equal(5, (int)Ok("", "drawings", FilePath, Path.Combine(_folder, "parts.pdf"), "--only", "parts", "--paper", "a4")["pages"]!);
        Assert.Equal(2, Run("", "drawings", FilePath, Path.Combine(_folder, "d.pdf"), "--only", "all").Code);
        Assert.Equal(2, Run("", "drawings", FilePath, Path.Combine(_folder, "e.pdf"), "--paper", "a3", "--paper", "a4").Code);
        Assert.StartsWith("%PDF-1.7", File.ReadAllText(target, System.Text.Encoding.Latin1));
        Assert.Equal("fileExists", (string)Fails("", "drawings", FilePath, target)["code"]!);
        Assert.Equal("badName", (string)Fails("", "drawings", FilePath, Path.Combine(_folder, "drawings.txt"))["code"]!);

        var a3 = Path.Combine(_folder, "a3.pdf");
        Ok("", "drawings", FilePath, a3, "--paper", "a3");
        Assert.Contains("/MediaBox [0 0 1190.551 841.89]", File.ReadAllText(a3, System.Text.Encoding.Latin1));
        Assert.Equal(2, Run("", "drawings", FilePath, Path.Combine(_folder, "b.pdf"), "--paper", "a5").Code);
        Assert.Equal("fileNotFound", (string)Fails("", "drawings", Path.Combine(_folder, "none.furn"), Path.Combine(_folder, "c.pdf"))["code"]!);
    }

    [Fact]
    public void Labels_are_written_as_pdf()
    {
        New();
        var target = Path.Combine(_folder, "labels.pdf");
        var result = Ok("", "labels", FilePath, target);
        Assert.Equal((8, 1), ((int)result["labels"]!, (int)result["sheets"]!));
        Assert.Contains("/MediaBox [0 0 595.276 841.89]", File.ReadAllText(target, System.Text.Encoding.Latin1));
        Assert.Equal(2, (int)Ok("", "labels", FilePath, Path.Combine(_folder, "b.pdf"), "--start", "20", "--outlines")["sheets"]!);
        Assert.Equal(1, (int)Ok("", "labels", FilePath, Path.Combine(_folder, "c.pdf"), "--sheet", "105x37")["sheets"]!);
        Assert.Equal("badStart", (string)Fails("", "labels", FilePath, Path.Combine(_folder, "d.pdf"), "--start", "25")["code"]!);
        Assert.Equal(2, Run("", "labels", FilePath, Path.Combine(_folder, "e.pdf"), "--sheet", "a4").Code);
        Assert.Equal("fileExists", (string)Fails("", "labels", FilePath, target)["code"]!);
    }

    // The cabinet of section 5.3: Board 18 and Back 3 on a sheet each; waste 1 - 3 203 112 / 11 592 000 = 72.4 %.
    [Fact]
    public void The_cutting_plan_shows_every_part_on_a_sheet()
    {
        New();
        var plan = Ok("", "cutting", FilePath);
        Assert.Equal((2, 72.4m, 4m, 10m), ((int)plan["sheets"]!, (decimal)plan["waste"]!, (decimal)plan["kerf"]!, (decimal)plan["sheetTrim"]!));
        var board = plan["materials"]![0]!;
        Assert.Equal("Board 18", (string)board["material"]!);
        var parts = board["sheets"]![0]!["parts"]!.AsArray();
        Assert.Equal(7, parts.Count);
        Assert.Equal((10m, 10m), ((decimal)parts[0]!["x"]!, (decimal)parts[0]!["y"]!));
        Assert.Contains(parts, p => (string)p!["part"]! == "door:1" && (decimal)p["length"]! == 714m && (decimal)p["width"]! == 394.5m);
        Assert.NotEmpty(board["sheets"]![0]!["cuts"]!.AsArray());
        Assert.Empty(plan["notPlaced"]!.AsArray());

        var project = Apply("""[{"do": "setStandard", "name": "kerf", "value": 3.2}, {"do": "setStandard", "name": "sheetTrim", "value": 0}]""");
        Assert.Equal((3.2m, 0m), ((decimal)project["standards"]!["kerf"]!, (decimal)project["standards"]!["sheetTrim"]!));
        Assert.Equal("standardInvalid",
            (string)Fails("""[{"do": "setStandard", "name": "kerf", "value": 21}]""", "apply", FilePath, "-")["code"]!);

        // Sides of 2000 high and 2060 deep do not fit across a sheet of 2070 without 2 × 10 of trim.
        Apply("""[{"do": "setStandard", "name": "sheetTrim", "value": 10}, {"do": "setHeight", "value": 2000}, {"do": "setDepth", "value": 2060}]""");
        Assert.Contains("leftSide", Ok("", "cutting", FilePath)["notPlaced"]!.AsArray().Select(p => (string)p!["part"]!));
    }

    // Two cabinets of section 5.3: Band 1 2 × 8180 = 16 360 mm on 26 edges.
    [Fact]
    public void Several_projects_are_cut_together()
    {
        New();
        var other = Path.Combine(_folder, "b.furn");
        File.Copy(FilePath, other);
        var plan = Ok("", "cutting", FilePath, other);
        Assert.Equal(2, plan["pieces"]!.AsArray().Count);
        var band = Assert.Single(plan["bands"]!.AsArray())!;
        Assert.Equal((26, 16_360m), ((int)band["edges"]!, (decimal)band["length"]!));
        var parts = plan["materials"]!.AsArray().SelectMany(m => m!["sheets"]!.AsArray().SelectMany(x => x!["parts"]!.AsArray())).ToList();
        Assert.Equal(16, parts.Count);
        Assert.Contains(parts, p => (int)p!["piece"]! == 2 && ((string)p["number"]!).StartsWith("2-"));
        Assert.All(plan["materials"]![0]!["sheets"]![0]!["cuts"]!.AsArray(), c => Assert.True((decimal)c!["size"]! > 0m));
        Assert.Empty(plan["otherRules"]!.AsArray());

        Apply("""[{"do": "setStandard", "name": "kerf", "value": 3}]""");
        Assert.Equal(["a"], Ok("", "cutting", other, FilePath)["otherRules"]!.AsArray().Select(n => (string)n!));
        Ok("", "cutting", FilePath, other, Path.Combine(_folder, "two.pdf"));
        Assert.True(File.Exists(Path.Combine(_folder, "two.pdf")));
    }

    [Fact]
    public void The_cutting_plan_is_written_as_pdf()
    {
        New();
        var target = Path.Combine(_folder, "cutting.pdf");
        Assert.Equal((2, 3), ((int)Ok("", "cutting", FilePath, target)["sheets"]!, (int)Ok("", "cutting", FilePath, Path.Combine(_folder, "b.pdf"))["pages"]!));
        Assert.Contains("/MediaBox [0 0 841.89 595.276]", File.ReadAllText(target, System.Text.Encoding.Latin1));
        Ok("", "cutting", FilePath, Path.Combine(_folder, "c.pdf"), "--paper", "a3");
        Assert.Equal(2, Run("", "cutting", FilePath, Path.Combine(_folder, "d.pdf"), "--only", "parts").Code);
        Assert.Equal(2, Run("", "cutting", FilePath, "--paper", "a3").Code);
        Assert.Equal("fileExists", (string)Fails("", "cutting", FilePath, target)["code"]!);
        Assert.Equal("badName", (string)Fails("", "cutting", FilePath, Path.Combine(_folder, "e.txt"))["code"]!);
    }

    // A measured L-shaped room: 4000 along x, up 1500, back 1500, up 2000 (a corner of 270), back 2500, and the last
    // wall down to the start: 3500, measured 3510. Area 4000 × 1500 + 2500 × 2000 = 11 m².
    [Fact]
    public void A_measured_room_is_drawn_from_its_walls()
    {
        New();
        var project = Apply("""[{"do": "createRoom", "width": 4000, "depth": 3500}]""");
        Assert.Equal((2600m, 4, 14m), ((decimal)project["room"]!["height"]!, project["room"]!["walls"]!.AsArray().Count, (decimal)project["room"]!["area"]!));

        var room = Apply("""
            [{"do": "setWall", "wall": 2, "length": 1500},
             {"do": "splitWall", "wall": 3},
             {"do": "splitWall", "wall": 3},
             {"do": "setWall", "wall": 3, "length": 1500, "angle": 90},
             {"do": "setWall", "wall": 4, "length": 2000, "angle": 270},
             {"do": "setWall", "wall": 5, "length": 2500, "angle": 90},
             {"do": "setWall", "wall": 6, "length": 3510},
             {"do": "addOpening", "wall": 1, "kind": "door", "offset": 500, "width": 900, "height": 2000},
             {"do": "addOpening", "wall": 5, "kind": "window", "offset": 700, "width": 1200, "height": 1200, "sill": 900},
             {"do": "addObstacle", "wall": 2, "kind": "radiator", "offset": 200, "elevation": 150, "width": 1000, "height": 600, "depth": 100},
             {"do": "setRoom", "height": 2500, "floorColor": "#a0a0a0"}]
            """)["room"]!;
        Assert.Equal((11m, 2500m, "#A0A0A0"), ((decimal)room["area"]!, (decimal)room["height"]!, (string)room["floorColor"]!));
        var walls = room["walls"]!.AsArray();
        Assert.Equal([4000m, 1500m, 1500m, 2000m, 2500m, 3500m], walls.Select(w => (decimal)w!["length"]!));
        Assert.Equal("{\"x\":2500,\"y\":1500}", walls[3]!["start"]!.ToJsonString());
        Assert.Equal(-10m, (decimal)room["lastWallDifference"]!);
        Assert.Equal(("window", 5), ((string)room["openings"]![1]!["kind"]!, (int)room["openings"]![1]!["wall"]!));
        Assert.Equal("radiator", (string)room["obstacles"]![0]!["kind"]!);

        Assert.Equal("openingDoesNotFit",
            (string)Fails("""[{"do": "setOpening", "opening": 1, "width": 3600}]""", "apply", FilePath, "-")["code"]!);
        Assert.Equal("roomDoesNotClose",
            (string)Fails("""[{"do": "setWall", "wall": 4, "angle": 90}]""", "apply", FilePath, "-")["code"]!);
        Assert.Equal("roomItemNotFound",
            (string)Fails("""[{"do": "removeWall", "wall": 9}]""", "apply", FilePath, "-")["code"]!);
        Assert.Equal("badValue",
            (string)Fails("""[{"do": "setRoom", "wallColor": "white"}]""", "apply", FilePath, "-")["code"]!);

        // Without wall 4 the walls would cross. Without the last wall, the room closes from 2500, 3500 to the start.
        Assert.Equal("roomDoesNotClose", (string)Fails("""[{"do": "removeWall", "wall": 4}]""", "apply", FilePath, "-")["code"]!);
        room = Apply("""[{"do": "removeOpening", "opening": 1}, {"do": "removeObstacle", "obstacle": 1}, {"do": "removeWall", "wall": 6}]""")["room"]!;
        Assert.Equal(5, room["walls"]!.AsArray().Count);
        Assert.Equal("window", (string)Assert.Single(room["openings"]!.AsArray())!["kind"]!);
        Assert.Empty(room["obstacles"]!.AsArray());
        Assert.Null(Apply("""[{"do": "removeRoom"}]""")["room"]);
        Assert.Equal("noRoom", (string)Fails("""[{"do": "setRoom", "height": 2500}]""", "apply", FilePath, "-")["code"]!);
    }

    // Cabinet 1 (800 × 720 × 560) against wall 1 of 4000 × 3000, 100 from its start: x 100 to 900, its doors 581 into
    // the room. Made unique and narrowed to 500: x 100 to 600.
    [Fact]
    public void A_room_is_furnished_with_designs()
    {
        New();
        var project = Apply("""
            [{"do": "createRoom", "width": 4000, "depth": 3000},
             {"do": "addInstance", "wall": 1, "along": 100},
             {"do": "addDesign", "name": "Wardrobe", "template": "wardrobe"},
             {"do": "addInstance", "wall": 3, "along": 500},
             {"do": "addInstance", "design": 1, "x": 2000, "y": 1500, "angle": 90, "elevation": 1400}]
            """);
        var instances = project["room"]!["instances"]!.AsArray();
        Assert.Equal([1, 2, 1], instances.Select(i => (int)i!["design"]!));
        Assert.Equal("""[{"x":900,"y":581},{"x":100,"y":581},{"x":100,"y":0},{"x":900,"y":0}]""", instances[0]!["footprint"]!.ToJsonString());
        Assert.Equal((180m, 0m, 720m), ((decimal)instances[0]!["angle"]!, (decimal)instances[0]!["bottom"]!, (decimal)instances[0]!["top"]!));
        Assert.Equal(1400m, (decimal)instances[2]!["bottom"]!);
        Assert.Equal(["Cabinet 1", "Wardrobe"], project["designs"]!.AsArray().Select(d => (string)d!["name"]!));

        // Every apply starts with design 1; useDesign changes another one.
        project = Apply("""
            [{"do": "useDesign", "design": "wardrobe"}, {"do": "renameDesign", "value": "Hall wardrobe"},
             {"do": "useDesign", "design": 1}, {"do": "setWidth", "value": 600},
             {"do": "makeUnique", "instance": 1, "name": "Narrow"}, {"do": "setWidth", "value": 500}]
            """);
        Assert.Equal(["Cabinet 1", "Hall wardrobe", "Narrow"], project["designs"]!.AsArray().Select(d => (string)d!["name"]!));
        // "cabinet" is the current design: the copy.
        Assert.Equal((500m, 600m, true), ((decimal)project["cabinet"]!["width"]!, (decimal)project["designs"]![0]!["width"]!,
            (bool)project["designs"]![2]!["current"]!));
        instances = project["room"]!["instances"]!.AsArray();
        Assert.Equal([3, 2, 1], instances.Select(i => (int)i!["design"]!));
        Assert.Equal("""[{"x":600,"y":581},{"x":100,"y":581},{"x":100,"y":0},{"x":600,"y":0}]""", instances[0]!["footprint"]!.ToJsonString());

        Assert.Empty(project["room"]!["warnings"]!.AsArray());
        var warnings = Apply("""[{"do": "setInstance", "instance": 1, "along": 1900}, {"do": "setInstance", "instance": 3, "elevation": 0, "wall": 1, "along": 1800}]""")["room"]!["warnings"]!.AsArray();
        Assert.Equal("piecesOverlap", (string)warnings[0]!["kind"]!);
        Assert.Equal((1, 3), ((int)warnings[0]!["instance"]!, (int)warnings[0]!["other"]!));
        Assert.Equal("Instances 1 and 3 take the same space.", (string)warnings[0]!["message"]!);
        Apply("""[{"do": "setInstance", "instance": 1, "along": 100}, {"do": "setInstance", "instance": 3, "x": 2000, "y": 1500, "angle": 90, "elevation": 1400}]""");
        Assert.Equal("designInUse", (string)Fails("""[{"do": "removeDesign", "design": 2}]""", "apply", FilePath, "-")["code"]!);
        Assert.Equal("designNotFound", (string)Fails("""[{"do": "useDesign", "design": "nope"}]""", "apply", FilePath, "-")["code"]!);
        Assert.Equal("designNameInvalid", (string)Fails("""[{"do": "addDesign", "name": "narrow"}]""", "apply", FilePath, "-")["code"]!);
        Assert.Equal("wallInUse", (string)Fails("""[{"do": "removeWall", "wall": 1}]""", "apply", FilePath, "-")["code"]!);

        project = Apply("""[{"do": "setInstance", "instance": 3, "wall": 2, "along": 0}, {"do": "removeInstance", "instance": 2}, {"do": "removeDesign", "design": 2}]""");
        Assert.Equal(2, project["designs"]!.AsArray().Count);
        Assert.Equal(2, (int)project["room"]!["instances"]![1]!["wall"]!);
    }

    [Fact]
    public void Free_panels_are_added_moved_and_removed()
    {
        // 800 x 720 x 560: lying on the bottom (z 18), at the front, centered (400 - 200 = 200).
        New();
        var project = Apply("""[{"do": "addPanel", "length": 400, "width": 300}]""");
        var panel = project["panels"]![0]!;
        Assert.Equal("panel:1", (string)panel["ref"]!);
        Assert.Equal("{\"x\":200,\"y\":0,\"z\":18}", panel["from"]!.ToJsonString());
        Assert.Equal("{\"to\":\"bottom\",\"at\":\"high\",\"own\":\"low\",\"offset\":0}", panel["z"]!.ToJsonString());
        Assert.Contains("Panel 1x 400x300 cut 400x300", Rows(project));

        // Standing, on top of the shelf (369), 10 from the inside of the left side (18 + 10 = 28).
        project = Apply("""
            [{"do": "setPanel", "part": "panel:1", "lies": "upright",
              "x": {"to": "leftSide", "at": "high", "offset": 10}, "z": {"to": "shelf:1", "at": "high"}}]
            """);
        Assert.Equal("{\"x\":28,\"y\":0,\"z\":369}", project["panels"]![0]!["from"]!.ToJsonString());

        Assert.Equal("panelPartMissing", (string)Fails("""[{"do": "setShelves", "section": "inside", "value": 0}]""", "apply", FilePath, "-")["code"]!);
        Assert.Equal("badValue", (string)Fails("""[{"do": "setPanel", "part": "leftSide", "width": 10}]""", "apply", FilePath, "-")["code"]!);
        Assert.Equal("badValue", (string)Fails("""[{"do": "setPanel", "part": "panel:1", "x": {"at": "left"}}]""", "apply", FilePath, "-")["code"]!);

        project = Apply("""[{"do": "removePanel", "part": "panel:1"}]""");
        Assert.Empty(project["panels"]!.AsArray());
    }

    [Fact]
    public void Free_panels_are_copied_mirrored_and_grouped()
    {
        // 800 wide: a standing panel 100 right of the left side (x 118-136), and a small one on the bottom.
        New();
        Apply("""
            [{"do": "addPanel", "length": 500, "width": 300, "lies": "upright", "x": {"to": "leftSide", "at": "high", "offset": 100}},
             {"do": "addPanel", "length": 100, "width": 100, "x": {"offset": 140}},
             {"do": "joinPanel", "part": "panel:2", "with": "panel:1"}]
            """);
        var project = Apply("""[{"do": "copyPanel", "part": "panel:1", "along": "x", "distance": 200, "count": 2}]""");
        var panels = project["panels"]!.AsArray();
        Assert.Equal(6, panels.Count);
        Assert.Equal(["118", "140", "318", "340", "518", "540"], panels.Select(p => p!["from"]!["x"]!.ToJsonString()));
        Assert.Equal(["", "panel:1", "", "panel:3", "", "panel:5"], panels.Select(p => (string?)p!["movesWith"] ?? ""));

        // The mirror of panel:1 and panel:2: 800 - 136 = 664, and 800 - 240 = 560.
        project = Apply("""[{"do": "mirrorPanel", "part": "panel:1"}]""");
        panels = project["panels"]!.AsArray();
        Assert.Equal(["664", "560"], panels.Skip(6).Select(p => p!["from"]!["x"]!.ToJsonString()));
        Assert.Equal("rightSide", (string)panels[6]!["x"]!["to"]!);

        project = Apply("""[{"do": "leavePanel", "part": "panel:2"}]""");
        Assert.Null(project["panels"]![1]!["movesWith"]);
        Assert.Equal("partNotFound", (string)Fails("""[{"do": "joinPanel", "part": "panel:2", "with": "leftSide"}]""", "apply", FilePath, "-")["code"]!);
    }

    [Fact]
    public void Totals_are_shown()
    {
        New();
        var totals = Show()["totals"]!;
        Assert.Equal("[{\"material\":\"Board 18\",\"thickness\":18,\"parts\":7,\"areaM2\":2.633},{\"material\":\"Back 3\",\"thickness\":3,\"parts\":1,\"areaM2\":0.57}]",
            totals["materials"]!.ToJsonString());
        Assert.Equal("[{\"band\":\"Band 1\",\"edges\":13,\"lengthM\":8.18}]", totals["bands"]!.ToJsonString());
    }

    [Fact]
    public void Numbers_do_not_depend_on_the_language_of_windows()
    {
        var old = Thread.CurrentThread.CurrentCulture;
        try
        {
            Thread.CurrentThread.CurrentCulture = new("bg-BG");
            New();
            Assert.Contains(",716,396.5,", Run("", "export", FilePath, "--format", "csv").Text);
            Assert.Contains("\"width\": 396.5", Run("", "show", FilePath).Text);
            Assert.Contains("(18 mm)", (string)Fails("""[{"do": "setBoard", "value": "x"}]""", "apply", FilePath, "-")["message"]!);
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = old;
        }
    }

    [Fact]
    public void Every_error_has_a_message()
    {
        foreach (var error in Enum.GetValues<CabinetError>())
            Assert.NotEqual("", Messages.Of(error, WorkshopStandards.Default));
    }

    [Fact]
    public void The_help_names_every_command_and_every_standard()
    {
        var help = Run("", "help").Text;
        var message = (string)ApplyUnknown()["message"]!;
        foreach (var name in message[(message.IndexOf(": ") + 2)..].TrimEnd('.').Split(", ")) Assert.Contains(name, help);
        foreach (var name in Show()["standards"]!.AsObject().Select(s => s.Key).Where(k => k is not ("board" or "backPanel" or "band" or "joints" or "fittings" or "hinges" or "drawers" or "drawerBoard" or "drawerBottom")).Concat(Furniture.Core.Drawers.DrawerStandards.Fields.Select(f => f.Name)).Concat(Furniture.Core.Doors.HingeStandards.Fields.Select(f => f.Name)).Concat(JointStandards.Fields.Select(f => f.Name)).Concat(FittingStandards.Fields.Select(f => f.Name)))
            Assert.Contains(name, help);

        JsonNode ApplyUnknown()
        {
            New();
            return Fails("""[{"do": "x"}]""", "apply", FilePath, "-");
        }
    }

    [Theory]
    [InlineData("baseCabinet", 8)]     // 2 sides, top, bottom, shelf, 2 doors, back
    [InlineData("wallCabinet", 9)]     // 2 shelves
    [InlineData("bookcase", 10)]       // 5 shelves, no doors
    [InlineData("chestOfDrawers", 29)] // 4 body parts, back, 4 drawers of 6 parts
    [InlineData("wardrobe", 29)]       // 4, back, divider, 6 shelves, 2 doors, 3 inner drawers of 5 parts
    public void A_new_project_can_start_from_a_template(string template, int parts)
    {
        var project = Ok("", "new", FilePath, "--template", template)["project"]!;
        Assert.Equal(parts, Show()["parts"]!.AsArray().Count);
        Assert.Empty(project["warnings"]!.AsArray());
    }

    [Fact]
    public void An_unknown_template_is_explained()
    {
        var error = Fails("", "new", FilePath, "--template", "desk");
        Assert.Equal("templateNotFound", (string)error["code"]!);
        Assert.Contains("wardrobe", (string)error["message"]!);
        Assert.False(File.Exists(FilePath));
    }

    [Fact]
    public void A_template_that_the_library_does_not_allow_is_explained()
    {
        _library.Save(WorkshopStandards.Default with
        {
            Hinges = new() { Type = Furniture.Core.Doors.HingeType.Cup, Clearance = 0m }, Fittings = new() { Pins = Furniture.Core.Fittings.PinMode.Around },
        }, 0);
        Assert.Equal("pinsDoNotFit", (string)Fails("", "new", FilePath, "--template", "wardrobe")["code"]!);
        Assert.False(File.Exists(FilePath));
    }

    [Fact]
    public void Warnings_are_listed()
    {
        New();
        var project = Apply("""
            [
              {"do": "setHeight", "value": 2900},
              {"do": "setStandard", "name": "sheetLength", "value": 2850}
            ]
            """);
        var warnings = Show()["warnings"]!.AsArray();
        // 2896 high doors, and a back of 2896, are larger as well.
        Assert.Equal(["leftSide", "rightSide", "door:1", "door:2", "back"], warnings.Select(w => (string)w!["part"]!));
        Assert.All(warnings, w => Assert.Equal("largerThanSheet", (string)w!["kind"]!));
        Assert.Contains("2850 x 2070", (string)warnings[0]!["message"]!);
    }

    [Fact]
    public void Corner_dowels_can_be_chosen()
    {
        New();
        Apply("""[{"do": "setShelves", "section": "inside", "value": 0}, {"do": "setDrawers", "section": "inside", "value": 2}, {"do": "setDrawerCorners", "value": "dowels"}]""");
        Assert.Equal("dowels", (string)Show()["standards"]!["drawers"]!["corners"]!);
        Assert.Contains("\"item\":\"dowel\"", Show()["hardware"]!.ToJsonString());
    }

    [Fact]
    public void Drawers_and_slides()
    {
        New();
        Apply("""
            [
              {"do": "setShelves", "section": "inside", "value": 0},
              {"do": "setDrawers", "section": "inside", "value": 3},
              {"do": "setDrawerHeights", "section": "inside", "value": [null, null, 140]},
              {"do": "setDrawerBoard", "value": "White 18"},
              {"do": "setSlides", "value": "side"},
              {"do": "setStandard", "name": "slideHeight", "value": 40}
            ]
            """);
        var project = Show();
        var drawers = project["inside"]!["drawers"]!;
        Assert.Equal((3, "overlay", "[null,null,140]"), ((int)drawers["count"]!, (string)drawers["front"]!, drawers["heights"]!.ToJsonString()));
        Assert.Equal(("side", 40m, "White 18"), ((string)project["standards"]!["drawers"]!["slides"]!,
            (decimal)project["standards"]!["drawers"]!["slideHeight"]!, (string)project["standards"]!["drawerBoard"]!["name"]!));
        Assert.Contains("\"item\":\"slides\",\"quantity\":3,\"length\":550", project["hardware"]!.ToJsonString());
        foreach (var part in new[] { "drawer:1:front", "drawer:3:boxBack", "drawer:2:left", "drawer:2:right", "drawer:2:boxFront", "drawer:1:bottom" })
            Assert.Contains($"\"{part}\"", project["parts"]!.ToJsonString());
        Apply("""[{"do": "setPartName", "part": "drawer:1:front", "value": "Cutlery"}, {"do": "setDrawerFront", "section": "inside", "value": "inset"}]""");
        Assert.Contains("Cutlery", Show()["partList"]!.ToJsonString());
        Assert.Contains("Drawer box front / back", Show()["partList"]!.ToJsonString());
    }

    [Theory]
    [InlineData("""[{"do": "setDrawers", "section": "inside", "value": 1}]""", "drawersNeedSpace")]
    [InlineData("""[{"do": "setDrawers", "value": 1}]""", "missingField")]
    [InlineData("""[{"do": "setDrawerFront", "section": "inside/1", "value": "inner"}]""", "noDrawers")]
    [InlineData("""[{"do": "setDrawers", "section": "inside/1", "value": 2}, {"do": "setDrawerHeights", "section": "inside/1", "value": [100, 100]}]""", "drawerHeights")]
    [InlineData("""[{"do": "setDrawerHeights", "section": "inside/1", "value": ["100"]}]""", "badValue")]
    [InlineData("""[{"do": "setDrawerHeights", "section": "inside/1", "value": 100}]""", "badValue")]
    [InlineData("""[{"do": "setDrawers", "section": "inside/1", "value": 9}]""", "drawersDoNotFit")]
    public void Wrong_drawers_are_explained(string commands, string code)
    {
        New();
        Assert.Equal(code, (string)Fails(commands, "apply", FilePath, "-")["code"]!);
    }

    [Fact]
    public void Doors_per_section_and_hinges()
    {
        New();
        var project = Apply("""
            [
              {"do": "setShelves", "section": "inside", "value": 0},
              {"do": "setDividers", "section": "inside", "value": 1},
              {"do": "setDoors", "section": "inside/1", "value": 1},
              {"do": "setDoors", "section": "inside/2", "value": 1},
              {"do": "setDoorMount", "section": "inside/1", "value": "inset"},
              {"do": "setDoorHinges", "section": "inside/2", "value": "right"},
              {"do": "setHinges", "value": "cup"},
              {"do": "setStandard", "name": "hingeEnd", "value": 120}
            ]
            """);
        project = Show();
        Assert.Equal(0, (int)project["cabinet"]!["doors"]!);
        Assert.Null(project["cabinet"]!["wholeFront"]);
        var doors = project["inside"]!["children"]!.AsArray().Select(c => c!["doors"]!).ToList();
        Assert.Equal([(1, "inset", "left"), (1, "overlay", "right")],
            doors.Select(d => ((int)d["count"]!, (string)d["mount"]!, (string)d["hinges"]!)));
        Assert.Contains("hingeInset", project["hardware"]!.ToJsonString());
        Assert.Contains("hingeFull", project["hardware"]!.ToJsonString());
        Assert.Equal(("cup", 120m), ((string)project["standards"]!["hinges"]!["type"]!, (decimal)project["standards"]!["hinges"]!["hingeEnd"]!));
        Assert.Contains("\"door:2\"", project["parts"]!.ToJsonString());
    }

    [Theory]
    [InlineData("""[{"do": "setDoorMount", "section": "inside/1", "value": "inset"}]""", "noDoors")]
    [InlineData("""[{"do": "setDoorMount", "value": "outset"}]""", "badValue")]
    [InlineData("""[{"do": "setDoors", "section": "inside/9", "value": 1}]""", "sectionNotFound")]
    [InlineData("""[{"do": "setHinges", "value": "cup"}, {"do": "setStandard", "name": "hingeCupDepth", "value": 19}]""", "hingesDoNotFit")]
    public void Wrong_doors_are_explained(string commands, string code)
    {
        New();
        Assert.Equal(code, (string)Fails(commands, "apply", FilePath, "-")["code"]!);
    }

    [Fact]
    public void Notices_about_hinges_are_passed_on()
    {
        New();
        var project = Apply("""[{"do": "setDoors", "value": 3}, {"do": "setHinges", "value": "cup"}, {"do": "setSectionSize", "section": "inside/1", "value": 60}]""");
        var notices = Show()["fittingNotices"]!.AsArray().Select(n => (string)n!).ToList();
        Assert.Equal(["door:2 has no hinges, because there is no side or divider behind its edge.",
            "shelf:1 may be in the way of a hinge of door:1.", "shelf:1 may be in the way of a hinge of door:3."], notices);
    }

    [Fact]
    public void The_example_in_the_help_works()
    {
        New();
        var help = Messages.Help;
        var start = help.IndexOf("    [\n", StringComparison.Ordinal) is var i && i >= 0 ? i : help.IndexOf("    [\r\n", StringComparison.Ordinal);
        var end = help.IndexOf("    ]", start, StringComparison.Ordinal) + 5;
        Assert.Contains("Divider 1x", string.Join(";", Rows(Apply(help[start..end]))));
    }
}
