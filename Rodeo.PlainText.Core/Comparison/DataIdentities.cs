using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Rodeo.PlainText.Core.Entities;
using Rodeo.PlainText.Core.Json;

namespace Rodeo.PlainText.Core.Comparison;

/// <summary>
/// Gives each value, object and list a number, so that two of them have the same number exactly when they hold the same data.
/// That makes it quick to skip the parts of two documents that match, however big they are.
/// </summary>
/// <remarks>
/// The number for an object or list is looked up from the numbers of what's inside it. Nothing is ever compared twice.
/// </remarks>
internal sealed partial class DataIdentities(ComparisonRules rules)
{
    private const string Empty = "empty";

    private readonly Dictionary<string, int> _numbers = [];
    private readonly Dictionary<DataNode, int> _known = new(ReferenceEqualityComparer.Instance);

    public bool AreSame(DataNode first, DataNode second) => Of(first) == Of(second);

    public bool IsEmpty(DataNode node) => Of(node) == NumberFor(Empty);

    public int Of(DataNode node)
    {
        if (!_known.TryGetValue(node, out var number))
        {
            number = node.NodeType == DataNodeType.Array && node.Children.Count == 1 && rules.SingleItemMatchesList
                ? Of(node.Children[0])
                : NumberFor(Describe(node));
            _known.Add(node, number);
        }
        return number;
    }

    /// <summary>
    /// An object's properties, without any that the comparison should ignore. If a name is repeated the last one counts, as it does in most JSON readers.
    /// </summary>
    public OrderedDictionary<string, DataNode> PropertiesOf(DataNode node)
    {
        var properties = new OrderedDictionary<string, DataNode>();
        foreach (var child in node.Children)
        {
            var name = child.Name ?? string.Empty;
            // <person id="7"> and {"person": {"id": 7}} are the same data, unless there's an <id> element as well
            if (rules.AttributesMatchProperties && name.StartsWith('@') && node.Children.All(other => other.Name != name[1..]))
            {
                name = name[1..];
            }

            if (!rules.EmptyMatchesMissing || !IsEmpty(child))
            {
                properties[name] = child;
            }
        }
        return properties;
    }

    private int NumberFor(string description)
    {
        if (!_numbers.TryGetValue(description, out var number))
        {
            number = _numbers.Count;
            _numbers.Add(description, number);
        }
        return number;
    }

    private string Describe(DataNode node)
    {
        switch (node.NodeType)
        {
            case DataNodeType.Object:
                var properties = PropertiesOf(node);
                // Sorted, because the order of an object's properties doesn't mean anything. The length stops one name from running into the next
                return properties.Count == 0 && rules.IgnoreTypes
                    ? Empty
                    : "{" + string.Concat(properties
                        .OrderBy(property => property.Key, StringComparer.Ordinal)
                        .Select(property => $"{property.Key.Length}:{property.Key}={Of(property.Value)};"));
            case DataNodeType.Array:
                return node.Children.Count == 0 && rules.IgnoreTypes ? Empty : "[" + string.Join(',', node.Children.Select(Of));
            case DataNodeType.Null:
                return rules.IgnoreTypes ? Empty : "null";
            case DataNodeType.Boolean:
                return "boolean " + node.Value?.ToLowerInvariant();
            case DataNodeType.Number:
                return DescribeNumber(node.Value ?? string.Empty);
            default:
                return DescribeText(node.Value ?? string.Empty);
        }
    }

    private string DescribeText(string text)
    {
        if (rules.IgnoreTypes)
        {
            if (text.Length == 0)
            {
                return Empty;
            }
            // Not "007", because the zeros could matter
            if (JsonDataWriter.IsJsonNumber(text))
            {
                return DescribeNumber(text);
            }
            if (bool.TryParse(text, out var value))
            {
                return value ? "boolean true" : "boolean false";
            }
            // XML turns every line ending into \n
            text = text.Replace("\r\n", "\n");
        }
        return "text " + text;
    }

    // 1, 1.0 and 10e-1 are the same number. This works on the digits, because converting to a double or decimal would round a long number
    // and make it look the same as another one
    private static string DescribeNumber(string text)
    {
        var match = Number().Match(text);
        var exponent = 0L;
        if (!match.Success || (match.Groups["exponent"].Success
            && !long.TryParse(match.Groups["exponent"].Value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out exponent)))
        {
            // Something only YAML allows, such as infinity
            return "number " + text;
        }

        var fraction = match.Groups["fraction"].Value;
        var digits = (match.Groups["whole"].Value + fraction).TrimStart('0');
        var significant = digits.TrimEnd('0');
        if (significant.Length == 0)
        {
            return "number 0";
        }

        return new StringBuilder("number ").Append(match.Groups["minus"].Value).Append(significant)
            .Append('e').Append((decimal)exponent - fraction.Length + (digits.Length - significant.Length)).ToString();
    }

    [GeneratedRegex(@"^(\+|(?<minus>-))?(?=\.?[0-9])(?<whole>[0-9]*)(\.(?<fraction>[0-9]*))?([eE](?<exponent>[+-]?[0-9]+))?\z")]
    private static partial Regex Number();
}
