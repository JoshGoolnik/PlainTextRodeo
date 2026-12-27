namespace Rodeo.PlainText.ViewModels;

/// <summary>
/// Saves what a preview is showing as a file. The preview control does this itself, because only it has the finished page, with the diagrams drawn.
/// </summary>
public interface IPreviewExporter
{
    // Writes a PDF if the path ends in .pdf, and otherwise a web page. Throws if it can't be written
    Task ExportAsync(string path);
}
