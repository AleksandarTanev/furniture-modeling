using Furniture.Core.Cabinets;
using Furniture.Core.Fittings;
using Furniture.Core.Joints;
using Furniture.Core.Parts;
using Furniture.Storage;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Furniture.Storage.Tests;

public sealed class LibraryTests : IDisposable
{
    private readonly TempFolder _folder = new();

    private string FilePath => _folder.File("library.db");

    public void Dispose() => _folder.Dispose();

    private SqliteLibraryStore Open() => new(FilePath);

    private static WorkshopStandards Unusual => new()
    {
        Board = new Material("Дъб 'A'", 16.5m, HasGrain: false),
        BackPanel = new Material("Гръб", 4m, HasGrain: true),
        Band = new EdgeBand("ABS", 0.4m),
        BackMargin = 2.5m, ShelfWidthClearance = 1m, ShelfDepthReduction = 25m, DoorMargin = 1.5m, DoorGap = 4.25m,
        PreMilling = 0.3m, SizeStep = 0.05m, MaxDimension = 4000m,
        Materials = new([new Material("M; DROP TABLE materials", 18m, true), new Material("N", 0.1m, false)]),
        Bands = new([new EdgeBand("B", 0.7m)]),
        Joints = new() { TopBottom = JointType.Cam, Shelf = JointType.Dowel, Front = 40.5m, CamDepth = 14m },
        Fittings = new() { Back = BackType.Groove, Pins = PinMode.Row, Base = BaseType.Legs, PinDepth = 11.5m },
    };

    [Fact]
    public void The_first_start_creates_the_examples() =>
        Assert.Equal(new Library(WorkshopStandards.Default, 1), Open().Load());

    [Fact]
    public void A_saved_library_is_identical_in_another_program()
    {
        var saved = Open().Save(Unusual, 1);
        Assert.Equal(new Library(Unusual, 2), saved);
        Assert.Equal(saved, Open().Load());
    }

    [Fact]
    public void The_result_does_not_depend_on_the_language_of_windows()
    {
        var old = Thread.CurrentThread.CurrentCulture;
        try
        {
            Thread.CurrentThread.CurrentCulture = new("bg-BG");
            Open().Save(Unusual, 1);
            Thread.CurrentThread.CurrentCulture = new("en-US");
            Assert.Equal(Unusual, Open().Load().Standards);
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = old;
        }
    }

    [Fact]
    public void Empty_lists_are_possible()
    {
        var empty = Unusual with { Materials = new([]), Bands = new([]) };
        Open().Save(empty, 1);
        Assert.Equal(empty, Open().Load().Standards);
    }

    [Fact]
    public void A_change_by_another_program_is_not_overwritten()
    {
        var (first, second) = (Open().Load(), Open().Load());
        Open().Save(Unusual, first.Version);
        Assert.Equal(LibraryError.Conflict,
            Assert.Throws<LibraryException>(() => Open().Save(WorkshopStandards.Default, second.Version)).Error);
        Assert.Equal(Unusual, Open().Load().Standards);
    }

    [Fact]
    public void Invalid_standards_are_never_saved()
    {
        Assert.Throws<ArgumentException>(() => Open().Save(Unusual with { DoorGap = -1m }, 1));
        Assert.Equal(WorkshopStandards.Default, Open().Load().Standards);
    }

    [Fact]
    public void Many_programs_at_once_create_one_library()
    {
        Parallel.For(0, 8, _ => Assert.Equal(1, Open().Load().Version));
        Assert.Equal(WorkshopStandards.Default, Open().Load().Standards);
    }

    [Fact]
    public void Of_many_programs_that_save_at_once_exactly_one_succeeds()
    {
        Open().Load();
        var succeeded = 0;
        Parallel.For(0, 8, _ =>
        {
            try
            {
                Open().Save(Unusual, 1);
                Interlocked.Increment(ref succeeded);
            }
            catch (LibraryException e) when (e.Error == LibraryError.Conflict)
            {
            }
        });
        Assert.Equal(1, succeeded);
        Assert.Equal(2, Open().Load().Version);
    }

    [Fact]
    public void A_damaged_file_is_reported_and_kept()
    {
        File.WriteAllText(FilePath, new string('x', 5000));
        Assert.Equal(LibraryError.Unavailable, Assert.Throws<LibraryException>(() => Open().Load()).Error);
        Assert.Equal(LibraryError.Unavailable, Assert.Throws<LibraryException>(() => Open().Save(Unusual, 1)).Error);
        Assert.Equal(new string('x', 5000), File.ReadAllText(FilePath));
    }

    private void Sql(string sql)
    {
        using var connection = new SqliteConnection($"Data Source={FilePath};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    [Theory]
    [InlineData("PRAGMA user_version = 10", LibraryError.NewerVersion)]
    [InlineData("UPDATE materials SET thickness = '-1'", LibraryError.Unavailable)]
    [InlineData("UPDATE materials SET thickness = 'abc'", LibraryError.Unavailable)]
    [InlineData("UPDATE materials SET name = ''", LibraryError.Unavailable)]
    [InlineData("UPDATE settings SET value = '{}' WHERE name = 'standards'", LibraryError.Unavailable)]
    [InlineData("UPDATE settings SET value = 'x' WHERE name = 'version'", LibraryError.Unavailable)]
    [InlineData("DELETE FROM settings", LibraryError.Unavailable)]
    [InlineData("DROP TABLE bands", LibraryError.Unavailable)]
    public void Invalid_content_is_reported(string sql, LibraryError expected)
    {
        Open().Load();
        Sql(sql);
        Assert.Equal(expected, Assert.Throws<LibraryException>(() => Open().Load()).Error);
    }

    /// <summary>A library of schema 1. It must stay readable forever; never edit it.</summary>
    [Fact]
    public void Schema_1_stays_readable()
    {
        Sql("""
            CREATE TABLE materials (position INTEGER PRIMARY KEY, name TEXT NOT NULL, thickness TEXT NOT NULL, has_grain INTEGER NOT NULL);
            CREATE TABLE bands (position INTEGER PRIMARY KEY, name TEXT NOT NULL, thickness TEXT NOT NULL);
            CREATE TABLE settings (name TEXT PRIMARY KEY, value TEXT NOT NULL);
            INSERT INTO materials VALUES (1, 'Oak', '18.5', 1);
            INSERT INTO bands VALUES (1, 'Thin', '0.4');
            INSERT INTO settings VALUES ('version', '7'), ('standards', '{"board":{"name":"B","thickness":18,"hasGrain":true},"backPanel":{"name":"K","thickness":3,"hasGrain":false},"band":{"name":"E","thickness":1},"backMargin":2,"shelfWidthClearance":2,"shelfDepthReduction":20,"doorMargin":2,"doorGap":3,"preMilling":0,"sizeStep":0.1,"maxDimension":5000,"materials":[],"bands":[]}');
            PRAGMA user_version = 1;
            """);
        var library = Open().Load();
        Assert.Equal(7, library.Version);
        Assert.Equal([new Material("Oak", 18.5m, true)], library.Standards.Materials);
        Assert.Equal([new EdgeBand("Thin", 0.4m)], library.Standards.Bands);
        Assert.Equal("B", library.Standards.Board.Name);
        Assert.Equal(new JointStandards(), library.Standards.Joints);
        Open().Save(library.Standards with { Joints = new() { TopBottom = JointType.Cam } }, 7);
        Assert.Equal(JointType.Cam, Open().Load().Standards.Joints.TopBottom);

        // A program from before joints would lose them when it saves, so it must not be able to open the library.
        using var connection = new SqliteConnection($"Data Source={FilePath};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA user_version";
        Assert.Equal(9L, command.ExecuteScalar());
    }

    private static FittingModel Hinge => new(HardwareKind.HingeFull, "hinge.stl", ModelFormat.Stl, new ModelData([1, 2, 3]))
    {
        Unit = ModelUnit.Meter, TurnX = 1, TurnY = 2, TurnZ = 3, Offset = new(1.5m, -2m, 0.25m),
    };

    [Fact]
    public void Models_of_fittings_are_kept_with_their_settings()
    {
        var store = Open();
        var version = store.Load().Version;
        var saved = store.SaveModels([Hinge], version);
        Assert.Equal(version + 1, saved.Version);
        Assert.Equal([Hinge], Open().Load().Models);

        // Saving the standards keeps the models, and the models keep the standards.
        Open().Save(saved.Standards with { DoorGap = 4m }, saved.Version);
        Assert.Equal([Hinge], Open().Load().Models);
        var leg = Hinge with { Kind = HardwareKind.Leg, Name = "leg.obj", Format = ModelFormat.Obj };
        Open().SaveModels([leg], Open().Load().Version);
        Assert.Equal(4m, Open().Load().Standards.DoorGap);
        Assert.Equal([leg], Open().Load().Models);

        Assert.Equal(LibraryError.Conflict, Assert.Throws<LibraryException>(() => Open().SaveModels([], version)).Error);
        Assert.Throws<ArgumentException>(() => Open().SaveModels([Hinge, Hinge], Open().Load().Version));
        Assert.Throws<ArgumentException>(() => Open().SaveModels([Hinge with { TurnX = 4 }], Open().Load().Version));
        Assert.Equal([leg], Open().Load().Models);
    }

    [Theory]
    [InlineData("UPDATE models SET kind = 'Spoon'")]
    [InlineData("UPDATE models SET kind = '7'")]
    [InlineData("UPDATE models SET settings = '{}'")]
    [InlineData("UPDATE models SET settings = 'x'")]
    [InlineData("UPDATE models SET data = x''")]
    public void A_damaged_model_makes_the_library_unavailable(string sql)
    {
        Open().SaveModels([Hinge], Open().Load().Version);
        Sql(sql);
        Assert.Equal(LibraryError.Unavailable, Assert.Throws<LibraryException>(() => Open().Load()).Error);
    }

    [Fact]
    public void The_memory_library_keeps_models_too()
    {
        var store = new MemoryLibraryStore();
        var saved = store.SaveModels([Hinge], 0);
        Assert.Equal([Hinge], store.Save(saved.Standards, saved.Version).Models);
    }

    [Fact]
    public void An_exported_library_imports_identically()
    {
        var file = _folder.File("x.furnlib");
        LibraryFile.Export(file, Unusual);
        Assert.Equal(Unusual, LibraryFile.Import(file));
        Assert.Equal([file], Directory.GetFiles(_folder.Path));
    }

    [Theory]
    [InlineData("", ProjectFileError.Damaged)]
    [InlineData("{}", ProjectFileError.Damaged)]
    [InlineData("""{"furnitureLibrary": 9}""", ProjectFileError.NewerVersion)]
    [InlineData("""{"furnitureLibrary": 1, "standards": {}}""", ProjectFileError.Damaged)]
    public void An_unusable_import_is_reported(string text, ProjectFileError expected)
    {
        var file = _folder.File("x.furnlib");
        File.WriteAllText(file, text);
        Assert.Equal(expected, Assert.Throws<ProjectFileException>(() => LibraryFile.Import(file)).Error);
    }
}
