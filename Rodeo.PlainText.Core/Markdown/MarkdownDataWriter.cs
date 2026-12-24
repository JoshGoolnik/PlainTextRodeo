using Markdig.Extensions.Tables;
using Markdig.Syntax;
using Rodeo.PlainText.Core.Conversion;
using Rodeo.PlainText.Core.Entities;
using Rodeo.PlainText.Core.Interfaces;

namespace Rodeo.PlainText.Core.Markdown;

/// <summary>
/// Writes a table as a Markdown table, already lined up.
/// </summary>
public class MarkdownDataWriter : IPlainTextDataWriter
{
    public string Write(ConversionData data, string newLine)
    {
        var table = data.AsTable();
        var markdown = Write(table, newLine, escapeAll: false);
        // Some values affect the cells around them. A lone backtick in two cells of a row, for example, turns everything between them into code.
        // That's rare, so rather than always escaping everything, check that the table reads back with the right cells
        return HasRightCells(markdown, table) ? markdown : Write(table, newLine, escapeAll: true);
    }

    private static string Write(TableData table, string newLine, bool escapeAll)
    {
        var rows = table.Rows.Prepend(table.Headers)
            .Select(row => (IReadOnlyList<string>)row.Select(value => MarkdownCell.Write(value, escapeAll)).ToList())
            .ToList();
        return string.Join(newLine, MarkdownTableWriter.Write(rows, []));
    }

    // Checked with both Markdig, which draws the preview, and MarkdownTableReader, which reads tables for beautifying and converting.
    // They don't always agree about where unusual cells end
    private static bool HasRightCells(string markdown, TableData table)
    {
        var columnCount = table.Headers.Count;
        return Markdig.Markdown.Parse(markdown, MarkdownParser.Pipeline) is [Table parsed]
            && parsed.Count == table.Rows.Count + 1
            && parsed.OfType<TableRow>().All(row => row.Count == columnCount)
            && MarkdownTableReader.ReadAll(markdown) is [var read]
            && read.Rows.All(row => row.Count == columnCount);
    }
}
