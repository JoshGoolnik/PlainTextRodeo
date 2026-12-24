using System.Text.RegularExpressions;
using Rodeo.PlainText.Core.Conversion;
using Rodeo.PlainText.Core.Entities;
using Rodeo.PlainText.Core.Interfaces;
using Rodeo.PlainText.Core.Json;

namespace Rodeo.PlainText.Core.Yaml;

/// <remarks>
/// This writes the YAML itself rather than using YamlDotNet, which turns emoji into escape codes and folds text with line breaks in it.
/// </remarks>
public partial class YamlDataWriter : IPlainTextDataWriter
{
    private const string Indent = "  ";

    public string Write(ConversionData data, string newLine)
    {
        var lines = WriteNode(data.AsTree());
        return string.Join(newLine, lines);
    }

    // Returns the lines for one value, with no indentation. Whatever contains the value indents it
    private static List<string> WriteNode(DataNode node) => node.NodeType switch
    {
        DataNodeType.Object when node.Children.Count > 0 => node.Children.SelectMany(WriteProperty).ToList(),
        DataNodeType.Array when node.Children.Count > 0 => node.Children.SelectMany(WriteItem).ToList(),
        _ => [WriteOnOneLine(node)]
    };

    private static IEnumerable<string> WriteProperty(DataNode property)
    {
        var key = WriteString(property.Name ?? string.Empty) + ":";
        return property.Children.Count == 0
            ? [$"{key} {WriteOnOneLine(property)}"]
            : WriteNode(property).Select(line => Indent + line).Prepend(key);
    }

    // The first line goes next to the dash, and the rest line up underneath it
    private static IEnumerable<string> WriteItem(DataNode item) =>
        WriteNode(item).Select((line, index) => (index == 0 ? "- " : Indent) + line);

    private static string WriteOnOneLine(DataNode node) => node.NodeType switch
    {
        DataNodeType.Object => "{}",
        DataNodeType.Array => "[]",
        DataNodeType.Null => "null",
        DataNodeType.Boolean => node.Value?.ToLowerInvariant() ?? "null",
        DataNodeType.Number when JsonDataWriter.IsJsonNumber(node.Value) => node.Value!,
        _ => WriteString(node.Value ?? string.Empty)
    };

    // YAML text only needs quotes if it could be read as something else. When in doubt, quote it: that's always correct, just less pretty
    private static string WriteString(string text)
    {
        var isPlain = PlainText().IsMatch(text)
            && !text.EndsWith(' ')
            && !text.EndsWith(':')
            && !text.Contains(": ")
            && !text.Contains(" #")
            && !ReservedWord().IsMatch(text);
        return isPlain ? text : JsonDataWriter.Quote(text);
    }

    // Starts with a letter, so it can't be taken for a number, a date or YAML punctuation, and only has characters that are safe after that
    [GeneratedRegex(@"^\p{L}[\p{L}\p{M}\p{N} _.,:;/()@&'+%#!?=*$£€~-]*\z")]
    private static partial Regex PlainText();

    // Some of these are only special in older versions of YAML, but plenty of tools still use those
    [GeneratedRegex(@"^(null|true|false|yes|no|on|off|y|n)\z", RegexOptions.IgnoreCase)]
    private static partial Regex ReservedWord();
}
