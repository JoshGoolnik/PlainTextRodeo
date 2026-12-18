namespace Rodeo.PlainText.Core.Entities;

public record TableResult : ParseResult
{
    public TableData? Table { get; init; }
}
