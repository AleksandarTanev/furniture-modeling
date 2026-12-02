using System.Globalization;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Furniture.App.Resources;
using Furniture.Core.Parts;
using Furniture.Output.Drawings;
using Furniture.Output.Pdf;

namespace Furniture.App.ViewModels;

public sealed record PaperOption(string Name, PaperSize Size);

public sealed record ContentOption(string Name, DrawingContent Content);

/// <summary>
/// The part drawings of the cabinet as it was when the window opened: pages to look at, print and save as PDF.
/// Nothing here changes the project.
/// </summary>
public sealed partial class DrawingsViewModel : ObservableObject
{
    private readonly CabinetDrawing _cabinet;
    private readonly PartId? _selected;
    private readonly IDialogs _dialogs;
    private readonly DrawingFonts _fonts;
    private readonly DateTimeOffset _created = DateTimeOffset.Now;

    [ObservableProperty]
    private IReadOnlyList<DrawingPage> _pages = [];

    [ObservableProperty]
    private string _summary = "";

    [ObservableProperty]
    private string _notice = "";

    public DrawingsViewModel(CabinetDrawing cabinet, string projectName, PartId? selected, IDialogs dialogs, DrawingFonts fonts)
    {
        _cabinet = cabinet;
        ProjectName = projectName;
        _selected = selected is { } id && cabinet.Parts.Any(p => p.Id == id) ? id : null;
        _dialogs = dialogs;
        _fonts = fonts;
        _paper = PaperOptions[0];
        _content = ContentOptions[0];
        Update();
    }

    public IReadOnlyList<ContentOption> ContentOptions { get; } =
    [
        new(Text.Get("DrawingsAll"), DrawingContent.All), new(Text.Get("DrawingsCabinet"), DrawingContent.Cabinet),
        new(Text.Get("DrawingsParts"), DrawingContent.Parts),
    ];

    /// <summary>Which drawings are shown. Only the selected part shows its part drawing alone.</summary>
    public ContentOption Content
    {
        get => _content;
        set
        {
            if (value is null || !SetProperty(ref _content, value)) return;
            Update();
        }
    }

    private ContentOption _content;

    public string ProjectName { get; }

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

    public bool HasSelection => _selected is not null;

    /// <summary>Only the drawing of the selected part, to make it again.</summary>
    public bool OnlySelected
    {
        get => _onlySelected;
        set
        {
            if (!SetProperty(ref _onlySelected, value && HasSelection)) return;
            Update();
        }
    }

    private bool _onlySelected;

    public string Title => $"{ProjectName} - {Text.Get("DrawingsTitle")}";

    public static DrawingWords Words { get; } = new(
        Text.Get,
        d => d.Name ?? Text.Get("Part" + d.Kind),
        s => Text.Get("Side" + s).ToLower(CultureInfo.CurrentCulture),
        p => Text.Get("Purpose" + p),
        g => Text.Get("Grain" + g),
        MainViewModel.Format,
        h => Text.Get("Hardware" + h.Kind) + (h.Length is { } length ? " " + MainViewModel.Format(length) : ""));

    private void Update()
    {
        var info = new SheetInfo(ProjectName, _paper.Size, _created.LocalDateTime.ToString("d", CultureInfo.CurrentCulture));
        Pages = _onlySelected
            ? DrawingSet.Layout(_cabinet, DrawingContent.Parts, info, Words, _fonts,
                _cabinet.Drawings.Where(d => d.Parts.Contains(_selected!.Value)).ToList())
            : DrawingSet.Layout(_cabinet, _content.Content, info, Words, _fonts);
        Summary = string.Format(CultureInfo.CurrentCulture, Text.Get("DrawingsCount"), Pages.Count);
    }

    [RelayCommand]
    private void SavePdf()
    {
        if (_dialogs.PickExport($"{ProjectName} - {Text.Get("DrawingsTitle")}", "pdf") is not { } path) return;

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
