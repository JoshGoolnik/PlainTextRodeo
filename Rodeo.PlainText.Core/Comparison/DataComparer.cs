using Rodeo.PlainText.Core.Conversion;
using Rodeo.PlainText.Core.Entities;
using Rodeo.PlainText.Core.Json;

namespace Rodeo.PlainText.Core.Comparison;

/// <summary>
/// Compares two documents by the data in them, whatever their formats. Layout and the order of properties don't matter.
/// </summary>
/// <remarks>
/// Items in two lists are matched up by something that identifies them, such as an "id", if there is anything. Otherwise identical items are matched first,
/// wherever they are, and what's left over is paired up in order. So one new row in the middle of a table is one difference, not a difference in every row after it.
/// </remarks>
public sealed class DataComparer
{
    // Longer values are cut short. The user needs to recognise them, not read all of them
    private const int MaxValueLength = 200;

    // How much to show before the first difference in two long texts
    private const int LengthBeforeDifference = 40;

    // More than enough for the wrappers people really use
    private const int MaxSkipped = 4;

    private static readonly string[] IdentifyingNames = ["id", "key", "uuid", "guid", "code", "name"];

    private readonly ComparisonRules _rules;
    private readonly DataIdentities _identities;
    private readonly bool _isTable;
    private readonly List<DataDifference> _differences = [];

    // How many values are different altogether. Better than the number of differences for judging how well two documents line up,
    // because "everything has changed" is only one difference
    private long _differentValues;

    private DataComparer(ComparisonRules rules, DataIdentities identities, bool isTable)
    {
        _rules = rules;
        _identities = identities;
        _isTable = isTable;
    }

    public static DataComparison Compare(ConversionData first, ConversionData second)
    {
        var rules = ComparisonRules.For(first, second);
        var identities = new DataIdentities(rules);
        DataComparison? best = null;
        var fewestDifferentValues = long.MaxValue;

        // XML has to have a root element, and a table can't have anything around it, so [...] in JSON could be <people><person>...</person></people> in XML.
        // Try it with and without the wrapping, and keep whichever lines up best. The first ones tried skip the least, so they win if it's a draw
        foreach (var (firstNode, firstSkipped) in PossibleRoots(first, second))
        {
            foreach (var (secondNode, secondSkipped) in PossibleRoots(second, first))
            {
                var comparer = new DataComparer(rules, identities, first.IsTable || second.IsTable);
                comparer.CompareNodes(firstNode, secondNode, string.Empty);
                if (comparer._differentValues < fewestDifferentValues)
                {
                    fewestDifferentValues = comparer._differentValues;
                    best = new DataComparison(comparer._differences, firstSkipped, secondSkipped, rules.IgnoreTypes);
                }
            }
        }
        return best!;
    }

    private static List<(DataNode Node, IReadOnlyList<string> Skipped)> PossibleRoots(ConversionData data, ConversionData other)
    {
        var node = data.AsTree();
        if (data.IsTable && !other.IsTable)
        {
            node = ReadNestedCells(node);
        }

        var roots = new List<(DataNode, IReadOnlyList<string>)> { (node, []) };
        // A list of plain values becomes a table with one column, and has nowhere to keep the column's name
        if (data.IsTable && !other.IsTable && node.Children.Count > 0 && node.Children.All(row => row.Children.Count == 1))
        {
            roots.Add((node with { Children = node.Children.Select(row => row.Children[0]).ToList() }, [node.Children[0].Children[0].Name!]));
        }

        var canSkip = (data.IsXml && !other.IsXml) || (other.IsTable && !data.IsTable);
        var skipped = new List<string>();
        while (canSkip && skipped.Count < MaxSkipped && node is { NodeType: DataNodeType.Object, Children: [var onlyChild] })
        {
            skipped.Add(onlyChild.Name ?? string.Empty);
            node = onlyChild;
            roots.Add((node, skipped.ToList()));
        }
        return roots;
    }

    // Converting to a table writes nested objects and lists into their cells as JSON, so read them back
    private static DataNode ReadNestedCells(DataNode table) => table with
    {
        Children = table.Children.Select(row => row with { Children = row.Children.Select(ReadNestedCell).ToList() }).ToList()
    };

    private static DataNode ReadNestedCell(DataNode cell) =>
        cell is { NodeType: DataNodeType.String, Value: ['{' or '[', ..] value } && new JsonParser().Parse(value) is TreeResult { Node: { } nested }
            ? nested with { Name = cell.Name }
            : cell;

    private void CompareNodes(DataNode first, DataNode second, string path)
    {
        if (_identities.AreSame(first, second))
        {
            return;
        }

        if (_rules.SingleItemMatchesList && (first.NodeType == DataNodeType.Array) != (second.NodeType == DataNodeType.Array))
        {
            first = AsList(first);
            second = AsList(second);
        }

        if (first.NodeType == DataNodeType.Object && second.NodeType == DataNodeType.Object)
        {
            CompareObjects(first, second, path);
        }
        else if (first.NodeType == DataNodeType.Array && second.NodeType == DataNodeType.Array)
        {
            CompareLists(first.Children, second.Children, path);
        }
        else
        {
            AddChange(path, first, second);
        }
    }

    private DataNode AsList(DataNode node) => node.NodeType == DataNodeType.Array
        ? node
        : new DataNode { Name = node.Name, NodeType = DataNodeType.Array, Children = _identities.IsEmpty(node) ? [] : [node] };

    private void CompareObjects(DataNode first, DataNode second, string path)
    {
        var firstProperties = _identities.PropertiesOf(first);
        var secondProperties = _identities.PropertiesOf(second);
        foreach (var (name, value) in firstProperties)
        {
            if (secondProperties.TryGetValue(name, out var otherValue))
            {
                CompareNodes(value, otherValue, Join(path, name));
            }
            else
            {
                AddOnlyInFirst(Join(path, name), value);
            }
        }

        foreach (var (name, value) in secondProperties.Where(property => !firstProperties.ContainsKey(property.Key)))
        {
            AddOnlyInSecond(Join(path, name), value);
        }
    }

    private void CompareLists(IReadOnlyList<DataNode> first, IReadOnlyList<DataNode> second, string path)
    {
        var key = FindKey(first, second);
        int IdentityOf(DataNode item) => key is null ? _identities.Of(item) : _identities.Of(_identities.PropertiesOf(item)[key]);

        // The positions of the second list's items, by identity. A queue, because without a key the same item can be there several times
        var available = new Dictionary<int, Queue<int>>();
        for (var index = 0; index < second.Count; index++)
        {
            var identity = IdentityOf(second[index]);
            if (!available.TryGetValue(identity, out var positions))
            {
                available.Add(identity, positions = new Queue<int>());
            }
            positions.Enqueue(index);
        }

        var matches = first.Select(item => available.TryGetValue(IdentityOf(item), out var positions) && positions.TryDequeue(out var position) ? position : (int?)null).ToList();
        var matched = matches.OfType<int>().ToList();
        var leftOver = new Queue<int>(Enumerable.Range(0, second.Count).Except(matched));

        for (var index = 0; index < first.Count; index++)
        {
            var itemPath = path + DescribeItem(first[index], index, key, path);
            if (matches[index] is { } position)
            {
                CompareNodes(first[index], second[position], itemPath);
            }
            else if (key is null && leftOver.TryDequeue(out var other))
            {
                CompareNodes(first[index], second[other], itemPath);
            }
            else
            {
                AddOnlyInFirst(itemPath, first[index]);
            }
        }

        foreach (var index in leftOver)
        {
            AddOnlyInSecond(path + DescribeItem(second[index], index, key, path), second[index]);
        }

        if (matched.Zip(matched.Skip(1)).Any(pair => pair.First > pair.Second))
        {
            _differences.Add(new DataDifference(DifferenceKind.Reordered, path, null, null));
            _differentValues++;
        }
    }

    // Finds a property that tells the items apart: every item has it, it's different in each one, and at least half of the values are in both lists.
    // Something like "id" is best. Failing that try the first property, which is often a name of some sort
    private string? FindKey(IReadOnlyList<DataNode> first, IReadOnlyList<DataNode> second)
    {
        if (first.Count == 0 || second.Count == 0 || first.Concat(second).Any(item => item.NodeType != DataNodeType.Object))
        {
            return null;
        }

        var firstItems = first.Select(_identities.PropertiesOf).ToList();
        var secondItems = second.Select(_identities.PropertiesOf).ToList();
        var names = firstItems[0].Keys.ToList();
        return names
            .Where(IsIdentifyingName)
            .OrderBy(name => Array.IndexOf(IdentifyingNames, name.ToLowerInvariant()) is >= 0 and var position ? position : int.MaxValue)
            .Concat(names.Take(1))
            .FirstOrDefault(name =>
                ReadKeys(firstItems, name) is { } firstKeys && ReadKeys(secondItems, name) is { } secondKeys
                && firstKeys.Count(secondKeys.Contains) * 2 >= Math.Min(firstKeys.Count, secondKeys.Count));
    }

    private static bool IsIdentifyingName(string name) =>
        IdentifyingNames.Contains(name, StringComparer.OrdinalIgnoreCase) || name.EndsWith("Id", StringComparison.Ordinal) || name.EndsWith("_id", StringComparison.Ordinal);

    // Null if this property can't be the key
    private HashSet<int>? ReadKeys(List<OrderedDictionary<string, DataNode>> items, string name)
    {
        var keys = new HashSet<int>();
        return items.All(item => item.TryGetValue(name, out var value)
            && value.NodeType is DataNodeType.String or DataNodeType.Number
            && keys.Add(_identities.Of(value)))
                ? keys
                : null;
    }

    // [id=7] if the items have a key, otherwise [0], [1] and so on, as in code. People count a table's rows from 1, though (without the headers)
    private string DescribeItem(DataNode item, int index, string? key, string path) =>
        key is not null ? $"[{key}={_identities.PropertiesOf(item)[key].Value}]"
        : _isTable && path.Length == 0 ? $"[row {index + 1}]"
        : $"[{index}]";

    // address.postcode, or ["post.code"] if the name could be misread
    private static string Join(string path, string name) =>
        name.Length == 0 || name.AsSpan().ContainsAny('.', '[', ']') ? $"{path}[{JsonDataWriter.Quote(name)}]"
        : path.Length == 0 ? name
        : $"{path}.{name}";

    private void AddOnlyInFirst(string path, DataNode node)
    {
        _differences.Add(new DataDifference(DifferenceKind.OnlyInFirst, path, Shorten(JsonDataWriter.WriteCompact(node), 0), null));
        _differentValues += CountValues(node);
    }

    private void AddOnlyInSecond(string path, DataNode node)
    {
        _differences.Add(new DataDifference(DifferenceKind.OnlyInSecond, path, null, Shorten(JsonDataWriter.WriteCompact(node), 0)));
        _differentValues += CountValues(node);
    }

    private void AddChange(string path, DataNode first, DataNode second)
    {
        var firstText = JsonDataWriter.WriteCompact(first);
        var secondText = JsonDataWriter.WriteCompact(second);
        // If they're long and start the same, skip ahead to where the difference is, or they'd look identical
        var start = firstText.AsSpan().CommonPrefixLength(secondText) - LengthBeforeDifference;
        if (Math.Max(firstText.Length, secondText.Length) <= MaxValueLength || start < 0)
        {
            start = 0;
        }
        _differences.Add(new DataDifference(DifferenceKind.Changed, path, Shorten(firstText, start), Shorten(secondText, start)));
        _differentValues += CountValues(first) + CountValues(second);
    }

    private static string Shorten(string text, int start)
    {
        var end = Math.Min(text.Length, start + MaxValueLength);
        return (start > 0 ? "…" : string.Empty) + text[start..end] + (end < text.Length ? "…" : string.Empty);
    }

    private static long CountValues(DataNode node) => 1 + node.Children.Sum(CountValues);
}
