using System.IO;
using System.Text;
using Furniture.App.ViewModels;
using Furniture.Output.Drawings;
using Furniture.Storage;
using Xunit;

namespace Furniture.App.Tests;

public sealed class CuttingTests : IDisposable
{
    private readonly FakeDialogs _dialogs = new();
    private readonly MainViewModel _vm;
    private readonly string _folder = Directory.CreateTempSubdirectory("furniture-test-").FullName;

    public CuttingTests() =>
        _vm = new(_dialogs, new RecoveryStore(Path.Combine(Path.GetTempPath(), "furniture-test-unused")));

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private CuttingViewModel Open()
    {
        _vm.ShowCuttingCommand.Execute(null);
        return _dialogs.Cutting!;
    }

    // The cabinet of section 5.3: 2 633 176 mm² of Board 18 and 569 936 mm² of Back 3, each on a sheet of 2800 × 2070.
    // Waste: 1 - 3 203 112 / 11 592 000 = 72.4 %.
    [Fact]
    public void The_menu_opens_a_page_for_every_sheet()
    {
        var cutting = Open();
        Assert.Equal("2 sheets, waste 72.4 %", cutting.Summary);
        Assert.Equal("Untitled - Cutting plan", cutting.Title);
        Assert.Equal(2, cutting.Pages.Count);
        Assert.Equal((297m, 210m), (cutting.Pages[0].Width, cutting.Pages[0].Height));
        var texts = cutting.Pages[1].Shapes.OfType<TextShape>().Select(t => t.Text).ToList();
        Assert.Contains("Back 3 (3)", texts);
        Assert.Contains(texts, t => t is "796 × 716" or "716 × 796"); // the back has no grain, so it may be turned

        cutting.Paper = cutting.PaperOptions[1];
        Assert.Equal((420m, 297m), (cutting.Pages[0].Width, cutting.Pages[0].Height));
    }

    [Fact]
    public void Kerf_and_trim_are_standards()
    {
        var field = _vm.StandardFields.Single(f => f.Id == "SheetTrim").Field;
        field.BeginEdit();
        field.Text = "0";
        field.EndEdit();
        Assert.Equal(0m, Open().Plan.Trim);
    }

    [Fact]
    public void The_plan_is_saved_as_pdf()
    {
        var cutting = Open();
        _dialogs.ExportPath = Path.Combine(_folder, "cutting.pdf");
        cutting.SavePdfCommand.Execute(null);
        Assert.StartsWith("%PDF-1.7", Encoding.ASCII.GetString(File.ReadAllBytes(_dialogs.ExportPath)[..8]));
        Assert.Equal("Exported to cutting.pdf.", cutting.Notice);
    }
}
