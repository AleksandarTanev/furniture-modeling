using System.Globalization;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;
using Furniture.Output.Drawings;
using Pen = System.Windows.Media.Pen;
using DrawingPen = Furniture.Output.Drawings.Pen;
using Furniture.Output.Pdf;

namespace Furniture.App.Views;

/// <summary>Draws a page of a drawing, for the screen and the printer. The PDF file is drawn from the same shapes.</summary>
public sealed class DrawingPageElement : FrameworkElement
{
    private const double DipPerMillimeter = 96 / 25.4;

    private static readonly Typeface Regular = new(new FontFamily(DrawingFonts.Family), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
    private static readonly Typeface Bold = new(new FontFamily(DrawingFonts.Family), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);

    public DrawingPageElement(DrawingPage page)
    {
        Page = page;
        Width = Dip(page.Width);
        Height = Dip(page.Height);
    }

    public DrawingPage Page { get; }

    /// <summary>The pages as a document, for the viewer and for printing.</summary>
    public static FixedDocument Document(IEnumerable<DrawingPage> pages)
    {
        var document = new FixedDocument();
        foreach (var page in pages)
        {
            var element = new DrawingPageElement(page);
            var fixedPage = new FixedPage { Width = element.Width, Height = element.Height, Background = Brushes.White };
            fixedPage.Children.Add(element);
            document.Pages.Add(new PageContent { Child = fixedPage });
        }

        return document;
    }

    /// <summary>Asks for a printer and prints, on paper of the size and orientation of the first page.</summary>
    public static void Print(IReadOnlyList<DrawingPage> pages, string title)
    {
        if (pages.Count == 0) return;
        var (w, h) = (pages[0].Width, pages[0].Height);
        var dialog = new System.Windows.Controls.PrintDialog();
        dialog.PrintTicket.PageOrientation = w > h
            ? System.Printing.PageOrientation.Landscape : System.Printing.PageOrientation.Portrait;
        dialog.PrintTicket.PageMediaSize = new System.Printing.PageMediaSize(Math.Max(w, h) > 300m
            ? System.Printing.PageMediaSizeName.ISOA3 : System.Printing.PageMediaSizeName.ISOA4);
        if (dialog.ShowDialog() != true) return;
        dialog.PrintDocument(Document(pages).DocumentPaginator, title);
    }

    public static double Dip(decimal millimeters) => (double)millimeters * DipPerMillimeter;

    protected override void OnRender(DrawingContext dc)
    {
        foreach (var shape in Page.Shapes)
        {
            switch (shape)
            {
                case LineShape l:
                    dc.DrawLine(PenOf(l.Pen), new Point(Dip(l.X1), Dip(l.Y1)), new Point(Dip(l.X2), Dip(l.Y2)));
                    break;
                case RectShape r:
                    dc.DrawRectangle(r.Fill is { } rf ? BrushOf(rf) : null, r.Pen is { } rp ? PenOf(rp) : null,
                        new Rect(Dip(r.X), Dip(r.Y), Dip(r.Width), Dip(r.Height)));
                    break;
                case CircleShape c:
                    dc.DrawEllipse(c.Fill is { } cf ? BrushOf(cf) : null, c.Pen is { } cp ? PenOf(cp) : null,
                        new Point(Dip(c.X), Dip(c.Y)), Dip(c.Radius), Dip(c.Radius));
                    break;
                case TextShape t when t.Text.Length > 0:
                    Text(dc, t);
                    break;
            }
        }
    }

    private void Text(DrawingContext dc, TextShape t)
    {
        var text = new FormattedText(t.Text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, t.Bold ? Bold : Regular,
            Dip(t.Size), BrushOf(t.Color), VisualTreeHelper.GetDpi(this).PixelsPerDip);
        var shift = t.Align switch
        {
            TextAlign.Center => text.WidthIncludingTrailingWhitespace / 2,
            TextAlign.Right => text.WidthIncludingTrailingWhitespace,
            _ => 0,
        };
        var (x, y) = (Dip(t.X), Dip(t.Y));
        if (t.Upward)
        {
            // Turned a quarter to the left around the start of the base line.
            dc.PushTransform(new RotateTransform(-90, x, y + shift));
            dc.DrawText(text, new Point(x, y + shift - text.Baseline));
            dc.Pop();
        }
        else dc.DrawText(text, new Point(x - shift, y - text.Baseline));
    }

    private static Pen PenOf(DrawingPen pen)
    {
        var result = new Pen(BrushOf(pen.Color), Dip(pen.Width)) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        if (pen.Dashed) result.DashStyle = new DashStyle([(double)(1.5m / pen.Width), (double)(0.8m / pen.Width)], 0);
        result.Freeze();
        return result;
    }

    private static SolidColorBrush BrushOf(Rgb color)
    {
        var brush = new SolidColorBrush(Color.FromRgb(color.R, color.G, color.B));
        brush.Freeze();
        return brush;
    }
}
