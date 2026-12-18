using Rodeo.PlainText.Core.Entities;
using Rodeo.PlainText.Core.Formats;

namespace Rodeo.PlainText.ViewModels;

/// <summary>
/// Everything the main window shows and does, with no WPF types in sight, so it can be unit tested (and reused by another UI one day).
/// The window binds to these properties. When the text or the format changes, the input is parsed again and the preview properties update.
/// </summary>
public class MainViewModel : ObservableObject
{
    public const string DefaultInputText = "Hello, World!";
    public const string ValidInputMessage = "Valid Input :)";
    public const string NothingToDisplayMessage = "Nothing to display.";

    private PlainTextFormat _selectedFormat;
    private string _inputText;

    public MainViewModel(FormatRegistry formatRegistry, string initialText = DefaultInputText)
    {
        Formats = formatRegistry.Formats;
        if (Formats.Count == 0)
        {
            throw new ArgumentException("The format registry has no formats in it.", nameof(formatRegistry));
        }

        // The fields are set directly, not through the properties, so the initial text is parsed once (below) rather than once per property
        _selectedFormat = Formats[0];
        _inputText = initialText;
        Refresh();
    }

    public IReadOnlyList<PlainTextFormat> Formats { get; }

    public PlainTextFormat SelectedFormat
    {
        get => _selectedFormat;
        set
        {
            // WPF can briefly push null into a ComboBox's SelectedItem (e.g. while its items are being rebuilt). That isn't a real choice, so ignore it
            if (value is null)
            {
                return;
            }

            if (SetProperty(ref _selectedFormat, value))
            {
                // A preview left over from the previous format would be misleading (e.g. a JSON tree sitting under an XML error), so start clean
                ClearPreviews();
                Refresh();
            }
        }
    }

    public string InputText
    {
        get => _inputText;
        set
        {
            if (SetProperty(ref _inputText, value ?? string.Empty))
            {
                Refresh();
            }
        }
    }

    // "field" (C# 14) is the compiler-generated backing field, so these properties don't each need a private field declared alongside them
    public string StatusText { get; private set => SetProperty(ref field, value); } = string.Empty;

    public IReadOnlyList<DataNode>? TreeNodes { get; private set => SetProperty(ref field, value); }

    public string? MarkdownHtml { get; private set => SetProperty(ref field, value); }

    public TableData? Table { get; private set => SetProperty(ref field, value); }

    // The line the parser complained about, so the editor can mark it. Null whenever the input is valid (or empty)
    public long? ErrorLineNumber { get; private set => SetProperty(ref field, value); }

    public PreviewKind ActivePreview
    {
        get;
        private set
        {
            if (SetProperty(ref field, value))
            {
                // These two are calculated from ActivePreview, so they change whenever it does
                OnPropertyChanged(nameof(IsTreePreviewVisible));
                OnPropertyChanged(nameof(IsMarkdownPreviewVisible));
                OnPropertyChanged(nameof(IsTablePreviewVisible));
            }
        }
    }

    public bool IsTreePreviewVisible => ActivePreview == PreviewKind.Tree;

    public bool IsMarkdownPreviewVisible => ActivePreview == PreviewKind.Markdown;

    public bool IsTablePreviewVisible => ActivePreview == PreviewKind.Table;

    private void Refresh()
    {
        var result = _selectedFormat.Parser.Parse(_inputText);
        ErrorLineNumber = result.Message != null ? result.LineNumber : null;

        if (result.Message != null)
        {
            // Invalid input: keep showing the last good preview, and say what's wrong.
            // Some errors (e.g. YAML's InvalidOperationException) come without a line number, so only mention the line when there is one
            StatusText = result.LineNumber != null ? $"Line {result.LineNumber}: {result.Message}" : result.Message;
            return;
        }

        switch (result)
        {
            case TreeResult { Node: not null } tree:
                TreeNodes = [tree.Node];
                ActivePreview = PreviewKind.Tree;
                StatusText = ValidInputMessage;
                break;
            case MarkdownResult { Html: not null } markdown:
                MarkdownHtml = markdown.Html;
                ActivePreview = PreviewKind.Markdown;
                StatusText = ValidInputMessage;
                break;
            case TableResult { Table: not null } table:
                Table = table.Table;
                ActivePreview = PreviewKind.Table;
                // The size of the table is worth knowing at a glance, especially for a file too long to scroll through
                StatusText = $"{ValidInputMessage} {CountOf(table.Table.Rows.Count, "row")}, {CountOf(table.Table.Headers.Count, "column")}";
                break;
            default:
                ClearPreviews();
                StatusText = NothingToDisplayMessage;
                break;
        }
    }

    private void ClearPreviews()
    {
        TreeNodes = null;
        MarkdownHtml = null;
        Table = null;
        ActivePreview = PreviewKind.None;
    }

    private static string CountOf(int count, string thing) => count == 1 ? $"1 {thing}" : $"{count} {thing}s";
}
