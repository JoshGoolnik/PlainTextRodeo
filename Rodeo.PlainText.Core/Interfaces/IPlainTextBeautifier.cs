namespace Rodeo.PlainText.Core.Interfaces;

/// <summary>
/// Tidies up the layout of source text (indentation, table columns and so on) without changing what it means.
/// </summary>
public interface IPlainTextBeautifier
{
    // Returns the tidied text, or null if the text has an error that stops it from being tidied
    string? Beautify(string input);
}
