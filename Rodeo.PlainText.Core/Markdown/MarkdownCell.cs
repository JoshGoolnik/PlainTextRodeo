using System.Text;
using System.Text.RegularExpressions;
using Rodeo.PlainText.Core.Entities;

namespace Rodeo.PlainText.Core.Markdown;

/// <summary>
/// Converts between a plain value and the way it's written in a Markdown table cell.
/// Formatting such as **bold** is left as it is in both directions, so it survives a trip through CSV and back.
/// </summary>
internal static partial class MarkdownCell
{
    public static TableData ReadTable(MarkdownTable table)
    {
        // The first row is the header row, but Markdown lets other rows be shorter or longer than it
        var columnCount = table.Rows.Max(row => row.Count);
        var rows = table.Rows
            .Select(row => (IReadOnlyList<string>)Enumerable.Range(0, columnCount)
                .Select(column => column < row.Count ? Read(row[column]) : string.Empty)
                .ToList())
            .ToList();
        return new TableData(rows[0], rows.Skip(1).ToList());
    }

    public static string Read(string cell) =>
        Transform(cell,
            text => LineBreakTag().Replace(EscapedPunctuation().Replace(text, "$1"), "\n"),
            // A backslash is an ordinary character in code, except in front of a pipe
            code => code.Replace(@"\|", "|"));

    // escapeAll also escapes everything that could start some formatting. It's uglier, so it's only for when the table wouldn't work without it
    public static string Write(string value, bool escapeAll)
    {
        // A cell can't span lines, and <br> is the usual way round that
        var cell = LineBreak().Replace(value.Trim(), "<br>");
        return escapeAll
            ? AnyPunctuation().Replace(cell, @"\$0").Replace(@"\<br\>", "<br>")
            // A backslash in front of punctuation would be taken as escaping it, so the backslash needs escaping too
            : Transform(cell, text => PipeOrBackslash().Replace(text, @"\$0"), code => code.Replace("|", @"\|"));
    }

    // Applies one function to the ordinary text in a cell, and another to any `code` in it
    private static string Transform(string cell, Func<string, string> transformText, Func<string, string> transformCode)
    {
        var output = new StringBuilder();
        var textStart = 0;
        var position = 0;
        while (position < cell.Length)
        {
            if (cell[position] == '\\')
            {
                position += 2;
                continue;
            }

            if (cell[position] != '`')
            {
                position++;
                continue;
            }

            var end = MarkdownTableReader.SkipCode(cell, position);
            // Backticks that never close are just text, and SkipCode only steps over the backticks themselves
            if (cell.AsSpan(position, end - position).ContainsAnyExcept('`'))
            {
                output.Append(transformText(cell[textStart..position])).Append(transformCode(cell[position..end]));
                textStart = end;
            }
            position = end;
        }
        return output.Append(transformText(cell[textStart..])).ToString();
    }

    [GeneratedRegex(@"\\([!-/:-@\[-`{-~])")]
    private static partial Regex EscapedPunctuation();

    [GeneratedRegex(@"\||\\(?=[!-/:-@\[-`{-~])")]
    private static partial Regex PipeOrBackslash();

    [GeneratedRegex(@"[\\`*_{}\[\]<>()#+\-.!|$~^=:""']")]
    private static partial Regex AnyPunctuation();

    [GeneratedRegex(@"\r\n|\n|\r")]
    private static partial Regex LineBreak();

    [GeneratedRegex(@"<br\s*/?>", RegexOptions.IgnoreCase)]
    private static partial Regex LineBreakTag();
}
