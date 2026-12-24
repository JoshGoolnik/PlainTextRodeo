using Rodeo.PlainText.Core.Json;
using Rodeo.PlainText.Core.Markdown;
using Rodeo.PlainText.Core.Xml;

namespace Rodeo.PlainText.Tests;

// Unit tests for the Beautifiers. Inputs use \n line endings unless the test is about line endings
public class BeautifierUnitTests
{
    private static string Lines(params string[] lines) => string.Join("\n", lines);

    [Fact]
    public void TestMarkdownBeautifier_Table_LinesUpColumns()
    {
        // Arrange
        var input = Lines("|Name|Age|Gender|", "|-|-|-|", "|Javinder|9|Male|", "|Debbie|22|Female|", "|Roy|17|Male|", "|Lorraine|40|Female|");
        var expected = Lines(
            "|Name     |Age |Gender |",
            "|---------|----|-------|",
            "|Javinder |9   |Male   |",
            "|Debbie   |22  |Female |",
            "|Roy      |17  |Male   |",
            "|Lorraine |40  |Female |");
        // Act & Assert
        Assert.Equal(expected, new MarkdownBeautifier().Beautify(input));
        Assert.Equal(expected, new MarkdownBeautifier().Beautify(expected));
    }

    [Fact]
    public void TestMarkdownBeautifier_AlignedColumns_KeepAlignment()
    {
        // Arrange
        var input = Lines("|Left|Centre|Right|", "|:-|:-:|-:|", "|a|b|c|");
        var expected = Lines("|Left |Centre | Right|", "|:----|:-----:|-----:|", "|a    |   b   |     c|");
        // Act & Assert
        Assert.Equal(expected, new MarkdownBeautifier().Beautify(input));
    }

    [Theory]
    // No pipes at the ends of the rows
    [InlineData("a|b\n-|-\nlong|2", "|a    |b  |\n|-----|---|\n|long |2  |")]
    // Pipes that are part of a cell
    [InlineData("|a|b|\n|-|-|\n|`x|y`|p \\| q|", "|a     |b      |\n|------|-------|\n|`x|y` |p \\| q |")]
    // A row that's too short, and an empty cell
    [InlineData("|a||\n|-|-|\n|1|", "|a  |   |\n|---|---|\n|1  |   |")]
    // Maths with a pipe in it would be split wrongly, so that table is left alone and the other one is still tidied
    [InlineData("|a|\n|-|\n|$x|y$|\n\n|b|\n|-|\n|2|", "|a|\n|-|\n|$x|y$|\n\n|b  |\n|---|\n|2  |")]
    // Inside a quote and a list, with text before and after
    [InlineData("> x\n>\n> |a|b|\n> |-|-|\n> |1|2|\n\nend", "> x\n>\n> |a  |b  |\n> |---|---|\n> |1  |2  |\n\nend")]
    [InlineData("- |a|b|\n  |-|-|\n  |1|2|\n", "- |a  |b  |\n  |---|---|\n  |1  |2  |\n")]
    // An accent stored as a separate character still counts as part of its letter
    [InlineData("|a|\n|-|\n|Zoe\u0308y|\n|Anna|", "|a    |\n|-----|\n|Zoe\u0308y |\n|Anna |")]
    public void TestMarkdownBeautifier_TableVariations_AreTidied(string input, string expected)
    {
        // Act & Assert
        Assert.Equal(expected, new MarkdownBeautifier().Beautify(input));
    }

    [Theory]
    [InlineData("")]
    [InlineData("# Title\n\nText   with  odd spacing  \nand a line break")]
    [InlineData("```\n|a|b|\n|-|-|\n|1|2|\n```")]
    [InlineData("|a|b|\n|1|2|")]
    [InlineData("+---+---+\n| A | B |\n+===+===+\n| 1 | 2 |\n+---+---+")]
    public void TestMarkdownBeautifier_NoPipeTable_ChangesNothing(string input)
    {
        // Act & Assert
        Assert.Equal(input, new MarkdownBeautifier().Beautify(input));
    }

    [Fact]
    public void TestMarkdownBeautifier_WindowsLineEndings_AreKept()
    {
        // Act & Assert
        Assert.Equal("|a  |\r\n|---|\r\n|1  |\r\n\r\nend\r\n", new MarkdownBeautifier().Beautify("|a|\r\n|-|\r\n|1|\r\n\r\nend\r\n"));
    }

    [Fact]
    public void TestJsonBeautifier_ValidJson_IsIndented()
    {
        // Arrange
        var input = "{\"name\":\"Josh\",\n\"tags\":[1,  {\"a\":null}],\"empty\":{ },\"none\":[]}\n";
        var expected = Lines(
            "{",
            "  \"name\": \"Josh\",",
            "  \"tags\": [",
            "    1,",
            "    {",
            "      \"a\": null",
            "    }",
            "  ],",
            "  \"empty\": {},",
            "  \"none\": []",
            "}",
            "");
        // Act & Assert
        Assert.Equal(expected, new JsonBeautifier().Beautify(input));
        Assert.Equal(expected, new JsonBeautifier().Beautify(expected));
    }

    [Fact]
    public void TestJsonBeautifier_StringsAndNumbers_AreNotRewritten()
    {
        // Arrange (each of these would come back different from a JSON library: the escapes, the exponent and the trailing zero)
        var input = Lines("[", "\"a\\/b \\u00eb \\\" {,:} \\\\\",", "1.50e+3", "]");
        var expected = Lines("[", "  \"a\\/b \\u00eb \\\" {,:} \\\\\",", "  1.50e+3", "]");
        // Act & Assert
        Assert.Equal(expected, new JsonBeautifier().Beautify(input));
    }

    [Fact]
    public void TestXmlBeautifier_ValidXml_IsIndented()
    {
        // Arrange
        var input = Lines(
            "<?xml version=\"1.0\"?><!DOCTYPE items [<!ELEMENT item (a)> <!-- ]> -->]><items><!-- note --><item id=\"a > b\"><name>Josh</name>",
            "<empty></empty><none/></item>",
            "",
            "",
            "        <item>",
            "</item></items>");
        var expected = Lines(
            "<?xml version=\"1.0\"?>",
            "<!DOCTYPE items [<!ELEMENT item (a)> <!-- ]> -->]>",
            "<items>",
            "  <!-- note -->",
            "  <item id=\"a > b\">",
            "    <name>Josh</name>",
            "    <empty></empty>",
            "    <none/>",
            "  </item>",
            "",
            "  <item></item>",
            "</items>");
        // Act & Assert
        Assert.Equal(expected, new XmlBeautifier().Beautify(input));
        Assert.Equal(expected, new XmlBeautifier().Beautify(expected));
    }

    [Theory]
    [InlineData("<a><p>Hello <b>big</b> <i>wide</i>\n world</p></a>", "<a>\n  <p>Hello <b>big</b> <i>wide</i>\n world</p>\n</a>")]
    [InlineData("<a>\n<b xml:space=\"preserve\"> <c/> </b></a>", "<a>\n  <b xml:space=\"preserve\"> <c/> </b>\n</a>")]
    [InlineData("<a>\n<b><![CDATA[ x < y ]]></b><c>  </c></a>", "<a>\n  <b><![CDATA[ x < y ]]></b>\n  <c>  </c>\n</a>")]
    [InlineData("<a>\n<b>\u00A0<c/></b></a>", "<a>\n  <b>\u00A0<c/></b>\n</a>")]
    public void TestXmlBeautifier_WhitespaceThatMatters_IsKept(string input, string expected)
    {
        // Act & Assert
        Assert.Equal(expected, new XmlBeautifier().Beautify(input));
    }

    [Fact]
    public void TestBeautifiers_InvalidInput_ReturnsNull()
    {
        // Act & Assert
        Assert.Null(new JsonBeautifier().Beautify("{\"a\": "));
        Assert.Null(new XmlBeautifier().Beautify("<a><b></a>"));
    }
}
