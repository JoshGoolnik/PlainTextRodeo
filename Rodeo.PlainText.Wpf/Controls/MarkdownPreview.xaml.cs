using Microsoft.Web.WebView2.Core;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Rodeo.PlainText.ViewModels;

namespace Rodeo.PlainText.Wpf.Controls;

/// <summary>
/// Shows an HTML fragment from the Markdown parser in a locked-down WebView2.
/// WebView2 has no property you can bind HTML to, so this control adds one: bind Html, and the control updates the page whenever it changes.
/// </summary>
public partial class MarkdownPreview : UserControl, IPreviewExporter
{
    // A dependency property is what makes Html bindable in XAML. OnHtmlChanged runs whenever the bound value changes
    public static readonly DependencyProperty HtmlProperty = DependencyProperty.Register(
        nameof(Html), typeof(string), typeof(MarkdownPreview), new PropertyMetadata(null, OnHtmlChanged));

    // How long to wait after the last change before redrawing a page with diagrams
    private static readonly TimeSpan DiagramDelay = TimeSpan.FromMilliseconds(400);

    // How long an export waits for the page to be up to date
    private static readonly TimeSpan ExportTimeout = TimeSpan.FromSeconds(10);

    // Read the first time it's needed
    private static readonly Lazy<string> PreviewScript = new(ReadPreviewScript);

    private readonly DispatcherTimer _diagramTimer = new() { Interval = DiagramDelay };
    private bool _initialisationStarted;
    private bool _ready;

    // True from deciding to load a page until it can be updated
    private bool _loading;

    // Which navigation is loading our page, so events about any other can be ignored
    private ulong _navigationId;

    // The HTML the page is showing (or about to), and where to scroll to once it has loaded
    private string? _pageHtml;
    private double _scrollPosition;

    public MarkdownPreview()
    {
        InitializeComponent();
        Loaded += MarkdownPreview_Loaded;
        _diagramTimer.Tick += (_, _) => UpdatePage();
    }

    public string? Html
    {
        get => (string?)GetValue(HtmlProperty);
        set => SetValue(HtmlProperty, value);
    }

    public async Task ExportAsync(string path)
    {
        var html = await GetFinishedHtmlAsync();
        if (!string.Equals(Path.GetExtension(path), ".pdf", StringComparison.OrdinalIgnoreCase))
        {
            await File.WriteAllTextAsync(path, MarkdownPreviewPage.BuildForExport(Path.GetFileNameWithoutExtension(path), html));
            return;
        }

        // WebView2 prints the page that's on the screen. Sizes are in inches, and the default is US Letter
        var settings = webView.CoreWebView2.Environment.CreatePrintSettings();
        if (RegionInfo.CurrentRegion.IsMetric)
        {
            // A4
            (settings.PageWidth, settings.PageHeight) = (8.27, 11.69);
        }
        settings.MarginTop = settings.MarginBottom = settings.MarginLeft = settings.MarginRight = 0.7;
        // The shading behind code and table headers
        settings.ShouldPrintBackgrounds = true;
        if (!await webView.CoreWebView2.PrintToPdfAsync(path, settings))
        {
            throw new IOException("The file couldn't be written. It may be open in another program.");
        }
    }

    // Waits for any changes that aren't on the page yet, such as a diagram that's still being drawn
    private async Task<string> GetFinishedHtmlAsync()
    {
        var timer = Stopwatch.StartNew();
        while (timer.Elapsed < ExportTimeout)
        {
            if (_ready && !_loading && !_diagramTimer.IsEnabled
                && await RunScriptAsync("window.rodeoPreview?.getHtml()") is { } json && JsonSerializer.Deserialize<string?>(json) is { } html)
            {
                return html;
            }
            await Task.Delay(50);
        }
        throw new TimeoutException("The preview isn't ready.");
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
        // WebView2 starts up asynchronously and can't show anything until it's ready, and a page can't be updated until it has loaded. That's fine:
        // Html always holds the latest value, and this is called again once WebView2 or the page is ready, so nothing is lost in the meantime
        if (!_ready || _loading)
        {
            return;
        }

        // Drawing diagrams is slow, so wait for a pause in the typing. Stop then Start restarts the countdown
        _diagramTimer.Stop();
        if (MarkdownPreviewPage.HasDiagram(Html))
        {
            _diagramTimer.Start();
        }
        else
        {
            UpdatePage();
        }
    }

    // Changes the page that's already there if possible, which keeps its scroll position. Loading a new page would jump back to the top.
    // async void because nothing waits for it. The methods it calls catch their own exceptions, because one escaping from here would crash the app
    private async void UpdatePage()
    {
        _diagramTimer.Stop();
        if (_loading)
        {
            return;
        }

        // Html is null when there's a new document or format, which should start at the top.
        // Scripts can only be switched on or off by loading a page, so that's also needed when the first diagram appears or the last one goes
        if (Html is not { } html || MarkdownPreviewPage.HasDiagram(html) != MarkdownPreviewPage.HasDiagram(_pageHtml))
        {
            await LoadPageAsync();
            return;
        }

        _pageHtml = html;
        // Serialising the HTML turns it into a JavaScript string, with all the escaping that needs
        if (await RunScriptAsync($"window.rodeoPreview?.show({JsonSerializer.Serialize(html)}) === true") != "true")
        {
            await LoadPageAsync();
        }
    }

    private async Task LoadPageAsync()
    {
        if (_loading)
        {
            return;
        }

        _loading = true;
        _scrollPosition = Html is null ? 0 : await GetScrollPositionAsync();
        _pageHtml = Html;
        try
        {
            // Only a page with diagrams needs scripts. This setting takes effect from the next navigation, which is the one below
            webView.CoreWebView2.Settings.IsScriptEnabled = MarkdownPreviewPage.HasDiagram(_pageHtml);
            // WebView2 asks for this address through WebView_WebResourceRequested, which is where the page gets built.
            // (NavigateToString would be simpler, but a page loaded that way can't load scripts from us, and it has a 2 MB limit)
            webView.CoreWebView2.Navigate(MarkdownPreviewPage.Address);
        }
        catch (Exception ex)
        {
            // For example, WebView2's own process has crashed. _loading stays true, so nothing tries to use it again
            ShowUnavailable($"Markdown preview unavailable: {ex.Message} Restart the app to get it back.");
        }
    }

    // The page's text is all there (though pictures may still be on their way)
    private async void WebView_DOMContentLoaded(object? sender, CoreWebView2DOMContentLoadedEventArgs e)
    {
        if (e.NavigationId != _navigationId)
        {
            return;
        }

        // A page with a diagram has already loaded this script itself
        if (!MarkdownPreviewPage.HasDiagram(_pageHtml))
        {
            await RunScriptAsync(PreviewScript.Value);
        }
        await RunScriptAsync($"window.rodeoPreview?.scrollToPosition({_scrollPosition.ToString(CultureInfo.InvariantCulture)})");
        FinishLoading();
    }

    // Normally the page has already finished loading by now, and this is only needed if it couldn't be loaded
    private void WebView_NavigationCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs e)
    {
        if (e.NavigationId == _navigationId && !e.IsSuccess)
        {
            FinishLoading();
        }
    }

    private void FinishLoading()
    {
        _loading = false;
        // Catch up with anything typed while the page was loading
        if (Html != _pageHtml)
        {
            ShowCurrentHtml();
        }
    }

    private async Task<double> GetScrollPositionAsync() =>
        double.TryParse(await RunScriptAsync("window.scrollY"), CultureInfo.InvariantCulture, out var position) ? position : 0;

    // Runs a script of ours in the page and returns its result as JSON, or null if it couldn't be run.
    // IsScriptEnabled and the content security policy only apply to scripts in the page itself, so this works even when they block everything
    private async Task<string?> RunScriptAsync(string script)
    {
        try
        {
            return await webView.CoreWebView2.ExecuteScriptAsync(script);
        }
        catch (Exception)
        {
            // The caller tries loading the page again, and if that fails too it says so
            return null;
        }
    }

    private static string ReadPreviewScript()
    {
        using var reader = new StreamReader(OpenResource("preview.js"));
        return reader.ReadToEnd();
    }

    // The scripts are built into the .exe (see the .csproj), so diagrams work offline
    private static Stream OpenResource(string fileName) =>
        typeof(MarkdownPreview).Assembly.GetManifestResourceStream("Rodeo.Preview." + fileName)
        ?? throw new InvalidOperationException($"{fileName} is missing from the app.");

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
        // Off to begin with. LoadPageAsync switches scripts on for pages with diagrams, and the content security policy limits which ones can run
        settings.IsScriptEnabled = false;
        settings.IsWebMessageEnabled = false;
        // Hides the URL box that pops up in the bottom corner when hovering over a link
        settings.IsStatusBarEnabled = false;

        webView.CoreWebView2.AddWebResourceRequestedFilter(MarkdownPreviewPage.Origin + "/*", CoreWebView2WebResourceContext.All);
        webView.CoreWebView2.WebResourceRequested += WebView_WebResourceRequested;
        webView.CoreWebView2.NavigationStarting += WebView_NavigationStarting;
        webView.CoreWebView2.DOMContentLoaded += WebView_DOMContentLoaded;
        webView.CoreWebView2.NavigationCompleted += WebView_NavigationCompleted;
        webView.CoreWebView2.NewWindowRequested += WebView_NewWindowRequested;

        _ready = true;
        await LoadPageAsync();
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
                new MemoryStream(Encoding.UTF8.GetBytes(MarkdownPreviewPage.Build(_pageHtml))), 200, "OK",
                $"Content-Type: text/html; charset=utf-8\r\nContent-Security-Policy: {MarkdownPreviewPage.ContentSecurityPolicy}\r\nCache-Control: no-store"),
            MarkdownPreviewPage.Origin + MarkdownPreviewPage.MermaidScriptPath => ScriptResponse("mermaid.min.js"),
            MarkdownPreviewPage.Origin + MarkdownPreviewPage.PreviewScriptPath => ScriptResponse("preview.js"),
            // Something in the Markdown with a relative address, such as ![x](picture.png)
            _ => environment.CreateWebResourceResponse(null, 404, "Not Found", string.Empty)
        };

        CoreWebView2WebResourceResponse ScriptResponse(string fileName) => environment.CreateWebResourceResponse(
            OpenResource(fileName), 200, "OK", "Content-Type: text/javascript; charset=utf-8");
    }

    private void WebView_NavigationStarting(object? sender, CoreWebView2NavigationStartingEventArgs e)
    {
        // The preview page itself, or the empty page that WebView2 starts with
        if (e.Uri == MarkdownPreviewPage.Address || e.Uri == "about:blank")
        {
            _navigationId = e.NavigationId;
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
