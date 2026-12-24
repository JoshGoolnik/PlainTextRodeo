using Rodeo.PlainText.Core.Interfaces;

namespace Rodeo.PlainText.Core.Markdown;

/// <summary>
/// Lines up the columns of Markdown tables. Everything else in the document is left exactly as it is.
/// </summary>
public class MarkdownBeautifier : IPlainTextBeautifier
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
        var newLine = LineEndings.Detect(text);
        return MarkdownTableReader.ReadAll(text)
            .Select(table => new Replacement(table.Start, table.End,
                string.Join(newLine + table.Prefix, MarkdownTableWriter.Write(table.Rows, table.Alignments))))
            .ToList();
    }
}
