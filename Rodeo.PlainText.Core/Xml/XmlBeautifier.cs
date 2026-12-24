using System.Text;
using System.Text.RegularExpressions;
using Rodeo.PlainText.Core.Interfaces;

namespace Rodeo.PlainText.Core.Xml;

/// <summary>
/// Puts each XML element on its own line, indented by depth.
/// </summary>
/// <remarks>
/// Whitespace can be part of the data in XML. In "&lt;p&gt;Hello &lt;b&gt;big&lt;/b&gt; world&lt;/p&gt;", new lines around the b element would change the text.
/// So an element that directly contains text is copied exactly as it is, and so is one marked xml:space="preserve".
/// Tags, attributes and comments are copied as they are too: only the whitespace between elements changes.
/// </remarks>
public partial class XmlBeautifier : IPlainTextBeautifier
{
    private const string Indent = "  ";

    private readonly XmlParser _parser = new();

    private enum TokenKind
    {
        OpeningTag,
        ClosingTag,
        // A self-closing tag, comment, processing instruction or DOCTYPE: one line, with nothing inside to indent
        Standalone,
        Text,
        Whitespace
    }

    private sealed record Token(TokenKind Kind, int Start, int End)
    {
        // These are only used on opening tags, and are filled in by MatchTags
        public int ClosingIndex { get; set; }
        public bool HasChildren { get; set; }
        public bool KeepAsIs { get; set; }
    }

    public string? Beautify(string input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return input;
        }

        // The code below relies on every tag being complete and matched, so it only runs on valid XML
        if (_parser.Parse(input).Message is not null)
        {
            return null;
        }

        var tokens = ReadTokens(input);
        MatchTags(input, tokens);

        var newLine = LineEndings.Detect(input);
        var output = new StringBuilder();
        var depth = 0;

        for (var index = 0; index < tokens.Count; index++)
        {
            var token = tokens[index];
            switch (token.Kind)
            {
                case TokenKind.Whitespace:
                    // A blank line is often there to group things, so keep one (but not straight after an opening tag or before a closing one)
                    var isBetweenItems = index > 0 && index < tokens.Count - 1
                        && tokens[index - 1].Kind != TokenKind.OpeningTag && tokens[index + 1].Kind != TokenKind.ClosingTag;
                    if (isBetweenItems && input.AsSpan(token.Start, token.End - token.Start).Count('\n') > 1)
                    {
                        output.Append(newLine);
                    }
                    break;
                case TokenKind.OpeningTag when token.KeepAsIs:
                    WriteLine(input[token.Start..tokens[token.ClosingIndex].End]);
                    index = token.ClosingIndex;
                    break;
                case TokenKind.OpeningTag when !token.HasChildren:
                    // Nothing inside but whitespace. Spaces might be the value, but a line break is only layout
                    var closing = tokens[token.ClosingIndex];
                    var content = input[token.End..closing.Start];
                    WriteLine(input[token.Start..token.End] + (content.Contains('\n') ? string.Empty : content) + input[closing.Start..closing.End]);
                    index = token.ClosingIndex;
                    break;
                case TokenKind.OpeningTag:
                    WriteLine(input[token.Start..token.End]);
                    depth++;
                    break;
                case TokenKind.ClosingTag:
                    depth--;
                    WriteLine(input[token.Start..token.End]);
                    break;
                default:
                    WriteLine(input[token.Start..token.End]);
                    break;
            }
        }

        if (input.EndsWith('\n'))
        {
            output.Append(newLine);
        }
        return output.ToString();

        void WriteLine(string content)
        {
            if (output.Length > 0)
            {
                output.Append(newLine);
            }
            for (var level = 0; level < depth; level++)
            {
                output.Append(Indent);
            }
            output.Append(content);
        }
    }

    private static List<Token> ReadTokens(string text)
    {
        var tokens = new List<Token>();
        var position = 0;
        while (position < text.Length)
        {
            var start = position;
            TokenKind kind;
            if (text[position] != '<')
            {
                var next = text.IndexOf('<', position);
                position = next < 0 ? text.Length : next;
                // Only these four characters count as whitespace in XML. A non-breaking space, for example, is text
                kind = text.AsSpan(start, position - start).Trim(" \t\r\n").IsEmpty ? TokenKind.Whitespace : TokenKind.Text;
            }
            else if (StartsWith(text, position, "<!--"))
            {
                position = FindEnd(text, position + 4, "-->");
                kind = TokenKind.Standalone;
            }
            else if (StartsWith(text, position, "<![CDATA["))
            {
                position = FindEnd(text, position + 9, "]]>");
                kind = TokenKind.Text;
            }
            else if (StartsWith(text, position, "<?"))
            {
                position = FindEnd(text, position + 2, "?>");
                kind = TokenKind.Standalone;
            }
            else if (StartsWith(text, position, "<!"))
            {
                position = FindDocTypeEnd(text, position + 2);
                kind = TokenKind.Standalone;
            }
            else
            {
                position = FindTagEnd(text, position + 1);
                kind = text[start + 1] == '/' ? TokenKind.ClosingTag
                    : text[position - 2] == '/' ? TokenKind.Standalone
                    : TokenKind.OpeningTag;
            }
            tokens.Add(new Token(kind, start, position));
        }
        return tokens;
    }

    // Links each opening tag to its closing tag, and works out what the element directly contains
    private static void MatchTags(string text, List<Token> tokens)
    {
        var open = new Stack<Token>();
        for (var index = 0; index < tokens.Count; index++)
        {
            var token = tokens[index];
            if (token.Kind == TokenKind.ClosingTag)
            {
                open.Pop().ClosingIndex = index;
                continue;
            }

            if (open.TryPeek(out var parent))
            {
                parent.KeepAsIs |= token.Kind == TokenKind.Text;
                parent.HasChildren |= token.Kind is TokenKind.OpeningTag or TokenKind.Standalone;
            }

            if (token.Kind == TokenKind.OpeningTag)
            {
                token.KeepAsIs = PreserveSpaceAttribute().IsMatch(text[token.Start..token.End]);
                open.Push(token);
            }
        }
    }

    [GeneratedRegex("""\sxml:space\s*=\s*["']preserve["']""")]
    private static partial Regex PreserveSpaceAttribute();

    // A ">" inside a quoted attribute value doesn't end the tag
    private static int FindTagEnd(string text, int position)
    {
        while (text[position] != '>')
        {
            position = text[position] is '"' or '\'' ? text.IndexOf(text[position], position + 1) + 1 : position + 1;
        }
        return position + 1;
    }

    // A DOCTYPE can hold declarations in square brackets. Those contain ">" characters of their own, plus quotes and comments that could contain anything
    private static int FindDocTypeEnd(string text, int position)
    {
        var isInBrackets = false;
        while (isInBrackets || text[position] != '>')
        {
            if (StartsWith(text, position, "<!--"))
            {
                position = FindEnd(text, position + 4, "-->");
            }
            else if (StartsWith(text, position, "<?"))
            {
                position = FindEnd(text, position + 2, "?>");
            }
            else if (text[position] is '"' or '\'')
            {
                position = text.IndexOf(text[position], position + 1) + 1;
            }
            else
            {
                isInBrackets = text[position] switch { '[' => true, ']' => false, _ => isInBrackets };
                position++;
            }
        }
        return position + 1;
    }

    private static int FindEnd(string text, int position, string ending) =>
        text.IndexOf(ending, position, StringComparison.Ordinal) + ending.Length;

    private static bool StartsWith(string text, int position, string value) =>
        string.CompareOrdinal(text, position, value, 0, value.Length) == 0;
}
