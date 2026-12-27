using Rodeo.PlainText.Core.Conversion;

namespace Rodeo.PlainText.Core.Comparison;

/// <summary>
/// What counts as the same. Two JSON or YAML documents are compared strictly. The other formats can't express everything that those can,
/// so a comparison with one of them has to overlook whatever got lost, or a file would never match a converted copy of itself.
/// </summary>
internal sealed record ComparisonRules
{
    // XML, CSV, TSV and Markdown only have text, so 5 matches "5", and null matches empty text
    public bool IgnoreTypes { get; private init; }

    // In XML, a list with one item looks just like a single value. A table with one row could be a single object
    public bool SingleItemMatchesList { get; private init; }

    // A table has a cell for every column, even if that row's object didn't have the property
    public bool EmptyMatchesMissing { get; private init; }

    // Only XML has attributes
    public bool AttributesMatchProperties { get; private init; }

    public static ComparisonRules For(ConversionData first, ConversionData second)
    {
        var onlyOneIsTable = first.IsTable != second.IsTable;
        return new ComparisonRules
        {
            IgnoreTypes = first.IsXml || second.IsXml || first.IsTable || second.IsTable,
            SingleItemMatchesList = first.IsXml || second.IsXml || onlyOneIsTable,
            EmptyMatchesMissing = onlyOneIsTable,
            AttributesMatchProperties = first.IsXml != second.IsXml
        };
    }
}
