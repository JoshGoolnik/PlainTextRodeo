using Rodeo.PlainText.Core.Conversion;
using Rodeo.PlainText.Core.Formats;

namespace Rodeo.PlainText.Tests;

// Unit tests for converting between formats. All the text uses \n line endings unless the test is about line endings
public class ConversionUnitTests
{
    private const string Csv = "Name,Age\nJavinder,9\nDebbie,22";
    private const string Tsv = "Name\tAge\nJavinder\t9\nDebbie\t22";
    private const string Markdown = "|Name     |Age |\n|---------|----|\n|Javinder |9   |\n|Debbie   |22  |";
    private const string Json = "[\n  {\n    \"Name\": \"Javinder\",\n    \"Age\": 9\n  },\n  {\n    \"Name\": \"Debbie\",\n    \"Age\": 22\n  }\n]";
    private const string Yaml = "- Name: Javinder\n  Age: 9\n- Name: Debbie\n  Age: 22";
    private const string Xml =
        "<root>\n  <item>\n    <Name>Javinder</Name>\n    <Age>9</Age>\n  </item>\n  <item>\n    <Name>Debbie</Name>\n    <Age>22</Age>\n  </item>\n</root>";

    private static readonly Dictionary<string, string> SameTable = new()
    {
        ["CSV"] = Csv, ["TSV"] = Tsv, ["Markdown"] = Markdown, ["JSON"] = Json, ["YAML"] = Yaml, ["XML"] = Xml
    };

    // Every format to every other format, except from XML to JSON and YAML, which keep the element names (see the XML tests below)
    public static TheoryData<string, string> TablePairs() => new(
        from source in SameTable.Keys
        from target in SameTable.Keys
        where source != target && !(source == "XML" && target is "JSON" or "YAML")
        select (source, target));

    private static ConversionResult Convert(string text, string from, string to)
    {
        var registry = FormatRegistry.CreateDefault();
        return FormatConverter.Convert(text, registry.FindByName(from)!, registry.FindByName(to)!);
    }

    [Theory]
    [MemberData(nameof(TablePairs))]
    public void TestConversion_SameTable_InEveryFormat(string from, string to)
    {
        // Act
        var result = Convert(SameTable[from], from, to);
        // Assert
        Assert.Equal(SameTable[to], result.Text);
        Assert.Null(result.Message);
    }

    [Fact]
    public void TestConversion_NestedXml_KeepsElementNamesAttributesAndLists()
    {
        // Arrange
        var xml = "<order id=\"7\">\n  <note lang=\"en\">Fragile</note>\n  <item>a</item>\n  <item>b</item>\n  <empty />\n</order>";
        var yaml = "order:\n  \"@id\": 7\n  note:\n    \"@lang\": en\n    \"#text\": Fragile\n  item:\n    - a\n    - b\n  empty: null";
        // Act & Assert (there and back)
        Assert.Equal(yaml, Convert(xml, "XML", "YAML").Text);
        Assert.Equal(xml, Convert(yaml, "YAML", "XML").Text);
    }

    [Fact]
    public void TestConversion_XmlNamesThatAreNotAllowed_AreCleanedUp()
    {
        // Act & Assert
        Assert.Equal("<root>\n  <item>\n    <First_Name>Josh</First_Name>\n    <_2nd>&lt;x&gt;</_2nd>\n  </item>\n</root>",
            Convert("First Name,2nd\nJosh,<x>", "CSV", "XML").Text);
    }

    [Fact]
    public void TestConversion_TextThatOnlyLooksLikeANumber_StaysText()
    {
        // Act & Assert
        Assert.Equal("- a: \"007\"\n  b: \"12E3\"\n  c: \"4111111111111111\"\n  d: -1.50\n  e: true\n  f: \"\"",
            Convert("a,b,c,d,e,f\n007,12E3,4111111111111111,-1.50,TRUE,", "CSV", "YAML").Text);
    }

    [Fact]
    public void TestConversion_YamlTextThatNeedsQuotes_IsQuoted()
    {
        // Act & Assert
        Assert.Equal("- plain text\n- \"yes\"\n- \"a: b\"\n- \"- x\"\n- https://example.com/a?b=c\n- \"line 1\\nline 2\"\n- \"😀\"\n- \"5\"",
            Convert("[\"plain text\",\"yes\",\"a: b\",\"- x\",\"https://example.com/a?b=c\",\"line 1\\nline 2\",\"😀\",\"5\"]", "JSON", "YAML").Text);
    }

    [Fact]
    public void TestConversion_ObjectsWithDifferentProperties_GetAllTheColumns()
    {
        // Arrange
        var json = "{\"people\": [{\"a\": 1, \"b\": null}, {\"a\": 2, \"c\": [1, {\"d\": \"x\"}]}]}";
        // Act
        var result = Convert(json, "JSON", "CSV");
        // Assert
        Assert.Equal("a,b,c\n1,,\n2,,\"[1,{\"\"d\"\":\"\"x\"\"}]\"", result.Text);
        Assert.Equal("Nested values were written as JSON.", result.Message);
    }

    [Theory]
    [InlineData("{\"tags\": [\"x\", \"y\"]}", "tags\nx\ny")]
    [InlineData("[1, 2]", "value\n1\n2")]
    [InlineData("{\"a\": 1, \"b\": 2}", "a,b\n1,2")]
    [InlineData("[{\"a\": \"\"}]", "a\n\"\"")]
    public void TestConversion_OtherShapesOfJson_BecomeTables(string json, string expected)
    {
        // Act & Assert
        Assert.Equal(expected, Convert(json, "JSON", "CSV").Text);
    }

    [Fact]
    public void TestConversion_BlankAndRepeatedHeaders_GetUniqueNames()
    {
        // Act & Assert
        Assert.Equal("- a: 1\n  a 3: 2\n  Column 3: 3\n  a 2: 4", Convert("a,a,,a 2\n1,2,3,4", "CSV", "YAML").Text);
    }

    [Theory]
    // Pipes, line breaks and backslashes in front of punctuation
    [InlineData("a|b,\"line 1\nline 2\",C:\\*.*,x\\y")]
    // Code, with and without a pipe
    [InlineData("`a|b`,`code`,**bold**,")]
    // Characters that would run into the next cell if they weren't escaped
    [InlineData("`,`,$a,b$")]
    public void TestConversion_AwkwardCsvValues_SurviveMarkdown(string row)
    {
        // Arrange
        var csv = "w,x,y,z\n" + row;
        // Act
        var markdown = Convert(csv, "CSV", "Markdown").Text;
        // Assert
        Assert.Equal(csv, Convert(markdown!, "Markdown", "CSV").Text);
    }

    [Fact]
    public void TestConversion_MarkdownWithMoreThanATable_SaysWhatWasLeftOut()
    {
        // Act
        var withText = Convert("# Title\n\n" + Markdown, "Markdown", "CSV");
        var withTwoTables = Convert(Markdown + "\n\ntext\n\n" + Markdown, "Markdown", "CSV");
        // Assert
        Assert.Equal(Csv, withText.Text);
        Assert.Equal("Only the table was converted, not the text around it.", withText.Message);
        Assert.Equal(Csv, withTwoTables.Text);
        Assert.Equal("Only the first of the 2 tables was converted.", withTwoTables.Message);
    }

    [Theory]
    [InlineData("", "CSV", "JSON", "There's nothing to convert.")]
    [InlineData("just text", "Markdown", "CSV", "There's no table in this Markdown to convert.")]
    [InlineData("[{\"a\": 1}, 2]", "JSON", "CSV", "The items in this list have different shapes, so they can't be laid out as a table.")]
    [InlineData("[]", "JSON", "Markdown", "There's no data to lay out as a table.")]
    [InlineData("\"x\"", "JSON", "CSV", "A single value can't be laid out as a table.")]
    [InlineData("<p>Hello <b>big</b> world</p>", "XML", "JSON", "The <p> element mixes text with other elements, which the other formats have no way to show.")]
    [InlineData("[\"\\u0001\"]", "JSON", "XML", "This data contains a control character, which XML doesn't allow.")]
    [InlineData("a,b\n1", "CSV", "JSON", "This row has 1 field, but the header row has 2 fields.")]
    public void TestConversion_NotPossible_SaysWhy(string text, string from, string to, string expectedMessage)
    {
        // Act
        var result = Convert(text, from, to);
        // Assert
        Assert.Null(result.Text);
        Assert.Equal(expectedMessage, result.Message);
    }

    [Fact]
    public void TestConversion_WindowsLineEndings_AreKept()
    {
        // Act & Assert
        Assert.Equal("- a: 1", Convert("a\r\n1", "CSV", "YAML").Text);
        Assert.Equal("[\r\n  {\r\n    \"a\": 1\r\n  }\r\n]", Convert("a\r\n1", "CSV", "JSON").Text);
    }
}
