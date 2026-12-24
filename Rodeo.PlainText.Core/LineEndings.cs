namespace Rodeo.PlainText.Core;

internal static class LineEndings
{
    // The line ending the text already uses, so text generated from it matches. Text with only one line gets the computer's usual line ending
    public static string Detect(string text)
    {
        var index = text.IndexOf('\n');
        if (index < 0)
        {
            return Environment.NewLine;
        }
        return index > 0 && text[index - 1] == '\r' ? "\r\n" : "\n";
    }
}
