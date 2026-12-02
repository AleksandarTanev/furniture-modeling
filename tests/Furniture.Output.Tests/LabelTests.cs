using Furniture.Core.Cabinets;
using Furniture.Core.Drawings;
using Furniture.Core.Editing;
using Furniture.Core.Joints;
using Furniture.Core.Parts;
using Furniture.Output.Drawings;
using Furniture.Output.Pdf;
using Xunit;

namespace Furniture.Output.Tests;

public class LabelTests
{
    private static DrawingFonts Fonts => DrawingFonts.Windows;

    /// <summary>800 x 720 x 560 with dowels, so that the sides are drilled as mirror images (1a and 1b).</summary>
    private static CabinetDocument Example()
    {
        var document = new CabinetDocument(new CabinetParameters(800m, 720m, 560m), WorkshopStandards.Default);
        Assert.Null(document.Execute(new SetStandards(document.Standards with
        {
            Joints = new JointStandards { TopBottom = JointType.Dowel },
        })));
        return document;
    }

    private static IReadOnlyList<PartLabel> Labels(CabinetDocument document) =>
        LabelSheets.Labels(PartDrawings.From(document.Parts, document.Standards));

    [Fact]
    public void Every_part_has_one_label_with_the_number_of_its_drawing()
    {
        var document = Example();
        var labels = Labels(document);
        Assert.Equal(document.Parts.Select(p => p.Id.Value).Order(), labels.Select(l => l.Part.Value).Order());

        var drawings = PartDrawings.From(document.Parts, document.Standards);
        foreach (var label in labels) Assert.Contains(label.Part, Assert.Single(drawings, d => d.Label == label.Drawing.Label).Parts);
        Assert.Equal(["1a", "1b", "2", "2", "3", "4", "4", "5"], labels.Select(l => l.Drawing.Label));
        Assert.Equal([1, 1, 1, 2, 1, 1, 2, 1], labels.Select(l => l.Index));
    }

    [Fact]
    public void A_label_has_the_sizes_of_its_row_of_the_cut_list()
    {
        var document = Example();
        var rows = PartList.From(document.Parts, document.Standards);
        foreach (var label in Labels(document))
        {
            var row = rows.Single(r => r.Number == label.Drawing.Row);
            Assert.Equal((row.Finished, row.Cut, row.Material), (label.Drawing.Finished, label.Drawing.Cut, label.Drawing.Material));
        }

        // The door of section 5.3: 716 × 396.5 finished, 714 × 394.5 cut.
        var page = LabelSheets.Layout(Labels(document), LabelFormat.All[0], 1, false, "Kitchen", DrawingWords.English, Fonts)[0];
        var texts = page.Shapes.OfType<TextShape>().Select(t => t.Text).ToList();
        Assert.Contains("716 × 396.5 × 18", texts);
        Assert.Contains("Cut 714 × 394.5", texts);
        Assert.Contains("Door", texts);
        Assert.Contains(texts, t => t.StartsWith("Kitchen · ", StringComparison.Ordinal) && t.EndsWith(" · 2 of 2", StringComparison.Ordinal));
    }

    [Fact]
    public void Every_sheet_fits_on_a4_and_its_labels_do_not_overlap()
    {
        Assert.Equal(5, LabelFormat.All.Count);
        foreach (var f in LabelFormat.All)
        {
            var (x, y) = f.Position(f.PerSheet - 1);
            Assert.InRange(f.Left, 0m, 10m);
            Assert.InRange(x + f.Width, f.Width, LabelFormat.PaperWidth);
            Assert.InRange(y + f.Height, f.Height, LabelFormat.PaperHeight);
            Assert.True(f.PitchX >= f.Width && f.PitchY >= f.Height, f.Id);
        }

        // 3 × 8 of 70 × 37 fill the width and leave (297 - 296) / 2 at the top.
        Assert.Equal((0m, 0.5m, 24), (LabelFormat.All[0].Left, LabelFormat.All[0].Top, LabelFormat.All[0].PerSheet));
    }

    [Fact]
    public void Used_labels_at_the_start_of_the_first_sheet_are_skipped()
    {
        var labels = Labels(Example());
        var format = LabelFormat.All[0];

        // 8 labels from label 20: 5 on the first sheet (20-24) and 3 on the second.
        var pages = LabelSheets.Layout(labels, format, 20, false, "Kitchen", DrawingWords.English, Fonts);
        Assert.Equal(2, pages.Count);
        var first = pages[0].Shapes.OfType<TextShape>().First();
        var (x, y) = format.Position(19);
        Assert.InRange(first.X, x, x + format.Width);
        Assert.InRange(first.Y, y, y + format.Height);

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            LabelSheets.Layout(labels, format, 25, false, "Kitchen", DrawingWords.English, Fonts));
    }

    [Fact]
    public void Text_and_signs_stay_inside_their_label()
    {
        var document = Example();
        Assert.Null(document.Execute(new SetPartName(document.Parts[0].Id, "A very long name of a side panel with many words")));
        var labels = Labels(document);
        foreach (var format in LabelFormat.All)
        {
            var page = LabelSheets.Layout(labels, format, 1, false, "A project with a very long name indeed", DrawingWords.English, Fonts)[0];
            foreach (var shape in page.Shapes)
            {
                var (x1, x2, y) = shape switch
                {
                    TextShape t => (t.X, t.X + Fonts.Width(t.Text, t.Size, t.Bold), t.Y),
                    RectShape r => (r.X, r.X + r.Width, r.Y + r.Height),
                    LineShape l => (Math.Min(l.X1, l.X2), Math.Max(l.X1, l.X2), Math.Max(l.Y1, l.Y2)),
                    _ => (0m, 0m, 0m),
                };
                var index = Enumerable.Range(0, format.PerSheet).First(i =>
                    format.Position(i).X <= x1 + 0.01m && x1 < format.Position(i).X + format.Width
                    && format.Position(i).Y <= y && y < format.Position(i).Y + format.Height);
                var (lx, ly) = format.Position(index);
                Assert.True(x2 <= lx + format.Width - 2m && y <= ly + format.Height - 2m, $"{format.Id}: {shape}");
            }
        }
    }

    [Fact]
    public void Outlines_are_drawn_only_when_asked()
    {
        var labels = Labels(Example());
        int Dashed(bool outlines) => LabelSheets.Layout(labels, LabelFormat.All[0], 1, outlines, "K", DrawingWords.English, Fonts)[0]
            .Shapes.OfType<RectShape>().Count(r => r.Pen is { Dashed: true });
        Assert.Equal(0, Dashed(false));
        Assert.Equal(24, Dashed(true));
    }
}
