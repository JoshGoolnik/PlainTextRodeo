using System.Globalization;
using System.Text;

namespace Rodeo.PlainText.Core.Markdown;

internal enum ColumnAlignment
{
    // No colons in the line under the header row, so it's up to whatever renders the table (usually left)
    Default,
    Left,
    Centre,
    Right
}

/// <summary>
/// Writes a Markdown table with its columns lined up, for reading in a monospaced font.
/// </summary>
internal static class MarkdownTableWriter
{
    // Three dashes is the shortest line under a header that every Markdown renderer accepts
    private const int MinColumnWidth = 3;

    /// <summary>
    /// Returns the lines of the table: the header row, the line of dashes, then the other rows. Rows that are too short get empty cells.
    /// </summary>
    public static List<string> Write(IReadOnlyList<IReadOnlyList<string>> rows, IReadOnlyList<ColumnAlignment> alignments)
    {
        var columnCount = rows.Max(row => row.Count);
        var columns = Enumerable.Range(0, columnCount)
            .Select(column => (
                // One wider than the longest cell, so there's always a space before the next "|"
                Width: Math.Max(MinColumnWidth, rows.Max(row => DisplayLength(CellAt(row, column))) + 1),
                Alignment: column < alignments.Count ? alignments[column] : ColumnAlignment.Default))
            .ToList();

        var lines = rows
            .Select(row => WriteLine(columns.Select((column, index) => Pad(CellAt(row, index), column.Width, column.Alignment))))
            .ToList();
        lines.Insert(1, WriteLine(columns.Select(column => WriteDashes(column.Width, column.Alignment))));
        return lines;
    }

    private static string CellAt(IReadOnlyList<string> row, int column) => column < row.Count ? row[column] : string.Empty;

    private static string WriteLine(IEnumerable<string> cells)
    {
        var line = new StringBuilder("|");
        foreach (var cell in cells)
        {
            line.Append(cell).Append('|');
        }
        return line.ToString();
    }

    private static string Pad(string cell, int width, ColumnAlignment alignment)
    {
        var spaces = width - DisplayLength(cell);
        var before = alignment switch
        {
            ColumnAlignment.Right => spaces,
            ColumnAlignment.Centre => spaces / 2,
            _ => 0
        };
        return new string(' ', before) + cell + new string(' ', spaces - before);
    }

    private static string WriteDashes(int width, ColumnAlignment alignment) => alignment switch
    {
        ColumnAlignment.Left => ":" + new string('-', width - 1),
        ColumnAlignment.Centre => ":" + new string('-', width - 2) + ":",
        ColumnAlignment.Right => new string('-', width - 1) + ":",
        _ => new string('-', width)
    };

    // Counts what the reader sees as one character. string.Length would count an accent stored separately from its letter as an extra one
    private static int DisplayLength(string text) => new StringInfo(text).LengthInTextElements;
}
