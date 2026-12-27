using System.Text;

namespace Rodeo.PlainText.ViewModels;

/// <summary>
/// Works out which encoding a text file uses when it's opened, and which one to write it back with when it's saved.
/// </summary>
internal static class TextFileEncoding
{
    // UTF-8 without a byte order mark (BOM): the usual choice for plain text files, and what new files are saved as
    public static readonly Encoding Default = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

    // The normal UTF-8 decoder silently swaps bytes it can't read for U+FFFD, and saving would then lose the original characters.
    // This one throws instead, which is how a file that isn't UTF-8 is spotted
    private static readonly Encoding StrictUtf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    // The older single-byte encoding used by Western European Windows, e.g. by Excel's plain "CSV (Comma delimited)" export.
    // Modern .NET only includes it through CodePagesEncodingProvider. It throws rather than saving a character it doesn't have as "?"
    private static readonly Encoding Windows1252 =
        CodePagesEncodingProvider.Instance.GetEncoding(1252, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback)!;

    /// <summary>
    /// Reads the file, and returns its text with the encoding to save it back in. A BOM decides the encoding if there is one.
    /// Otherwise the file is read as UTF-8 if it's valid UTF-8, and as Windows-1252 if it isn't.
    /// </summary>
    /// <remarks>
    /// Windows-1252 is a guess: a file in another old encoding (e.g. Greek or Cyrillic) will show the wrong letters.
    /// But every byte maps to a character and back again, so whatever isn't edited is still saved exactly as it was.
    /// </remarks>
    public static (string Text, Encoding Encoding) ReadFile(string path)
    {
        try
        {
            return ReadFile(path, StrictUtf8);
        }
        catch (DecoderFallbackException)
        {
            return ReadFile(path, Windows1252);
        }
    }

    // The preferred encoding if it can hold every character in the text, otherwise UTF-8, which can hold them all.
    // E.g. typing an arrow into a Windows-1252 file means it has to become UTF-8, or the arrow would be lost
    public static Encoding ChooseForSaving(string text, Encoding preferred)
    {
        try
        {
            preferred.GetByteCount(text);
            return preferred;
        }
        catch (EncoderFallbackException)
        {
            return Default;
        }
    }

    // Finds an encoding again from its number and whether it has a BOM, which is how a draft remembers it. Only for encodings that came from ReadFile
    public static Encoding FromCodePage(int codePage, bool hasByteOrderMark) => codePage switch
    {
        65001 => new UTF8Encoding(encoderShouldEmitUTF8Identifier: hasByteOrderMark),
        1252 => Windows1252,
        // UTF-16 and UTF-32 are only recognised by their BOM, and these always write one
        1200 or 1201 or 12000 or 12001 => Encoding.GetEncoding(codePage),
        _ => Default
    };

    private static (string Text, Encoding Encoding) ReadFile(string path, Encoding encodingWithoutBom)
    {
        using var reader = new StreamReader(path, encodingWithoutBom, detectEncodingFromByteOrderMarks: true);
        var text = reader.ReadToEnd();
        // After reading, CurrentEncoding is whatever the reader settled on: the encoding the BOM names, or the one passed in
        return (text, reader.CurrentEncoding);
    }
}
