namespace Rodeo.PlainText.Core.Entities;

/// <summary>
/// A table read from CSV or TSV: the header row, then the data rows. Every row has the same number of fields as the header.
/// </summary>
public record TableData(IReadOnlyList<string> Headers, IReadOnlyList<IReadOnlyList<string>> Rows);
