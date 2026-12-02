using System.IO;
using System.Text;
using Furniture.App.ViewModels;
using Furniture.Core.Parts;
using Furniture.Output.Drawings;
using Furniture.Storage;
using Xunit;

namespace Furniture.App.Tests;

public sealed class LabelsTests : IDisposable
{
    private readonly FakeDialogs _dialogs = new();
    private readonly MainViewModel _vm;
    private readonly string _folder = Directory.CreateTempSubdirectory("furniture-test-").FullName;

    public LabelsTests() =>
        _vm = new(_dialogs, new RecoveryStore(Path.Combine(Path.GetTempPath(), "furniture-test-unused")));

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private LabelsViewModel Open()
    {
        _vm.ShowLabelsCommand.Execute(null);
        return _dialogs.Labels!;
    }

    [Fact]
    public void The_menu_opens_a_label_for_every_part_on_a4_sheets()
    {
        var labels = Open();
        Assert.Equal($"{_vm.Parts.Count} labels on 1 sheets", labels.Summary);
        Assert.Equal("Untitled - Labels", labels.Title);
        Assert.Equal((210m, 297m), (labels.Pages[0].Width, labels.Pages[0].Height));
        Assert.Equal("3 × 8 labels of 70 × 37 mm", labels.FormatOptions[0].Name);
    }

    [Fact]
    public void The_start_and_the_sheet_can_be_chosen()
    {
        var labels = Open();
        labels.StartText = "20";
        Assert.Equal("", labels.Error);
        Assert.Equal(2, labels.Pages.Count);

        labels.StartText = "25";
        Assert.Equal("Enter a label from 1 to 24.", labels.Error);
        Assert.Equal(2, labels.Pages.Count);

        // A sheet with fewer labels starts again at 1.
        labels.Format = labels.FormatOptions.Single(f => f.Format.Id == "105x37");
        Assert.Single(labels.Pages);
    }

    [Fact]
    public void Only_the_label_of_the_selected_part_can_be_printed()
    {
        _vm.SelectedPartId = _vm.Parts.Single(p => p.Kind == PartKind.Shelf).Id;
        var labels = Open();
        labels.OnlySelected = true;
        Assert.Equal("1 labels on 1 sheets", labels.Summary);
        Assert.Contains("Shelf", labels.Pages[0].Shapes.OfType<TextShape>().Select(t => t.Text));
    }

    [Fact]
    public void Labels_are_saved_as_pdf()
    {
        var labels = Open();
        _dialogs.ExportPath = Path.Combine(_folder, "labels.pdf");
        labels.SavePdfCommand.Execute(null);
        Assert.StartsWith("%PDF-1.7", Encoding.ASCII.GetString(File.ReadAllBytes(_dialogs.ExportPath)[..8]));
        Assert.Equal("Exported to labels.pdf.", labels.Notice);
    }
}
