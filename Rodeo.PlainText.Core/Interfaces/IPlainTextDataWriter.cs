using Rodeo.PlainText.Core.Conversion;

namespace Rodeo.PlainText.Core.Interfaces;

/// <summary>
/// Writes data out as text in one format. It's the opposite of IPlainTextDataParser, and is what makes it possible to convert to that format.
/// </summary>
public interface IPlainTextDataWriter
{
    // Throws a ConversionException if the data can't be written in this format
    string Write(ConversionData data, string newLine);
}
