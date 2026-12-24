using Rodeo.PlainText.Core.Conversion;
using Rodeo.PlainText.Core.Entities;

namespace Rodeo.PlainText.Core.Xml;

/// <summary>
/// Turns the tree that XmlParser makes (elements, attributes and text) into the objects, lists and values that the other formats use.
/// </summary>
/// <remarks>
/// - An element with only text becomes a value, and an empty one becomes null.
/// - Anything else becomes an object. Attributes keep the "@" that XmlParser gives them, and text next to attributes is called "#text".
/// - Several elements with the same name become a list. XML doesn't mark lists, so a list that happens to have one item can't be told apart from a single value.
/// </remarks>
internal static class XmlTreeReader
{
    public const string TextName = "#text";

    // The root element's name is kept by wrapping it in an object: <items>...</items> becomes {"items": ...}
    public static DataNode Read(DataNode root) => new() { NodeType = DataNodeType.Object, Children = [ReadElement(root)] };

    private static DataNode ReadElement(DataNode element)
    {
        var elements = element.Children.Where(child => child.NodeType == DataNodeType.Element).ToList();
        // XmlParser gives attributes a name, but not text
        var attributes = element.Children.Where(child => child.NodeType == DataNodeType.Text && child.Name is not null).ToList();
        if (elements.Count + attributes.Count < element.Children.Count)
        {
            throw new ConversionException($"The <{element.Name}> element mixes text with other elements, which the other formats have no way to show.");
        }

        if (elements.Count == 0 && attributes.Count == 0)
        {
            return ReadValue(element.Name, element.Value);
        }

        var children = attributes.Select(attribute => ReadValue(attribute.Name, attribute.Value)).ToList();
        if (element.Value is not null)
        {
            children.Add(ReadValue(TextName, element.Value));
        }

        // GroupBy keeps the groups in the order their first elements appear
        foreach (var group in elements.GroupBy(child => child.Name))
        {
            var items = group.Select(ReadElement).ToList();
            children.Add(items.Count == 1 ? items[0] : new DataNode { Name = group.Key, NodeType = DataNodeType.Array, Children = items });
        }
        return new DataNode { Name = element.Name, NodeType = DataNodeType.Object, Children = children };
    }

    private static DataNode ReadValue(string? name, string? value) =>
        value is null ? new DataNode { Name = name, NodeType = DataNodeType.Null } : ConversionData.ReadUntypedValue(name, value);
}
