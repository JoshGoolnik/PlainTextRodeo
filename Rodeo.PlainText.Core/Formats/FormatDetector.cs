using System.Text.RegularExpressions;
using Rodeo.PlainText.Core.Entities;
using Rodeo.PlainText.Core.Markdown;

namespace Rodeo.PlainText.Core.Formats;

/// <summary>
/// Guesses which format some text is in, or returns null when it isn't clear. A wrong guess is more annoying than no guess, so if in doubt it's null.
/// </summary>
/// <remarks>
/// Trying each parser and taking the first that works isn't enough. Nearly any text is valid YAML, and any text at all is valid Markdown.
/// So the formats are tried from the most distinctive to the least, and the vaguer ones need some evidence as well as (or instead of) parsing without an error.
/// Text that's clearly meant to be JSON or XML is recognised even if it has an error, because finding the error is often why it was pasted.
/// </remarks>
public sealed partial class FormatDetector(FormatRegistry registry)
{
    // How much evidence of Markdown is needed. One sign on its own could easily be something else: "# Title" is also a comment in YAML
    private const int EnoughMarkdownSigns = 2;

    // The largest share of lines that can look like code before the whole text is taken to be code
    private const double MostCodeLines = 0.15;

    public PlainTextFormat? Detect(string text)
    {
        var trimmed = text.Trim();
        if (trimmed.Length == 0)
        {
            return null;
        }

        var name =
            IsJson(trimmed) ? "JSON"
            : IsXml(trimmed) ? "XML"
            : IsTable(trimmed, "TSV") ? "TSV"
            : IsTable(trimmed, "CSV") ? "CSV"
            : HasFrontMatter(trimmed) ? "Markdown"
            : IsYaml(trimmed) ? "YAML"
            : IsMarkdown(trimmed) ? "Markdown"
            : null;
        return name is null ? null : registry.FindByName(name);
    }

    // A number or a word in quotes is valid JSON on its own, but it's not much to go on, so there has to be an object or a list
    private bool IsJson(string text) =>
        JsonStart().IsMatch(text) || (text[0] is '{' or '[' && Parse("JSON", text) is TreeResult { Node: not null });

    private bool IsXml(string text)
    {
        if (text[0] != '<' || HtmlDocType().IsMatch(text))
        {
            return false;
        }

        // Markdown can start with an HTML tag, but then it's rare for the whole text to be one well-formed element.
        // If there's an error, look for the start and end tags of a single element around everything
        return text.StartsWith("<?xml", StringComparison.Ordinal)
            || Parse("XML", text) is TreeResult { Node: not null }
            || (WrappedInOneElement().IsMatch(text) && CountMarkdownSigns(text) == 0);
    }

    // Every row has to have the same number of fields, which CsvParser already checks. That can still happen by chance in ordinary text, mostly with commas
    private bool IsTable(string text, string formatName)
    {
        // "|" starts a Markdown table, and "name:" or "- " starts YAML. A first row that starts with a number is more likely to be a log file than headers
        if (text[0] == '|' || char.IsAsciiDigit(text[0]) || YamlKeyOrItem().IsMatch(text))
        {
            return false;
        }

        if (Parse(formatName, text) is not TableResult { Table: { Headers.Count: > 1, Rows.Count: > 0 } table }
            || table.Headers.Any(string.IsNullOrWhiteSpace)
            || !table.Headers.All(HasMatchingBrackets))
        {
            return false;
        }

        // Tabs hardly ever appear between words in ordinary text, but commas do. In a sentence there's a space after the comma, and in CSV there usually isn't
        return formatName == "TSV"
            || (table.Headers.Count + table.Rows.Count >= 4 && CommaThenSpace().Count(text) * 2 < text.Count(character => character == ','));
    }

    // Splitting code at its commas usually breaks up a pair of brackets: "add(a,b)" becomes "add(a" and "b)"
    private static bool HasMatchingBrackets(string header) =>
        header.Count(character => character is '(' or '[' or '{') == header.Count(character => character is ')' or ']' or '}');

    // YAML between two "---" lines, with something that isn't YAML after it. (YAML files can have several parts separated by "---" too.)
    private bool HasFrontMatter(string text) =>
        FrontMatter().Match(text) is { Success: true } match
        && text[match.Length..].Trim() is { Length: > 0 } body
        && IsYaml(match.Groups["yaml"].Value, minProperties: 1)
        && (CountMarkdownSigns(body) > 0 || !IsYaml(body, minProperties: 1));

    // Several properties, unless it starts with "---", which is how YAML files often begin
    private bool IsYaml(string text) => IsYaml(text, minProperties: text.StartsWith("---", StringComparison.Ordinal) ? 1 : 2);

    // A sentence with a colon in it is valid YAML, and so is a list of bullet points. Look for enough properties with sensible names,
    // or one property with something nested inside it, or a list of objects
    private bool IsYaml(string text, int minProperties) =>
        Parse("YAML", text) is TreeResult { Node: { } root } && root.NodeType switch
        {
            DataNodeType.Object => HasSensibleNames(root) && (root.Children.Count >= minProperties || root.Children[0].Children.Count > 0),
            DataNodeType.Array => root.Children.Count > 0 && root.Children.All(child => child.NodeType == DataNodeType.Object && HasSensibleNames(child)),
            _ => false
        };

    private static bool HasSensibleNames(DataNode node) =>
        node.Children.Count > 0 && node.Children.All(child => child.Name is { } name && SensibleName().IsMatch(name));

    private static bool IsMarkdown(string text) => CountMarkdownSigns(text) >= EnoughMarkdownSigns && !LooksLikeCode(text);

    // Program code has plenty that looks like Markdown: "#" comments, backticks, bullet points in comments, and even links, as in items[0](x).
    // Code inside ``` fences doesn't count, because that's normal in Markdown
    private static bool LooksLikeCode(string text)
    {
        text = FencedCode().Replace(text, string.Empty);
        if (DefinitelyCode().IsMatch(text)) return true;

        var lines = CodeComment().Replace(text, "//").Split('\n').Where(line => !string.IsNullOrWhiteSpace(line)).ToList();
        return lines.Count(line => CodeLine().IsMatch(line)) > lines.Count * MostCodeLines;
    }

    private static int CountMarkdownSigns(string text) =>
        (MarkdownTableReader.ReadAll(text).Count > 0 ? 2 : 0)
        + (CodeFence().IsMatch(text) ? 2 : 0)
        + (Link().IsMatch(text) ? 2 : 0)
        + (TaskListItem().IsMatch(text) ? 2 : 0)
        + (Bold().IsMatch(text) ? 1 : 0)
        + (InlineCode().IsMatch(text) ? 1 : 0)
        + (ListItem().IsMatch(text) ? 1 : 0)
        + (Quote().IsMatch(text) ? 1 : 0)
        // One heading could be a comment in a script or a settings file. Headings of different sizes are a better sign
        + Math.Min(2, Heading().Matches(text).Select(match => match.Groups["level"].Length).Distinct().Count());

    private ParseResult? Parse(string formatName, string text) =>
        registry.FindByName(formatName)?.Parser.Parse(text) is { Message: null } result ? result : null;

    // {"  or  [{  or  ["  with any spacing in between
    [GeneratedRegex("""^(\{\s*"|\[\s*\{\s*"|\[\s*"[^"\r\n]*"\s*[,\]])""")]
    private static partial Regex JsonStart();

    [GeneratedRegex(@"^<!doctype\s+html", RegexOptions.IgnoreCase)]
    private static partial Regex HtmlDocType();

    [GeneratedRegex(@"^<([\w:.-]+)[^<]*>.*</\1\s*>\z", RegexOptions.Singleline)]
    private static partial Regex WrappedInOneElement();

    [GeneratedRegex(@"^(-\s|---|[\w .-]+:(\s|\z))")]
    private static partial Regex YamlKeyOrItem();

    [GeneratedRegex(", ")]
    private static partial Regex CommaThenSpace();

    [GeneratedRegex(@"^---[ \t]*\r?\n(?<yaml>.*?)\r?\n---[ \t]*(\r?\n|\z)", RegexOptions.Singleline)]
    private static partial Regex FrontMatter();

    // Up to four words, so "First name" is fine but "The thing to remember is this" isn't
    [GeneratedRegex(@"^[\w@$./*-]+( [\w@$./*()-]+){0,3}\z")]
    private static partial Regex SensibleName();

    // Exactly three "~", because a longer row of them is often used to underline a heading in plain text
    [GeneratedRegex(@"^[ \t>]*(```|~~~(?!~))", RegexOptions.Multiline)]
    private static partial Regex CodeFence();

    // Not straight after a word or another bracket, which would be code
    [GeneratedRegex(@"(?<![\w\])])\[[^\]\r\n]+\]\([^)\s]+[^)\r\n]*\)")]
    private static partial Regex Link();

    [GeneratedRegex(@"^[ \t>]*(```|~~~(?!~)).*?(^[ \t>]*\1|\z)", RegexOptions.Multiline | RegexOptions.Singleline)]
    private static partial Regex FencedCode();

    // One of these lines is enough: "#!/bin/sh" at the very start, or a whole line that imports or defines something
    [GeneratedRegex(@"\A#!/|^(import [\w.]+( as \w+)?|from [\w.]+ import [\w*(][^\r\n]*|(def|class) \w+[^\r\n]*:)\r?$", RegexOptions.Multiline)]
    private static partial Regex DefinitelyCode();

    // The lines in the middle of a long comment often start with "*", like bullet points, so the whole comment is counted as one line of code
    [GeneratedRegex(@"/\*.*?\*/", RegexOptions.Singleline)]
    private static partial Regex CodeComment();

    // Lines that end like code, start with a comment or a common keyword, or set a value ("name = ..." or "[section]")
    [GeneratedRegex(@"([;{}]|\):|\*/)\s*\z|^\s*(//|/\*|#\s*(include|define|ifn?def|if|endif|pragma)\b|(import|from|def|class|return|if|elif|else|for|while|const|let|var|function|func|public|private|export|package|using|echo|local)\b.*[(={:]|[\w.\-""']+\s*[+:]?=\s|\[[\w. \-""']+\]\s*\z)")]
    private static partial Regex CodeLine();

    [GeneratedRegex(@"^\s*[-*+] \[[ xX]\] ", RegexOptions.Multiline)]
    private static partial Regex TaskListItem();

    [GeneratedRegex(@"(?<!\S)\*\*[^\s*][^*\r\n]*\*\*")]
    private static partial Regex Bold();

    [GeneratedRegex(@"(?<!`)`[^`\r\n]+`(?!`)")]
    private static partial Regex InlineCode();

    // Two or more in a row
    [GeneratedRegex(@"^\s{0,3}([-*+]|\d+\.) \S.*\r?\n(\s{0,6}([-*+]|\d+\.) \S)", RegexOptions.Multiline)]
    private static partial Regex ListItem();

    [GeneratedRegex(@"^> \S", RegexOptions.Multiline)]
    private static partial Regex Quote();

    [GeneratedRegex(@"^(?<level>\#{1,6}) \S", RegexOptions.Multiline)]
    private static partial Regex Heading();
}
