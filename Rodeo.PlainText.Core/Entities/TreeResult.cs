namespace Rodeo.PlainText.Core.Entities;

public record TreeResult : ParseResult
{
    public DataNode? Node { get; init; }
}
