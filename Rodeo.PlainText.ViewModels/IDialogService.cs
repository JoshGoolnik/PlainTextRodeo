using Rodeo.PlainText.Core.Formats;

namespace Rodeo.PlainText.ViewModels;

/// <summary>
/// The dialogs the view model needs: open, save, "save your changes?", "recover this draft?" and errors.
/// The view model only knows this interface, so it stays free of WPF and the tests can supply a fake that answers instantly.
/// </summary>
public interface IDialogService
{
    // Returns the chosen file path, or null if the user cancelled
    string? ShowOpenDialog(IReadOnlyList<PlainTextFormat> formats, string? title = null);

    // Returns the chosen file path, or null if the user cancelled
    string? ShowSaveDialog(IReadOnlyList<PlainTextFormat> formats, PlainTextFormat selectedFormat, string suggestedFileName);

    // The same, for exporting the Markdown preview. The path ends in .html or .pdf
    string? ShowExportDialog(string suggestedFileName);

    UnsavedChangesChoice AskAboutUnsavedChanges(string documentName);

    // savedAt is in local time
    DraftChoice AskAboutDraft(string documentName, DateTime savedAt);

    // Shown beside the main window, not in front of it, so the user can carry on editing
    void ShowComparison(string title, string report);

    void ShowError(string message);
}

public enum DraftChoice
{
    Recover,
    Delete,
    DecideLater
}

public enum UnsavedChangesChoice
{
    Save,
    Discard,
    Cancel
}
