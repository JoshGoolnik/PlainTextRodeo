using Microsoft.Web.WebView2.Core;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;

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

    private bool _initialisationStarted;
    private bool _ready;

    public MarkdownPreview()
    {
        InitializeComponent();
        Loaded += MarkdownPreview_Loaded;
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

        // NavigateToString has a 2 MB limit. Fine for typical documents; very large ones will need a different approach later
        webView.CoreWebView2.NavigateToString(MarkdownPreviewPage.Build(Html));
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
        // Markdown can contain raw HTML, including <script> tags, and people paste Markdown from anywhere. Scripts stay off
        settings.IsScriptEnabled = false;
        settings.IsWebMessageEnabled = false;
        // Hides the URL box that pops up in the bottom corner when hovering over a link
        settings.IsStatusBarEnabled = false;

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

    private void WebView_NavigationStarting(object? sender, CoreWebView2NavigationStartingEventArgs e)
    {
        // Our own NavigateToString calls arrive as data: URIs (about:blank is the empty start page). Anything else means
        // someone clicked a link in the preview: open it in their browser rather than replacing the preview with a web page
        if (e.Uri.StartsWith("data:", StringComparison.OrdinalIgnoreCase) || e.Uri.StartsWith("about:", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }
        e.Cancel = true;
        OpenInDefaultBrowser(e.Uri);
    }

    private void WebView_NewWindowRequested(object? sender, CoreWebView2NewWindowRequestedEventArgs e)
    {
        // Links with target="_blank" would otherwise open a bare WebView2 popup window
        e.Handled = true;
        OpenInDefaultBrowser(e.Uri);
    }

    private static void OpenInDefaultBrowser(string uri)
    {
        // Web and email links only: a Markdown file shouldn't be able to launch programs or open local files with a click
        if (Uri.TryCreate(uri, UriKind.Absolute, out var parsed) &&
            (parsed.Scheme == Uri.UriSchemeHttp || parsed.Scheme == Uri.UriSchemeHttps || parsed.Scheme == Uri.UriSchemeMailto))
        {
            Process.Start(new ProcessStartInfo(parsed.AbsoluteUri) { UseShellExecute = true });
        }
    }
}
