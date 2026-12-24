using Microsoft.Web.WebView2.Core;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace Rodeo.PlainText.Wpf.Controls;

/// <summary>
/// Shows an HTML fragment from the Markdown parser in a locked-down WebView2.
/// WebView2 has no property you can bind HTML to, so this control adds one: bind Html, and the control navigates whenever it changes.
/// </summary>
public partial class MarkdownPreview : UserControl
{
    // A dependency property is what makes Html bindable in XAML. OnHtmlChanged runs whenever the bound value changes
    public static readonly DependencyProperty HtmlProperty = DependencyProperty.Register(
        nameof(Html), typeof(string), typeof(MarkdownPreview), new PropertyMetadata(null, OnHtmlChanged));

    // How long to wait after the last change before redrawing a page with diagrams
    private static readonly TimeSpan DiagramDelay = TimeSpan.FromMilliseconds(400);

    private readonly DispatcherTimer _diagramTimer = new() { Interval = DiagramDelay };
    private bool _initialisationStarted;
    private bool _ready;

    public MarkdownPreview()
    {
        InitializeComponent();
        Loaded += MarkdownPreview_Loaded;
        _diagramTimer.Tick += (_, _) => Navigate();
    }

    public string? Html
    {
        get => (string?)GetValue(HtmlProperty);
        set => SetValue(HtmlProperty, value);
    }

    private static void OnHtmlChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e) => ((MarkdownPreview)sender).ShowCurrentHtml();

    private async void MarkdownPreview_Loaded(object sender, RoutedEventArgs e)
    {
        // Loaded fires again if the control is removed from the window and put back, but WebView2 only needs starting once
        if (_initialisationStarted)
        {
            return;
        }
        _initialisationStarted = true;
        await InitialiseAsync();
    }

    private void ShowCurrentHtml()
    {
        // WebView2 starts up asynchronously and can't show anything until it's ready. That's fine: Html always holds the latest value,
        // and InitialiseAsync calls this again once WebView2 is up, so nothing is lost in the meantime
        if (!_ready)
        {
            return;
        }

        // Drawing diagrams is slow enough to flicker if it happens on every keystroke, so wait for a pause in the typing.
        // Stop then Start restarts the countdown
        _diagramTimer.Stop();
        if (MarkdownPreviewPage.HasDiagram(Html))
        {
            _diagramTimer.Start();
        }
        else
        {
            Navigate();
        }
    }

    private void Navigate()
    {
        _diagramTimer.Stop();
        // Only a page with diagrams needs scripts. This setting takes effect from the next navigation, which is the one below
        webView.CoreWebView2.Settings.IsScriptEnabled = MarkdownPreviewPage.HasDiagram(Html);
        // WebView2 asks for this address through WebView_WebResourceRequested, which is where the page gets built.
        // (NavigateToString would be simpler, but a page loaded that way can't load scripts from us, and it has a 2 MB limit)
        webView.CoreWebView2.Navigate(MarkdownPreviewPage.Address);
    }

    private async Task InitialiseAsync()
    {
        try
        {
            // By default WebView2 keeps its browser profile in a folder next to the .exe, which fails once the app is installed
            // somewhere read-only like Program Files. %LocalAppData%\PlainTextRodeo\WebView2 is always writable
            var userDataFolder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PlainTextRodeo", "WebView2");
            var environment = await CoreWebView2Environment.CreateAsync(browserExecutableFolder: null, userDataFolder: userDataFolder);
            await webView.EnsureCoreWebView2Async(environment);
        }
        catch (WebView2RuntimeNotFoundException)
        {
            ShowUnavailable("Markdown preview unavailable: the Microsoft Edge WebView2 Runtime isn't installed.");
            return;
        }
        catch (Exception ex)
        {
            // This runs from an async void event handler, so an exception escaping here would crash the app
            ShowUnavailable($"Markdown preview unavailable: {ex.Message}");
            return;
        }

        var settings = webView.CoreWebView2.Settings;
        // Off to begin with. Navigate switches scripts on for pages with diagrams, and the content security policy limits which ones can run
        settings.IsScriptEnabled = false;
        settings.IsWebMessageEnabled = false;
        // Hides the URL box that pops up in the bottom corner when hovering over a link
        settings.IsStatusBarEnabled = false;

        webView.CoreWebView2.AddWebResourceRequestedFilter(MarkdownPreviewPage.Origin + "/*", CoreWebView2WebResourceContext.All);
        webView.CoreWebView2.WebResourceRequested += WebView_WebResourceRequested;
        webView.CoreWebView2.NavigationStarting += WebView_NavigationStarting;
        webView.CoreWebView2.NewWindowRequested += WebView_NewWindowRequested;

        _ready = true;
        ShowCurrentHtml();
    }

    private void ShowUnavailable(string message)
    {
        webView.Visibility = Visibility.Collapsed;
        unavailableText.Text = message;
        unavailableText.Visibility = Visibility.Visible;
    }

    // Plays the part of the web server for the preview's address
    private void WebView_WebResourceRequested(object? sender, CoreWebView2WebResourceRequestedEventArgs e)
    {
        var environment = webView.CoreWebView2.Environment;
        e.Response = new Uri(e.Request.Uri).GetLeftPart(UriPartial.Path) switch
        {
            MarkdownPreviewPage.Address => environment.CreateWebResourceResponse(
                new MemoryStream(Encoding.UTF8.GetBytes(MarkdownPreviewPage.Build(Html))), 200, "OK",
                $"Content-Type: text/html; charset=utf-8\r\nContent-Security-Policy: {MarkdownPreviewPage.ContentSecurityPolicy}\r\nCache-Control: no-store"),
            MarkdownPreviewPage.Origin + MarkdownPreviewPage.MermaidScriptPath => ScriptResponse("mermaid.min.js"),
            MarkdownPreviewPage.Origin + MarkdownPreviewPage.DiagramsScriptPath => ScriptResponse("diagrams.js"),
            // Something in the Markdown with a relative address, such as ![x](picture.png)
            _ => environment.CreateWebResourceResponse(null, 404, "Not Found", string.Empty)
        };

        // The scripts are built into the .exe (see the .csproj), so diagrams work offline
        CoreWebView2WebResourceResponse ScriptResponse(string fileName) => environment.CreateWebResourceResponse(
            typeof(MarkdownPreview).Assembly.GetManifestResourceStream("Rodeo.Preview." + fileName), 200, "OK",
            "Content-Type: text/javascript; charset=utf-8");
    }

    private void WebView_NavigationStarting(object? sender, CoreWebView2NavigationStartingEventArgs e)
    {
        // The preview page itself, or the empty page that WebView2 starts with
        if (e.Uri == MarkdownPreviewPage.Address || e.Uri == "about:blank")
        {
            return;
        }

        // Anything else means someone clicked a link in the preview: open it in their browser rather than replacing the preview with a web page.
        // Raw HTML can also redirect the page without a click (<meta http-equiv="refresh">), and that shouldn't open anything
        e.Cancel = true;
        if (e.IsUserInitiated)
        {
            OpenInDefaultBrowser(e.Uri);
        }
    }

    private void WebView_NewWindowRequested(object? sender, CoreWebView2NewWindowRequestedEventArgs e)
    {
        // Links with target="_blank" would otherwise open a bare WebView2 popup window
        e.Handled = true;
        if (e.IsUserInitiated)
        {
            OpenInDefaultBrowser(e.Uri);
        }
    }

    private static void OpenInDefaultBrowser(string uri)
    {
        // A relative link, such as [notes](notes.md), points at the preview's made-up address, where there's nothing for a browser to open
        if (uri.StartsWith(MarkdownPreviewPage.Origin + "/", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        // Web and email links only: a Markdown file shouldn't be able to launch programs or open local files with a click
        if (Uri.TryCreate(uri, UriKind.Absolute, out var parsed) &&
            (parsed.Scheme == Uri.UriSchemeHttp || parsed.Scheme == Uri.UriSchemeHttps || parsed.Scheme == Uri.UriSchemeMailto))
        {
            Process.Start(new ProcessStartInfo(parsed.AbsoluteUri) { UseShellExecute = true });
        }
    }
}
