using System.Text;
using Rodeo.PlainText.Core.Interfaces;

namespace Rodeo.PlainText.Core.Json;

/// <summary>
/// Puts each JSON property and array item on its own line, indented by depth.
/// </summary>
/// <remarks>
/// Only the whitespace between values changes. Writing the JSON back out with System.Text.Json would be shorter,
/// but it rewrites strings too (e.g. "\/" becomes "/"), and tidying up shouldn't touch the data.
/// </remarks>
public class JsonBeautifier : IPlainTextBeautifier
{
    private const string Indent = "  ";

    private readonly JsonParser _parser = new();

    public string? Beautify(string input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return input;
        }

        // The code below relies on the brackets and quotes matching up, so it only runs on valid JSON
        if (_parser.Parse(input).Message is not null)
        {
            return null;
        }

        var newLine = LineEndings.Detect(input);
        var output = new StringBuilder();
        var depth = 0;

        for (var position = 0; position < input.Length; position++)
        {
            var character = input[position];
            switch (character)
            {
                case ' ' or '\t' or '\r' or '\n':
                    break;
                case '"':
                    var end = FindStringEnd(input, position);
                    output.Append(input, position, end - position);
                    position = end - 1;
                    break;
                case '{' or '[':
                    output.Append(character);
                    var next = SkipWhitespace(input, position + 1);
                    if (input[next] is '}' or ']')
                    {
                        // Keep empty objects and arrays together: {} and []
                        output.Append(input[next]);
                        position = next;
                    }
                    else
                    {
                        depth++;
                        StartLine();
                    }
                    break;
                case '}' or ']':
                    depth--;
                    StartLine();
                    output.Append(character);
                    break;
                case ',':
                    output.Append(character);
                    StartLine();
                    break;
                case ':':
                    output.Append(": ");
                    break;
                default:
                    // Part of a number, true, false or null
                    output.Append(character);
                    break;
            }
        }

        if (input.EndsWith('\n'))
        {
            output.Append(newLine);
        }
        return output.ToString();

        void StartLine()
        {
            output.Append(newLine);
            for (var level = 0; level < depth; level++)
            {
                output.Append(Indent);
            }
        }
    }

    // Returns the offset just after the closing quote
    private static int FindStringEnd(string text, int start)
    {
        var position = start + 1;
        while (text[position] != '"')
        {
            // A backslash applies to the next character, so skip both (that character could be a quote)
            position += text[position] == '\\' ? 2 : 1;
        }
        return position + 1;
    }

    private static int SkipWhitespace(string text, int position)
    {
        while (text[position] is ' ' or '\t' or '\r' or '\n')
        {
            position++;
        }
        return position;
    }
}
