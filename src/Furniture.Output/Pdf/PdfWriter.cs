using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using Furniture.Output.Drawings;

namespace Furniture.Output.Pdf;

/// <summary>
/// Writes pages as a PDF file (version 1.7), directly, so that no package is needed. Lines, circles and text stay
/// vectors. The fonts are embedded with only the letters that are used.
/// </summary>
public static class PdfWriter
{
    private const decimal PointsPerMillimeter = 72m / 25.4m;

    /// <param name="created">Written into the file as its date.</param>
    public static void Write(Stream stream, IReadOnlyList<DrawingPage> pages, DrawingFonts fonts, string title, DateTimeOffset created)
    {
        if (pages.Count == 0) throw new ArgumentException("A PDF file needs at least one page.", nameof(pages));

        var used = new[] { new SortedDictionary<ushort, int>(), new SortedDictionary<ushort, int>() };
        var contents = pages.Select(p => Content(p, fonts, used)).ToList();

        var file = new PdfFile(stream);
        const int catalog = 1, pageTree = 2, info = 3, regular = 4, bold = 5;
        var firstPage = 6;
        var fontObjects = firstPage + 2 * pages.Count;

        file.Object(catalog, "<< /Type /Catalog /Pages 2 0 R >>");
        file.Object(pageTree, $"<< /Type /Pages /Count {pages.Count} /Kids [{string.Join(" ",
            pages.Select((_, i) => $"{firstPage + 2 * i} 0 R"))}] >>");
        file.Object(info, $"<< /Title {Text(title)} /Producer {Text("Furniture")} /CreationDate {Text(Date(created))} >>");
        file.Object(regular, $"<< /Type /Font /Subtype /Type0 /BaseFont /{Tag(used[0])}+{fonts.Regular.PostScriptName} "
            + $"/Encoding /Identity-H /DescendantFonts [{fontObjects} 0 R] /ToUnicode {fontObjects + 3} 0 R >>");
        file.Object(bold, $"<< /Type /Font /Subtype /Type0 /BaseFont /{Tag(used[1])}+{fonts.Bold.PostScriptName} "
            + $"/Encoding /Identity-H /DescendantFonts [{fontObjects + 4} 0 R] /ToUnicode {fontObjects + 7} 0 R >>");

        for (var i = 0; i < pages.Count; i++)
        {
            var (w, h) = (Number(pages[i].Width * PointsPerMillimeter), Number(pages[i].Height * PointsPerMillimeter));
            file.Object(firstPage + 2 * i, $"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {w} {h}] "
                + $"/Resources << /Font << /F1 {regular} 0 R /F2 {bold} 0 R >> >> /Contents {firstPage + 2 * i + 1} 0 R >>");
            file.Stream(firstPage + 2 * i + 1, "", Encoding.ASCII.GetBytes(contents[i]));
        }

        WriteFont(file, fontObjects, fonts.Regular, used[0]);
        WriteFont(file, fontObjects + 4, fonts.Bold, used[1]);
        file.Finish(catalog, info);
    }

    /// <summary>The descendant font, its descriptor, the font file and the table back to Unicode.</summary>
    private static void WriteFont(PdfFile file, int first, TrueTypeFont font, SortedDictionary<ushort, int> used)
    {
        var scale = 1000m / font.UnitsPerEm;
        decimal Scaled(int units) => Math.Round(units * scale);
        var widths = string.Join(" ", used.Keys.Select(g => $"{g} [{Number(Scaled(font.AdvanceOf(g)))}]"));
        file.Object(first, $"<< /Type /Font /Subtype /CIDFontType2 /BaseFont /{Tag(used)}+{font.PostScriptName} "
            + "/CIDSystemInfo << /Registry (Adobe) /Ordering (Identity) /Supplement 0 >> "
            + $"/FontDescriptor {first + 1} 0 R /CIDToGIDMap /Identity /DW 1000 /W [{widths}] >>");

        var box = font.Box;
        file.Object(first + 1, $"<< /Type /FontDescriptor /FontName /{Tag(used)}+{font.PostScriptName} /Flags 32 "
            + $"/FontBBox [{Number(Scaled(box.XMin))} {Number(Scaled(box.YMin))} {Number(Scaled(box.XMax))} {Number(Scaled(box.YMax))}] "
            + $"/ItalicAngle {Number(font.ItalicAngle)} /Ascent {Number(Scaled(font.Ascent))} /Descent {Number(Scaled(font.Descent))} "
            + $"/CapHeight {Number(Scaled(font.CapHeight))} /StemV 80 /FontFile2 {first + 2} 0 R >>");

        var subset = font.Subset(used.Keys);
        file.Stream(first + 2, $"/Length1 {subset.Length}", subset);

        var cmap = new StringBuilder("""
            /CIDInit /ProcSet findresource begin 12 dict begin begincmap
            /CIDSystemInfo << /Registry (Adobe) /Ordering (UCS) /Supplement 0 >> def
            /CMapName /Adobe-Identity-UCS def /CMapType 2 def
            1 begincodespacerange <0000> <FFFF> endcodespacerange

            """);
        foreach (var chunk in used.Chunk(100))
        {
            cmap.Append(CultureInfo.InvariantCulture, $"{chunk.Length} beginbfchar\n");
            foreach (var (glyph, character) in chunk)
                cmap.Append(CultureInfo.InvariantCulture, $"<{glyph:X4}> <{Convert.ToHexString(Encoding.BigEndianUnicode.GetBytes(char.ConvertFromUtf32(character)))}>\n");
            cmap.Append("endbfchar\n");
        }

        cmap.Append("endcmap CMapName currentdict /CMap defineresource pop end end");
        file.Stream(first + 3, "", Encoding.ASCII.GetBytes(cmap.ToString()));
    }

    /// <summary>The drawing commands of a page. PDF counts in points from the lower left corner.</summary>
    private static string Content(DrawingPage page, DrawingFonts fonts, SortedDictionary<ushort, int>[] used)
    {
        var s = new StringBuilder();
        decimal X(decimal x) => x * PointsPerMillimeter;
        decimal Y(decimal y) => (page.Height - y) * PointsPerMillimeter;
        void Add(string format, params decimal[] values) =>
            s.Append(string.Format(CultureInfo.InvariantCulture, format, values.Select(v => (object)Number(v)).ToArray())).Append('\n');

        void Stroke(Pen pen)
        {
            Add("{0} w {1} {2} {3} RG", pen.Width * PointsPerMillimeter, pen.Color.R / 255m, pen.Color.G / 255m, pen.Color.B / 255m);
            if (pen.Dashed) Add("[{0} {1}] 0 d", 1.5m * PointsPerMillimeter, 0.8m * PointsPerMillimeter);
            else s.Append("[] 0 d\n");
        }

        void Fill(Rgb color) => Add("{0} {1} {2} rg", color.R / 255m, color.G / 255m, color.B / 255m);

        static string Paint(Pen? pen, Rgb? fill) => (pen, fill) switch
        {
            (not null, not null) => "B",
            (not null, null) => "S",
            (null, not null) => "f",
            _ => "n",
        };

        s.Append("1 J 1 j\n");
        foreach (var shape in page.Shapes)
        {
            switch (shape)
            {
                case LineShape l:
                    Stroke(l.Pen);
                    Add("{0} {1} m {2} {3} l S", X(l.X1), Y(l.Y1), X(l.X2), Y(l.Y2));
                    break;

                case RectShape r:
                    if (r.Pen is { } rp) Stroke(rp);
                    if (r.Fill is { } rf) Fill(rf);
                    Add("{0} {1} {2} {3} re " + Paint(r.Pen, r.Fill), X(r.X), Y(r.Y + r.Height), r.Width * PointsPerMillimeter,
                        r.Height * PointsPerMillimeter);
                    break;

                case CircleShape c:
                    if (c.Pen is { } cp) Stroke(cp);
                    if (c.Fill is { } cf) Fill(cf);
                    var (cx, cy, r0) = (X(c.X), Y(c.Y), c.Radius * PointsPerMillimeter);
                    var k = r0 * 0.5523m;
                    Add("{0} {1} m", cx + r0, cy);
                    Add("{0} {1} {2} {3} {4} {5} c", cx + r0, cy + k, cx + k, cy + r0, cx, cy + r0);
                    Add("{0} {1} {2} {3} {4} {5} c", cx - k, cy + r0, cx - r0, cy + k, cx - r0, cy);
                    Add("{0} {1} {2} {3} {4} {5} c", cx - r0, cy - k, cx - k, cy - r0, cx, cy - r0);
                    Add("{0} {1} {2} {3} {4} {5} c", cx + k, cy - r0, cx + r0, cy - k, cx + r0, cy);
                    s.Append("h ").Append(Paint(c.Pen, c.Fill)).Append('\n');
                    break;

                case TextShape t when t.Text.Length > 0:
                    var font = fonts.Of(t.Bold);
                    var glyphs = new StringBuilder();
                    foreach (var character in TrueTypeFont.Characters(t.Text))
                    {
                        var glyph = font.GlyphOf(character);
                        used[t.Bold ? 1 : 0].TryAdd(glyph, character);
                        glyphs.Append(glyph.ToString("X4", CultureInfo.InvariantCulture));
                    }

                    var width = font.Width(t.Text, t.Size);
                    var shift = t.Align switch { TextAlign.Center => width / 2, TextAlign.Right => width, _ => 0m };
                    Fill(t.Color);
                    s.Append("BT /F").Append(t.Bold ? '2' : '1').Append(' ').Append(Number(t.Size * PointsPerMillimeter)).Append(" Tf ");
                    if (t.Upward) Add("0 1 -1 0 {0} {1} Tm", X(t.X), Y(t.Y + shift));
                    else Add("1 0 0 1 {0} {1} Tm", X(t.X - shift), Y(t.Y));
                    s.Append('<').Append(glyphs).Append("> Tj ET\n");
                    break;
            }
        }

        return s.ToString();
    }

    /// <summary>Six capital letters that name the subset, the same for the same glyphs.</summary>
    private static string Tag(SortedDictionary<ushort, int> used)
    {
        var hash = SHA256.HashData(used.Keys.SelectMany(BitConverter.GetBytes).ToArray());
        return new string(hash.Take(6).Select(b => (char)('A' + b % 26)).ToArray());
    }

    private static string Date(DateTimeOffset date) =>
        "D:" + date.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture)
        + (date.Offset < TimeSpan.Zero ? "-" : "+") + date.Offset.ToString("hh\\'mm\\'", CultureInfo.InvariantCulture);

    /// <summary>A text string, as UTF-16 with a byte order mark.</summary>
    private static string Text(string text) => "<FEFF" + Convert.ToHexString(Encoding.BigEndianUnicode.GetBytes(text)) + ">";

    private static string Number(decimal value) => Math.Round(value, 3).ToString("0.###", CultureInfo.InvariantCulture);

    /// <summary>Numbered objects, then the table of where they start.</summary>
    private sealed class PdfFile(Stream stream)
    {
        private readonly SortedDictionary<int, long> _offsets = [];
        private readonly long _start = stream.Position;

        private long Position => stream.Position - _start;

        public void Object(int number, string body)
        {
            Begin(number);
            Raw($"{body}\nendobj\n");
        }

        /// <summary>A compressed stream.</summary>
        public void Stream(int number, string entries, byte[] data)
        {
            var packed = new MemoryStream();
            using (var zlib = new ZLibStream(packed, CompressionLevel.Optimal, leaveOpen: true)) zlib.Write(data);
            Begin(number);
            Raw($"<< /Length {packed.Length} /Filter /FlateDecode {entries} >>\nstream\n");
            packed.Position = 0;
            packed.CopyTo(stream);
            Raw("\nendstream\nendobj\n");
        }

        private void Begin(int number)
        {
            if (_offsets.Count == 0) Raw("%PDF-1.7\n%âãÏÓ\n", Encoding.Latin1);
            _offsets[number] = Position;
            Raw($"{number} 0 obj\n");
        }

        public void Finish(int catalog, int info)
        {
            var table = Position;
            var count = _offsets.Keys.Max() + 1;
            var text = new StringBuilder($"xref\n0 {count}\n0000000000 65535 f \n");
            for (var i = 1; i < count; i++)
                text.Append(_offsets.TryGetValue(i, out var at) ? $"{at:D10} 00000 n \n" : "0000000000 65535 f \n");
            text.Append(CultureInfo.InvariantCulture, $"trailer\n<< /Size {count} /Root {catalog} 0 R /Info {info} 0 R >>\nstartxref\n{table}\n%%EOF\n");
            Raw(text.ToString());
        }

        private void Raw(string text, Encoding? encoding = null) => stream.Write((encoding ?? Encoding.ASCII).GetBytes(text));
    }
}
