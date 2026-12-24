namespace Rodeo.PlainText.Core.Json;

/// <summary>
/// Pairs up brackets and quotes while JSON is being typed: adds the closing half after an opening one,
/// and lets the closing half be typed over rather than doubled up.
/// </summary>
/// <remarks>
/// Like XmlTagCompleter, this scans the text itself rather than using JsonParser, because half-typed JSON is nearly always invalid.
/// </remarks>
public static class JsonPairCompleter
{
    /// <summary>
    /// Call just after a character has been typed. Returns the closing bracket or quote to insert at the caret,
    /// or null if there's nothing to add: the character isn't an opening one, it's inside a string, or it's already closed.
    /// </summary>
    public static string? GetClosingText(string text, int caretOffset)
    {
        if (caretOffset < 1 || caretOffset > text.Length || !IsRoomForClosing(text, caretOffset))
        {
            return null;
        }

        var typedOffset = caretOffset - 1;
        if (IsInString(text, typedOffset))
        {
            // Either ordinary text in a string, or the quote that ends it
            return null;
        }

        return text[typedOffset] switch
        {
            '"' => "\"",
            '{' when HasUnclosedBracket(text, caretOffset, '{') => "}",
            '[' when HasUnclosedBracket(text, caretOffset, '[') => "]",
            _ => null
        };
    }

    /// <summary>
    /// Call just before a character is typed. Returns true if the same character is already there to close the current string or bracket,
    /// so the caret should step over it instead of adding a second one.
    /// </summary>
    public static bool ShouldTypeOver(string text, int caretOffset, char typed)
    {
        if (caretOffset < 0 || caretOffset >= text.Length || text[caretOffset] != typed)
        {
            return false;
        }

        return typed switch
        {
            // After a backslash the quote is part of the string (\"), so it has to be typed for real
            '"' => IsInString(text, caretOffset, out var isEscaped) && !isEscaped,
            '}' => IsClosedAfterCaret(text, caretOffset, '{'),
            ']' => IsClosedAfterCaret(text, caretOffset, '['),
            _ => false
        };
    }

    // Only add a closing half where a value could end. Typing a quote in front of an existing word, say, is more likely to be wrapping that word
    private static bool IsRoomForClosing(string text, int caretOffset) =>
        caretOffset == text.Length || char.IsWhiteSpace(text[caretOffset]) || text[caretOffset] is ',' or ':' or '}' or ']';

    // If another bracket is still waiting to be closed, the typed one is needed, so don't step over
    private static bool IsClosedAfterCaret(string text, int caretOffset, char opening) =>
        !IsInString(text, caretOffset)
        && OpenBracketsAt(text, caretOffset, out _).Any(offset => text[offset] == opening)
        && !HasUnclosedBracket(text, caretOffset, opening);

    // True if any bracket of this kind that's open at the caret never gets closed later in the text.
    // The brackets around the typed one count too: typing the inner bracket in "[[]" makes it take the outer one's "]", leaving the outer one unclosed
    private static bool HasUnclosedBracket(string text, int caretOffset, char opening)
    {
        OpenBracketsAt(text, text.Length, out var closedByEnd);
        return OpenBracketsAt(text, caretOffset, out _).Any(offset => text[offset] == opening && !closedByEnd.Contains(offset));
    }

    // The offsets of the brackets that are open just before endOffset, innermost last. closed gets the offsets of the opening brackets that have been closed
    private static List<int> OpenBracketsAt(string text, int endOffset, out HashSet<int> closed)
    {
        var open = new List<int>();
        closed = [];
        var inString = false;
        var isEscaped = false;
        for (var offset = 0; offset < endOffset; offset++)
        {
            var character = text[offset];
            var wasInString = inString;
            Advance(character, ref inString, ref isEscaped);
            if (wasInString)
            {
                continue;
            }

            if (character is '{' or '[')
            {
                open.Add(offset);
            }
            else if (character is '}' or ']')
            {
                // Closes the nearest bracket of its kind. Any opened inside that one were never closed, and can't be now, so they're dropped without counting as closed.
                // A closing bracket that matches nothing is a mistake in the document, and is ignored
                var opening = character == '}' ? '{' : '[';
                var index = open.FindLastIndex(candidate => text[candidate] == opening);
                if (index >= 0)
                {
                    closed.Add(open[index]);
                    open.RemoveRange(index, open.Count - index);
                }
            }
        }
        return open;
    }

    private static bool IsInString(string text, int endOffset) => IsInString(text, endOffset, out _);

    // isEscaped is true if the character before endOffset is a backslash that applies to the next character
    private static bool IsInString(string text, int endOffset, out bool isEscaped)
    {
        var inString = false;
        isEscaped = false;
        for (var offset = 0; offset < endOffset; offset++)
        {
            Advance(text[offset], ref inString, ref isEscaped);
        }
        return inString;
    }

    // Moves the "are we in a string?" state on by one character
    private static void Advance(char character, ref bool inString, ref bool isEscaped)
    {
        if (!inString)
        {
            inString = character == '"';
        }
        else if (character is '\r' or '\n')
        {
            // JSON strings can't span lines, so this one was never finished. Ending it here stops one missing quote from affecting the rest of the document
            inString = false;
            isEscaped = false;
        }
        else if (isEscaped)
        {
            isEscaped = false;
        }
        else if (character == '\\')
        {
            isEscaped = true;
        }
        else if (character == '"')
        {
            inString = false;
        }
    }
}
