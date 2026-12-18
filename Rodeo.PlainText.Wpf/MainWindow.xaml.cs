using Microsoft.Web.WebView2.Core;
using Rodeo.PlainText.Core.Entities;
using Rodeo.PlainText.Core.Interfaces;
using Rodeo.PlainText.Core.Json;
using Rodeo.PlainText.Core.Markdown;
using Rodeo.PlainText.Core.Xml;
using Rodeo.PlainText.Core.Yaml;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;

namespace Rodeo.PlainText.Wpf;

/// <summary>
/// Interaction logic for MainWindow.xaml
/// </summary>
public partial class MainWindow : Window
{
    private const string ValidInputMessage = "Valid Input :)";
    private const string NothingToDisplayMessage = "Nothing to display.";

    // WebView2 starts up asynchronously, after the window has loaded. Until it's ready it can't show anything,
    // so the latest Markdown page waits here and is shown as soon as WebView2 is up.
    private bool _markdownPreviewReady;
    private string? _pendingMarkdownPage;

    public MainWindow()
    {
        InitializeComponent();
        fileTypeComboBox.SelectionChanged += fileTypeComboBox_SelectionChanged;
        inputTextBox.TextChanged += inputTextBox_TextChanged;
        Loaded += MainWindow_Loaded;
        InputUpdate();
    }

    private async void MainWindow_Loaded(object sender, RoutedEventArgs e) => await InitialiseMarkdownPreviewAsync();

    private void fileTypeComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        // A preview left over from the previous format would be misleading (e.g. a JSON tree sitting under a YAML error), so start clean
        ClearPreviews();
        InputUpdate();
    }

    private void inputTextBox_TextChanged(object sender, TextChangedEventArgs e) => InputUpdate();

    private void InputUpdate()
    {
        var selectedFileType = ((ComboBoxItem)fileTypeComboBox.SelectedItem).Content.ToString();
        var input = inputTextBox.Text;
        ParseAndShowInput(selectedFileType, input);
    }

    private void ParseAndShowInput(string? fileType, string input)
    {
        IPlainTextDataParser parser;
        switch (fileType?.ToLower())
        {
            case "json":
                parser = new JsonParser();
                break;
            case "yaml":
                parser = new YamlParser();
                break;
            case "xml":
                parser = new XmlParser();
                break;
            case "markdown":
                parser = new MarkdownParser();
                break;
            // Add handling for other file types here
            default:
                statusTextBox.Text = $"Unsupported file type: {fileType}";
                ClearPreviews();
                return;
        }
        ShowResult(parser.Parse(input));
    }

    private void ShowResult(ParseResult result)
    {
        if (result.Message != null)
        {
            // Invalid input: keep showing the last good preview, and say what's wrong.
            // Some errors (e.g. YAML's InvalidOperationException) come without a line number, so only mention the line when we have one.
            statusTextBox.Text = result.LineNumber != null ? $"Line {result.LineNumber}: {result.Message}" : result.Message;
            return;
        }

        switch (result)
        {
            case TreeResult { Node: not null } tree:
                ShowTree(tree.Node);
                break;
            case MarkdownResult { Html: not null } markdown:
                ShowMarkdown(markdown.Html);
                break;
            default:
                ClearPreviews();
                statusTextBox.Text = NothingToDisplayMessage;
                break;
        }
    }

    private void ShowTree(DataNode node)
    {
        outputTreeView.ItemsSource = new[] { node };
        outputTreeView.Visibility = Visibility.Visible;
        markdownWebView.Visibility = Visibility.Collapsed;
        statusTextBox.Text = ValidInputMessage;
    }

    private void ShowMarkdown(string html)
    {
        outputTreeView.Visibility = Visibility.Collapsed;
        markdownWebView.Visibility = Visibility.Visible;
        NavigateMarkdownPreview(MarkdownPreviewPage.Build(html));
        statusTextBox.Text = ValidInputMessage;
    }

    private void ClearPreviews()
    {
        outputTreeView.ItemsSource = null;
        NavigateMarkdownPreview(MarkdownPreviewPage.Build(null));
    }

    private void NavigateMarkdownPreview(string page)
    {
        if (_markdownPreviewReady)
        {
            // NavigateToString has a 2 MB limit. Fine for typical documents; very large ones will need a different approach later
            markdownWebView.CoreWebView2.NavigateToString(page);
        }
        else
        {
            _pendingMarkdownPage = page;
        }
    }

    private async Task InitialiseMarkdownPreviewAsync()
    {
        try
        {
            // By default WebView2 keeps its browser profile in a folder next to the .exe, which fails once the app is installed
            // somewhere read-only like Program Files. %LocalAppData%\PlainTextRodeo\WebView2 is always writable
            var userDataFolder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PlainTextRodeo", "WebView2");
            var environment = await CoreWebView2Environment.CreateAsync(browserExecutableFolder: null, userDataFolder: userDataFolder);
            await markdownWebView.EnsureCoreWebView2Async(environment);
        }
        catch (WebView2RuntimeNotFoundException)
        {
            statusTextBox.Text = "Markdown preview unavailable: the Microsoft Edge WebView2 Runtime isn't installed.";
            return;
        }
        catch (Exception ex)
        {
            // This runs from an async void event handler, so an exception escaping here would crash the app
            statusTextBox.Text = $"Markdown preview unavailable: {ex.Message}";
            return;
        }

        var settings = markdownWebView.CoreWebView2.Settings;
        // Markdown can contain raw HTML, including <script> tags, and people paste Markdown from anywhere. Scripts stay off
        settings.IsScriptEnabled = false;
        settings.IsWebMessageEnabled = false;
        // Hides the URL box that pops up in the bottom corner when hovering over a link
        settings.IsStatusBarEnabled = false;

        markdownWebView.CoreWebView2.NavigationStarting += MarkdownWebView_NavigationStarting;
        markdownWebView.CoreWebView2.NewWindowRequested += MarkdownWebView_NewWindowRequested;

        _markdownPreviewReady = true;
        if (_pendingMarkdownPage != null)
        {
            markdownWebView.CoreWebView2.NavigateToString(_pendingMarkdownPage);
            _pendingMarkdownPage = null;
        }
    }

    private void MarkdownWebView_NavigationStarting(object? sender, CoreWebView2NavigationStartingEventArgs e)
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

    private void MarkdownWebView_NewWindowRequested(object? sender, CoreWebView2NewWindowRequestedEventArgs e)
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
