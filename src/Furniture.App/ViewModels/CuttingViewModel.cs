using System.Globalization;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Furniture.App.Resources;
using Furniture.Cutting;
using Furniture.Output.Drawings;
using Furniture.Output.Pdf;

namespace Furniture.App.ViewModels;

/// <summary>
/// The cutting plan of the cabinet as it was when the window opened: one page for each sheet. Nothing here changes the
/// project.
/// </summary>
public sealed partial class CuttingViewModel : ObservableObject
{
    private readonly CabinetDrawing _cabinet;
    private readonly IDialogs _dialogs;
    private readonly DrawingFonts _fonts;
    private readonly DateTimeOffset _created = DateTimeOffset.Now;

    [ObservableProperty]
    private IReadOnlyList<DrawingPage> _pages = [];

    [ObservableProperty]
    private string _notice = "";

    public CuttingViewModel(CuttingPlan plan, CabinetDrawing cabinet, string projectName, IDialogs dialogs, DrawingFonts fonts)
    {
        Plan = plan;
        _cabinet = cabinet;
        ProjectName = projectName;
        _dialogs = dialogs;
        _fonts = fonts;
        _paper = PaperOptions[0];
        Summary = CuttingSheets.Describe(plan, DrawingsViewModel.Words);
        Update();
    }

    public CuttingPlan Plan { get; }

    public string ProjectName { get; }

    public string Title => $"{ProjectName} - {Text.Get("CuttingTitle")}";

    /// <summary>Such as "2 sheets, waste 27.5 %".</summary>
    public string Summary { get; }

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

    private void Update()
    {
        var info = new SheetInfo(ProjectName, _paper.Size, _created.LocalDateTime.ToString("d", CultureInfo.CurrentCulture));
        Pages = CuttingSheets.Layout(Plan, _cabinet, info, DrawingsViewModel.Words, _fonts);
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
