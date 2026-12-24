using System.Xml;

namespace Rodeo.PlainText.Core.Xml;

/// <summary>
/// Works out which closing tag to add when an opening tag has just been typed, e.g. "&lt;/items&gt;" after "&lt;items&gt;".
/// </summary>
/// <remarks>
/// This is a small scanner rather than XmlParser, because the text is nearly always invalid XML at the moment it's needed: the closing tag is missing.
/// </remarks>
public static class XmlTagCompleter
{
    private const string CommentStart = "<!--";
    private const string CDataStart = "<![CDATA[";

    // One opening or closing tag. End is the offset just after its ">"
    private sealed record Tag(string Name, bool IsClosing, int End);

    /// <summary>
    /// Returns the closing tag to insert at the caret, or null if there's nothing to add: the caret isn't just after an opening tag
    /// (it might follow a comment, a self-closing tag or a loose "&gt;"), or the element already has its closing tag.
    /// </summary>
    public static string? GetClosingTag(string text, int caretOffset)
    {
        // The elements that are open at the current point in the scan, innermost last
        var open = new List<Tag>();
        Tag? typed = null;
        // The typed tag, plus any elements around it with the same name
        var candidates = new List<Tag>();

        foreach (var tag in FindTags(text))
        {
            if (typed is null && tag.End > caretOffset)
            {
                // Gone past the caret without finding an opening tag that ends there
                return null;
            }

            if (tag.IsClosing)
            {
                // Closes the nearest open element with that name. Anything opened inside that element and still open was never closed, so it stays a candidate.
                // A closing tag that matches nothing is a mistake in the document, and is ignored
                var index = open.FindLastIndex(candidate => candidate.Name == tag.Name);
                if (index >= 0)
                {
                    candidates.Remove(open[index]);
                    open.RemoveRange(index, open.Count - index);
                }
                continue;
            }

            open.Add(tag);
            if (tag.End == caretOffset)
            {
                typed = tag;
                candidates.AddRange(open.Where(candidate => candidate.Name == tag.Name));
            }
        }

        // Elements around the typed one matter because of nesting. Typing the inner tag in "<a><a></a>" makes it take the outer tag's closing tag,
        // so it's the outer one that ends up unclosed. Either way, one more closing tag is needed
        return typed is not null && candidates.Count > 0 ? $"</{typed.Name}>" : null;
    }

    // Finds the opening and closing tags in order. Self-closing tags, comments, CDATA, processing instructions and the DOCTYPE are skipped
    private static IEnumerable<Tag> FindTags(string text)
    {
        var position = 0;
        while ((position = text.IndexOf('<', position)) >= 0)
        {
            if (StartsWith(text, position, CommentStart))
            {
                position = SkipPast(text, "-->", position + CommentStart.Length);
            }
            else if (StartsWith(text, position, CDataStart))
            {
                position = SkipPast(text, "]]>", position + CDataStart.Length);
            }
            else if (StartsWith(text, position, "<?"))
            {
                position = SkipPast(text, "?>", position + 2);
            }
            else if (StartsWith(text, position, "<!"))
            {
                position = SkipDocType(text, position + 2);
            }
            else
            {
                var isClosing = StartsWith(text, position, "</");
                var nameStart = position + (isClosing ? 2 : 1);
                var nameEnd = FindNameEnd(text, nameStart);
                var tagEnd = nameEnd > nameStart ? FindTagEnd(text, nameEnd) : -1;
                if (tagEnd < 0)
                {
                    // Not a complete tag, e.g. "<" on its own or a tag that's still being typed. Carry on from the next character
                    position++;
                    continue;
                }

                position = tagEnd;
                var isSelfClosing = !isClosing && text[tagEnd - 2] == '/';
                if (!isSelfClosing)
                {
                    yield return new Tag(text[nameStart..nameEnd], isClosing, tagEnd);
                }
            }
        }
    }

    // Returns nameStart if there's no valid name there
    private static int FindNameEnd(string text, int nameStart)
    {
        if (nameStart >= text.Length || !(XmlConvert.IsStartNCNameChar(text[nameStart]) || text[nameStart] == ':'))
        {
            return nameStart;
        }

        var end = nameStart + 1;
        // The colon is for namespace prefixes, e.g. "xs:element"
        while (end < text.Length && (XmlConvert.IsNCNameChar(text[end]) || text[end] == ':'))
        {
            end++;
        }
        return end;
    }

    // Returns the offset just after the tag's ">", or -1 if the tag isn't finished. A ">" inside a quoted attribute value doesn't end the tag
    private static int FindTagEnd(string text, int position)
    {
        char? quote = null;
        for (; position < text.Length; position++)
        {
            var character = text[position];
            if (character == '<')
            {
                // Not allowed anywhere inside a tag, even in quotes, so this tag was never finished and another one is starting
                return -1;
            }

            if (quote is not null)
            {
                if (character == quote)
                {
                    quote = null;
                }
            }
            else if (character is '"' or '\'')
            {
                quote = character;
            }
            else if (character == '>')
            {
                return position + 1;
            }
        }
        return -1;
    }

    // A DOCTYPE can hold declarations in square brackets, which contain ">" characters of their own
    private static int SkipDocType(string text, int position)
    {
        var next = text.IndexOfAny(['[', '>'], position);
        if (next >= 0 && text[next] == '[')
        {
            next = text.IndexOf(']', next);
            next = next < 0 ? -1 : text.IndexOf('>', next);
        }
        return next < 0 ? text.Length : next + 1;
    }

    // An ending that never comes means the rest of the text belongs to the comment (or CDATA, etc.)
    private static int SkipPast(string text, string ending, int position)
    {
        var index = text.IndexOf(ending, position, StringComparison.Ordinal);
        return index < 0 ? text.Length : index + ending.Length;
    }

    private static bool StartsWith(string text, int position, string value) =>
        string.CompareOrdinal(text, position, value, 0, value.Length) == 0;
}
