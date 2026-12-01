using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using Furniture.Core.Cabinets;
using Furniture.Core.Editing;
using Furniture.Core.Parts;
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
        new CabinetParameters(801.5m, 722.3m, 563m, ShelfCount: 3, DoorCount: 4),
        new WorkshopStandards
        {
            Board = new Material("Дъб \"18.5\"", 18.5m, HasGrain: false),
            BackPanel = new Material("Гръб", 4m, HasGrain: true),
            Band = new EdgeBand("ABS", 0.4m),
            BackMargin = 2.5m,
            ShelfWidthClearance = 1m,
            ShelfDepthReduction = 25m,
            DoorMargin = 1.5m,
            DoorGap = 4m,
            PreMilling = 0.3m,
            SizeStep = 0.05m,
            MaxDimension = 4000m,
        });

    private static CabinetDocument Simple() => new(new(800m, 720m, 560m), WorkshopStandards.Default);

    private void SaveAndCheckIdentical(CabinetDocument document)
    {
        ProjectStore.Save(FilePath, Project.From(document));
        var opened = ProjectStore.Load(FilePath).ToDocument();
        Assert.Equal(document.Parameters, opened.Parameters);
        Assert.Equal(document.Standards, opened.Standards);
        Assert.Equal(document.Parts, opened.Parts); // includes IDs, numbers and positions
    }

    [Fact]
    public void A_reopened_project_is_identical() => SaveAndCheckIdentical(Unusual());

    [Fact]
    public void A_project_without_shelves_and_doors_is_identical() =>
        SaveAndCheckIdentical(new(new(800m, 720m, 560m, 0, 0), WorkshopStandards.Default));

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
        Assert.Equal(new CabinetParameters(800m, 720m, 560m, 1, 1), project.Cabinet);
        Assert.Equal(WorkshopStandards.Default, project.Standards);
        Assert.Equal(new PartId(new Guid("00000000-0000-0000-0000-000000000005")),
            project.PartIds[new PartSlot(PartRole.Shelf)]);
    }

    [Theory]
    [InlineData("\"formatVersion\": 1", "\"formatVersion\": 2", ProjectFileError.NewerVersion)]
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
