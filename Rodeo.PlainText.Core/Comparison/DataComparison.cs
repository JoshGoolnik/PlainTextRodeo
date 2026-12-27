namespace Rodeo.PlainText.Core.Comparison;

public enum DifferenceKind
{
    OnlyInFirst,
    OnlyInSecond,
    Changed,

    // A list with the same items in both documents, but not in the same order
    Reordered
}

/// <summary>
/// One thing that isn't the same in both documents. Path says where, e.g. "people[id=7].address.postcode". It's empty for the document as a whole.
/// First and Second are the values, written as JSON. A value that isn't there is null.
/// </summary>
public sealed record DataDifference(DifferenceKind Kind, string Path, string? First, string? Second);

/// <summary>
/// The result of comparing two documents.
/// </summary>
/// <param name="Differences">Empty if the data is the same</param>
/// <param name="SkippedInFirst">The names of anything wrapped around the first document's data that the second has no equivalent of, such as XML's root element</param>
/// <param name="SkippedInSecond">The same for the second document</param>
/// <param name="TypesIgnored">True if one of the formats doesn't say what type its values are, so 5 and "5" counted as the same</param>
public sealed record DataComparison(
    IReadOnlyList<DataDifference> Differences, IReadOnlyList<string> SkippedInFirst, IReadOnlyList<string> SkippedInSecond, bool TypesIgnored);
