using Rodeo.PlainText.Core.Interfaces;

namespace Rodeo.PlainText.Core.Formats;

/// <summary>
/// One plain text format the app understands: its display name, the file extensions it uses, and the parser that reads it.
/// </summary>
/// <remarks>
/// Parsers hold no state between calls, so one parser instance per format is shared by everything that uses the format.
/// </remarks>
public sealed record PlainTextFormat(string Name, IReadOnlyList<string> FileExtensions, IPlainTextDataParser Parser)
{
    // A record's default ToString lists every property. Anything that displays a format without a template (a ComboBox, the debugger) should just show the name
    public override string ToString() => Name;
}
