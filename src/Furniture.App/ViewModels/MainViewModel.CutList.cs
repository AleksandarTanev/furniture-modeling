using System.IO;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Furniture.App.Resources;
using Furniture.Core.Cabinets;
using Furniture.Cutting;
using Furniture.Output;
using Furniture.Output.Drawings;

namespace Furniture.App.ViewModels;

/// <summary>Totals of the cut list, and its export.</summary>
public sealed partial class MainViewModel
{
    [ObservableProperty]
    private string _cutListTotals = "";

    private CutList CutList => CutList.From(_document.Parts, _document.Parameters, _document.Standards);

    [RelayCommand]
    private void ExportCsv() => Export("csv");

    [RelayCommand]
    private void ExportExcel() => Export("xlsx");

    private void Export(string extension)
    {
        CommitEdits();
        if (_dialogs.PickExport($"{ProjectName} - {Text.Get("CutListTitle")}", extension) is not { } path) return;

        try
        {
            var sheets = CutListTable.Of(CutList, Words);
            if (extension == "xlsx")
            {
                using var file = File.Create(path);
                XlsxWriter.Write(file, sheets);
            }
            else
            {
                // With a byte order mark, Excel reads the letters correctly.
                File.WriteAllText(path, CsvWriter.Write(sheets), new UTF8Encoding(true));
            }

            Notice = string.Format(Text.Get("Exported"), Path.GetFileName(path));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _dialogs.ShowError(string.Format(Text.Get("ExportFailed"), e.Message));
        }
    }

    /// <summary>The drawings of the cabinet as it is now. Later changes do not change an open drawing window.</summary>
    [RelayCommand]
    private void ShowDrawings()
    {
        CommitEdits();
        try
        {
            _dialogs.ShowDrawings(new DrawingsViewModel(
                CabinetDrawing.From(_document.Parts, _document.Parameters, _document.Standards), ProjectName, SelectedPartId,
                _dialogs, Fonts()));
        }
        catch (Exception e) when (e is IOException or InvalidDataException)
        {
            _dialogs.ShowError(string.Format(Text.Get("DrawingsFontMissing"), e.Message));
        }
    }

    /// <summary>Labels of the cabinet as it is now.</summary>
    [RelayCommand]
    private void ShowLabels()
    {
        CommitEdits();
        try
        {
            _dialogs.ShowLabels(new LabelsViewModel(
                CabinetDrawing.From(_document.Parts, _document.Parameters, _document.Standards), ProjectName, SelectedPartId,
                _dialogs, Fonts()));
        }
        catch (Exception e) when (e is IOException or InvalidDataException)
        {
            _dialogs.ShowError(string.Format(Text.Get("DrawingsFontMissing"), e.Message));
        }
    }

    /// <summary>The cutting plan of the cabinet as it is now.</summary>
    [RelayCommand]
    private void ShowCutting()
    {
        CommitEdits();
        try
        {
            _dialogs.ShowCutting(new CuttingViewModel(
                SheetLayout.Calculate(_document.Parts, _document.Standards),
                CabinetDrawing.From(_document.Parts, _document.Parameters, _document.Standards), ProjectName, _dialogs, Fonts()));
        }
        catch (Exception e) when (e is IOException or InvalidDataException)
        {
            _dialogs.ShowError(string.Format(Text.Get("DrawingsFontMissing"), e.Message));
        }
    }

    /// <summary>The fonts of drawings. Tests can give others.</summary>
    internal Func<Furniture.Output.Pdf.DrawingFonts> Fonts { get; set; } = () => Furniture.Output.Pdf.DrawingFonts.Windows;

    private CutListWords Words => new(
        c => Text.Get("Column" + c), r => ToRow(r).Name, g => Text.Get("Grain" + g),
        h => Text.Get("Hardware" + h.Kind) + (h.Length is { } length ? " " + Format(length) : ""),
        Text.Get("CutListTitle"), Text.Get("MaterialsTitle"), Text.Get("BandsTitle"), Text.Get("HardwareHeading").TrimEnd(':'));

    private void ShowCutListTotals()
    {
        var list = CutList;
        CutListTotals = string.Join("    ", list.Materials.Select(m =>
                string.Format(Text.Get("MaterialTotal"), m.Material.Name, m.Parts, Format(Math.Round(m.Area / 1_000_000m, 2))))
            .Concat(list.Bands.Select(b => string.Format(Text.Get("BandTotal"), b.Band.Name, Format(Math.Round(b.Length / 1000m, 2))))));
    }
}
