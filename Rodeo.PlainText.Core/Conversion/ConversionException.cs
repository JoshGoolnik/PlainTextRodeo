namespace Rodeo.PlainText.Core.Conversion;

/// <summary>
/// The data can't be represented in the other format. The message is shown to the user, so it says what the problem is in plain English.
/// </summary>
public sealed class ConversionException(string message) : Exception(message);
