using Rodeo.PlainText.Core.Xml;

namespace Rodeo.PlainText.Tests;

// Unit tests for the XML Tag Completer. In each input, | marks the caret, which is where the editor is just after ">" has been typed
public class XmlTagCompleterUnitTests
{
    private static string? GetClosingTag(string textWithCaret)
    {
        var caretOffset = textWithCaret.IndexOf('|');
        return XmlTagCompleter.GetClosingTag(textWithCaret.Remove(caretOffset, 1), caretOffset);
    }

    [Theory]
    [InlineData("<items>|", "</items>")]
    [InlineData("<item id=\"1\" name='two'>|", "</item>")]
    [InlineData("<item\r\n  id=\"1\">|", "</item>")]
    [InlineData("<xs:element>|", "</xs:element>")]
    [InlineData("<item note=\"a > b\">|", "</item>")]
    [InlineData("<item path=\"a/\">|", "</item>")]
    public void TestXmlTagCompleter_OpeningTag_ReturnsClosingTag(string input, string expected)
    {
        // Act & Assert
        Assert.Equal(expected, GetClosingTag(input));
    }

    [Theory]
    [InlineData("<items><item>|</items>", "</item>")]
    [InlineData("<items><item>|<item>2</item></items>", "</item>")]
    [InlineData("<a><a>|</a>", "</a>")]
    [InlineData("<a><b><a>|</b></a>", "</a>")]
    [InlineData("<?xml version=\"1.0\"?><!DOCTYPE a [<!ELEMENT a (b)>]><!-- <c> --><a>|", "</a>")]
    [InlineData("<unfinished <a>|", "</a>")]
    public void TestXmlTagCompleter_OpeningTagInsideDocument_ReturnsClosingTag(string input, string expected)
    {
        // Act & Assert
        Assert.Equal(expected, GetClosingTag(input));
    }

    [Theory]
    [InlineData("<items>|</items>")]
    [InlineData("<items>|<item>1</item></items>")]
    [InlineData("<a><a>|</a></a>")]
    public void TestXmlTagCompleter_AlreadyClosed_ReturnsNull(string input)
    {
        // Act & Assert
        Assert.Null(GetClosingTag(input));
    }

    [Theory]
    [InlineData("|")]
    [InlineData("<item/>|")]
    [InlineData("<item id=\"1\" />|")]
    [InlineData("</item>|")]
    [InlineData("<a>1 >|</a>")]
    [InlineData("<>|")]
    [InlineData("<1>|")]
    [InlineData("<item note=\"a >|")]
    [InlineData("<!-- <item>|")]
    [InlineData("<![CDATA[<item>|]]>")]
    [InlineData("<?xml version=\"1.0\"?>|")]
    [InlineData("<!DOCTYPE note>|")]
    [InlineData("<items>1|")]
    public void TestXmlTagCompleter_NotAfterOpeningTag_ReturnsNull(string input)
    {
        // Act & Assert
        Assert.Null(GetClosingTag(input));
    }
}
