using System.Globalization;
using System.Text.Json;
using Furniture.Core.Cabinets;
using Furniture.Core.Fittings;
using Furniture.Core.Parts;
using Furniture.Core.Sections;
using Microsoft.Data.Sqlite;

namespace Furniture.Storage;

/// <summary>
/// The materials and bands of the workshop, and the standards for new projects. The lists are in the standards.
/// A project keeps its own copy, so a change of the library never changes a project.
/// </summary>
/// <param name="Standards">Standards for new projects, with all materials and bands.</param>
/// <param name="Version">Counts the changes, to notice a change by another program.</param>
public sealed record Library(WorkshopStandards Standards, long Version)
{
    /// <summary>
    /// Models of manufacturers, at most one for each kind of fitting. Only for display, so projects do not keep a copy.
    /// </summary>
    public ValueList<FittingModel> Models { get; init; } = ValueList<FittingModel>.Empty;

    public static bool AreValid(IReadOnlyList<FittingModel> models) =>
        models.All(m => m.IsValid) && models.Select(m => m.Kind).Distinct().Count() == models.Count;
}

public enum LibraryError
{
    Unavailable,
    NewerVersion,
    Conflict,
}

public sealed class LibraryException(LibraryError error, Exception? inner = null)
    : Exception($"Library: {error}", inner)
{
    public LibraryError Error { get; } = error;
}

/// <summary>Where the library is kept. A shared server can replace the file later.</summary>
public interface ILibraryStore
{
    /// <exception cref="LibraryException">The library cannot be read.</exception>
    Library Load();

    /// <summary>Replaces the library. Fails with a conflict if it was changed since the given version.</summary>
    /// <exception cref="LibraryException">The library was not changed.</exception>
    Library Save(WorkshopStandards standards, long expectedVersion);

    /// <summary>Replaces the models of fittings, and keeps the standards. Fails with a conflict like <see cref="Save"/>.</summary>
    /// <exception cref="LibraryException">The library was not changed.</exception>
    /// <exception cref="ArgumentException">A model is not valid, or two are for the same kind.</exception>
    Library SaveModels(IReadOnlyList<FittingModel> models, long expectedVersion);
}

/// <summary>A library that is not kept, for tests and for when the file cannot be used.</summary>
public sealed class MemoryLibraryStore : ILibraryStore
{
    private Library _library = new(WorkshopStandards.Default, 0);

    public Library Load() => _library;

    public Library Save(WorkshopStandards standards, long expectedVersion) =>
        expectedVersion == _library.Version
            ? _library = new Library(standards, expectedVersion + 1) { Models = _library.Models }
            : throw new LibraryException(LibraryError.Conflict);

    public Library SaveModels(IReadOnlyList<FittingModel> models, long expectedVersion)
    {
        if (!Library.AreValid(models)) throw new ArgumentException("Invalid models", nameof(models));
        return expectedVersion == _library.Version
            ? _library = new Library(_library.Standards, expectedVersion + 1) { Models = new(models) }
            : throw new LibraryException(LibraryError.Conflict);
    }
}

/// <summary>The library in a SQLite file. Created with examples the first time.</summary>
public sealed class SqliteLibraryStore(string path) : ILibraryStore
{
    /// <summary>
    /// 2: the standards contain joints. 3: they contain fittings. The tables are the same, but an older program would lose them when it
    /// saves, so it must refuse the library.
    /// </summary>
    /// 9: models of fittings, in a table of their own.
    private const int SchemaVersion = 9;

    public Library Load() => Run(connection => Read(connection, null));

    public Library Save(WorkshopStandards standards, long expectedVersion) => Run(connection =>
    {
        if (!StandardsValidator.IsValid(standards)) throw new ArgumentException("Invalid standards", nameof(standards));

        using var transaction = connection.BeginTransaction(deferred: false);
        if (Read(connection, transaction).Version != expectedVersion) throw new LibraryException(LibraryError.Conflict);

        Write(connection, transaction, standards, expectedVersion + 1);
        var written = Read(connection, transaction);
        transaction.Commit();
        return written;
    });

    public Library SaveModels(IReadOnlyList<FittingModel> models, long expectedVersion)
    {
        if (!Library.AreValid(models)) throw new ArgumentException("Invalid models", nameof(models));

        return Run(connection =>
        {
            using var transaction = connection.BeginTransaction(deferred: false);
            if (Read(connection, transaction).Version != expectedVersion) throw new LibraryException(LibraryError.Conflict);

            Execute(connection, transaction, "DELETE FROM models");
            foreach (var m in models)
                Execute(connection, transaction, "INSERT INTO models (kind, name, format, data, settings) VALUES ($a, $b, $c, $d, $e)",
                    m.Kind.ToString(), m.Name, m.Format.ToString(), m.Data.ToArray(), JsonSerializer.Serialize(new ModelSettings(
                        m.Unit.ToString(), m.TurnX, m.TurnY, m.TurnZ, m.Offset.X, m.Offset.Y, m.Offset.Z)));
            Execute(connection, transaction, "UPDATE settings SET value = $a WHERE name = 'version'",
                (expectedVersion + 1).ToString(CultureInfo.InvariantCulture));
            var written = Read(connection, transaction);
            transaction.Commit();
            return written;
        });
    }

    private sealed record ModelSettings(string Unit, int TurnX, int TurnY, int TurnZ, decimal X, decimal Y, decimal Z);

    private Library Run(Func<SqliteConnection, Library> action)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
            {
                DataSource = path, Pooling = false, DefaultTimeout = 5,
            }.ToString());
            connection.Open();
            Prepare(connection);
            return action(connection);
        }
        catch (Exception e) when (e is SqliteException or IOException or UnauthorizedAccessException
            or InvalidDataException or FormatException or OverflowException or InvalidCastException
            or System.Text.Json.JsonException)
        {
            throw new LibraryException(LibraryError.Unavailable, e);
        }
    }

    private static void Prepare(SqliteConnection connection)
    {
        // Immediate, so that two programs started together do not both create the library.
        using var transaction = connection.BeginTransaction(deferred: false);
        var version = (long)Scalar(connection, transaction, "PRAGMA user_version")!;
        if (version > SchemaVersion) throw new LibraryException(LibraryError.NewerVersion);
        if (version == 0)
        {
            Execute(connection, transaction, """
                CREATE TABLE materials (
                    position INTEGER PRIMARY KEY, name TEXT NOT NULL, thickness TEXT NOT NULL, has_grain INTEGER NOT NULL);
                CREATE TABLE bands (position INTEGER PRIMARY KEY, name TEXT NOT NULL, thickness TEXT NOT NULL);
                CREATE TABLE settings (name TEXT PRIMARY KEY, value TEXT NOT NULL);
                """);
            Write(connection, transaction, WorkshopStandards.Default, 1);
        }

        if (version < 9)
            Execute(connection, transaction, """
                CREATE TABLE models (
                    kind TEXT PRIMARY KEY, name TEXT NOT NULL, format TEXT NOT NULL, data BLOB NOT NULL, settings TEXT NOT NULL);
                """);

        if (version < SchemaVersion) Execute(connection, transaction, $"PRAGMA user_version = {SchemaVersion}");

        transaction.Commit();
    }

    private static void Write(SqliteConnection c, SqliteTransaction t, WorkshopStandards s, long version)
    {
        Execute(c, t, "DELETE FROM materials; DELETE FROM bands; DELETE FROM settings;");
        foreach (var m in s.Materials)
            Execute(c, t, "INSERT INTO materials (name, thickness, has_grain) VALUES ($a, $b, $c)",
                m.Name, Format(m.Thickness), m.HasGrain ? 1 : 0);
        foreach (var b in s.Bands)
            Execute(c, t, "INSERT INTO bands (name, thickness) VALUES ($a, $b)", b.Name, Format(b.Thickness));
        Execute(c, t, "INSERT INTO settings VALUES ('version', $a), ('standards', $b)",
            version.ToString(CultureInfo.InvariantCulture), LibraryFormat.SerializeRules(s));
    }

    private static Library Read(SqliteConnection c, SqliteTransaction? t)
    {
        var materials = Query(c, t, "SELECT name, thickness, has_grain FROM materials ORDER BY position",
            r => new Material(r.GetString(0), Parse(r.GetString(1)), r.GetInt64(2) != 0));
        var bands = Query(c, t, "SELECT name, thickness FROM bands ORDER BY position",
            r => new EdgeBand(r.GetString(0), Parse(r.GetString(1))));
        var version = long.Parse(Setting("version"), CultureInfo.InvariantCulture);
        var standards = LibraryFormat.DeserializeRules(Setting("standards")) with
        {
            Materials = new(materials), Bands = new(bands),
        };
        var models = Query(c, t, "SELECT kind, name, format, data, settings FROM models ORDER BY kind", r =>
        {
            var settings = JsonSerializer.Deserialize<ModelSettings>(r.GetString(4)) ?? throw new InvalidDataException("Model");
            return new FittingModel(
                EnumOf<HardwareKind>(r.GetString(0)), r.GetString(1), EnumOf<ModelFormat>(r.GetString(2)),
                new ModelData((byte[])r.GetValue(3)))
            {
                Unit = EnumOf<ModelUnit>(settings.Unit), TurnX = settings.TurnX, TurnY = settings.TurnY, TurnZ = settings.TurnZ,
                Offset = new Point3(settings.X, settings.Y, settings.Z),
            };
        });
        return StandardsValidator.IsValid(standards) && Library.AreValid(models)
            ? new Library(standards, version) { Models = new(models) }
            : throw new InvalidDataException("Invalid library");

        string Setting(string name) =>
            Scalar(c, t, $"SELECT value FROM settings WHERE name = '{name}'") as string
            ?? throw new InvalidDataException("Missing setting");
    }

    private static T EnumOf<T>(string name) where T : struct, Enum =>
        Enum.TryParse<T>(name, out var value) && Enum.IsDefined(value) && !char.IsDigit(name[0])
            ? value : throw new InvalidDataException($"Unknown {typeof(T).Name}: {name}");

    private static string Format(decimal value) => value.ToString(CultureInfo.InvariantCulture);

    private static decimal Parse(string value) => decimal.Parse(value, NumberStyles.Number, CultureInfo.InvariantCulture);

    private static SqliteCommand Command(SqliteConnection c, SqliteTransaction? t, string sql, object[] values)
    {
        var command = c.CreateCommand();
        command.CommandText = sql;
        command.Transaction = t;
        for (var i = 0; i < values.Length; i++) command.Parameters.AddWithValue("$" + (char)('a' + i), values[i]);
        return command;
    }

    private static void Execute(SqliteConnection c, SqliteTransaction? t, string sql, params object[] values)
    {
        using var command = Command(c, t, sql, values);
        command.ExecuteNonQuery();
    }

    private static object? Scalar(SqliteConnection c, SqliteTransaction? t, string sql)
    {
        using var command = Command(c, t, sql, []);
        return command.ExecuteScalar();
    }

    private static List<T> Query<T>(SqliteConnection c, SqliteTransaction? t, string sql, Func<SqliteDataReader, T> read)
    {
        using var command = Command(c, t, sql, []);
        using var reader = command.ExecuteReader();
        var result = new List<T>();
        while (reader.Read()) result.Add(read(reader));
        return result;
    }
}

/// <summary>The exported library: a JSON file that another PC can import.</summary>
public static class LibraryFile
{
    public const string Extension = ".furnlib";
    private const int MaxBytes = 16 * 1024 * 1024;

    /// <exception cref="IOException">The file cannot be written.</exception>
    public static void Export(string path, WorkshopStandards library)
    {
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporary, LibraryFormat.Serialize(library));
            File.Move(temporary, path, overwrite: true);
        }
        catch
        {
            RecoveryStore.TryDelete(temporary);
            throw;
        }
    }

    /// <exception cref="IOException">The file cannot be read.</exception>
    /// <exception cref="ProjectFileException">The file is damaged or from a newer version.</exception>
    public static WorkshopStandards Import(string path)
    {
        if (new FileInfo(path).Length > MaxBytes) throw new ProjectFileException(ProjectFileError.Damaged);
        return LibraryFormat.Deserialize(File.ReadAllText(path));
    }
}
