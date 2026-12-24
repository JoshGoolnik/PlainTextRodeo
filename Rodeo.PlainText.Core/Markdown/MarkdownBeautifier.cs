using System.Text.RegularExpressions;
using Markdig.Extensions.Tables;
using Markdig.Syntax;
using Rodeo.PlainText.Core.Interfaces;

namespace Rodeo.PlainText.Core.Markdown;

/// <summary>
/// Lines up the columns of Markdown tables. Everything else in the document is left exactly as it is.
/// </summary>
/// <remarks>
/// Markdig finds the tables, so something that only looks like a table (in a code block, say) isn't touched.
/// </remarks>
public partial class MarkdownBeautifier : IPlainTextBeautifier
{
    private sealed record Replacement(int Start, int End, string Text);

    public string? Beautify(string input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return input;
        }

        var replacements = FindTables(input);
        if (replacements.Count == 0)
        {
            return input;
        }

        // A tidied table must render exactly as it did before. If anything has changed, try the tables one at a time and skip the ones that cause it
        var originalHtml = ToHtml(input);
        var output = Apply(input, replacements);
        if (ToHtml(output) != originalHtml)
        {
            output = Apply(input, replacements.Where(replacement => ToHtml(Apply(input, [replacement])) == originalHtml));
        }
        return output;
    }

    private static string ToHtml(string markdown) => Markdig.Markdown.ToHtml(markdown, MarkdownParser.Pipeline);

    private static string Apply(string text, IEnumerable<Replacement> replacements)
    {
        // Last one first, so the earlier offsets are still right
        foreach (var replacement in replacements.OrderByDescending(replacement => replacement.Start))
        {
            text = text[..replacement.Start] + replacement.Text + text[replacement.End..];
        }
        return text;
    }

    private static List<Replacement> FindTables(string text)
    {
        var replacements = new List<Replacement>();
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

            if (TidyTable(text[start..end], ReadPrefix(text, start), LineEndings.Detect(text)) is { } tidied)
            {
                replacements.Add(new Replacement(start, end, tidied));
            }
        }
        return replacements;
    }

    // A table inside a quote or a list needs "> " or spaces at the start of every line. The first line shows what's needed:
    // everything before the table, with a list marker (e.g. "- ") swapped for spaces, because that only belongs on the first line
    private static string ReadPrefix(string text, int tableStart)
    {
        var lineStart = tableStart == 0 ? 0 : text.LastIndexOf('\n', tableStart - 1) + 1;
        return NotPrefixCharacter().Replace(text[lineStart..tableStart], " ");
    }

    // The source starts at the table itself, so its first line has no prefix but the others do.
    // Returns null if this isn't a table made with pipes. Markdig also supports "grid" tables, drawn with + and =, which are left alone
    private static string? TidyTable(string source, string prefix, string newLine)
    {
        var lines = source.Split('\n').Select(line => line.TrimEnd('\r')).ToList();
        if (lines.Count < 2)
        {
            return null;
        }

        var rows = lines.Select((line, index) => SplitCells(index == 0 ? line : LinePrefix().Replace(line, string.Empty))).ToList();

        if (!rows[1].All(cell => DashesCell().IsMatch(cell)))
        {
            return null;
        }

        var alignments = rows[1].Select(ReadAlignment).ToList();
        rows.RemoveAt(1);
        return string.Join(newLine + prefix, MarkdownTableWriter.Write(rows, alignments));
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

    // Code starts with one or more backticks and ends with the same number. Without a matching end, the backticks are just text
    private static int SkipCode(string line, int start)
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
