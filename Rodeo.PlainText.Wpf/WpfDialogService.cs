using System.Windows;
using Microsoft.Win32;
using Rodeo.PlainText.Core.Formats;
using Rodeo.PlainText.ViewModels;

namespace Rodeo.PlainText.Wpf;

/// <summary>
/// The real dialogs behind IDialogService: the standard Windows open and save dialogs, and message boxes.
/// </summary>
internal sealed class WpfDialogService : IDialogService
{
    public string? ShowOpenDialog(IReadOnlyList<PlainTextFormat> formats)
    {
        var dialog = new OpenFileDialog
        {
            Filter = FileDialogFilter.For(formats),
            FilterIndex = 1, // "All supported files"
            CheckFileExists = true
        };
        return ShowDialog(dialog) ? dialog.FileName : null;
    }

    public string? ShowSaveDialog(IReadOnlyList<PlainTextFormat> formats, PlainTextFormat selectedFormat, string suggestedFileName)
    {
        var dialog = new SaveFileDialog
        {
            Filter = FileDialogFilter.For(formats),
            // Start on the current format's entry, so "Untitled" becomes "Untitled.json" when the format is JSON
            FilterIndex = FileDialogFilter.IndexOf(formats, selectedFormat),
            FileName = suggestedFileName,
            // Added when the user types a name without an extension. The dialog wants it without the leading dot
            DefaultExt = selectedFormat.FileExtensions.FirstOrDefault()?.TrimStart('.') ?? string.Empty,
            AddExtension = true,
            OverwritePrompt = true
        };
        return ShowDialog(dialog) ? dialog.FileName : null;
    }

    public UnsavedChangesChoice AskAboutUnsavedChanges(string documentName)
    {
        var answer = ShowMessage($"Do you want to save the changes to {documentName}?", MessageBoxButton.YesNoCancel, MessageBoxImage.Warning);
        return answer switch
        {
            MessageBoxResult.Yes => UnsavedChangesChoice.Save,
            MessageBoxResult.No => UnsavedChangesChoice.Discard,
            _ => UnsavedChangesChoice.Cancel
        };
    }

    public void ShowError(string message) => ShowMessage(message, MessageBoxButton.OK, MessageBoxImage.Error);

    // Dialogs are shown "owned" by the main window, so they stay on top of it and it can't be clicked until they close.
    // Early in start-up there may be no main window yet, so fall back to an unowned dialog
    private static Window? Owner => Application.Current?.MainWindow;

    private static bool ShowDialog(CommonDialog dialog) =>
        (Owner is { } owner ? dialog.ShowDialog(owner) : dialog.ShowDialog()) == true;

    private static MessageBoxResult ShowMessage(string message, MessageBoxButton buttons, MessageBoxImage image) =>
        Owner is { } owner
            ? MessageBox.Show(owner, message, MainViewModel.AppName, buttons, image)
            : MessageBox.Show(message, MainViewModel.AppName, buttons, image);
}
