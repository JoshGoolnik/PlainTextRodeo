using Rodeo.PlainText.Core.Formats;

namespace Rodeo.PlainText.ViewModels;

/// <summary>
/// The dialogs the view model needs: open, save, "save your changes?" and errors.
/// The view model only knows this interface, so it stays free of WPF and the tests can supply a fake that answers instantly.
/// </summary>
public interface IDialogService
{
    // Returns the chosen file path, or null if the user cancelled
    string? ShowOpenDialog(IReadOnlyList<PlainTextFormat> formats);

    // Returns the chosen file path, or null if the user cancelled
    string? ShowSaveDialog(IReadOnlyList<PlainTextFormat> formats, PlainTextFormat selectedFormat, string suggestedFileName);

    UnsavedChangesChoice AskAboutUnsavedChanges(string documentName);

    void ShowError(string message);
}

public enum UnsavedChangesChoice
{
    Save,
    Discard,
    Cancel
}
