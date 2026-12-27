using Markdig.Extensions.Tables;
using Markdig.Syntax;
using Rodeo.PlainText.Core.Conversion;
using Rodeo.PlainText.Core.Csv;
using Rodeo.PlainText.Core.Entities;

namespace Rodeo.PlainText.Core.Markdown;

/// <summary>
/// Turns cells copied from a spreadsheet into a Markdown table. Excel and Google Sheets put them on the clipboard as tab-separated text.
/// </summary>
public static class MarkdownTablePaster
{
    /// <summary>
    /// Returns what to put in the document in place of the pasted text, or null if it should be pasted as it is.
    /// </summary>
    /// <param name="before">The text in front of the place it's being pasted</param>
    /// <param name="after">The text behind it</param>
    /// <param name="pasted">The text on the clipboard</param>
    /// <param name="isFromSpreadsheet">True if the clipboard shows that it definitely came from a spreadsheet. If it might not have, more care is needed</param>
    public static string? GetTable(string before, string after, string pasted, bool isFromSpreadsheet)
    {
        // A single row is more likely to be on its way into a table that's already there. There's nothing to line up in a single column
        if (new CsvParser('\t').Parse(pasted) is not TableResult { Table: { Headers.Count: > 1, Rows.Count: > 0 } table })
        {
            return null;
        }

        // Code indented with tabs also looks like a table, with nothing in its first column
        if (!isFromSpreadsheet && string.IsNullOrWhiteSpace(table.Headers[0]))
        {
            return null;
        }

        var original = before + after;
        if (MarkdownTableReader.ReadAll(original).Any(existing => existing.Start < before.Length && before.Length < existing.End))
        {
            return null;
        }

        var newLine = LineEndings.Detect(original + pasted);
        string markdown;
        try
        {
            markdown = new MarkdownDataWriter().Write(new ConversionData(table), newLine);
        }
        catch (ConversionException)
        {
            return null;
        }

        // Without an empty line on each side, the table could become part of the paragraph next to it
        var start = BlankLine(before, newLine, isBefore: true);
        var end = BlankLine(after, newLine, isBefore: false);

        // Check that it really is a table there. In a block of code, for example, it would just be text
        var document = Markdig.Markdown.Parse(before + start + markdown + end + after, MarkdownParser.Pipeline);
        return document.Descendants<Table>().Any(parsed => parsed.Span.Start == before.Length + start.Length)
            ? start + markdown + end
            : null;
    }

    // The line breaks needed to leave an empty line between the table and the text next to it
    private static string BlankLine(string text, string newLine, bool isBefore)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            // Nothing next to it, except that spaces in front would indent the first row
            return isBefore && text.Length > 0 && text[^1] is not ('\r' or '\n') ? newLine : string.Empty;
        }

        var spaces = isBefore ? text[text.TrimEnd().Length..] : text[..^text.TrimStart().Length];
        var lineBreaks = spaces.ReplaceLineEndings("\n").Count(character => character == '\n');
        // Spaces between the last line break and the table would indent the first row
        var isIndented = isBefore && spaces.Length > 0 && spaces[^1] is not ('\r' or '\n');
        return lineBreaks switch
        {
            0 => newLine + newLine,
            1 => newLine,
            _ => isIndented ? newLine : string.Empty
        };
    }
}
