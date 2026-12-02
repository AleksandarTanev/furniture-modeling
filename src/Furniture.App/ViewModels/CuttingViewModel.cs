using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Furniture.App.Resources;
using Furniture.Core.Cabinets;
using Furniture.Core.Editing;
using Furniture.Core.Parts;
using Furniture.Cutting;
using Furniture.Output.Drawings;
using Furniture.Output.Pdf;
using Furniture.Storage;

namespace Furniture.App.ViewModels;

/// <summary>
/// A piece of furniture in the cutting plan: the open project as it was when the window opened, or a project file that
/// was added.
/// </summary>
/// <param name="Number">From 1, as on the pages.</param>
/// <param name="CanRemove">The open project stays in the plan.</param>
public sealed record CuttingPieceRow(
    int Number, string Name, IReadOnlyList<Part> Parts, CabinetParameters Parameters, WorkshopStandards Standards, bool CanRemove)
{
    public string Text => $"{Number}  {Name}";

    public static CuttingPieceRow Of(int number, string name, CabinetDocument d, bool canRemove) =>
        new(number, name, d.Parts, d.Parameters, d.Standards, canRemove);

    /// <summary>One design of a project.</summary>
    public static CuttingPieceRow Of(int number, string name, CabinetDocument d, DesignId design, bool canRemove) =>
        new(number, name, d.PartsOf(design), d.Designs.First(x => x.Id == design).Parameters, d.Standards, canRemove);
}

/// <summary>
/// The cutting plan of the cabinet as it was when the window opened, and of other projects that were added: totals and
/// one page for each sheet. The sheet, kerf and trim are those of the open project. Nothing here changes a project.
/// </summary>
public sealed partial class CuttingViewModel : ObservableObject
{
    private readonly SheetRules _rules;
    private readonly IDialogs _dialogs;
    private readonly DrawingFonts _fonts;
    private readonly DateTimeOffset _created = DateTimeOffset.Now;

    [ObservableProperty]
    private IReadOnlyList<DrawingPage> _pages = [];

    [ObservableProperty]
    private string _notice = "";

    [ObservableProperty]
    private string _summary = "";

    [ObservableProperty]
    private string _rulesNotice = "";

    [ObservableProperty]
    private CuttingPlan _plan = null!;

    public CuttingViewModel(CabinetDocument document, string projectName, IDialogs dialogs, DrawingFonts fonts)
    {
        _rules = SheetRules.From(document.Standards);
        ProjectName = projectName;
        _dialogs = dialogs;
        _fonts = fonts;
        _paper = PaperOptions[0];
        var name = document.Designs.Count > 1 ? document.Design.Name : projectName;
        Pieces.Add(CuttingPieceRow.Of(1, name, document, canRemove: false));

        // Each design as often as it stands in the room, and at least once.
        _project = document.Designs.SelectMany(d => Enumerable.Repeat(d, Math.Max(1, document.Room?.Instances.Count(i => i.Design == d.Id) ?? 0)))
            .Select(d => CuttingPieceRow.Of(0, d.Name, document, d.Id, canRemove: true)).ToList();
        Update();
    }

    /// <summary>The designs of the project, as they were when the window opened.</summary>
    private readonly IReadOnlyList<CuttingPieceRow> _project;

    /// <summary>Cuts every design of the project: as many times as it stands in the room, at least once.</summary>
    [RelayCommand]
    private void AddProjectDesigns()
    {
        Pieces.Clear();
        foreach (var (row, i) in _project.Select((r, i) => (r, i)))
            Pieces.Add(row with { Number = i + 1, CanRemove = i > 0 });
        Update();
    }

    public string ProjectName { get; }

    public string Title => $"{ProjectName} - {Text.Get("CuttingTitle")}";

    public ObservableCollection<CuttingPieceRow> Pieces { get; } = [];

    public IReadOnlyList<PaperOption> PaperOptions { get; } =
        [new(Text.Get("PaperA4"), PaperSize.A4), new(Text.Get("PaperA3"), PaperSize.A3)];

    public PaperOption Paper
    {
        get => _paper;
        set
        {
            if (value is null || !SetProperty(ref _paper, value)) return;
            Update();
        }
    }

    private PaperOption _paper;

    /// <summary>Adds the cabinets of other project files. The same file twice is two cabinets.</summary>
    [RelayCommand]
    private void AddProjects()
    {
        var added = false;
        foreach (var path in _dialogs.PickOpenMany())
        {
            try
            {
                // Every design of the file, named after the file and the design if it has several.
                var document = ProjectStore.Load(path).ToDocument();
                var file = Path.GetFileNameWithoutExtension(path);
                foreach (var design in document.Designs)
                    Pieces.Add(CuttingPieceRow.Of(Pieces.Count + 1, document.Designs.Count > 1 ? $"{file}: {design.Name}" : file,
                        document, design.Id, canRemove: true));
                added = true;
            }
            catch (ProjectFileException e)
            {
                _dialogs.ShowError(string.Format(CultureInfo.CurrentCulture, Text.Get("File" + e.Error), path));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                _dialogs.ShowError(string.Format(CultureInfo.CurrentCulture, Text.Get("FileCannotOpen"), path, e.Message));
            }
        }

        if (added) Update();
    }

    [RelayCommand]
    private void RemovePiece(CuttingPieceRow? row)
    {
        if (row is not { CanRemove: true } || !Pieces.Remove(row)) return;
        var rows = Pieces.Select((p, i) => p with { Number = i + 1 }).ToList();
        Pieces.Clear();
        foreach (var r in rows) Pieces.Add(r);
        Update();
    }

    private void Update()
    {
        Plan = SheetLayout.Calculate(
            Pieces.Select(p => new CuttingPiece(p.Name, p.Parts, p.Standards.PreMilling)).ToList(), _rules);
        var planPieces = Pieces.Select(p => PlanPiece.From(p.Name, p.Parts, p.Parameters, p.Standards))
            .ToList();
        var project = string.Join(", ", Pieces.Select(p => p.Name).Distinct());
        var info = new SheetInfo(project, _paper.Size, _created.LocalDateTime.ToString("d", CultureInfo.CurrentCulture));
        Pages = CuttingSheets.Layout(Plan, planPieces, info, DrawingsViewModel.Words, _fonts);
        Summary = CuttingSheets.Describe(Plan, DrawingsViewModel.Words);

        var other = Pieces.Skip(1).Where(p => SheetRules.From(p.Standards) != _rules).Select(p => p.Name).Distinct().ToList();
        RulesNotice = other.Count == 0 ? ""
            : string.Format(CultureInfo.CurrentCulture, Text.Get("CuttingOtherRules"), string.Join(", ", other), ProjectName);
    }

    [RelayCommand]
    private void SavePdf()
    {
        if (_dialogs.PickExport($"{ProjectName} - {Text.Get("CuttingTitle")}", "pdf") is not { } path) return;

        try
        {
            using (var file = File.Create(path)) PdfWriter.Write(file, Pages, _fonts, Title, _created);
            Notice = string.Format(CultureInfo.CurrentCulture, Text.Get("Exported"), Path.GetFileName(path));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _dialogs.ShowError(string.Format(CultureInfo.CurrentCulture, Text.Get("ExportFailed"), e.Message));
        }
    }
}
