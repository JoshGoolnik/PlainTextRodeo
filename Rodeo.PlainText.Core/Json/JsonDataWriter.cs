using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Rodeo.PlainText.Core.Conversion;
using Rodeo.PlainText.Core.Entities;
using Rodeo.PlainText.Core.Interfaces;

namespace Rodeo.PlainText.Core.Json;

public partial class JsonDataWriter : IPlainTextDataWriter
{
    private readonly JsonBeautifier _beautifier = new();

    public string Write(ConversionData data, string newLine)
    {
        // The beautifier matches the line endings it's given, and compact JSON has none, so add one for it to find
        var beautified = _beautifier.Beautify(WriteCompact(data.AsTree()) + newLine);
        return beautified?.TrimEnd() ?? throw new ConversionException("This data can't be written as JSON.");
    }

    // All on one line, with no spaces
    internal static string WriteCompact(DataNode node)
    {
        var output = new StringBuilder();
        Append(output, node);
        return output.ToString();
    }

    // Also used for quoted strings in YAML, which accepts everything that JSON does.
    // System.Text.Json isn't used because it writes emoji as escape codes
    internal static string Quote(string text)
    {
        var output = new StringBuilder("\"");
        foreach (var character in text)
        {
            output.Append(character switch
            {
                '"' => "\\\"",
                '\\' => @"\\",
                '\n' => @"\n",
                '\r' => @"\r",
                '\t' => @"\t",
                // The rest of the control characters, plus Unicode's own line breaks, which YAML would treat as real ones
                _ when char.IsControl(character) || character is '\u2028' or '\u2029' or '\uFEFF' =>
                    "\\u" + ((int)character).ToString("x4", CultureInfo.InvariantCulture),
                _ => character.ToString()
            });
        }
        return output.Append('"').ToString();
    }

    // YAML allows numbers that JSON doesn't, such as .5 and +1
    internal static bool IsJsonNumber(string? text) => text is not null && JsonNumber().IsMatch(text);

    private static void Append(StringBuilder output, DataNode node)
    {
        switch (node.NodeType)
        {
            case DataNodeType.Object:
                AppendList(output, '{', node.Children, '}', child =>
                {
                    output.Append(Quote(child.Name ?? string.Empty)).Append(':');
                    Append(output, child);
                });
                break;
            case DataNodeType.Array:
                AppendList(output, '[', node.Children, ']', child => Append(output, child));
                break;
            case DataNodeType.Null:
                output.Append("null");
                break;
            case DataNodeType.Boolean:
                output.Append(node.Value?.ToLowerInvariant());
                break;
            case DataNodeType.Number when IsJsonNumber(node.Value):
                output.Append(node.Value);
                break;
            default:
                output.Append(Quote(node.Value ?? string.Empty));
                break;
        }
    }

    private static void AppendList(StringBuilder output, char opening, IReadOnlyList<DataNode> children, char closing, Action<DataNode> appendChild)
    {
        output.Append(opening);
        for (var index = 0; index < children.Count; index++)
        {
            if (index > 0)
            {
                output.Append(',');
            }
            appendChild(children[index]);
        }
        output.Append(closing);
    }

    [GeneratedRegex(@"^-?(0|[1-9][0-9]*)(\.[0-9]+)?([eE][+-]?[0-9]+)?\z")]
    private static partial Regex JsonNumber();
}
