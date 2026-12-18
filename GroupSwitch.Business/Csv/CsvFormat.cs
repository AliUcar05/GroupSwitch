using System.Text;
using Microsoft.VisualBasic.FileIO;

namespace GroupSwitch.Business.Csv;

public record CsvRow(long Line, string[] Values, string? Error = null);

public static class CsvFormat
{
    public static List<CsvRow> Parse(string text)
    {
        var result = new List<CsvRow>();
        using var reader = new StringReader(text);
        using var parser = new TextFieldParser(reader)
        {
            TextFieldType = FieldType.Delimited,
            HasFieldsEnclosedInQuotes = true,
            TrimWhiteSpace = false
        };
        parser.SetDelimiters(";");

        while (!parser.EndOfData)
        {
            long line = parser.LineNumber;
            try
            {
                var fields = parser.ReadFields();
                if (fields != null)
                    result.Add(new CsvRow(line, fields));
            }
            catch (MalformedLineException)
            {
                result.Add(new CsvRow(line, [], "Malformed CSV quotes or columns."));
            }
        }

        return result;
    }

    public static string Write(IEnumerable<IEnumerable<string?>> records)
    {
        var csv = new StringBuilder();
        foreach (var record in records)
            csv.AppendLine(string.Join(";", record.Select(Escape)));
        return csv.ToString();
    }

    private static string Escape(string? raw)
    {
        string value = raw ?? "";

        // Empêcher l'exécution accidentelle de formules lors de l'ouverture dans Excel.
        if (value.TrimStart().Length > 0 && "=+-@".Contains(value.TrimStart()[0]))
            value = "'" + value;

        if (value.Contains(';') || value.Contains('"') || value.Contains('\n') || value.Contains('\r'))
            return "\"" + value.Replace("\"", "\"\"") + "\"";

        return value;
    }
}
