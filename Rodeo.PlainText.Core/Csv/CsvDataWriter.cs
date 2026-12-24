using Rodeo.PlainText.Core.Conversion;
using Rodeo.PlainText.Core.Interfaces;

namespace Rodeo.PlainText.Core.Csv;

/// <summary>
/// Writes a table as CSV (or TSV, with a tab as the delimiter), following the same rules that CsvParser reads.
/// </summary>
public class CsvDataWriter(char delimiter = ',') : IPlainTextDataWriter
{
    public string Write(ConversionData data, string newLine)
    {
        var table = data.AsTable();
        return string.Join(newLine, table.Rows.Prepend(table.Headers).Select(WriteRow));
    }

    // A row with one empty field would be a completely empty line, which gets skipped when it's read back, so that needs quotes
    private string WriteRow(IReadOnlyList<string> row) => row is [""] ? "\"\"" : string.Join(delimiter, row.Select(WriteField));

    private string WriteField(string field) =>
        field.Contains(delimiter) || field.AsSpan().ContainsAny('"', '\r', '\n') ? $"\"{field.Replace("\"", "\"\"")}\"" : field;
}
