using Rodeo.PlainText.Core.Json;

namespace Rodeo.PlainText.Tests;

// Unit tests for the JSON Pair Completer. In each input, | marks the caret
public class JsonPairCompleterUnitTests
{
    private static (string Text, int CaretOffset) SplitAtCaret(string textWithCaret)
    {
        var caretOffset = textWithCaret.IndexOf('|');
        return (textWithCaret.Remove(caretOffset, 1), caretOffset);
    }

    // The caret is just after the character that has been typed
    [Theory]
    [InlineData("{|", "}")]
    [InlineData("[|", "]")]
    [InlineData("\"|", "\"")]
    [InlineData("{\"|}", "\"")]
    [InlineData("{\"a\": \"|, \"b\": 2}", "\"")]
    [InlineData("{\"a\": {|}", "}")]
    [InlineData("{\"a\": [|}", "]")]
    [InlineData("[[|]", "]")]
    [InlineData("[{|, {\"b\": 2}]", "}")]
    [InlineData("{\"unfinished: 1,\n\"b\": [|\n}", "]")]
    [InlineData("{\"a\": \"}\", \"b\": {|}", "}")]
    public void TestJsonPairCompleter_OpeningCharacter_ReturnsClosingText(string input, string expected)
    {
        // Arrange
        var (text, caretOffset) = SplitAtCaret(input);
        // Act & Assert
        Assert.Equal(expected, JsonPairCompleter.GetClosingText(text, caretOffset));
    }

    [Theory]
    [InlineData("|")]
    [InlineData("{}|")]
    [InlineData("{|}")]
    [InlineData("[|\n1, 2]")]
    [InlineData("{\"name\"|")]
    [InlineData("{\"a\": \"text {|")]
    [InlineData("{\"a\": \"say \\\"|")]
    [InlineData("{\"|name\": 1}")]
    [InlineData("[|1, 2")]
    [InlineData("[{\"a\": [},\n{\"b\": [|]}]")]
    public void TestJsonPairCompleter_NothingToClose_ReturnsNull(string input)
    {
        // Arrange
        var (text, caretOffset) = SplitAtCaret(input);
        // Act & Assert
        Assert.Null(JsonPairCompleter.GetClosingText(text, caretOffset));
    }

    // The caret is where the character is about to be typed
    [Theory]
    [InlineData("{|}", '}')]
    [InlineData("[1, 2|]", ']')]
    [InlineData("{\"name|\"}", '"')]
    [InlineData("{\"|\"}", '"')]
    [InlineData("{\"a\": \"C:\\\\|\"}", '"')]
    public void TestJsonPairCompleter_ClosingCharacterAlreadyThere_IsTypedOver(string input, char typed)
    {
        // Arrange
        var (text, caretOffset) = SplitAtCaret(input);
        // Act & Assert
        Assert.True(JsonPairCompleter.ShouldTypeOver(text, caretOffset, typed));
    }

    [Theory]
    [InlineData("{|", '}')]
    [InlineData("{|]", '}')]
    [InlineData("{\"a\": {|}", '}')]
    [InlineData("|}", '}')]
    [InlineData("{\"a\": \"text |}\"}", '}')]
    [InlineData("{|\"name\": 1}", '"')]
    [InlineData("{\"a\": \"say \\|\"}", '"')]
    [InlineData("{\"a\"|, \"b\"}", ',')]
    public void TestJsonPairCompleter_CharacterIsNeeded_IsNotTypedOver(string input, char typed)
    {
        // Arrange
        var (text, caretOffset) = SplitAtCaret(input);
        // Act & Assert
        Assert.False(JsonPairCompleter.ShouldTypeOver(text, caretOffset, typed));
    }
}
