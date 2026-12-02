using System.Globalization;
using System.IO.Compression;
using System.Security;
using System.Text;

namespace Furniture.Output;

/// <summary>
/// An Excel workbook with one sheet for each table. Written directly as Office Open XML, so that no package is needed.
/// Numbers stay numbers; the header row is bold and stays in view.
/// </summary>
public static class XlsxWriter
{
    public static void Write(Stream stream, IReadOnlyList<Sheet> sheets)
    {
        using var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true);
        Entry(zip, "[Content_Types].xml", """
            <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
            <Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
            <Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>
            <Default Extension="xml" ContentType="application/xml"/>
            <Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/>
            <Override PartName="/xl/styles.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml"/>
            """ + string.Concat(sheets.Select((_, i) =>
                $"<Override PartName=\"/xl/worksheets/sheet{i + 1}.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>"))
            + "</Types>");
        Entry(zip, "_rels/.rels", """
            <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
            <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
            <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="xl/workbook.xml"/>
            </Relationships>
            """);
        Entry(zip, "xl/workbook.xml", """
            <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
            <workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships"><sheets>
            """ + string.Concat(sheets.Select((s, i) => $"<sheet name=\"{Xml(SheetName(s.Title, i))}\" sheetId=\"{i + 1}\" r:id=\"rId{i + 1}\"/>"))
            + "</sheets></workbook>");
        Entry(zip, "xl/_rels/workbook.xml.rels", """
            <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
            <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
            """ + string.Concat(sheets.Select((_, i) =>
                $"<Relationship Id=\"rId{i + 1}\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet{i + 1}.xml\"/>"))
            + $"<Relationship Id=\"rId{sheets.Count + 1}\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles\" Target=\"styles.xml\"/></Relationships>");
        Entry(zip, "xl/styles.xml", """
            <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
            <styleSheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main">
            <fonts count="2"><font><sz val="11"/><name val="Calibri"/></font><font><b/><sz val="11"/><name val="Calibri"/></font></fonts>
            <fills count="2"><fill><patternFill patternType="none"/></fill><fill><patternFill patternType="gray125"/></fill></fills>
            <borders count="1"><border><left/><right/><top/><bottom/><diagonal/></border></borders>
            <cellStyleXfs count="1"><xf numFmtId="0" fontId="0" fillId="0" borderId="0"/></cellStyleXfs>
            <cellXfs count="2"><xf numFmtId="0" fontId="0" fillId="0" borderId="0" xfId="0"/><xf numFmtId="0" fontId="1" fillId="0" borderId="0" xfId="0" applyFont="1"/></cellXfs>
            </styleSheet>
            """);
        for (var i = 0; i < sheets.Count; i++) Entry(zip, $"xl/worksheets/sheet{i + 1}.xml", SheetXml(sheets[i]));
    }

    private static string SheetXml(Sheet sheet)
    {
        var xml = new StringBuilder("""
            <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
            <worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main">
            <sheetViews><sheetView workbookViewId="0"><pane ySplit="1" topLeftCell="A2" activePane="bottomLeft" state="frozen"/></sheetView></sheetViews>
            <cols>
            """);
        for (var c = 0; c < sheet.Header.Count; c++)
        {
            var widest = sheet.Rows.Select(r => r[c].ToString().Length).Append(sheet.Header[c].Length).Max();
            xml.Append(CultureInfo.InvariantCulture, $"<col min=\"{c + 1}\" max=\"{c + 1}\" width=\"{Math.Min(60, widest + 2)}\" customWidth=\"1\"/>");
        }

        xml.Append("</cols><sheetData>");
        Row(1, sheet.Header.Select(h => (Cell)h).ToList(), bold: true);
        for (var r = 0; r < sheet.Rows.Count; r++) Row(r + 2, sheet.Rows[r], bold: false);
        return xml.Append("</sheetData></worksheet>").ToString();

        void Row(int number, IReadOnlyList<Cell> cells, bool bold)
        {
            xml.Append(CultureInfo.InvariantCulture, $"<row r=\"{number}\">");
            for (var c = 0; c < cells.Count; c++)
            {
                var reference = Column(c) + number.ToString(CultureInfo.InvariantCulture);
                var style = bold ? " s=\"1\"" : "";
                xml.Append(cells[c].Number is { } n
                    ? $"<c r=\"{reference}\"{style}><v>{n.ToString("0.############################", CultureInfo.InvariantCulture)}</v></c>"
                    : $"<c r=\"{reference}\"{style} t=\"inlineStr\"><is><t xml:space=\"preserve\">{Xml(cells[c].Text ?? "")}</t></is></c>");
            }

            xml.Append("</row>");
        }
    }

    /// <summary>A, B, ..., Z, AA, ...</summary>
    public static string Column(int index) => index < 26 ? ((char)('A' + index)).ToString() : Column(index / 26 - 1) + Column(index % 26);

    /// <summary>Excel allows 31 characters and no : \ / ? * [ ].</summary>
    private static string SheetName(string title, int index)
    {
        var name = string.Join(" ", new string(title.Where(c => !":\\/?*[]".Contains(c)).ToArray())
            .Split(' ', StringSplitOptions.RemoveEmptyEntries));
        return name.Length == 0 ? $"Sheet {index + 1}" : name[..Math.Min(31, name.Length)];
    }

    /// <summary>Escapes text, and drops characters that XML does not allow.</summary>
    private static string Xml(string text) =>
        SecurityElement.Escape(new string(text.Where(c => c is '\t' or '\n' or '\r' || (c >= ' ' && c != '\uFFFE' && c != '\uFFFF')).ToArray()));

    private static void Entry(ZipArchive zip, string name, string content)
    {
        using var writer = new StreamWriter(zip.CreateEntry(name, CompressionLevel.Optimal).Open(), new UTF8Encoding(false));
        writer.Write(content.Replace("\r\n", "").Replace("\n", ""));
    }
}
