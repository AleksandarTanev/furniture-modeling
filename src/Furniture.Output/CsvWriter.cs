using System.Text;

namespace Furniture.Output;

/// <summary>
/// Comma separated, with a point as decimal separator, as most programs and cutting services expect. The tables follow
/// each other, each with its title, separated by an empty line.
/// </summary>
public static class CsvWriter
{
    public static string Write(IReadOnlyList<Sheet> sheets)
    {
        var text = new StringBuilder();
        foreach (var sheet in sheets)
        {
            if (text.Length > 0) text.Append("\r\n");
            if (sheets.Count > 1) text.Append(Quote(sheet.Title)).Append("\r\n");
            text.Append(string.Join(",", sheet.Header.Select(Quote))).Append("\r\n");
            foreach (var row in sheet.Rows) text.Append(string.Join(",", row.Select(c => Quote(c.ToString())))).Append("\r\n");
        }

        return text.ToString();
    }

    /// <summary>Text that a spreadsheet would read as a formula gets a leading apostrophe.</summary>
    public static string Quote(string value)
    {
        if (value.Length > 0 && "=+-@\t\r".Contains(value[0]) && !decimal.TryParse(value, System.Globalization.NumberStyles.Number,
            System.Globalization.CultureInfo.InvariantCulture, out _))
            value = "'" + value;
        return value.IndexOfAny([',', '"', '\n', '\r']) >= 0 ? "\"" + value.Replace("\"", "\"\"") + "\"" : value;
    }
}
