using System.IO;
using System.Resources;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Furniture.App.Resources;
using Furniture.App.ViewModels;
using Furniture.App.Views;
using Furniture.Core.Parts;
using Furniture.Output.Drawings;
using Furniture.Storage;
using Xunit;

namespace Furniture.App.Tests;

public sealed class DrawingsTests : IDisposable
{
    private readonly FakeDialogs _dialogs = new();
    private readonly MainViewModel _vm;
    private readonly string _folder = Directory.CreateTempSubdirectory("furniture-test-").FullName;

    public DrawingsTests() =>
        _vm = new(_dialogs, new RecoveryStore(Path.Combine(Path.GetTempPath(), "furniture-test-unused")));

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private DrawingsViewModel Open()
    {
        _vm.ShowDrawingsCommand.Execute(null);
        return _dialogs.Drawings!;
    }

    private static List<string> Texts(DrawingPage page) => page.Shapes.OfType<TextShape>().Select(t => t.Text).ToList();

    [Fact]
    public void The_menu_opens_the_overall_and_assembly_drawing_and_a_page_for_every_row_of_the_part_list()
    {
        var drawings = Open();
        Assert.Equal(2 + _vm.Rows.Count, drawings.Pages.Count);
        Assert.Equal("7 pages", drawings.Summary);
        Assert.Equal("Untitled - Drawings", drawings.Title);
        Assert.All(drawings.Pages, p => Assert.Equal((297m, 210m), (p.Width, p.Height)));
        Assert.Contains("Overall drawing", Texts(drawings.Pages[0]));
        Assert.Contains("Assembly drawing", Texts(drawings.Pages[1]));
        Assert.Contains("Part 1 Side", Texts(drawings.Pages[2]));
    }

    [Fact]
    public void Either_kind_of_drawing_can_be_shown_alone()
    {
        var drawings = Open();
        drawings.Content = drawings.ContentOptions.Single(c => c.Content == DrawingContent.Cabinet);
        Assert.Equal(2, drawings.Pages.Count);
        drawings.Content = drawings.ContentOptions.Single(c => c.Content == DrawingContent.Parts);
        Assert.Equal(_vm.Rows.Count, drawings.Pages.Count);
        Assert.Contains("Page 1 of 5", Texts(drawings.Pages[0]));
    }

    [Fact]
    public void A3_makes_larger_pages()
    {
        var drawings = Open();
        drawings.Paper = drawings.PaperOptions.Single(p => p.Size == PaperSize.A3);
        Assert.All(drawings.Pages, p => Assert.Equal((420m, 297m), (p.Width, p.Height)));
    }

    [Fact]
    public void Only_the_drawing_of_the_selected_part_can_be_shown()
    {
        Assert.False(Open().HasSelection);

        _vm.SelectedPartId = _vm.Parts.Single(p => p.Kind == PartKind.Shelf).Id;
        var drawings = Open();
        Assert.True(drawings.HasSelection);
        drawings.OnlySelected = true;
        var page = Assert.Single(drawings.Pages);
        Assert.Contains("Part 3 Shelf", Texts(page));
        Assert.Contains("Page 1 of 1", Texts(page));
    }

    [Fact]
    public void Drawings_are_saved_as_pdf_and_the_project_is_not_changed()
    {
        var before = _vm.Title;
        var drawings = Open();
        _dialogs.ExportPath = Path.Combine(_folder, "drawings.pdf");
        drawings.SavePdfCommand.Execute(null);

        Assert.StartsWith("%PDF-1.7", Encoding.ASCII.GetString(File.ReadAllBytes(_dialogs.ExportPath)[..8]));
        Assert.Equal("Exported to drawings.pdf.", drawings.Notice);
        Assert.Equal(before, _vm.Title);
    }

    [Fact]
    public void A_file_that_cannot_be_written_is_reported()
    {
        var drawings = Open();
        _dialogs.ExportPath = Path.Combine(_folder, "missing", "drawings.pdf");
        drawings.SavePdfCommand.Execute(null);
        Assert.Single(_dialogs.Errors);
        Assert.Equal("", drawings.Notice);
    }

    [Fact]
    public void A_missing_font_is_reported_instead_of_a_crash()
    {
        _vm.Fonts = () => throw new FileNotFoundException("The font Arial (arial.ttf) is not installed.");
        _vm.ShowDrawingsCommand.Execute(null);
        Assert.Null(_dialogs.Drawings);
        Assert.Equal("The drawings cannot be made: The font Arial (arial.ttf) is not installed.", Assert.Single(_dialogs.Errors));
    }

    [Fact]
    public void The_program_has_every_word_of_the_drawings()
    {
        var resources = new ResourceManager("Furniture.App.Resources.Strings", typeof(Text).Assembly);
        foreach (var (key, english) in DrawingWords.EnglishWords) Assert.Equal(english, resources.GetString(key));
        foreach (var purpose in Enum.GetValues<HolePurpose>()) Assert.NotNull(resources.GetString("Purpose" + purpose));
    }

    [Fact]
    public void Holes_and_bands_have_the_colors_of_the_3d_view()
    {
        static Rgb Of(Color c) => new(c.R, c.G, c.B);
        foreach (var purpose in Enum.GetValues<HolePurpose>())
            Assert.Equal(Of(Furniture.Rendering.MarkColors.Of(purpose)), PartSheets.ColorOf(purpose));
        Assert.Equal(Of(Furniture.Rendering.MarkColors.Band), PartSheets.BandColor);
    }

    [Fact]
    public void The_window_shows_the_pages_and_follows_the_paper() => Ui.Run(vm =>
    {
        var dialogs = new FakeDialogs();
        var drawings = new DrawingsViewModel(Cabinet(vm), "Test", null, dialogs, Furniture.Output.Pdf.DrawingFonts.Windows);
        var window = new DrawingsWindow(drawings)
        {
            Left = -5000, Top = -5000, ShowInTaskbar = false, ShowActivated = false,
            WindowStartupLocation = WindowStartupLocation.Manual,
        };
        window.Show();
        Ui.Pump();
        try
        {
            var viewer = (System.Windows.Controls.DocumentViewer)window.FindName("Viewer");
            Assert.Equal(7, viewer.PageCount);
            drawings.Paper = drawings.PaperOptions[1];
            Ui.Pump();
            Assert.Equal(DrawingPageElement.Dip(420m), ((System.Windows.Documents.FixedDocument)viewer.Document).Pages[0].Child.Width,
                precision: 6);
        }
        finally
        {
            window.Close();
        }
    });

    [Fact]
    public void A_page_is_drawn_on_the_screen() => Ui.Run(vm =>
    {
        var page = new DrawingsViewModel(Cabinet(vm), "Test", null, new FakeDialogs(),
            Furniture.Output.Pdf.DrawingFonts.Windows).Pages[1];
        var element = new DrawingPageElement(page);
        element.Measure(new Size(element.Width, element.Height));
        element.Arrange(new Rect(0, 0, element.Width, element.Height));
        var bitmap = new RenderTargetBitmap((int)element.Width, (int)element.Height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(element);

        var pixels = new byte[bitmap.PixelWidth * bitmap.PixelHeight * 4];
        bitmap.CopyPixels(pixels, bitmap.PixelWidth * 4, 0);
        Assert.True(Enumerable.Range(0, pixels.Length / 4).Count(i => pixels[4 * i + 3] > 0 && pixels[4 * i] < 100) > 1000);

        // For a look at it: set FURNITURE_RENDER_FOLDER.
        if (Environment.GetEnvironmentVariable("FURNITURE_RENDER_FOLDER") is { Length: > 0 } folder)
        {
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using var file = File.Create(Path.Combine(folder, "screen-page.png"));
            encoder.Save(file);
        }
    });

    private static CabinetDrawing Cabinet(MainViewModel vm) =>
        CabinetDrawing.From(vm.Parts, new Furniture.Core.Cabinets.CabinetParameters(800m, 720m, 560m),
            Furniture.Core.Cabinets.WorkshopStandards.Default);
}
