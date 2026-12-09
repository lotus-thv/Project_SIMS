using System.Text;
using Microsoft.VisualBasic.FileIO;

namespace SIMS.Web.Services;

public static class CsvFile
{
    public static List<string[]> Read(Stream stream)
    {
        using var parser = new TextFieldParser(stream, new UTF8Encoding(false, true));
        parser.TextFieldType = FieldType.Delimited;
        parser.SetDelimiters(",");
        parser.HasFieldsEnclosedInQuotes = true;
        parser.TrimWhiteSpace = true;
        var rows = new List<string[]>();
        while (!parser.EndOfData)
        {
            rows.Add(parser.ReadFields()!);
            if (rows.Count > 5001) throw new FormatException("A maximum of 5,000 data rows is allowed.");
        }
        return rows;
    }

    public static byte[] Write(IEnumerable<string[]> rows)
    {
        string Escape(string value)
        {
            // Prevent spreadsheet formulas when CSV is opened in Excel.
            if (value.TrimStart().StartsWith('=') || value.TrimStart().StartsWith('+') ||
                value.TrimStart().StartsWith('-') || value.TrimStart().StartsWith('@')) value = "'" + value;
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }
        return Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(
            string.Join("\r\n", rows.Select(row => string.Join(",", row.Select(Escape)))) + "\r\n")).ToArray();
    }
}
