using System.Text;
using System.Xml;
using Rodeo.PlainText.Core.Conversion;
using Rodeo.PlainText.Core.Entities;
using Rodeo.PlainText.Core.Interfaces;

namespace Rodeo.PlainText.Core.Xml;

/// <summary>
/// Writes a tree as XML. This is the reverse of XmlTreeReader: "@" properties become attributes, "#text" becomes text, and lists become repeated elements.
/// </summary>
public class XmlDataWriter : IPlainTextDataWriter
{
    // XML needs one element around everything, and an element name for each list item. Other formats don't always have names to use
    private const string DefaultRootName = "root";
    private const string DefaultItemName = "item";
    private const string AttributePrefix = "@";
    private const string NamespaceAttributePrefix = "@xmlns:";
    private const string Indent = "  ";

    private readonly XmlParser _parser = new();

    public string Write(ConversionData data, string newLine)
    {
        var tree = data.AsTree();
        // An object with one property already has a natural root element. A list doesn't, because it would become several root elements
        var root = tree.NodeType == DataNodeType.Object
            && tree.Children is [{ NodeType: not DataNodeType.Array, Name: { } name } onlyChild]
            && !IsAttribute(onlyChild) && name != XmlTreeReader.TextName
                ? onlyChild
                : tree with { Name = DefaultRootName };

        var output = new Output(newLine, FindNamespacePrefixes(tree).ToHashSet());
        WriteElement(output, root.Name!, root, depth: 0);
        var xml = output.Text.ToString();

        // A final check for anything unusual, such as two property names that turn into the same attribute name
        return _parser.Parse(xml).Message is { } message ? throw new ConversionException($"This data can't be written as XML: {message}") : xml;
    }

    private sealed record Output(string NewLine, HashSet<string> NamespacePrefixes)
    {
        public StringBuilder Text { get; } = new();

        public void StartLine(int depth)
        {
            if (Text.Length > 0)
            {
                Text.Append(NewLine);
            }
            Text.Insert(Text.Length, Indent, depth);
        }
    }

    private static void WriteElement(Output output, string name, DataNode node, int depth, bool isInline = false)
    {
        if (!isInline)
        {
            output.StartLine(depth);
        }

        var elementName = CleanName(name, output.NamespacePrefixes);
        output.Text.Append('<').Append(elementName);

        var isObject = node.NodeType == DataNodeType.Object;
        foreach (var attribute in node.Children.Where(child => isObject && IsAttribute(child)))
        {
            output.Text.Append(' ').Append(CleanName(attribute.Name![AttributePrefix.Length..], output.NamespacePrefixes))
                .Append("=\"").Append(Escape(attribute.Value, isAttribute: true)).Append('"');
        }

        var text = isObject ? node.Children.FirstOrDefault(IsText)?.Value : node.Value;
        var children = node.Children.Where(child => !isObject || !(IsAttribute(child) || IsText(child))).ToList();
        if (string.IsNullOrEmpty(text) && children.Count == 0)
        {
            output.Text.Append(" />");
            return;
        }

        output.Text.Append('>').Append(Escape(text, isAttribute: false));
        // Next to text, indentation would become part of the text, so everything stays on one line
        var childrenAreInline = isInline || !string.IsNullOrEmpty(text);
        foreach (var child in children)
        {
            if (isObject && child is { NodeType: DataNodeType.Array, Children.Count: > 0 })
            {
                // A list becomes one element per item, each with the list's name
                foreach (var item in child.Children)
                {
                    WriteElement(output, child.Name ?? DefaultItemName, item, depth + 1, childrenAreInline);
                }
            }
            else
            {
                WriteElement(output, isObject ? child.Name ?? DefaultItemName : DefaultItemName, child, depth + 1, childrenAreInline);
            }
        }

        if (children.Count > 0 && !childrenAreInline)
        {
            output.StartLine(depth);
        }
        output.Text.Append("</").Append(elementName).Append('>');
    }

    // Only a simple value fits in an attribute. An object or list with an "@" name has to be an element
    private static bool IsAttribute(DataNode node) =>
        node.Name is { Length: > 1 } name && name.StartsWith(AttributePrefix) && node.NodeType is not (DataNodeType.Object or DataNodeType.Array);

    private static bool IsText(DataNode node) =>
        node.Name == XmlTreeReader.TextName && node.NodeType is not (DataNodeType.Object or DataNodeType.Array);

    private static IEnumerable<string> FindNamespacePrefixes(DataNode node) =>
        node.Children.SelectMany(FindNamespacePrefixes)
            .Concat(node.Name?.StartsWith(NamespaceAttributePrefix) == true ? [node.Name[NamespaceAttributePrefix.Length..]] : []);

    // Element names can't have spaces or most punctuation, so "First Name" becomes "First_Name".
    // A colon is only allowed after a namespace prefix that the document declares
    private static string CleanName(string name, HashSet<string> namespacePrefixes)
    {
        if (name.Split(':') is [var prefix, var localName] && (prefix is "xml" or "xmlns" || namespacePrefixes.Contains(prefix)))
        {
            return $"{prefix}:{CleanName(localName, namespacePrefixes)}";
        }

        var cleaned = string.Concat(name.Select(character => XmlConvert.IsNCNameChar(character) ? character : '_'));
        // Names can't start with a digit, either
        return cleaned.Length > 0 && XmlConvert.IsStartNCNameChar(cleaned[0]) ? cleaned : "_" + cleaned;
    }

    private static string Escape(string? text, bool isAttribute)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        try
        {
            XmlConvert.VerifyXmlChars(text);
        }
        catch (XmlException)
        {
            throw new ConversionException("This data contains a control character, which XML doesn't allow.");
        }

        // A bare \r would be read back as \n, so it's written as a code
        var escaped = text.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\r", "&#xD;");
        return isAttribute ? escaped.Replace("\"", "&quot;").Replace("\n", "&#xA;").Replace("\t", "&#x9;") : escaped;
    }
}
