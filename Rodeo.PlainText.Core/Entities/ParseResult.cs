namespace Rodeo.PlainText.Core.Entities;

public record ParseResult
{
    public string? Message { get; init; }
    public long? LineNumber { get; init; }
}
