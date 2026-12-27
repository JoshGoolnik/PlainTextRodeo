namespace Rodeo.PlainText.ViewModels;

/// <summary>
/// A copy of a document with unsaved changes: everything needed to carry on with it after a crash.
/// </summary>
/// <param name="Text">The text as it was in the editor</param>
/// <param name="FormatName">The name of the format that was selected</param>
/// <param name="FilePath">The file the changes belong to, or null for a document that has never been saved</param>
/// <param name="FileModifiedAt">When that file was last changed (UTC), as of opening or saving it. Shows whether something else has changed it since</param>
/// <param name="SuggestedFileName">What Save As would have suggested</param>
/// <param name="CodePage">Windows' number for the encoding to save the file in, e.g. 65001 for UTF-8</param>
/// <param name="HasByteOrderMark">Whether the file should start with a byte order mark</param>
public sealed record Draft(
    string Text, string FormatName, string? FilePath, DateTime? FileModifiedAt, string SuggestedFileName, int CodePage, bool HasByteOrderMark);
