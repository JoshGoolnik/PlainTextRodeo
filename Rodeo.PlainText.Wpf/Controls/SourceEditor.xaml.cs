using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using ICSharpCode.AvalonEdit.Editing;
using ICSharpCode.AvalonEdit.Rendering;
using Rodeo.PlainText.Core.Json;
using Rodeo.PlainText.Core.Markdown;
using Rodeo.PlainText.Core.Xml;
using Rodeo.PlainText.Wpf.Highlighting;

namespace Rodeo.PlainText.Wpf.Controls;

/// <summary>
/// The source text editor: AvalonEdit with line numbers and a marker on the line the parser reports as wrong.
/// AvalonEdit's Text isn't a dependency property, so it can't be bound directly. This control adds a bindable Text and keeps the two in step.
/// </summary>
public partial class SourceEditor : UserControl
{
    // Two-way by default and updated on every change, to behave like the TextBox it replaces with UpdateSourceTrigger=PropertyChanged
    public static readonly DependencyProperty TextProperty = DependencyProperty.Register(
        nameof(Text), typeof(string), typeof(SourceEditor),
        new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnTextChanged)
        {
            DefaultUpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged
        });

    // Changes when a different document replaces the current one, which is when the undo history has to go
    public static readonly DependencyProperty DocumentNumberProperty = DependencyProperty.Register(
        nameof(DocumentNumber), typeof(int), typeof(SourceEditor), new PropertyMetadata(0, OnDocumentNumberChanged));

    // The name of the selected format (e.g. "JSON"), which picks the syntax colouring
    public static readonly DependencyProperty FormatNameProperty = DependencyProperty.Register(
        nameof(FormatName), typeof(string), typeof(SourceEditor), new PropertyMetadata(null, OnFormatNameChanged));

    public static readonly DependencyProperty ErrorLineNumberProperty = DependencyProperty.Register(
        nameof(ErrorLineNumber), typeof(long?), typeof(SourceEditor), new PropertyMetadata(null, OnErrorLineNumberChanged));

    // Run when pasted text has replaced everything in the editor (or gone into an empty one)
    public static readonly DependencyProperty DocumentPastedCommandProperty = DependencyProperty.Register(
        nameof(DocumentPastedCommand), typeof(ICommand), typeof(SourceEditor));

    private readonly ErrorLineRenderer _errorLineRenderer = new();

    // True while a change typed into the editor is being copied out to Text, so OnTextChanged doesn't copy it straight back in
    private bool _isCopyingEditorText;

    public SourceEditor()
    {
        InitializeComponent();

        textEditor.Options.HighlightCurrentLine = true;
        // Shows tabs as small arrows. Tabs matter in TSV (they separate the fields) and in YAML (they aren't allowed for indentation)
        textEditor.Options.ShowTabs = true;

        textEditor.TextArea.TextView.BackgroundRenderers.Add(_errorLineRenderer);
        textEditor.TextChanged += TextEditor_TextChanged;
        textEditor.TextArea.TextEntering += TextArea_TextEntering;
        DataObject.AddPastingHandler(textEditor.TextArea, TextArea_Pasting);
        textEditor.TextArea.TextEntered += TextArea_TextEntered;
    }

    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public int DocumentNumber
    {
        get => (int)GetValue(DocumentNumberProperty);
        set => SetValue(DocumentNumberProperty, value);
    }

    public string? FormatName
    {
        get => (string?)GetValue(FormatNameProperty);
        set => SetValue(FormatNameProperty, value);
    }

    public ICommand? DocumentPastedCommand
    {
        get => (ICommand?)GetValue(DocumentPastedCommandProperty);
        set => SetValue(DocumentPastedCommandProperty, value);
    }

    public long? ErrorLineNumber
    {
        get => (long?)GetValue(ErrorLineNumberProperty);
        set => SetValue(ErrorLineNumberProperty, value);
    }

    private void TextEditor_TextChanged(object? sender, EventArgs e)
    {
        _isCopyingEditorText = true;
        try
        {
            // SetCurrentValue rather than SetValue: SetValue would replace the binding on Text with a plain value, and the view model would stop hearing about changes
            SetCurrentValue(TextProperty, textEditor.Text);
        }
        finally
        {
            _isCopyingEditorText = false;
        }
    }

    // Raised just before text is pasted, so anything that depends on the new text has to wait. BeginInvoke queues it up to run once the paste has finished
    private void TextArea_Pasting(object sender, DataObjectPastingEventArgs e)
    {
        if (FormatName == "Markdown" && !e.IsDragDrop && GetPastedTable(e.SourceDataObject) is { } table)
        {
            var start = textEditor.SelectionStart;
            Dispatcher.BeginInvoke(() => ReplacePastedText(start, table));
            return;
        }

        // Pasting into the middle of something says nothing about the format of the whole text, so only a full replacement counts
        if (textEditor.SelectionLength == textEditor.Document.TextLength)
        {
            Dispatcher.BeginInvoke(() => DocumentPastedCommand?.Execute(null));
        }
    }

    // Returns null unless there are cells from a spreadsheet on the clipboard
    private string? GetPastedTable(IDataObject clipboard)
    {
        if (textEditor.TextArea.Selection is RectangleSelection || clipboard.GetData(DataFormats.UnicodeText) is not string pasted || !pasted.Contains('\t'))
        {
            return null;
        }

        var text = textEditor.Text;
        var selectionEnd = textEditor.SelectionStart + textEditor.SelectionLength;
        // Excel puts its cells on the clipboard as CSV as well as text
        var isFromSpreadsheet = clipboard.GetDataPresent(DataFormats.CommaSeparatedValue);
        return MarkdownTablePaster.GetTable(text[..textEditor.SelectionStart], text[selectionEnd..], pasted, isFromSpreadsheet);
    }

    // The text has already been pasted as it was. Replacing it separately means that undo first brings back the plain text, for anyone who didn't want a table
    private void ReplacePastedText(int start, string table)
    {
        textEditor.Document.Replace(start, textEditor.CaretOffset - start, table);
        textEditor.CaretOffset = start + table.Length;
        textEditor.TextArea.Caret.BringCaretToView();
    }

    // Raised before typed text goes into the document. In JSON, typing a closing bracket or quote that's already there steps over it
    private void TextArea_TextEntering(object sender, TextCompositionEventArgs e)
    {
        // With text selected, typing replaces the selection, so there's nothing to step over
        if (FormatName != "JSON" || e.Text is not ("}" or "]" or "\"") || textEditor.SelectionLength > 0)
        {
            return;
        }

        if (JsonPairCompleter.ShouldTypeOver(textEditor.Text, textEditor.CaretOffset, e.Text[0]))
        {
            textEditor.CaretOffset++;
            // Stops the editor from adding the character as well
            e.Handled = true;
        }
    }

    // Raised after typed text has gone into the document, but not for pasted text or an opened file.
    // Typing an opening XML tag, or an opening bracket or quote in JSON, adds the closing half after the caret
    private void TextArea_TextEntered(object sender, TextCompositionEventArgs e)
    {
        var caretOffset = textEditor.CaretOffset;
        var closingText = (FormatName, e.Text) switch
        {
            ("XML", ">") => XmlTagCompleter.GetClosingTag(textEditor.Text, caretOffset),
            ("JSON", "{" or "[" or "\"") => JsonPairCompleter.GetClosingText(textEditor.Text, caretOffset),
            _ => null
        };

        if (closingText is not null)
        {
            textEditor.Document.Insert(caretOffset, closingText);
            // Inserting at the caret pushes it to the end of the new text, so put it back between the two halves
            textEditor.CaretOffset = caretOffset;
        }
    }

    private static void OnTextChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
    {
        var editor = (SourceEditor)sender;
        if (editor._isCopyingEditorText)
        {
            return;
        }

        // The change came from outside: a file being opened, or the text being beautified
        var newText = (string?)e.NewValue ?? string.Empty;
        if (editor.textEditor.Text != newText)
        {
            editor.ReplaceText(newText);
        }
    }

    private void ReplaceText(string newText)
    {
        if (!IsLoaded)
        {
            // The initial text, set before the editor is on screen. Setting Text also clears the undo history, so undo can't remove it
            textEditor.Text = newText;
            return;
        }

        // Going through Document rather than Text keeps the undo history, so beautifying can be undone. New documents clear it in OnDocumentNumberChanged
        var caret = textEditor.TextArea.Caret.Location;
        var document = textEditor.Document;
        document.Replace(0, document.TextLength, newText);

        // The old caret position means nothing in the new text, so go back to the same line and column, or as near as the new text allows
        var line = document.GetLineByNumber(Math.Min(caret.Line, document.LineCount));
        textEditor.CaretOffset = line.Offset + Math.Min(caret.Column - 1, line.Length);
    }

    private static void OnDocumentNumberChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
    {
        var editor = (SourceEditor)sender;
        editor.textEditor.Document.UndoStack.ClearAll();
        editor.textEditor.CaretOffset = 0;
        editor.textEditor.ScrollToHome();
    }

    private static void OnFormatNameChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
    {
        var editor = (SourceEditor)sender;
        editor.textEditor.SyntaxHighlighting = FormatHighlighting.ForFormat((string?)e.NewValue);
    }

    private static void OnErrorLineNumberChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
    {
        var editor = (SourceEditor)sender;
        editor._errorLineRenderer.LineNumber = (long?)e.NewValue;
        // Ask the editor to repaint its background layer, which is where the renderer draws
        editor.textEditor.TextArea.TextView.InvalidateLayer(KnownLayer.Background);
    }
}
