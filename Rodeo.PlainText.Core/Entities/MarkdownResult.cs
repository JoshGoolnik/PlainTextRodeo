namespace Rodeo.PlainText.Core.Entities;

public record MarkdownResult : ParseResult
{
    // The rendered HTML fragment (just the body content, no <html> or <head>). How it gets styled and displayed is up to the UI
    public string? Html { get; init; }
}
