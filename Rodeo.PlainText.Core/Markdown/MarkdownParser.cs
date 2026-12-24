using Markdig;
using Rodeo.PlainText.Core.Entities;
using Rodeo.PlainText.Core.Interfaces;

namespace Rodeo.PlainText.Core.Markdown;

public class MarkdownParser : IPlainTextDataParser
{
    // Building a pipeline is the expensive part, and a built pipeline is safe to share, so it's built once and reused by every parser (and by MarkdownBeautifier)
    internal static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
        // Tables, task lists, footnotes, auto-links and the other GitHub-style extras on top of plain CommonMark
        .UseAdvancedExtensions()
        // A "---" block of YAML at the top of the file (common in blogs and docs) is recognised and left out of the HTML,
        // rather than being rendered as a horizontal line followed by a heading
        .UseYamlFrontMatter()
        .Build();

    public ParseResult Parse(string markdown)
    {
        if (string.IsNullOrWhiteSpace(markdown))
        {
            // Empty or whitespace Markdown string, return an empty MarkdownResult with no HTML and no message
            return new MarkdownResult { Html = null, Message = null, LineNumber = null };
        }

        // No try/catch here, unlike the other parsers: any text is valid Markdown. Text that isn't Markdown syntax just becomes a paragraph.
        // "Markdig." is needed because inside this namespace, plain "Markdown" would mean Rodeo.PlainText.Core.Markdown (the namespace), not Markdig's class
        return new MarkdownResult { Html = Markdig.Markdown.ToHtml(markdown, Pipeline) };
    }
}
