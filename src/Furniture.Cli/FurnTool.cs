using System.Globalization;
using Furniture.Core.Drawings;
using Furniture.Output;
using Furniture.Output.Drawings;
using Furniture.Output.Pdf;
using Furniture.Core.Sections;
using Furniture.Core.Templates;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Furniture.Core.Cabinets;
using Furniture.Core.Editing;
using Furniture.Cutting;
using Furniture.Storage;

namespace Furniture.Cli;

/// <summary>The command-line tool. Everything it changes goes through the commands of Core.</summary>
public sealed class FurnTool(TextWriter output, TextReader input, ILibraryStore library, ProjectLocks locks)
{
    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private static readonly JsonSerializerOptions CompactJson = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>Returns the exit code: 0 done, 1 not possible, 2 wrong usage, 3 unexpected.</summary>
    public int Run(string[] args)
    {
        try
        {
            switch (args)
            {
                case [] or ["help"] or ["--help"] or ["-h"]:
                    output.WriteLine(Messages.Help);
                    return 0;
                case ["new", var file]:
                    return New(file, null);
                case ["new", var file, "--template", var template]:
                    return New(file, template);
                case ["show", var file]:
                    return Write(Result(file, Load(file).ToDocument()));
                case ["show", var file, "--brief"]:
                    return Write(Result(file, Load(file).ToDocument(), brief: true), compact: true);
                case ["apply", var file, var commands, .. var options]
                    when options.Distinct().Count() == options.Length && options.All(o => o is "--try" or "--brief"):
                    return Apply(file, commands, save: !options.Contains("--try"), options.Contains("--brief"));
                case ["export", var file, "--format", "json"]:
                    return ExportJson(file);
                case ["export", var file, "--format", "csv"]:
                    return ExportCsv(file);
                case ["export", var file, "--format", "xlsx", var target]:
                    return ExportXlsx(file, target);
                case ["drawings", var file, var target, .. var options] when DrawingOptions(options) is { } o:
                    return Drawings(file, target, o.Paper, o.Content);
                case ["labels", var file, var target, .. var options] when LabelOptions(options) is { } l:
                    return Labels(file, target, l.Format, l.Start, l.Outlines);
                case ["cutting", .. var rest] when CuttingOptions(rest) is { } c:
                    return c.Target is null ? Cutting(c.Files) : CuttingPdf(c.Files, c.Target, c.Paper);
                default:
                    return Fail(2, "usage", "Wrong usage. Run \"furn help\".", null);
            }
        }
        catch (ToolException e)
        {
            return Fail(1, e.Code, e.Message, e.Command);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException
            or InvalidDataException)
        {
            return Fail(1, "fileAccess", e.Message, null);
        }
        catch (Exception e)
        {
            return Fail(3, "unexpected", e.ToString(), null);
        }
    }

    private int New(string file, string? templateId)
    {
        var template = templateId is null ? null : CabinetTemplate.All.FirstOrDefault(t => t.Id == templateId)
            ?? throw new ToolException("templateNotFound", $"There is no template \"{templateId}\". The templates are: "
                + string.Join(", ", CabinetTemplate.All.Select(t => t.Id)) + ".");
        CheckExtension(file);
        using var reserved = Lock(file);
        if (File.Exists(file)) throw new ToolException("fileExists", "This file already exists. Choose another name.");

        var library = LoadLibrary();
        CabinetParameters cabinet;
        try
        {
            cabinet = template?.Create(library) ?? new CabinetParameters(800m, 720m, 560m);
        }
        catch (CabinetCommandException e)
        {
            throw new ToolException(CommandReader.Camel(e.Error.ToString()),
                "The template cannot be built with the standards of the library: " + Messages.Of(e.Error, library));
        }

        var document = new CabinetDocument(cabinet, library);
        ProjectStore.Save(file, Project.From(document));
        return Write(Result(file, document));
    }

    private int Apply(string file, string commands, bool save, bool brief)
    {
        // Read before the lock is taken, so that waiting for input does not block the program.
        var json = commands == "-" ? input.ReadToEnd() : ReadCommands(commands);

        using var reserved = Lock(file);
        var before = FileStamp.Of(file);
        var document = Load(file).ToDocument();
        var start = document.CurrentState;
        var count = new CommandReader(document, LoadLibrary()).Execute(json);
        var changed = !ReferenceEquals(start, document.CurrentState);
        if (save && changed)
        {
            if (FileStamp.Of(file) != before)
                throw new ToolException("fileChanged", "Another program has just changed this file. Nothing was saved.");
            ProjectStore.Save(file, Project.From(document));
        }

        var result = Result(file, document, brief);
        result.Insert(1, "commands", count);
        result.Insert(2, "saved", save && changed);
        return Write(result, compact: brief);
    }

    private int ExportJson(string file)
    {
        var document = Load(file).ToDocument();
        return Write(new JsonObject
        {
            ["ok"] = true,
            ["partList"] = new JsonArray(
                PartList.From(document.Parts, document.Standards).Select(r => (JsonNode?)ProjectView.Row(r)).ToArray()),
        });
    }

    private int ExportCsv(string file)
    {
        output.Write(CsvWriter.Write(Sheets(Load(file).ToDocument())));
        return 0;
    }

    private int ExportXlsx(string file, string target)
    {
        if (!target.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase))
            throw new ToolException("badName", "The Excel file must end with .xlsx.");
        if (File.Exists(target)) throw new ToolException("fileExists", "This file already exists. Choose another name.");

        var sheets = Sheets(Load(file).ToDocument());
        using (var stream = File.Create(target)) XlsxWriter.Write(stream, sheets);
        return Write(new JsonObject { ["ok"] = true, ["file"] = Path.GetFullPath(target) });
    }

    /// <summary>--paper a4|a3 and --only cabinet|parts, each at most once, or null.</summary>
    private static (PaperSize Paper, DrawingContent Content)? DrawingOptions(string[] options)
    {
        var (paper, content) = (PaperSize.A4, DrawingContent.All);
        var seen = new HashSet<string>();
        for (var i = 0; i < options.Length; i += 2)
        {
            if (i + 1 >= options.Length || !seen.Add(options[i])) return null;
            switch (options[i], options[i + 1])
            {
                case ("--paper", "a4"): paper = PaperSize.A4; break;
                case ("--paper", "a3"): paper = PaperSize.A3; break;
                case ("--only", "cabinet"): content = DrawingContent.Cabinet; break;
                case ("--only", "parts"): content = DrawingContent.Parts; break;
                default: return null;
            }
        }

        return (paper, content);
    }

    /// <summary>--sheet id, --start n and --outlines, each at most once, or null.</summary>
    private static (LabelFormat Format, int Start, bool Outlines)? LabelOptions(string[] options)
    {
        var (format, start, outlines) = (LabelFormat.All[0], 1, false);
        var seen = new HashSet<string>();
        for (var i = 0; i < options.Length; i++)
        {
            if (!seen.Add(options[i])) return null;
            switch (options[i])
            {
                case "--outlines":
                    outlines = true;
                    break;
                case "--sheet" when i + 1 < options.Length && LabelFormat.All.FirstOrDefault(f => f.Id == options[i + 1]) is { } f:
                    format = f;
                    i++;
                    break;
                case "--start" when i + 1 < options.Length
                    && int.TryParse(options[i + 1], NumberStyles.None, CultureInfo.InvariantCulture, out var n):
                    start = n;
                    i++;
                    break;
                default:
                    return null;
            }
        }

        return (format, start, outlines);
    }

    private int Labels(string file, string target, LabelFormat format, int start, bool outlines)
    {
        if (!target.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
            throw new ToolException("badName", "The PDF file must end with .pdf.");
        if (start < 1 || start > format.PerSheet)
            throw new ToolException("badStart", $"--start must be from 1 to {format.PerSheet} for this sheet.");
        if (File.Exists(target)) throw new ToolException("fileExists", "This file already exists. Choose another name.");

        var document = Load(file).ToDocument();
        var fonts = DrawingFonts.Windows;
        var labels = LabelSheets.Labels(PartDrawings.From(document.Parts, document.Standards));
        var pages = LabelSheets.Layout(labels, format, start, outlines, Path.GetFileNameWithoutExtension(file),
            DrawingWords.English, fonts);
        using (var stream = File.Create(target))
            PdfWriter.Write(stream, pages, fonts, Path.GetFileNameWithoutExtension(file), DateTimeOffset.Now);
        return Write(new JsonObject
        {
            ["ok"] = true, ["file"] = Path.GetFullPath(target), ["labels"] = labels.Count, ["sheets"] = pages.Count,
        });
    }

    /// <summary>Project files, then a PDF file or none, and --paper; or null.</summary>
    private static (List<string> Files, string? Target, PaperSize Paper)? CuttingOptions(string[] args)
    {
        var paper = PaperSize.A4;
        var positional = new List<string>();
        var paperSeen = false;
        for (var i = 0; i < args.Length; i++)
        {
            if (args[i] != "--paper") { positional.Add(args[i]); continue; }
            if (paperSeen || i + 1 >= args.Length) return null;
            paperSeen = true;
            switch (args[++i])
            {
                case "a4": paper = PaperSize.A4; break;
                case "a3": paper = PaperSize.A3; break;
                default: return null;
            }
        }

        if (positional.Count == 0 || positional.Any(a => a.StartsWith("--", StringComparison.Ordinal))) return null;
        var target = positional.Count > 1 && !positional[^1].EndsWith(ProjectStore.Extension, StringComparison.OrdinalIgnoreCase)
            ? positional[^1] : null;
        if (target is null && paperSeen) return null;
        return (target is null ? positional : positional[..^1], target, paper);
    }

    /// <summary>The cabinets of the files, as pieces of one plan with the sheet, kerf and trim of the first.</summary>
    private static (CuttingPlan Plan, List<PlanPiece> Pieces, List<string> OtherRules) PlanOf(List<string> files)
    {
        var documents = files.Select(f => (Name: Path.GetFileNameWithoutExtension(f), Document: Load(f).ToDocument())).ToList();
        var rules = SheetRules.From(documents[0].Document.Standards);
        var plan = SheetLayout.Calculate(
            documents.Select(d => new CuttingPiece(d.Name, d.Document.Parts, d.Document.Standards.PreMilling)).ToList(), rules);
        var pieces = documents.Select(d => PlanPiece.From(d.Name, d.Document.Parts, d.Document.Parameters, d.Document.Standards)).ToList();
        var other = documents.Skip(1).Where(d => SheetRules.From(d.Document.Standards) != rules).Select(d => d.Name).Distinct().ToList();
        return (plan, pieces, other);
    }

    private int Cutting(List<string> files)
    {
        var (plan, pieces, other) = PlanOf(files);
        static JsonNode Percent(decimal waste) => ProjectView.N(Math.Round(waste * 100m, 1));
        var bands = pieces.SelectMany(p => p.CutList.Bands).GroupBy(b => b.Band);
        var hardware = pieces.SelectMany(p => p.CutList.Hardware).GroupBy(h => (h.Kind, h.Length));
        return Write(new JsonObject
        {
            ["ok"] = true,
            ["pieces"] = new JsonArray(files.Select((f, i) => (JsonNode)new JsonObject
            {
                ["piece"] = i + 1, ["file"] = Path.GetFullPath(f), ["parts"] = plan.Pieces[i].Parts.Count,
            }).ToArray()),
            ["sheets"] = plan.SheetCount,
            ["waste"] = Percent(plan.Waste),
            ["sheetLength"] = ProjectView.N(plan.SheetLength), ["sheetWidth"] = ProjectView.N(plan.SheetWidth),
            ["kerf"] = ProjectView.N(plan.Kerf), ["sheetTrim"] = ProjectView.N(plan.Trim),
            ["otherRules"] = new JsonArray(other.Select(o => (JsonNode)o).ToArray()),
            ["materials"] = new JsonArray(plan.Materials.Select(m => (JsonNode)new JsonObject
            {
                ["material"] = m.Material.Name, ["thickness"] = ProjectView.N(m.Material.Thickness),
                ["parts"] = m.PartCount, ["waste"] = Percent(m.Waste),
                ["sheets"] = new JsonArray(m.Sheets.Select(sheet => (JsonNode)new JsonObject
                {
                    ["waste"] = Percent(1m - sheet.PartArea / (plan.SheetLength * plan.SheetWidth)),
                    ["parts"] = new JsonArray(sheet.Parts.Select(p => (JsonNode)new JsonObject
                    {
                        ["piece"] = p.Piece + 1, ["part"] = ProjectView.RefOf(p.Part),
                        ["number"] = CuttingSheets.LabelOf(pieces, p.Piece, p.Part.Id, DrawingWords.English),
                        ["x"] = ProjectView.N(p.X), ["y"] = ProjectView.N(p.Y),
                        ["length"] = ProjectView.N(p.Length), ["width"] = ProjectView.N(p.Width), ["turned"] = p.Turned,
                    }).ToArray()),
                    ["cuts"] = new JsonArray(sheet.Cuts.Select(c => (JsonNode)new JsonObject
                    {
                        ["direction"] = c.Direction == CutDirection.Across ? "across" : "along",
                        ["size"] = ProjectView.N(c.Size),
                        ["position"] = ProjectView.N(c.Position), ["from"] = ProjectView.N(c.From), ["to"] = ProjectView.N(c.To),
                    }).ToArray()),
                }).ToArray()),
            }).ToArray()),
            ["bands"] = new JsonArray(bands.Select(g => (JsonNode)new JsonObject
            {
                ["band"] = g.Key.Name, ["edges"] = g.Sum(b => b.Edges), ["length"] = ProjectView.N(g.Sum(b => b.Length)),
            }).ToArray()),
            ["hardware"] = new JsonArray(hardware.Select(g => (JsonNode)new JsonObject
            {
                ["kind"] = CommandReader.Camel(g.Key.Kind.ToString()),
                ["length"] = g.Key.Length is { } l ? ProjectView.N(l) : null,
                ["quantity"] = g.Sum(h => h.Quantity),
            }).ToArray()),
            ["notPlaced"] = new JsonArray(plan.NotPlaced.Select(p => (JsonNode)new JsonObject
            {
                ["piece"] = p.Piece + 1, ["part"] = ProjectView.RefOf(p.Part),
            }).ToArray()),
        });
    }

    private int CuttingPdf(List<string> files, string target, PaperSize paper)
    {
        if (!target.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
            throw new ToolException("badName", "The PDF file must end with .pdf.");
        if (File.Exists(target)) throw new ToolException("fileExists", "This file already exists. Choose another name.");

        var (plan, pieces, _) = PlanOf(files);
        var fonts = DrawingFonts.Windows;
        var now = DateTimeOffset.Now;
        var name = string.Join(", ", pieces.Select(p => p.Name).Distinct());
        var pages = CuttingSheets.Layout(plan, pieces,
            new SheetInfo(name, paper, now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)), DrawingWords.English, fonts);
        using (var stream = File.Create(target))
            PdfWriter.Write(stream, pages, fonts, name, now);
        return Write(new JsonObject
        {
            ["ok"] = true, ["file"] = Path.GetFullPath(target), ["sheets"] = plan.SheetCount, ["pages"] = pages.Count,
        });
    }

    private int Drawings(string file, string target, PaperSize paper, DrawingContent content)
    {
        if (!target.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
            throw new ToolException("badName", "The PDF file must end with .pdf.");
        if (File.Exists(target)) throw new ToolException("fileExists", "This file already exists. Choose another name.");

        var document = Load(file).ToDocument();
        var fonts = DrawingFonts.Windows;
        var now = DateTimeOffset.Now;
        var cabinet = CabinetDrawing.From(document.Parts, document.Parameters, document.Standards);
        var pages = DrawingSet.Layout(cabinet, content,
            new SheetInfo(Path.GetFileNameWithoutExtension(file), paper, now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
            DrawingWords.English, fonts);
        using (var stream = File.Create(target))
            PdfWriter.Write(stream, pages, fonts, Path.GetFileNameWithoutExtension(file), now);
        return Write(new JsonObject
        {
            ["ok"] = true, ["file"] = Path.GetFullPath(target),
            ["partDrawings"] = content == DrawingContent.Cabinet ? 0 : cabinet.Drawings.Count, ["pages"] = pages.Count,
        });
    }

    /// <summary>The cut list in the words of the tool: English, and the names of "show".</summary>
    private static IReadOnlyList<Sheet> Sheets(CabinetDocument document) => CutListTable.Of(
        CutList.From(document.Parts, document.Parameters, document.Standards),
        new CutListWords(c => c, r => r.Name ?? ProjectView.KindName(r.Kind), ProjectView.Grain,
            h => CommandReader.Camel(h.Kind.ToString()) + (h.Length is { } l ? " " + Messages.Format(l) : ""),
            "Cut list", "Materials", "Bands", "Hardware"));

    /// <summary>A text that a spreadsheet would take for a formula gets a quote in front.</summary>
    private static string Quote(string text)
    {
        if (text.Length > 0 && "=+-@\t\r".Contains(text[0])) text = "'" + text;
        return text.IndexOfAny([',', '"', '\n', '\r']) < 0 ? text : "\"" + text.Replace("\"", "\"\"") + "\"";
    }

    private JsonObject Result(string file, CabinetDocument document, bool brief = false) => new()
    {
        ["ok"] = true,
        ["file"] = Path.GetFullPath(file),
        ["project"] = ProjectView.Describe(document, LoadLibrary(), brief),
    };

    private static string ReadCommands(string file) =>
        File.Exists(file)
            ? File.ReadAllText(file)
            : throw new ToolException("commandsNotFound", $"The file with the commands does not exist: {file}");

    private static Project Load(string file)
    {
        if (!File.Exists(file)) throw new ToolException("fileNotFound", $"The project does not exist: {file}");

        try
        {
            return ProjectStore.Load(file);
        }
        catch (ProjectFileException e)
        {
            throw e.Error == ProjectFileError.NewerVersion
                ? new ToolException("newerVersion", "This project was made with a newer version of the program.")
                : new ToolException("damaged", "This file is damaged or is not a furniture project.");
        }
    }

    private IDisposable Lock(string file) => locks.TryLock(file)
        ?? throw new ToolException("projectOpen",
            "This project is open in the furniture program or used by another tool. Ask the user to close it there first.");

    /// <summary>If the library cannot be used, the examples are used, as in the program.</summary>
    private WorkshopStandards LoadLibrary()
    {
        try
        {
            return library.Load().Standards;
        }
        catch (LibraryException)
        {
            return WorkshopStandards.Default;
        }
    }

    private static void CheckExtension(string file)
    {
        if (!string.Equals(Path.GetExtension(file), ProjectStore.Extension, StringComparison.OrdinalIgnoreCase))
            throw new ToolException("badName", $"The name of a project must end with {ProjectStore.Extension}.");
    }

    private int Write(JsonObject result, bool compact = false)
    {
        output.WriteLine(result.ToJsonString(compact ? CompactJson : Json));
        return 0;
    }

    private int Fail(int exitCode, string code, string message, int? command)
    {
        var error = new JsonObject { ["code"] = code, ["message"] = message };
        if (command is not null) error["command"] = command;
        Write(new JsonObject { ["ok"] = false, ["error"] = error });
        return exitCode;
    }
}

internal static class Program
{
    private static int Main(string[] args)
    {
        // UTF-8 without a mark at the start, which would not be valid JSON.
        var utf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
        using var output = new StreamWriter(Console.OpenStandardOutput(), utf8);
        using var input = new StreamReader(Console.OpenStandardInput(), utf8);
        return new FurnTool(
            output, input, new SqliteLibraryStore(DataFolder.Library), new ProjectLocks(DataFolder.Locks)).Run(args);
    }
}
