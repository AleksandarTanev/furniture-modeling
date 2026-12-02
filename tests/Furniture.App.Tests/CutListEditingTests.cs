using System.IO;
using System.IO.Compression;
using System.Text;
using Furniture.App.ViewModels;
using Furniture.Storage;
using Xunit;

namespace Furniture.App.Tests;

public sealed class CutListEditingTests : IDisposable
{
    private readonly FakeDialogs _dialogs = new();
    private readonly MainViewModel _vm;
    private readonly string _folder = Directory.CreateTempSubdirectory("furniture-test-").FullName;

    public CutListEditingTests() =>
        _vm = new(_dialogs, new RecoveryStore(Path.Combine(Path.GetTempPath(), "furniture-test-unused")));

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void The_part_list_shows_grain_bands_and_totals()
    {
        var door = _vm.Rows.Single(r => r.Name == "Door");
        Assert.Equal(("Along the length", "Band 1: 2 long, 2 short"), (door.Grain, door.Bands));
        Assert.Equal("Band 1: 1 long, 0 short", _vm.Rows.Single(r => r.Name == "Side").Bands);
        Assert.Equal("", _vm.Rows.Single(r => r.Name == "Back").Bands);

        // Worked out by hand in CutListTests: 2 633 176 and 569 936 mm2, 8180 mm.
        Assert.Equal($"Board 18: 7 parts, {2.63m} m²    Back 3: 1 parts, {0.57m} m²    Band 1: {8.18m} m", _vm.CutListTotals);
    }

    [Fact]
    public void Csv_is_written_with_a_byte_order_mark_and_the_words_of_the_program()
    {
        _dialogs.ExportPath = Path.Combine(_folder, "list.csv");
        _vm.ExportCsvCommand.Execute(null);
        var bytes = File.ReadAllBytes(_dialogs.ExportPath);
        Assert.Equal([0xEF, 0xBB, 0xBF], bytes[..3]);
        var text = Encoding.UTF8.GetString(bytes[3..]);
        Assert.StartsWith("Cut list\r\nNo.,Part,Qty,Material,Thickness,Finished length,", text);
        Assert.Contains("\r\nEdge bands\r\n", text);
        Assert.Equal("Exported to list.csv.", _vm.Notice);
    }

    [Fact]
    public void Excel_is_written_with_four_sheets()
    {
        _dialogs.ExportPath = Path.Combine(_folder, "list.xlsx");
        _vm.ExportExcelCommand.Execute(null);
        using var zip = ZipFile.OpenRead(_dialogs.ExportPath);
        Assert.Equal(4, zip.Entries.Count(e => e.FullName.StartsWith("xl/worksheets/")));
    }

    [Fact]
    public void Cancelling_writes_nothing_and_an_error_is_shown()
    {
        _vm.ExportCsvCommand.Execute(null);
        Assert.Empty(Directory.GetFiles(_folder));
        _dialogs.ExportPath = Path.Combine(_folder, "missing", "list.csv");
        _vm.ExportCsvCommand.Execute(null);
        Assert.Contains("could not be written", _dialogs.Errors.Single());
    }

    [Fact]
    public void Exporting_changes_nothing()
    {
        _dialogs.ExportPath = Path.Combine(_folder, "list.xlsx");
        _vm.ExportExcelCommand.Execute(null);
        Assert.False(_vm.IsModified);
        Assert.False(_vm.UndoCommand.CanExecute(null));
    }
}
