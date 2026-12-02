using System.Globalization;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Furniture.App.Resources;
using Furniture.Core.Parts;
using Furniture.Output.Drawings;
using Furniture.Output.Pdf;

namespace Furniture.App.ViewModels;

public sealed record LabelFormatOption(string Name, LabelFormat Format);

/// <summary>
/// Labels for the parts of the cabinet as it was when the window opened, on A4 sheets of sticky labels.
/// Nothing here changes the project.
/// </summary>
public sealed partial class LabelsViewModel : ObservableObject
{
    private readonly IReadOnlyList<PartLabel> _labels;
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

    [ObservableProperty]
    private string _error = "";

    public LabelsViewModel(CabinetDrawing cabinet, string projectName, PartId? selected, IDialogs dialogs, DrawingFonts fonts)
    {
        _labels = LabelSheets.Labels(cabinet.Drawings);
        ProjectName = projectName;
        _selected = selected is { } id && cabinet.Parts.Any(p => p.Id == id) ? id : null;
        _dialogs = dialogs;
        _fonts = fonts;
        FormatOptions = LabelFormat.All.Select(f => new LabelFormatOption(LabelSheets.Describe(f, DrawingsViewModel.Words), f)).ToList();
        _format = FormatOptions[0];
        Update();
    }

    public string ProjectName { get; }

    public string Title => $"{ProjectName} - {Text.Get("LabelsTitle")}";

    public IReadOnlyList<LabelFormatOption> FormatOptions { get; }

    public LabelFormatOption Format
    {
        get => _format;
        set
        {
            if (value is null || !SetProperty(ref _format, value)) return;
            if (_start > value.Format.PerSheet) StartText = "1";
            Update();
        }
    }

    private LabelFormatOption _format;

    /// <summary>The first free label of the first sheet, from 1, counted by rows.</summary>
    public string StartText
    {
        get => _startText;
        set
        {
            if (!SetProperty(ref _startText, value)) return;
            if (int.TryParse(value, NumberStyles.None, CultureInfo.CurrentCulture, out var start)
                && start >= 1 && start <= _format.Format.PerSheet)
            {
                _start = start;
                Error = "";
                Update();
            }
            else Error = string.Format(CultureInfo.CurrentCulture, Text.Get("LabelsStartInvalid"), _format.Format.PerSheet);
        }
    }

    private string _startText = "1";
    private int _start = 1;

    public bool Outlines
    {
        get => _outlines;
        set
        {
            if (!SetProperty(ref _outlines, value)) return;
            Update();
        }
    }

    private bool _outlines;

    public bool HasSelection => _selected is not null;

    /// <summary>Only the label of the selected part, to make it again.</summary>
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

    private void Update()
    {
        var labels = _onlySelected ? _labels.Where(l => l.Part == _selected).ToList() : _labels;
        Pages = LabelSheets.Layout(labels, _format.Format, _start, _outlines, ProjectName, DrawingsViewModel.Words, _fonts);
        Summary = string.Format(CultureInfo.CurrentCulture, Text.Get("LabelsCount"), labels.Count, Pages.Count);
    }

    [RelayCommand]
    private void SavePdf()
    {
        if (_dialogs.PickExport($"{ProjectName} - {Text.Get("LabelsTitle")}", "pdf") is not { } path) return;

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
