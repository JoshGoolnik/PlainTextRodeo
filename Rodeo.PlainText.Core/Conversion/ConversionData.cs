using System.Text.RegularExpressions;
using Rodeo.PlainText.Core.Entities;
using Rodeo.PlainText.Core.Json;

namespace Rodeo.PlainText.Core.Conversion;

/// <summary>
/// The data being converted, on its way from one format to another. It starts as either a tree (JSON, YAML, XML) or a table (CSV, TSV, Markdown),
/// and each writer asks for whichever shape its own format needs. With this in the middle, each format only needs one reader and one writer,
/// rather than a converter for every pair of formats.
/// </summary>
/// <remarks>
/// Trees here only use the Object, Array, String, Number, Boolean and Null node types. XmlTreeReader turns XML's elements into those.
/// </remarks>
public sealed partial class ConversionData
{
    // Used when a list of plain values becomes a table, and the list has no name to use as the column header
    private const string DefaultColumnName = "value";

    // Spreadsheets and JavaScript both start losing digits beyond this, so a longer number (a card number, say) is safer left as text
    private const int MaxNumberLength = 15;

    private readonly DataNode? _tree;
    private readonly TableData? _table;
    private readonly List<string> _notes = [];

    public ConversionData(DataNode tree) => _tree = tree;

    public ConversionData(TableData table) => _table = table;

    public bool IsTable => _table is not null;

    public bool IsXml { get; init; }

    // Anything the user should know about how the data was converted
    public IReadOnlyList<string> Notes => _notes;

    public void AddNote(string note)
    {
        if (!_notes.Contains(note))
        {
            _notes.Add(note);
        }
    }

    public DataNode AsTree() => _tree ?? ToTree(_table!);

    public TableData AsTable() => _table ?? ToTable(_tree!);

    /// <summary>
    /// CSV, Markdown and XML don't say what type a value is, so this works it out from the text. Text that only looks like a number stays as text:
    /// "007" would lose its zeros, and "12E3" is more likely to be a product code than 12,000.
    /// </summary>
    internal static DataNode ReadUntypedValue(string? name, string text)
    {
        if (PlainNumber().IsMatch(text) && text.Count(char.IsAsciiDigit) <= MaxNumberLength)
        {
            return new DataNode { Name = name, NodeType = DataNodeType.Number, Value = text };
        }

        // Excel writes TRUE and FALSE
        return text is "true" or "false" or "TRUE" or "FALSE"
            ? new DataNode { Name = name, NodeType = DataNodeType.Boolean, Value = text.ToLowerInvariant() }
            : new DataNode { Name = name, NodeType = DataNodeType.String, Value = text };
    }

    // Each row becomes an object with the headers as its property names
    private static DataNode ToTree(TableData table)
    {
        var names = MakeNamesUnique(table.Headers);
        var rows = table.Rows.Select(row => new DataNode
        {
            NodeType = DataNodeType.Object,
            Children = names.Select((name, column) => ReadUntypedValue(name, row[column])).ToList()
        });
        return new DataNode { NodeType = DataNodeType.Array, Children = rows.ToList() };
    }

    // Tables can have blank or repeated headers, but property names have to be different from each other
    private static List<string> MakeNamesUnique(IReadOnlyList<string> headers)
    {
        var names = new List<string>();
        for (var column = 0; column < headers.Count; column++)
        {
            var baseName = string.IsNullOrWhiteSpace(headers[column]) ? $"Column {column + 1}" : headers[column];
            var name = baseName;
            // Checked against all the headers as well, so a made-up "Name 2" can't clash with a real one later on
            for (var number = 2; names.Contains(name) || (name != baseName && headers.Contains(name)); number++)
            {
                name = $"{baseName} {number}";
            }
            names.Add(name);
        }
        return names;
    }

    private TableData ToTable(DataNode tree)
    {
        // The rows are often wrapped in something, e.g. {"items": [...]}, or <items><item>...</item></items> in XML. Step inside until there's a choice
        var node = tree;
        while (node.NodeType == DataNodeType.Object && node.Children is [{ NodeType: DataNodeType.Object or DataNodeType.Array } onlyChild])
        {
            node = onlyChild;
        }

        // One object on its own is a table with one row
        var items = node.NodeType switch
        {
            DataNodeType.Array => node.Children,
            DataNodeType.Object => [node],
            _ => throw new ConversionException("A single value can't be laid out as a table.")
        };

        if (items.All(item => item.Children.Count == 0 && item.NodeType is DataNodeType.Object or DataNodeType.Array or DataNodeType.Null))
        {
            throw new ConversionException("There's no data to lay out as a table.");
        }

        if (items.All(item => item.NodeType is DataNodeType.Object or DataNodeType.Null))
        {
            // Not every object has to have the same properties, so the columns are all the different names, in the order they first appear
            var headers = items.SelectMany(item => item.Children).Select(child => child.Name ?? string.Empty).Distinct().ToList();
            var rows = items.Select(item => (IReadOnlyList<string>)headers
                .Select(header => WriteCell(item.Children.LastOrDefault(child => child.Name == header)))
                .ToList());
            return new TableData(headers, rows.ToList());
        }

        if (items.All(item => item.NodeType is not (DataNodeType.Object or DataNodeType.Array)))
        {
            return new TableData([node.Name ?? DefaultColumnName], items.Select(item => (IReadOnlyList<string>)[WriteCell(item)]).ToList());
        }

        throw new ConversionException("The items in this list have different shapes, so they can't be laid out as a table.");
    }

    // Null (or a property that this row doesn't have) becomes an empty cell. A table has no way to show an object or list inside a cell, so those are written as JSON
    private string WriteCell(DataNode? node)
    {
        if (node?.NodeType is DataNodeType.Object or DataNodeType.Array)
        {
            AddNote("Nested values were written as JSON.");
            return JsonDataWriter.WriteCompact(node);
        }
        return node?.Value ?? string.Empty;
    }

    [GeneratedRegex(@"^-?(0|[1-9][0-9]*)(\.[0-9]+)?\z")]
    private static partial Regex PlainNumber();
}
