using Rodeo.PlainText.Core.Formats;

namespace Rodeo.PlainText.Core.Conversion;

/// <summary>
/// Text is null if the conversion couldn't be done, and Message says why. When it worked, Message is anything the user should know about the result.
/// </summary>
public sealed record ConversionResult(string? Text, string? Message);

/// <summary>
/// Converts text from one format to another: reads it with the old format's parser, then writes it with the new format's writer.
/// </summary>
public static class FormatConverter
{
    public static ConversionResult Convert(string text, PlainTextFormat from, PlainTextFormat to)
    {
        if (to.Writer is null)
        {
            return new ConversionResult(null, $"Converting to {to.Name} isn't supported.");
        }

        try
        {
            var data = DataReader.Read(text, from);
            var converted = to.Writer.Write(data, LineEndings.Detect(text));
            return new ConversionResult(converted, data.Notes.Count > 0 ? string.Join(" ", data.Notes) : null);
        }
        catch (ConversionException ex)
        {
            return new ConversionResult(null, ex.Message);
        }
    }
}
