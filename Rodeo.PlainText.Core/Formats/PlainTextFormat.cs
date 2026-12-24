using Rodeo.PlainText.Core.Interfaces;

namespace Rodeo.PlainText.Core.Formats;

/// <summary>
/// One plain text format the app understands: its display name, the file extensions it uses, the parser that reads it,
/// the beautifier that tidies it, and the writer that other formats use to convert to it (either is null if the format doesn't have one).
/// </summary>
/// <remarks>
/// Parsers, beautifiers and writers hold no state between calls, so one instance of each per format is shared by everything that uses the format.
/// </remarks>
public sealed record PlainTextFormat(
    string Name,
    IReadOnlyList<string> FileExtensions,
    IPlainTextDataParser Parser,
    IPlainTextBeautifier? Beautifier = null,
    IPlainTextDataWriter? Writer = null)
{
    // A record's default ToString lists every property. Anything that displays a format without a template (a ComboBox, the debugger) should just show the name
    public override string ToString() => Name;
}
