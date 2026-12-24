using Rodeo.PlainText.Core.Formats;

namespace Rodeo.PlainText.ViewModels;

/// <summary>
/// Builds the "Files of type" list for open and save dialogs from the format registry, so a new format appears in the dialogs automatically.
/// The result uses the Windows filter syntax: "Description|*.ext;*.ext2|Description|*.ext3" and so on.
/// </summary>
public static class FileDialogFilter
{
    public static string For(IReadOnlyList<PlainTextFormat> formats)
    {
        var patterns = formats.Select(format => string.Join(";", format.FileExtensions.Select(extension => "*" + extension))).ToList();

        var entries = new List<string> { $"All supported files|{string.Join(";", patterns)}" };
        entries.AddRange(formats.Select((format, index) => $"{format.Name} files ({patterns[index]})|{patterns[index]}"));
        entries.Add("All files (*.*)|*.*");

        return string.Join("|", entries);
    }

    // The dialog's FilterIndex for a format. It counts from 1, and entry 1 is "All supported files", so the first format is entry 2
    public static int IndexOf(IReadOnlyList<PlainTextFormat> formats, PlainTextFormat format)
    {
        var index = formats.ToList().IndexOf(format);
        return index < 0 ? 1 : index + 2;
    }
}
