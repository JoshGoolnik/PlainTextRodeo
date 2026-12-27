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
    public string? ShowOpenDialog(IReadOnlyList<PlainTextFormat> formats, string? title = null)
    {
        var dialog = new OpenFileDialog
        {
            // Empty means the usual title, "Open"
            Title = title ?? string.Empty,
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

    public string? ShowExportDialog(string suggestedFileName)
    {
        var dialog = new SaveFileDialog
        {
            Title = "Export",
            Filter = "Web page (*.html)|*.html|PDF document (*.pdf)|*.pdf",
            FileName = suggestedFileName,
            DefaultExt = "html",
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

    public DraftChoice AskAboutDraft(string documentName, DateTime savedAt)
    {
        // "g" is the short date and time, in the user's own style. Nothing is deleted unless they choose No: Esc or closing the box means Cancel
        var answer = ShowMessage(
            $"{MainViewModel.AppName} didn't close properly last time, and {documentName} had unsaved changes. This copy is from {savedAt:g}.\n\n"
            + "Do you want to recover it?\n\nYes: open it now\nNo: delete it for good\nCancel: ask me again next time",
            MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
        return answer switch
        {
            MessageBoxResult.Yes => DraftChoice.Recover,
            MessageBoxResult.No => DraftChoice.Delete,
            _ => DraftChoice.DecideLater
        };
    }

    // Show rather than ShowDialog, so the main window can still be used. Having an owner keeps it in front, and closes it when the main window closes
    public void ShowComparison(string title, string report) =>
        new ComparisonWindow { Owner = Owner, Title = $"{title} - {MainViewModel.AppName}", Report = report }.Show();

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
