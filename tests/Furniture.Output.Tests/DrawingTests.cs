using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using Furniture.Core.Cabinets;
using Furniture.Core.Drawings;
using Furniture.Core.Editing;
using Furniture.Core.Parts;
using Furniture.Output.Drawings;
using Furniture.Output.Pdf;
using Xunit;

namespace Furniture.Output.Tests;

public class DrawingTests
{
    private static DrawingFonts Fonts => DrawingFonts.Windows;

    private static CabinetDocument Example() =>
        new(new CabinetParameters(800m, 720m, 560m), WorkshopStandards.Default);

    private static IReadOnlyList<DrawingPage> Pages(CabinetDocument document, PaperSize paper = PaperSize.A4) =>
        PartSheets.Layout(PartDrawings.From(document.Parts, document.Standards), new SheetInfo("Kitchen", paper, "2026-12-02"),
            DrawingWords.English, Fonts);

    private static IEnumerable<string> Texts(DrawingPage page) => page.Shapes.OfType<TextShape>().Select(t => t.Text);

    // ---- Font ----

    [Fact]
    public void Arial_has_latin_and_cyrillic_letters_and_the_signs_of_the_drawings()
    {
        Assert.All("AzЖщØ×—".Select(c => (int)c), c => Assert.NotEqual(0, Fonts.Regular.GlyphOf(c)));
        Assert.Equal(0, Fonts.Regular.GlyphOf(0xE000)); // a private character
    }

    [Fact]
    public void Text_is_as_wide_as_the_font_says()
    {
        // Digits of Arial are 0.556 em wide, as in Helvetica.
        Assert.Equal(22.2m, Math.Round(Fonts.Width("0000", 10m), 1));
        Assert.True(Fonts.Width("Part", 3m, bold: true) > Fonts.Width("Part", 3m));
    }

    [Fact]
    public void A_subset_keeps_the_glyph_numbers_and_widths_and_is_much_smaller()
    {
        var used = "Side 720 × 560".Select(c => Fonts.Regular.GlyphOf(c)).ToList();
        var subset = TrueTypeFont.Load(Fonts.Regular.Subset(used));

        Assert.Equal(Fonts.Regular.GlyphCount, subset.GlyphCount);
        Assert.Equal(used.Select(Fonts.Regular.AdvanceOf), used.Select(subset.AdvanceOf));
        Assert.True(Fonts.Regular.Subset(used).Length < 200_000);
    }

    // ---- PDF ----

    private static byte[] Pdf(IReadOnlyList<DrawingPage> pages)
    {
        using var stream = new MemoryStream();
        PdfWriter.Write(stream, pages, Fonts, "Kitchen", new DateTimeOffset(2026, 12, 2, 10, 0, 0, TimeSpan.FromHours(2)));
        return stream.ToArray();
    }

    [Fact]
    public void The_table_of_a_pdf_file_points_at_its_objects()
    {
        var pdf = Pdf(Pages(Example()));
        var text = Encoding.Latin1.GetString(pdf);
        Assert.StartsWith("%PDF-1.7\n", text);
        Assert.EndsWith("%%EOF\n", text);

        var start = int.Parse(Regex.Match(text, @"startxref\n(\d+)\n%%EOF\n$").Groups[1].Value, CultureInfo.InvariantCulture);
        Assert.StartsWith("xref\n", text[start..]);
        var offsets = Regex.Matches(text[start..], @"(\d{10}) 00000 n ").Select(m => int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture)).ToList();
        Assert.NotEmpty(offsets);
        for (var i = 0; i < offsets.Count; i++) Assert.StartsWith($"{i + 1} 0 obj\n", text[offsets[i]..]);
        Assert.Contains("/Type /Pages /Count 5 ", text);
    }

    [Fact]
    public void Pages_are_landscape_in_points()
    {
        var a4 = Encoding.Latin1.GetString(Pdf(Pages(Example())));
        Assert.Contains("/MediaBox [0 0 841.89 595.276]", a4);
        var a3 = Encoding.Latin1.GetString(Pdf(Pages(Example(), PaperSize.A3)));
        Assert.Contains("/MediaBox [0 0 1190.551 841.89]", a3);
    }

    [Fact]
    public void Text_can_be_found_and_copied_from_the_file()
    {
        // The table back to Unicode maps every glyph of the text to its letter.
        var text = Encoding.Latin1.GetString(Pdf(Pages(Example())));
        var maps = Regex.Matches(text, @"stream\n(.*?)\nendstream", RegexOptions.Singleline)
            .Select(m => Inflate(Encoding.Latin1.GetBytes(m.Groups[1].Value)))
            .Where(s => s.Contains("beginbfchar")).ToList();
        var letters = maps.SelectMany(m => Regex.Matches(m, @"<[0-9A-F]{4}> <([0-9A-F]+)>"))
            .Select(m => Encoding.BigEndianUnicode.GetString(Convert.FromHexString(m.Groups[1].Value))).ToHashSet();
        Assert.Superset("Side720×5".Select(c => c.ToString()).ToHashSet(), letters);
    }

    private static string Inflate(byte[] data)
    {
        try
        {
            using var zlib = new ZLibStream(new MemoryStream(data), CompressionMode.Decompress);
            using var reader = new StreamReader(zlib, Encoding.Latin1);
            return reader.ReadToEnd();
        }
        catch (InvalidDataException)
        {
            return "";
        }
    }

    // ---- Layout ----

    private static FaceView View(decimal width, decimal height)
    {
        var part = Example().Parts[0];
        return PartDrawings.ViewOf(part, PartFace.High) with { Width = width, Height = height };
    }

    // Each view needs 31 mm beside it and 34 mm above and below it for dimensions and names.
    [Fact]
    public void The_scale_is_the_largest_standard_one_that_fits()
    {
        // 2200 high: 1:10 needs 220 + 34; 1:20 needs 110 + 34 = 144 of 184.
        Assert.Equal((20, true), PartSheets.ScaleFor([View(580m, 2200m)], 164m, 184m));
        // Two of 964 x 580: side by side at 1:10 they need 2 × (96.4 + 31) = 254.8; above each other 127.4 × 184.
        Assert.Equal((10, false), PartSheets.ScaleFor([View(964m, 580m), View(964m, 580m)], 164m, 184m));
        Assert.Equal((1, true), PartSheets.ScaleFor([View(100m, 50m)], 164m, 184m));
    }

    [Theory]
    [InlineData(new[] { 37.0, 280.0, 523.0 }, "37 to 523, every 243")]
    [InlineData(new[] { 37.0, 280.0, 524.0 }, "37, 280, 524")]
    [InlineData(new[] { 9.0, 711.0 }, "9, 711")]
    [InlineData(new[] { 96.5 }, "96.5")]
    public void Positions_with_equal_steps_are_written_short(double[] values, string text) =>
        Assert.Equal(text, PartSheets.ListOf(values.Select(v => (decimal)v).ToList(), DrawingWords.English));

    [Fact]
    public void Every_drawing_has_a_page_with_its_sizes_and_a_page_number()
    {
        var pages = Pages(Example());
        Assert.Equal(5, pages.Count);
        Assert.All(pages, p => Assert.Equal((297m, 210m), (p.Width, p.Height)));

        var side = Texts(pages[0]).ToList();
        Assert.Contains("Part 1 Side", side);
        Assert.Contains("720 × 560", side); // finished
        Assert.Contains("720 × 559", side); // cut
        Assert.Contains("front: Band 1 (1)", side);
        Assert.Contains("Kitchen", side);
        Assert.Contains("Page 1 of 5", side);
        Assert.Contains("No holes or grooves.", side);
        Assert.Contains("Page 5 of 5", Texts(pages[4]));
    }

    [Fact]
    public void The_table_gives_every_hole_from_the_named_edges()
    {
        var document = Example();
        var side = document.Parts.Single(p => p.Slot.Role == PartRole.LeftSide);
        Assert.Null(document.Execute(new SetOperation(side.Id, new Hole(OperationId.New(), PartFace.High, new(100m), new(37m), 5m, 12m))));
        Assert.Null(document.Execute(new SetOperation(side.Id, new Hole(OperationId.New(), PartFace.High, new(100m), new(37m, true), 5m, 12m))));

        var texts = Texts(Pages(document)[0]).ToList();
        Assert.Contains("View A: x from the front edge, y from the bottom edge", texts);
        Assert.Contains("2× Ø5 × 12 own", texts);
        Assert.Contains("x 37, 523", texts);
        Assert.Contains("y 100", texts);
    }

    [Fact]
    public void A_long_table_continues_on_the_next_page()
    {
        var document = Example();
        var side = document.Parts.Single(p => p.Slot.Role == PartRole.LeftSide);
        for (var i = 0; i < 80; i++)
        {
            var hole = new Hole(OperationId.New(), PartFace.High, new(20m + 8m * i), new(20m + 6m * i), 5m, 10m);
            Assert.Null(document.Execute(new SetOperation(document.Parts.Single(p => p.Id == side.Id).Id, hole)));
        }

        var pages = Pages(document);
        Assert.True(pages.Count > 5);
        Assert.Contains("Part 1 Side (continued)", Texts(pages[1]));
        var rows = pages.Take(pages.Count - 4).SelectMany(Texts).Count(t => t.StartsWith("1× Ø5 × 10", StringComparison.Ordinal));
        Assert.Equal(80, rows);
    }

    [Fact]
    public void Shapes_stay_inside_the_paper()
    {
        foreach (var paper in new[] { PaperSize.A4, PaperSize.A3 })
            foreach (var page in Pages(Example(), paper))
                foreach (var shape in page.Shapes)
                {
                    var (x, y) = shape switch
                    {
                        LineShape l => (Math.Max(l.X1, l.X2), Math.Max(l.Y1, l.Y2)),
                        RectShape r => (r.X + r.Width, r.Y + r.Height),
                        CircleShape c => (c.X + c.Radius, c.Y + c.Radius),
                        TextShape t => (t.X, t.Y),
                        _ => (0m, 0m),
                    };
                    Assert.InRange(x, 0m, page.Width);
                    Assert.InRange(y, 0m, page.Height);
                }
    }

    // ---- Overall and assembly ----

    private static IReadOnlyList<DrawingPage> CabinetPages(CabinetDocument document) =>
        CabinetSheets.Layout(CabinetDrawing.From(document.Parts, document.Parameters, document.Standards),
            new SheetInfo("Kitchen", PaperSize.A4, "2026-12-02"), DrawingWords.English, Fonts);

    // Each view needs 32 mm beside it and 30 mm above and below it. Front 800 × 720 and side 581 × 720 next to each other,
    // top 800 × 581 below: at 1:10 they are 80 + 32 + 58.1 + 32 = 202.1 wide; at 1:20 133.05 wide and
    // 36 + 30 + 29.05 + 30 = 125.05 high.
    [Fact]
    public void The_views_of_the_cabinet_get_the_largest_scale_that_fits() =>
        Assert.Equal(20, CabinetSheets.ScaleFor([[(800m, 720m), (581m, 720m)], [(800m, 581m)]], 164m, 184m));

    [Fact]
    public void The_overall_drawing_gives_the_outside_and_the_body()
    {
        // Doors 18 in front and back 3 behind: 560 + 21 = 581 deep.
        var texts = Texts(CabinetPages(Example())[0]).ToList();
        Assert.Contains("Overall drawing", texts);
        Assert.Contains("800 × 720 × 581", texts);
        Assert.Contains("800 × 720 × 560", texts);
        Assert.Contains("4", texts); // the doors, by the number of their part drawing
        Assert.Contains("581", texts);
        Assert.Contains("Page 1 of 2", texts);
    }

    [Fact]
    public void A_base_adds_to_the_outside_height()
    {
        var document = Example();
        Assert.Null(document.Execute(new SetStandards(document.Standards with
        {
            Fittings = document.Standards.Fittings with { Base = Core.Fittings.BaseType.Legs },
        })));
        var height = 720m + document.Standards.Fittings.BaseHeight;
        var texts = Texts(CabinetPages(document)[0]).ToList();
        Assert.Contains($"800 × {height} × 581", texts);
        Assert.Contains(document.Standards.Fittings.BaseHeight.ToString(CultureInfo.InvariantCulture) + " high", texts);
    }

    [Fact]
    public void The_assembly_drawing_has_clear_sizes_and_the_parts()
    {
        // 18 + 764 + 18 across, and 333 below and above the shelf (see CabinetViewTests).
        var texts = Texts(CabinetPages(Example())[1]).ToList();
        Assert.Contains("Assembly drawing", texts);
        Assert.Equal(2, texts.Count(t => t == "333"));
        Assert.Contains("764", texts);
        Assert.Contains("720 × 560 × 18", texts);
        Assert.Contains("796 × 716 × 3", texts);
        Assert.Contains("Back 3", texts);
        Assert.DoesNotContain("Hardware", texts);
        foreach (var label in new[] { "1", "2", "3", "5" }) Assert.Contains(label, texts);
    }

    [Fact]
    public void All_drawings_are_numbered_together()
    {
        var document = Example();
        var pages = DrawingSet.Layout(CabinetDrawing.From(document.Parts, document.Parameters, document.Standards),
            DrawingContent.All, new SheetInfo("Kitchen", PaperSize.A4, "2026-12-02"), DrawingWords.English, Fonts);
        Assert.Equal(7, pages.Count);
        Assert.Contains("Page 3 of 7", Texts(pages[2]));
        Assert.Contains("Part 1 Side", Texts(pages[2]));
    }
}
