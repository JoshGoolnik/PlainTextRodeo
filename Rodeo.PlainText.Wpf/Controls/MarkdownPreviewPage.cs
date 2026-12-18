using System.Net;

namespace Rodeo.PlainText.Wpf.Controls;

/// <summary>
/// Wraps the HTML fragment from the Markdown parser in a complete page, with styling and a content security policy, ready for WebView2.
/// </summary>
public static class MarkdownPreviewPage
{
    // The Content Security Policy is the second lock on the door (scripts are already switched off in the WebView2 settings).
    // default-src 'none' blocks everything that isn't listed: scripts, iframes, external stylesheets, fonts and so on.
    // Images are allowed from https and data: URIs so that ![pictures](https://...) still show, and inline styles are allowed for the <style> block below.
    private const string ContentSecurityPolicy = "default-src 'none'; img-src https: data:; style-src 'unsafe-inline'";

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
        """;

    public static string Build(string? bodyHtml)
    {
        return $"""
            <!DOCTYPE html>
            <html>
            <head>
            <meta charset="utf-8">
            <meta http-equiv="Content-Security-Policy" content="{WebUtility.HtmlEncode(ContentSecurityPolicy)}">
            <style>
            {Styles}
            </style>
            </head>
            <body>
            {bodyHtml ?? string.Empty}
            </body>
            </html>
            """;
    }
}
