using System.Net;

namespace Rodeo.PlainText.Wpf.Controls;

/// <summary>
/// Wraps the HTML fragment from the Markdown parser in a complete page, with styling and a content security policy, ready for WebView2.
/// </summary>
/// <remarks>
/// The page needs an address so that it can load the diagram scripts. Nothing is really on the network there: MarkdownPreview answers every request itself.
/// 0.0.0.1 can never be a real website, and it's what Microsoft's own BlazorWebView uses for the same job.
/// </remarks>
public static class MarkdownPreviewPage
{
    public const string Origin = "https://0.0.0.1";
    public const string Address = Origin + "/preview";
    public const string MermaidScriptPath = "/mermaid.min.js";
    public const string PreviewScriptPath = "/preview.js";

    // The Content Security Policy says what the page is allowed to load. Markdown can contain raw HTML, including <script> tags, and people paste it from anywhere.
    // default-src 'none' blocks everything that isn't listed: iframes, external stylesheets, fonts and so on.
    // The only scripts allowed are our own two files, by exact address, so a script in the Markdown itself never runs.
    // For a page with no diagrams there's a second lock: MarkdownPreview switches scripts off completely.
    // Images are allowed from https and data: URIs so that ![pictures](https://...) still show. Inline styles are for the <style> block below, and Mermaid's.
    // base-uri and form-action aren't covered by default-src, so they're blocked separately
    public const string ContentSecurityPolicy =
        $"default-src 'none'; script-src {Origin}{MermaidScriptPath} {Origin}{PreviewScriptPath}; "
        + "img-src https: data:; style-src 'unsafe-inline'; base-uri 'none'; form-action 'none'";

    // An exported page has no scripts of ours, so none are allowed at all. It can also show pictures from the folder it's in
    private const string ExportContentSecurityPolicy =
        "default-src 'none'; img-src 'self' file: https: data:; style-src 'unsafe-inline'; base-uri 'none'; form-action 'none'";

    // A plain, GitHub-like look. Kept deliberately small: it's a preview, not a theme
    private const string Styles = """
        :root { color-scheme: light; }
        body { font-family: "Segoe UI", system-ui, sans-serif; font-size: 15px; line-height: 1.5; color: #1f2328; margin: 0; padding: 16px 24px; }
        h1, h2 { border-bottom: 1px solid #d1d9e0; padding-bottom: 0.3em; }
        h1, h2, h3, h4, h5, h6 { margin: 1.2em 0 0.6em; line-height: 1.25; }
        h1:first-child, h2:first-child, h3:first-child { margin-top: 0; }
        a { color: #0969da; }
        code, pre { font-family: Consolas, "Cascadia Mono", monospace; font-size: 13px; background: #f6f8fa; border-radius: 6px; }
        code { padding: 0.15em 0.35em; }
        pre { padding: 12px 16px; overflow-x: auto; }
        pre code { padding: 0; background: none; }
        blockquote { margin: 0; padding: 0 1em; color: #59636e; border-left: 4px solid #d1d9e0; }
        table { border-collapse: collapse; }
        th, td { border: 1px solid #d1d9e0; padding: 6px 13px; }
        th { background: #f6f8fa; }
        img { max-width: 100%; }
        hr { border: none; border-top: 1px solid #d1d9e0; }
        ul.contains-task-list { list-style: none; padding-left: 1.2em; }
        .diagram { margin: 1em 0; text-align: center; }
        .diagram svg { max-width: 100%; height: auto; }
        .diagram-error { margin: 1em 0 0.5em; padding: 8px 12px; color: #82071e; background: #ffebe9; border-radius: 6px; font-family: Consolas, "Cascadia Mono", monospace; font-size: 13px; white-space: pre-wrap; }
        @media print {
            body { padding: 0; }
            pre { white-space: pre-wrap; overflow-wrap: anywhere; }
            h1, h2, h3, h4, h5, h6 { break-after: avoid; }
            tr, img, .diagram { break-inside: avoid; }
        }
        """;

    // Looks for what Markdig writes for a ```mermaid block. A mention of it in ordinary text doesn't match, because the quotes are escaped there
    public static bool HasDiagram(string? bodyHtml) =>
        bodyHtml?.Contains("<pre class=\"mermaid\"", StringComparison.OrdinalIgnoreCase) == true;

    public static string Build(string? bodyHtml)
    {
        // In the head, because an unclosed comment in the Markdown would swallow anything after it. "defer" makes them wait for the rest of the page.
        // preview.js has to be in the page here, because it must stop Mermaid from drawing everything by itself as soon as the page has loaded
        var scripts = HasDiagram(bodyHtml)
            ? $"""
                <script defer src="{MermaidScriptPath}"></script>
                <script defer src="{PreviewScriptPath}"></script>
                """
            : string.Empty;

        // No line breaks around the HTML, because preview.js compares what's in the body with the HTML of the next version
        return $"""
            <!DOCTYPE html>
            <html>
            <head>
            <meta charset="utf-8">
            <style>
            {Styles}
            </style>
            {scripts}
            </head>
            <body>{bodyHtml ?? string.Empty}</body></html>
            """;
    }

    /// <summary>
    /// A page that can be opened on its own. The body comes from the preview, so its diagrams are already drawn.
    /// </summary>
    public static string BuildForExport(string title, string bodyHtml) => $$"""
        <!DOCTYPE html>
        <html>
        <head>
        <meta charset="utf-8">
        <meta http-equiv="Content-Security-Policy" content="{{ExportContentSecurityPolicy}}">
        <meta name="viewport" content="width=device-width">
        <title>{{WebUtility.HtmlEncode(title)}}</title>
        <style>
        {{Styles}}
        @media screen { body { max-width: 900px; margin: 0 auto; } }
        </style>
        </head>
        <body>{{bodyHtml}}</body></html>
        """;
}
