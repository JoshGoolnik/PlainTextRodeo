using Rodeo.PlainText.Core.Formats;
using Rodeo.PlainText.ViewModels;

namespace Rodeo.PlainText.Tests;

/// <summary>
/// Stands in for the real dialogs in tests: each dialog returns whatever the test set up, and records that it was shown.
/// </summary>
internal sealed class FakeDialogService : IDialogService
{
    public string? OpenPath { get; set; }
    public string? SavePath { get; set; }
    public UnsavedChangesChoice UnsavedChangesAnswer { get; set; } = UnsavedChangesChoice.Cancel;

    public DraftChoice DraftAnswer { get; set; } = DraftChoice.DecideLater;

    // The names of the documents it asked about
    public List<string> DraftQuestions { get; } = [];

    public int OpenDialogCount { get; private set; }
    public int SaveDialogCount { get; private set; }
    public int UnsavedChangesQuestionCount { get; private set; }
    public string? LastSuggestedFileName { get; private set; }
    public List<string> Errors { get; } = [];

    public string? ShowOpenDialog(IReadOnlyList<PlainTextFormat> formats, string? title = null)
    {
        OpenDialogCount++;
        return OpenPath;
    }

    public string? ShowSaveDialog(IReadOnlyList<PlainTextFormat> formats, PlainTextFormat selectedFormat, string suggestedFileName)
    {
        SaveDialogCount++;
        LastSuggestedFileName = suggestedFileName;
        return SavePath;
    }

    public string? ShowExportDialog(string suggestedFileName)
    {
        LastSuggestedFileName = suggestedFileName;
        return SavePath;
    }

    public UnsavedChangesChoice AskAboutUnsavedChanges(string documentName)
    {
        UnsavedChangesQuestionCount++;
        return UnsavedChangesAnswer;
    }

    public DraftChoice AskAboutDraft(string documentName, DateTime savedAt)
    {
        DraftQuestions.Add(documentName);
        return DraftAnswer;
    }

    public string? LastComparison { get; private set; }

    public void ShowComparison(string title, string report) => LastComparison = report;

    public void ShowError(string message) => Errors.Add(message);
}
