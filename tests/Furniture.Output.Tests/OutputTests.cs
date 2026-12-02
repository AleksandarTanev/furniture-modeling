using System.IO.Compression;
using System.Xml.Linq;
using Furniture.Core.Cabinets;
using Furniture.Core.Editing;
using Furniture.Core.Parts;
using Furniture.Output;
using Xunit;

namespace Furniture.Output.Tests;

public class OutputTests
{
    private static readonly CutListWords English = new(c => c, r => r.Name ?? r.Kind.ToString(), g => g.ToString(),
        h => h.Kind.ToString() + (h.Length is { } l ? " " + l : ""), "Cut list", "Materials", "Bands", "Hardware");

    private static IReadOnlyList<Sheet> Example()
    {
        var document = new CabinetDocument(new CabinetParameters(800m, 720m, 560m), WorkshopStandards.Default);
        return CutListTable.Of(CutList.From(document.Parts, document.Parameters, document.Standards), English);
    }

    [Fact]
    public void The_tables_contain_the_cut_list_and_the_totals()
    {
        var sheets = Example();
        Assert.Equal(["Cut list", "Materials", "Bands", "Hardware"], sheets.Select(s => s.Title));
        Assert.Equal("1,Side,2,Board 18,18,720,560,720,559,AlongLength,,,Band 1,", string.Join(",", sheets[0].Rows[0]));
        Assert.Equal(["Board 18,18,7,2.633", "Back 3,3,1,0.57"], sheets[1].Rows.Select(r => string.Join(",", r)));
        Assert.Equal("Band 1,1,13,8.18", string.Join(",", sheets[2].Rows[0]));
        Assert.Empty(sheets[3].Rows);
    }

    [Fact]
    public void Csv_has_one_table_after_another()
    {
        var csv = CsvWriter.Write(Example());
        var lines = csv.Split("\r\n");
        Assert.Equal("Cut list", lines[0]);
        Assert.StartsWith("Number,Part,Quantity,Material,Thickness,FinishedLength", lines[1]);
        Assert.Equal("4,Door,2,Board 18,18,716,396.5,714,394.5,AlongLength,Band 1,Band 1,Band 1,Band 1", lines[5]);
        Assert.Contains("\r\n\r\nMaterials\r\n", csv);
    }

    [Theory]
    [InlineData("plain", "plain")]
    [InlineData("a,b", "\"a,b\"")]
    [InlineData("say \"x\"", "\"say \"\"x\"\"\"")]
    [InlineData("=HYPERLINK(1)", "'=HYPERLINK(1)")]
    [InlineData("+1+2", "'+1+2")]
    [InlineData("-5", "-5")]
    [InlineData("@x", "'@x")]
    [InlineData("Дъб 18", "Дъб 18")]
    public void Csv_values_are_quoted_and_formulas_are_not_executed(string value, string expected) =>
        Assert.Equal(expected, CsvWriter.Quote(value));

    private static Dictionary<string, XDocument> Read(byte[] bytes)
    {
        using var zip = new ZipArchive(new MemoryStream(bytes));
        return zip.Entries.ToDictionary(e => e.FullName, e => XDocument.Load(e.Open()));
    }

    private static byte[] Xlsx(IReadOnlyList<Sheet> sheets)
    {
        using var stream = new MemoryStream();
        XlsxWriter.Write(stream, sheets);
        return stream.ToArray();
    }

    private static readonly XNamespace Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";

    [Fact]
    public void Excel_has_a_sheet_for_each_table_and_numbers_stay_numbers()
    {
        var files = Read(Xlsx(Example()));
        Assert.Equal(["Cut list", "Materials", "Bands", "Hardware"],
            files["xl/workbook.xml"].Descendants(Main + "sheet").Select(s => (string)s.Attribute("name")!));
        var cells = files["xl/worksheets/sheet1.xml"].Descendants(Main + "c").ToList();
        var row2 = cells.Where(c => ((string)c.Attribute("r")!).EndsWith('2') && ((string)c.Attribute("r")!).Length == 2).ToList();
        Assert.Equal(("A2", "1", null), ((string)row2[0].Attribute("r")!, row2[0].Value, (string?)row2[0].Attribute("t")));
        Assert.Equal(("B2", "Side", "inlineStr"), ((string)row2[1].Attribute("r")!, row2[1].Value, (string?)row2[1].Attribute("t")));
        Assert.Equal("559", row2[8].Value);
        Assert.Equal("1", (string)cells[0].Attribute("s")!); // the header is bold
        Assert.Equal("0.57", files["xl/worksheets/sheet2.xml"].Descendants(Main + "v").Last().Value);
    }

    [Fact]
    public void Text_that_xml_does_not_allow_is_dropped_and_sheet_names_are_valid()
    {
        var sheet = new Sheet("Parts: [all] / *new*? and more than thirty-one letters", ["A"], [["a\u0001b<&>"]]);
        var files = Read(Xlsx([sheet]));
        Assert.Equal("Parts all new and more than thi", (string)files["xl/workbook.xml"].Descendants(Main + "sheet").Single().Attribute("name")!);
        Assert.Equal("ab<&>", files["xl/worksheets/sheet1.xml"].Descendants(Main + "t").Last().Value);
    }

    [Theory]
    [InlineData(0, "A")]
    [InlineData(25, "Z")]
    [InlineData(26, "AA")]
    [InlineData(27, "AB")]
    [InlineData(701, "ZZ")]
    [InlineData(702, "AAA")]
    public void Columns_are_named_like_in_excel(int index, string name) => Assert.Equal(name, XlsxWriter.Column(index));
}
