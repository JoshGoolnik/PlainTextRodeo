using System.Text.RegularExpressions;
using Markdig.Extensions.Tables;
using Markdig.Syntax;

namespace Rodeo.PlainText.Core.Markdown;

/// <summary>
/// A table found in Markdown source. Start and End are its offsets, and Prefix is what every line after the first needs in front of it.
/// The first row is the header row. Cells hold the source text, so any Markdown in them is still there.
/// </summary>
internal sealed record MarkdownTable(int Start, int End, string Prefix, List<List<string>> Rows, List<ColumnAlignment> Alignments);

/// <summary>
/// Finds the tables in Markdown source and splits them into cells.
/// </summary>
/// <remarks>
/// Markdig finds the tables, so something that only looks like a table (in a code block, say) isn't included.
/// </remarks>
internal static partial class MarkdownTableReader
{
    public static List<MarkdownTable> ReadAll(string text)
    {
        var tables = new List<MarkdownTable>();
        foreach (var table in Markdig.Markdown.Parse(text, MarkdownParser.Pipeline).Descendants<Table>())
        {
            var start = table.Span.Start;
            // Take in any spaces after the last row
            var end = text.IndexOf('\n', table.Span.End);
            end = end < 0 ? text.Length : end;
            if (end > 0 && end < text.Length && text[end - 1] == '\r')
            {
                end--;
            }

            if (Read(text, start, end) is { } markdownTable)
            {
                tables.Add(markdownTable);
            }
        }
        return tables;
    }

    // The source starts at the table itself, so its first line has no prefix but the others do.
    // Returns null if this isn't a table made with pipes. Markdig also supports "grid" tables, drawn with + and =, which are left out
    private static MarkdownTable? Read(string text, int start, int end)
    {
        var rows = text[start..end].Split('\n')
            .Select((line, index) => SplitCells(index == 0 ? line : LinePrefix().Replace(line, string.Empty)))
            .ToList();
        if (rows.Count < 2 || !rows[1].All(cell => DashesCell().IsMatch(cell)))
        {
            return null;
        }

        var alignments = rows[1].Select(ReadAlignment).ToList();
        rows.RemoveAt(1);
        return new MarkdownTable(start, end, ReadPrefix(text, start), rows, alignments);
    }

    // A table inside a quote or a list needs "> " or spaces at the start of every line. The first line shows what's needed:
    // everything before the table, with a list marker (e.g. "- ") swapped for spaces, because that only belongs on the first line
    private static string ReadPrefix(string text, int tableStart)
    {
        var lineStart = tableStart == 0 ? 0 : text.LastIndexOf('\n', tableStart - 1) + 1;
        return NotPrefixCharacter().Replace(text[lineStart..tableStart], " ");
    }

    private static ColumnAlignment ReadAlignment(string dashes) => (dashes.StartsWith(':'), dashes.EndsWith(':')) switch
    {
        (true, true) => ColumnAlignment.Centre,
        (true, false) => ColumnAlignment.Left,
        (false, true) => ColumnAlignment.Right,
        _ => ColumnAlignment.Default
    };

    // Splits a row at each "|", except an escaped one (\|) or one inside `code`
    private static List<string> SplitCells(string line)
    {
        line = line.Trim();
        var cells = new List<string>();
        var cellStart = line.StartsWith('|') ? 1 : 0;
        var position = cellStart;
        while (position < line.Length)
        {
            switch (line[position])
            {
                case '\\':
                    position += 2;
                    break;
                case '`':
                    position = SkipCode(line, position);
                    break;
                case '|':
                    cells.Add(line[cellStart..position].Trim());
                    position++;
                    cellStart = position;
                    break;
                default:
                    position++;
                    break;
            }
        }

        // The "|" at the end of a row is optional. Without one, the last cell is still waiting to be added
        if (cellStart < line.Length)
        {
            cells.Add(line[cellStart..].Trim());
        }
        return cells;
    }

    // Returns the offset after the code that starts here. Code starts with one or more backticks and ends with the same number. Without a matching end, the backticks are just text
    public static int SkipCode(string line, int start)
    {
        var contentStart = SkipBackticks(line, start);
        var position = contentStart;
        while ((position = line.IndexOf('`', position)) >= 0)
        {
            var end = SkipBackticks(line, position);
            if (end - position == contentStart - start)
            {
                return end;
            }
            position = end;
        }
        return contentStart;
    }

    private static int SkipBackticks(string line, int position)
    {
        while (position < line.Length && line[position] == '`')
        {
            position++;
        }
        return position;
    }

    [GeneratedRegex(@"^[ \t>]*")]
    private static partial Regex LinePrefix();

    [GeneratedRegex(@"[^ \t>]")]
    private static partial Regex NotPrefixCharacter();

    [GeneratedRegex("^:?-+:?$")]
    private static partial Regex DashesCell();
}
