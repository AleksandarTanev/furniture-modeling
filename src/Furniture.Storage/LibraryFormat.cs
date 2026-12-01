using System.Text.Json;
using System.Text.Json.Nodes;
using Furniture.Core.Cabinets;

namespace Furniture.Storage;

/// <summary>The JSON of the library. Uses the same description of standards as project files.</summary>
internal static class LibraryFormat
{
    private const int CurrentVersion = 3;

    public static string Serialize(WorkshopStandards library) => new JsonObject
    {
        ["furnitureLibrary"] = CurrentVersion,
        ["standards"] = JsonNode.Parse(ProjectFormat.SerializeStandards(library)),
    }.ToJsonString(new JsonSerializerOptions { WriteIndented = true });

    public static WorkshopStandards Deserialize(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var version = document.RootElement.GetProperty("furnitureLibrary").GetInt32();
            if (version > CurrentVersion) throw new ProjectFileException(ProjectFileError.NewerVersion);

            return ProjectFormat.DeserializeStandards(document.RootElement.GetProperty("standards").GetRawText());
        }
        catch (Exception e) when (e is not ProjectFileException and not OutOfMemoryException)
        {
            throw new ProjectFileException(ProjectFileError.Damaged, e);
        }
    }

    /// <summary>The rules without the lists, which have their own tables.</summary>
    public static string SerializeRules(WorkshopStandards s) =>
        ProjectFormat.SerializeStandards(s with { Materials = new([]), Bands = new([]) });

    public static WorkshopStandards DeserializeRules(string json) => ProjectFormat.DeserializeStandards(json);
}
