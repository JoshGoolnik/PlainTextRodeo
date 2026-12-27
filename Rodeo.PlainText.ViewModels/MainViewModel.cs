using System.Text;
using System.Windows.Input;
using Rodeo.PlainText.Core.Comparison;
using Rodeo.PlainText.Core.Conversion;
using Rodeo.PlainText.Core.Entities;
using Rodeo.PlainText.Core.Formats;

namespace Rodeo.PlainText.ViewModels;

/// <summary>
/// Everything the main window shows and does, with no WPF types in sight, so it can be unit tested (and reused by another UI one day).
/// The window binds to these properties. When the text or the format changes, the input is parsed again and the preview properties update.
/// </summary>
public class MainViewModel : ObservableObject
{
    public const string AppName = "Plain Text Rodeo";
    public const string UntitledDocumentName = "Untitled";
    public const string DefaultInputText = "Hello, World!";
    public const string ValidInputMessage = "Valid Input :)";
    public const string NothingToDisplayMessage = "Nothing to display.";
    public const string NothingToBeautifyMessage = "Nothing to beautify.";
    public const string CannotBeautifyMessage = "Fix this error before beautifying. ";
    public const string CannotConvertMessage = "Couldn't convert to {0}. {1}";
    public const string DetectedMessage = "This looks like {0}. ";
    public const string CompareDialogTitle = "Compare with";
    public const string CannotCompareMessage = "Couldn't compare. {0}: {1}";
    public const string UnknownFormatMessage = "Can't tell what format this file is.";
    public const string ExportedMessage = "Exported to {0}.";
    public const string RecoveredMessage = "Recovered your unsaved changes. ";
    public const string RecoveredCopyMessage = "Recovered your unsaved changes as a new document, because {0} has been changed or moved since. ";
    public const string ConvertedMessage = "Converted from {0} to {1}.";

    private readonly FormatRegistry _formatRegistry;
    private readonly FormatDetector _formatDetector;
    private readonly IDialogService _dialogs;
    private readonly DraftStore? _draftStore;
    private readonly RelayCommand _beautifyCommand;
    private readonly RelayCommand _convertCommand;
    private PlainTextFormat _selectedFormat;
    private string _inputText;

    // What Save As suggests for a document that has never been saved
    private string _suggestedFileName = UntitledDocumentName;

    // The encoding the current file was read with, so saving writes it back the same way (e.g. keeping a BOM if it had one)
    private Encoding _encoding = TextFileEncoding.Default;

    // When the current file was last changed (UTC), as of opening or saving it. Null if there's no file
    private DateTime? _fileModifiedAt;

    // Without a draft store, no drafts are kept
    public MainViewModel(
        FormatRegistry formatRegistry, IDialogService dialogService, string initialText = DefaultInputText, DraftStore? draftStore = null)
    {
        _formatRegistry = formatRegistry;
        _formatDetector = new FormatDetector(formatRegistry);
        _dialogs = dialogService;
        _draftStore = draftStore;
        Formats = formatRegistry.Formats;
        if (Formats.Count == 0)
        {
            throw new ArgumentException("The format registry has no formats in it.", nameof(formatRegistry));
        }

        NewCommand = new RelayCommand(New);
        OpenCommand = new RelayCommand(Open);
        SaveCommand = new RelayCommand(() => Save());
        SaveAsCommand = new RelayCommand(() => SaveAs());
        _beautifyCommand = new RelayCommand(Beautify, () => _selectedFormat?.Beautifier is not null);
        CompareCommand = new RelayCommand(Compare);
        DetectFormatCommand = new RelayCommand(DetectFormat);
        // The parameter is the format to convert to. WPF can ask before it has set the parameter, so null gets a yes, and Convert ignores it
        _convertCommand = new RelayCommand(
            parameter => Convert(parameter as PlainTextFormat),
            parameter => parameter is not PlainTextFormat format || (format != _selectedFormat && format.Writer is not null));

        // The fields are set directly, not through the properties, so the initial text is parsed once (below) rather than once per property
        _selectedFormat = Formats[0];
        _inputText = initialText;
        Refresh();
    }

    public IReadOnlyList<PlainTextFormat> Formats { get; }

    public ICommand NewCommand { get; }

    public ICommand OpenCommand { get; }

    public ICommand SaveCommand { get; }

    public ICommand SaveAsCommand { get; }

    // Only available when the selected format has a beautifier
    public ICommand BeautifyCommand => _beautifyCommand;

    // Takes the format to convert to as its parameter. Available for every format except the current one
    public ICommand ConvertCommand => _convertCommand;

    // Compares the current text with a file
    public ICommand CompareCommand { get; }

    // The editor runs this when pasted text has replaced everything in it
    public ICommand DetectFormatCommand { get; }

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
                RaiseFormatCommandsChanged();
            }
        }
    }

    // Goes up by one each time a different document replaces the current one (New or Open), as opposed to the current one being edited.
    // The editor uses it to forget the undo history, so undo can't bring back the previous document's text
    public int DocumentNumber { get; private set => SetProperty(ref field, value); }

    public string InputText
    {
        get => _inputText;
        set
        {
            if (SetProperty(ref _inputText, value ?? string.Empty))
            {
                // Changing the format doesn't count as a change to the document (only the text is saved), but changing the text does
                IsDirty = true;
                Refresh();
            }
        }
    }

    // The file the text came from or was last saved to. Null for a document that has never been saved
    public string? FilePath
    {
        get;
        private set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(DocumentName));
                OnPropertyChanged(nameof(WindowTitle));
            }
        }
    }

    // True when the text has changed since it was opened or last saved
    public bool IsDirty
    {
        get;
        private set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(WindowTitle));
            }
        }
    }

    public string DocumentName => FilePath is null ? UntitledDocumentName : Path.GetFileName(FilePath);

    // The usual Windows convention: "file.json* - App", where the * means there are unsaved changes
    public string WindowTitle => $"{DocumentName}{(IsDirty ? "*" : string.Empty)} - {AppName}";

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
                // These are calculated from ActivePreview, so they change whenever it does
                OnPropertyChanged(nameof(IsTreePreviewVisible));
                OnPropertyChanged(nameof(IsMarkdownPreviewVisible));
                OnPropertyChanged(nameof(IsTablePreviewVisible));
            }
        }
    }

    public bool IsTreePreviewVisible => ActivePreview == PreviewKind.Tree;

    public bool IsMarkdownPreviewVisible => ActivePreview == PreviewKind.Markdown;

    public bool IsTablePreviewVisible => ActivePreview == PreviewKind.Table;

    /// <summary>
    /// Called by the window when it's about to close. Returns false if the window should stay open
    /// (the user cancelled, or chose to save and then cancelled the save or the save failed).
    /// </summary>
    public bool ConfirmCanClose()
    {
        if (!ConfirmCanDiscardChanges())
        {
            return false;
        }

        // The changes have been saved or the user doesn't want them, so there's nothing to recover next time
        _draftStore?.Delete();
        return true;
    }

    /// <summary>
    /// Asks where to save the preview as a web page or PDF, and saves it. The window calls this, because it has the preview.
    /// The document itself isn't affected: it still has unsaved changes if it did before.
    /// </summary>
    public async Task ExportAsync(IPreviewExporter exporter)
    {
        var path = _dialogs.ShowExportDialog(Path.GetFileNameWithoutExtension(FilePath ?? _suggestedFileName));
        if (path is null)
        {
            return;
        }

        try
        {
            await exporter.ExportAsync(path);
            StatusText = string.Format(ExportedMessage, path);
        }
        catch (Exception ex)
        {
            // Any exception, because this comes from WebView2 as well as from writing the file, and one escaping from here would crash the app
            _dialogs.ShowError($"Couldn't export to {Path.GetFileName(path)}: {ex.Message}");
        }
    }

    /// <summary>
    /// Brings the draft up to date: saves one if there are unsaved changes, and deletes it if there aren't. The app calls this every few seconds.
    /// Returns false if there's a draft to save but it couldn't be written.
    /// </summary>
    public bool UpdateDraft()
    {
        if (_draftStore is null)
        {
            return true;
        }

        // An empty document that has never been saved isn't worth asking about later
        if (!IsDirty || (FilePath is null && string.IsNullOrWhiteSpace(_inputText)))
        {
            _draftStore.Delete();
            return true;
        }

        return _draftStore.Save(new Draft(
            _inputText, _selectedFormat.Name, FilePath, _fileModifiedAt, _suggestedFileName, _encoding.CodePage, _encoding.GetPreamble().Length > 0));
    }

    /// <summary>
    /// Offers to bring back work that was never saved because the app crashed. Called once, when the app has started.
    /// The window holds one document, so it stops at the first draft the user wants. Any others are offered the next time the app starts.
    /// </summary>
    public void OfferToRecoverDraft()
    {
        foreach (var abandoned in _draftStore?.FindAbandoned() ?? [])
        {
            using (abandoned)
            {
                var draft = abandoned.Draft;
                switch (_dialogs.AskAboutDraft(Path.GetFileName(draft.FilePath) ?? draft.SuggestedFileName, abandoned.SavedAt))
                {
                    case DraftChoice.Recover:
                        Recover(draft);
                        // It's this window's draft now. Only let go of the old copy once the new one is safely on the disk
                        if (UpdateDraft())
                        {
                            abandoned.Delete();
                        }
                        return;
                    case DraftChoice.Delete:
                        abandoned.Delete();
                        break;
                }
            }
        }
    }

    private void Recover(Draft draft)
    {
        // If the file isn't as it was, saving these changes over it could lose someone's work, so they become a new document instead
        var fileIsUnchanged = draft.FilePath is not null && GetModifiedTime(draft.FilePath) is { } modifiedAt && modifiedAt == draft.FileModifiedAt;

        LoadDocument(draft.Text, _formatRegistry.FindByName(draft.FormatName) ?? _selectedFormat, fileIsUnchanged ? draft.FilePath : null);
        _encoding = TextFileEncoding.FromCodePage(draft.CodePage, draft.HasByteOrderMark);
        _suggestedFileName = Path.GetFileName(draft.FilePath) ?? draft.SuggestedFileName;
        IsDirty = true;
        StatusText = (draft.FilePath is null || fileIsUnchanged
            ? RecoveredMessage
            : string.Format(RecoveredCopyMessage, Path.GetFileName(draft.FilePath))) + StatusText;
    }

    // Null if the file isn't there or can't be reached
    private static DateTime? GetModifiedTime(string path)
    {
        try
        {
            return File.Exists(path) ? File.GetLastWriteTimeUtc(path) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private void New()
    {
        if (!ConfirmCanDiscardChanges())
        {
            return;
        }

        _encoding = TextFileEncoding.Default;
        LoadDocument(string.Empty, _selectedFormat, filePath: null);
    }

    private void Open()
    {
        if (!ConfirmCanDiscardChanges())
        {
            return;
        }

        if (ChooseAndReadFile() is not var (path, text, encoding))
        {
            return;
        }

        _encoding = encoding;
        // The extension picks the format. For an extension the registry doesn't know (e.g. .txt), look at the text, and if that's not clear keep the current format
        var knownFormat = _formatRegistry.FindByFilePath(path);
        var detectedFormat = knownFormat is null ? _formatDetector.Detect(text) : null;
        LoadDocument(text, knownFormat ?? detectedFormat ?? _selectedFormat, path);
        if (detectedFormat is not null)
        {
            StatusText = string.Format(DetectedMessage, detectedFormat.Name) + StatusText;
        }
    }

    // Asks for a file and reads it. Returns null if the user cancelled, or if it couldn't be read (after telling them why)
    private (string Path, string Text, Encoding Encoding)? ChooseAndReadFile(string? title = null)
    {
        var path = _dialogs.ShowOpenDialog(Formats, title);
        if (path is null)
        {
            return null;
        }

        try
        {
            var (text, encoding) = TextFileEncoding.ReadFile(path);
            return (path, text, encoding);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _dialogs.ShowError($"Couldn't open {Path.GetFileName(path)}: {ex.Message}");
            return null;
        }
    }

    // Reports how the data in the current text (including any unsaved changes) differs from the data in a file. Neither of them is changed
    private void Compare()
    {
        if (ChooseAndReadFile(CompareDialogTitle) is not var (path, otherText, _))
        {
            return;
        }

        var name = DocumentName;
        var otherName = Path.GetFileName(path);
        if (name == otherName)
        {
            // Two versions of the same file, perhaps in different folders
            name += " (open now)";
            otherName += " (on disk)";
        }

        // Kept up to date with whichever document is being read, so an error says which one it's in
        var reading = name;
        try
        {
            var data = DataReader.Read(_inputText, _selectedFormat);
            reading = otherName;
            var otherFormat = _formatRegistry.FindByFilePath(path) ?? _formatDetector.Detect(otherText) ?? throw new ConversionException(UnknownFormatMessage);
            var otherData = DataReader.Read(otherText, otherFormat);

            var notes = data.Notes.Select(note => $"{name}: {note}").Concat(otherData.Notes.Select(note => $"{otherName}: {note}"));
            var report = ComparisonReport.Write(DataComparer.Compare(data, otherData), name, otherName, notes);
            _dialogs.ShowComparison($"{name} and {otherName}", report);
        }
        catch (ConversionException ex)
        {
            _dialogs.ShowError(string.Format(CannotCompareMessage, reading, ex.Message));
        }
    }

    private void DetectFormat()
    {
        // A file's format comes from its extension, so pasting over the text of people.json doesn't make it a CSV file
        if (FilePath is not null || _formatDetector.Detect(_inputText) is not { } format || format == _selectedFormat)
        {
            return;
        }

        SelectedFormat = format;
        // Say why the format has changed
        StatusText = string.Format(DetectedMessage, format.Name) + StatusText;
    }

    // Tidies up the source text. It goes through InputText like any other edit, so it marks the document as changed and can be undone
    private void Beautify()
    {
        if (_selectedFormat.Beautifier is not { } beautifier)
        {
            return;
        }

        var tidied = beautifier.Beautify(_inputText);
        if (tidied is null)
        {
            // Refresh puts the error itself in the status bar, then this explains why nothing happened
            Refresh();
            StatusText = CannotBeautifyMessage + StatusText;
        }
        else if (tidied == _inputText)
        {
            StatusText = NothingToBeautifyMessage;
        }
        else
        {
            InputText = tidied;
        }
    }

    // Replaces the text with the same data in another format, and switches to that format
    private void Convert(PlainTextFormat? target)
    {
        if (target is null || target == _selectedFormat)
        {
            return;
        }

        var source = _selectedFormat;
        var result = FormatConverter.Convert(_inputText, source, target);
        if (result.Text is null)
        {
            StatusText = string.Format(CannotConvertMessage, target.Name, result.Message);
            return;
        }

        // The result is a new, unsaved document. If it kept the old path, Save would write Markdown (say) over the original people.csv.
        // Suggesting people.md instead is more helpful than Untitled
        if (FilePath is not null)
        {
            _suggestedFileName = Path.GetFileNameWithoutExtension(FilePath) + target.FileExtensions.FirstOrDefault();
        }
        FilePath = null;
        _fileModifiedAt = null;
        _encoding = TextFileEncoding.Default;

        // As in LoadDocument, the fields are set directly so that the text is only parsed once.
        // DocumentNumber stays the same, so the editor keeps its undo history and the original text can be brought back
        _inputText = result.Text;
        _selectedFormat = target;
        OnPropertyChanged(nameof(InputText));
        OnPropertyChanged(nameof(SelectedFormat));
        RaiseFormatCommandsChanged();
        IsDirty = true;
        ClearPreviews();
        Refresh();

        StatusText = string.Format(ConvertedMessage, source.Name, target.Name) + (result.Message is null ? string.Empty : " " + result.Message);
    }

    // Which of these are available depends on the selected format
    private void RaiseFormatCommandsChanged()
    {
        _beautifyCommand.RaiseCanExecuteChanged();
        _convertCommand.RaiseCanExecuteChanged();
    }

    // Returns true if the file was saved
    private bool Save() => FilePath is null ? SaveAs() : WriteFile(FilePath);

    // Returns true if the file was saved
    private bool SaveAs()
    {
        var suggestedFileName = FilePath is null ? _suggestedFileName : Path.GetFileName(FilePath);
        var path = _dialogs.ShowSaveDialog(Formats, _selectedFormat, suggestedFileName);
        return path is not null && WriteFile(path);
    }

    private bool WriteFile(string path)
    {
        // Chosen before the file is touched, because WriteAllText empties the file before it starts writing
        var encoding = TextFileEncoding.ChooseForSaving(_inputText, _encoding);
        try
        {
            // The text is written exactly as it is in the editor, including its line endings
            File.WriteAllText(path, _inputText, encoding);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _dialogs.ShowError($"Couldn't save {Path.GetFileName(path)}: {ex.Message}");
            return false;
        }

        _encoding = encoding;
        FilePath = path;
        _fileModifiedAt = GetModifiedTime(path);
        IsDirty = false;
        UpdateDraft();
        return true;
    }

    // Before anything replaces the current text: if it has unsaved changes, ask whether to save them first.
    // Returns true if it's fine to go ahead
    private bool ConfirmCanDiscardChanges()
    {
        if (!IsDirty)
        {
            return true;
        }

        return _dialogs.AskAboutUnsavedChanges(DocumentName) switch
        {
            UnsavedChangesChoice.Save => Save(),
            UnsavedChangesChoice.Discard => true,
            _ => false
        };
    }

    // Replaces the whole document: text, format and file. The fields are set directly and the notifications raised by hand,
    // so the text is parsed once and the document isn't marked as changed (InputText's setter would do both)
    private void LoadDocument(string text, PlainTextFormat format, string? filePath)
    {
        _inputText = text;
        _selectedFormat = format;
        OnPropertyChanged(nameof(InputText));
        OnPropertyChanged(nameof(SelectedFormat));
        RaiseFormatCommandsChanged();
        // After InputText, so the editor already has the new text when it clears the undo history
        DocumentNumber++;

        FilePath = filePath;
        _fileModifiedAt = filePath is null ? null : GetModifiedTime(filePath);
        _suggestedFileName = UntitledDocumentName;
        IsDirty = false;
        UpdateDraft();
        ClearPreviews();
        Refresh();
    }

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
