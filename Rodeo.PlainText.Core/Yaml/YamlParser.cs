using Rodeo.PlainText.Core.Entities;
using Rodeo.PlainText.Core.Interfaces;
using System.Globalization;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;
namespace Rodeo.PlainText.Core.Yaml;

public class YamlParser : IPlainTextDataParser
{
    // Aliases to lists of aliases can multiply up, so that a few lines turn into billions of values and use up all the memory. XmlParser has a similar limit
    private const int MaxNodes = 1_000_000;

    // Where we've got to in the document being parsed. Ancestors holds the nodes we're currently inside
    private sealed class Progress
    {
        public List<YamlNode> Ancestors { get; } = [];
        public int NodeCount { get; set; }
    }

    public ParseResult Parse(string yaml)
    {
        if (string.IsNullOrWhiteSpace(yaml))
        {
            // Empty or whitespace YAML string, return an empty ParseResult with no node and no message
            return EmptyTreeResult();
        }
        else
        {
            try
            {
                var input = new StringReader(yaml);
                var yamlStream = new YamlStream();
                yamlStream.Load(input);

                if (yamlStream.Documents.Count == 0)
                {
                    // No documents found in the YAML string, return an empty TreeResult with no node and no message
                    return EmptyTreeResult();
                }

                var rootNode = yamlStream.Documents[0].RootNode;
                var dataNode = ParseElement(rootNode, null, new Progress());
                return new TreeResult { Node = dataNode };
            }
            // We have two catches here, for two different issues - first if there's a normal YamlException...
            catch (YamlException ex)
            {
                return new TreeResult { Message = ex.Message, LineNumber = ex.Start.Line };
            }
            // ... second if you get specific errors, like an unclosed bracket and a new line. I'm not sure why it doesn't use Yaml Exception...
            catch (InvalidOperationException ex)
            {
                return new TreeResult { Message = ex.Message };
            }
        }
    }

    // An alias can point back at one of them (e.g. "&a [*a]", a list that contains itself).
    // Following that would never end, and running out of stack closes the whole app: .NET doesn't let a catch block handle it
    private DataNode ParseElement(YamlNode node, string? name, Progress progress)
    {
        // Compared by reference, because comparing two YAML nodes by value would follow the same loop
        if (progress.Ancestors.Any(ancestor => ReferenceEquals(ancestor, node)))
        {
            throw new YamlException(node.Start, node.End, "This contains itself, through an alias (*) that points back at it.");
        }

        // Each use of an alias adds another copy of what it points at to the tree
        if (++progress.NodeCount > MaxNodes)
        {
            throw new YamlException(node.Start, node.End, $"The aliases (*) in this expand to more than {MaxNodes:N0} values.");
        }

        progress.Ancestors.Add(node);
        var dataNode = ParseNode(node, name, progress);
        progress.Ancestors.RemoveAt(progress.Ancestors.Count - 1);
        return dataNode;
    }

    private DataNode ParseNode(YamlNode node, string? name, Progress progress)
    {
        switch (node.NodeType)
        {
            case YamlNodeType.Mapping:
                var mappingNode = (YamlMappingNode)node;
                List<DataNode> mappingChildren = new List<DataNode>();
                foreach (var entry in mappingNode.Children)
                {
                    var childNode = ParseElement(entry.Value, entry.Key.ToString(), progress);
                    mappingChildren.Add(childNode);
                }
                return new DataNode
                {
                    Name = name,
                    NodeType = DataNodeType.Object,
                    Children = mappingChildren
                };
            case YamlNodeType.Sequence:
                var sequenceNode = (YamlSequenceNode)node;
                List<DataNode> sequenceChildren = new List<DataNode>();
                foreach (var item in sequenceNode.Children)
                {
                    var childNode = ParseElement(item, null, progress);
                    sequenceChildren.Add(childNode);
                }
                return new DataNode
                {
                    Name = name,
                    NodeType = DataNodeType.Array,
                    Children = sequenceChildren
                };
            case YamlNodeType.Scalar:
                var scalarNode = (YamlScalarNode)node;
                var nodeType = IdentifyScalarType(scalarNode);
                return new DataNode
                {
                    Name = name,
                    NodeType = nodeType,
                    Value = nodeType == DataNodeType.Null ? null : scalarNode.Value
                };
            default:
                throw new NotSupportedException($"Unsupported YAML node type: {node.NodeType}");
        }
    }

    private DataNodeType IdentifyScalarType(YamlScalarNode scalar)
    {
        var value = scalar.Value;

        if (scalar.Style != ScalarStyle.Plain)
            return DataNodeType.String;

        if (string.IsNullOrEmpty(value) || value == "null" || value == "~")
            return DataNodeType.Null;

        if (double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out _))
            return DataNodeType.Number;

        if (bool.TryParse(value, out _))
            return DataNodeType.Boolean;

        return DataNodeType.String;
    }

    private TreeResult EmptyTreeResult() => new TreeResult { Node = null, Message = null, LineNumber = null };
}
