using System.IO;
using System.Text;
using Furniture.App.ViewModels;
using Furniture.Core.Cabinets;
using Furniture.Core.Editing;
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

    private static List<string> Texts(DrawingPage page) => page.Shapes.OfType<TextShape>().Select(t => t.Text).ToList();

    /// <summary>A project file with the cabinet of section 5.3.</summary>
    private string Saved(string name, WorkshopStandards? standards = null)
    {
        var path = Path.Combine(_folder, name + ".furn");
        ProjectStore.Save(path, Project.From(new CabinetDocument(new(800m, 720m, 560m), standards ?? WorkshopStandards.Default)));
        return path;
    }

    // The cabinet of section 5.3: 2 633 176 mm² of Board 18 and 569 936 mm² of Back 3, each on a sheet of 2800 × 2070.
    // Waste: 1 - 3 203 112 / 11 592 000 = 72.4 %. Band 1: 8180 mm (see CutListTests).
    [Fact]
    public void The_menu_opens_the_totals_and_a_page_for_every_sheet()
    {
        var cutting = Open();
        Assert.Equal("2 sheets, waste 72.4 %", cutting.Summary);
        Assert.Equal("Untitled - Cutting plan", cutting.Title);
        Assert.Equal(3, cutting.Pages.Count);
        Assert.Equal((297m, 210m), (cutting.Pages[0].Width, cutting.Pages[0].Height));

        var totals = Texts(cutting.Pages[0]);
        Assert.Contains("Cutting plan: totals", totals);
        Assert.Contains("Board 18 (18)", totals);
        Assert.Contains("8.18 m", totals);

        var back = Texts(cutting.Pages[2]);
        Assert.Contains("Back 3 (3)", back);
        Assert.Contains(back, t => t is "796 × 716" or "716 × 796"); // the back has no grain, so it may be turned
        Assert.Contains("Cuts, in this order, after 10 is trimmed off every edge", back);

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

    // Three cabinets of section 5.3: Band 1 3 × 8180 = 24 540 mm.
    [Fact]
    public void Other_projects_are_cut_on_the_same_sheets()
    {
        var cutting = Open();
        var other = Saved("Other");
        _dialogs.OpenMany = [other, other];
        cutting.AddProjectsCommand.Execute(null);

        Assert.Equal(["1  Untitled", "2  Other", "3  Other"], cutting.Pieces.Select(p => p.Text));
        Assert.Equal(3, cutting.Plan.Pieces.Count);
        Assert.Contains("24.54 m", Texts(cutting.Pages[0]));
        Assert.Contains(cutting.Pages.Skip(1).SelectMany(Texts), t => t == "3-1");
        Assert.Equal("", cutting.RulesNotice);

        Assert.False(cutting.Pieces[0].CanRemove);
        cutting.RemovePieceCommand.Execute(cutting.Pieces[0]);
        cutting.RemovePieceCommand.Execute(cutting.Pieces[1]);
        Assert.Equal(["1  Untitled", "2  Other"], cutting.Pieces.Select(p => p.Text));
        Assert.Equal(2, cutting.Plan.Pieces.Count);
    }

    [Fact]
    public void The_open_project_is_cut_as_it_was_when_the_window_opened()
    {
        var cutting = Open();
        var field = _vm.Width;
        field.BeginEdit();
        field.Text = "900";
        field.EndEdit();
        _dialogs.OpenMany = [Saved("Other")];
        cutting.AddProjectsCommand.Execute(null);
        Assert.Equal(800m, cutting.Pieces[0].Parameters.Width);
    }

    [Fact]
    public void A_project_with_another_sheet_is_reported_and_a_damaged_one_is_refused()
    {
        var cutting = Open();
        var damaged = Path.Combine(_folder, "Damaged.furn");
        File.WriteAllText(damaged, "not a project");
        _dialogs.OpenMany = [damaged, Saved("Thin", WorkshopStandards.Default with { Kerf = 3m })];
        cutting.AddProjectsCommand.Execute(null);

        Assert.Single(_dialogs.Errors);
        Assert.Equal(["1  Untitled", "2  Thin"], cutting.Pieces.Select(p => p.Text));
        Assert.Equal("Thin: another sheet, kerf or trim in its standards. Those of Untitled are used.", cutting.RulesNotice);
        Assert.Equal(4m, cutting.Plan.Kerf);
    }

    // Cabinet 2 stands twice in the room, Cabinet 1 not at all: all designs of the project are Cabinet 1 once and Cabinet 2 twice.
    [Fact]
    public void All_designs_of_the_project_are_cut_as_often_as_they_stand_in_the_room()
    {
        _vm.NewDesignCommand.Execute(null);
        _vm.CreateRoomCommand.Execute(null);
        _vm.PlaceDesignCommand.Execute(null);
        _vm.PlaceDesignCommand.Execute(null);
        var cutting = Open();
        Assert.Equal(["1  Cabinet 2"], cutting.Pieces.Select(p => p.Text));
        cutting.AddProjectDesignsCommand.Execute(null);
        Assert.Equal(["1  Cabinet 1", "2  Cabinet 2", "3  Cabinet 2"], cutting.Pieces.Select(p => p.Text));
        Assert.Equal(3 * _vm.Parts.Count, cutting.Plan.Materials.Sum(m => m.PartCount));

        // A file with two designs brings both.
        _dialogs.Path = Path.Combine(_folder, "kitchen.furn");
        _vm.SaveAsCommand.Execute(null);
        _dialogs.OpenMany = [_dialogs.Path];
        cutting.AddProjectsCommand.Execute(null);
        Assert.Equal(["4  kitchen: Cabinet 1", "5  kitchen: Cabinet 2"], cutting.Pieces.Skip(3).Select(p => p.Text));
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
