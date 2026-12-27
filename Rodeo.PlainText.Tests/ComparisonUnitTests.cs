using Rodeo.PlainText.Core.Comparison;
using Rodeo.PlainText.Core.Conversion;
using Rodeo.PlainText.Core.Formats;
using Rodeo.PlainText.ViewModels;

namespace Rodeo.PlainText.Tests;

// Unit tests for comparing two documents by their data
public class ComparisonUnitTests
{
    private const string People = """{"people":[{"id":1,"name":"Ann","tags":["a","b"],"address":{"city":"York"}},{"id":2,"name":"Bob","tags":[],"address":null}]}""";

    private static readonly FormatRegistry Formats = FormatRegistry.CreateDefault();

    private static ConversionData Read(string text, string formatName) => DataReader.Read(text, Formats.FindByName(formatName)!);

    private static DataComparison Compare(string first, string firstFormat, string second, string secondFormat) =>
        DataComparer.Compare(Read(first, firstFormat), Read(second, secondFormat));

    // One line per difference: - for only in the first, + for only in the second, * for changed and ~ for reordered
    private static string Summarise(DataComparison comparison) => string.Join(" | ", comparison.Differences.Select(difference => difference.Kind switch
    {
        DifferenceKind.OnlyInFirst => $"-{difference.Path} {difference.First}",
        DifferenceKind.OnlyInSecond => $"+{difference.Path} {difference.Second}",
        DifferenceKind.Changed => $"*{difference.Path} {difference.First} {difference.Second}",
        _ => $"~{difference.Path}"
    }));

    [Theory]
    [InlineData("""{"a":1,"b":[1,2]}""", """{ "b": [1, 2], "a": 1 }""", "")]
    [InlineData("""{"a":1.0,"b":100,"c":0}""", """{"a":1,"b":1e2,"c":-0.00}""", "")]
    // Too long for a double or a decimal to tell them apart
    [InlineData("[12345678901234567890123456789012345]", "[12345678901234567890123456789012346]", "*[0] 12345678901234567890123456789012345 12345678901234567890123456789012346")]
    [InlineData("""{"x":1,"y":2,"d":123}""", """{"d":"five hundred","a":null}""", """-x 1 | -y 2 | *d 123 "five hundred" | +a null""")]
    // JSON says what type a value is, so these are all different
    [InlineData("""{"a":1,"b":null,"c":true}""", """{"a":"1","b":"","c":"true"}""", """*a 1 "1" | *b null "" | *c true "true" """)]
    [InlineData("""{"c":[{"address":{"postcode":"A"}}]}""", """{"c":[{"address":{"postcode":"B"}}]}""", """*c[0].address.postcode "A" "B" """)]
    [InlineData("""{"a.b":{"":1}}""", """{"a.b":{"":2}}""", """*["a.b"][""] 1 2""")]
    [InlineData("""{"a":1,"a":2}""", """{"a":2}""", "")]
    [InlineData("""{"a":[]}""", """{"a":{}}""", "*a [] {}")]
    [InlineData("1", "[1]", "* 1 [1]")]
    public void TestDataComparer_Json_FindsDifferences(string first, string second, string expected)
    {
        Assert.Equal(expected.Trim(), Summarise(Compare(first, "JSON", second, "JSON")));
    }

    [Theory]
    // One new item is one difference, not a change to everything after it
    [InlineData("[1,2,3]", "[1,9,2,3]", "+[1] 9")]
    [InlineData("[1,2,3]", "[1,3]", "-[1] 2")]
    [InlineData("[1,2,3]", "[1,5,3]", "*[1] 2 5")]
    [InlineData("[1,2,3]", "[3,1,2]", "~")]
    [InlineData("[1,1,2]", "[1,2]", "-[1] 1")]
    // Matched by id, even though both the position and another property are different
    [InlineData("""[{"id":1,"n":"a"},{"id":2,"n":"b"}]""", """[{"id":2,"n":"c"},{"id":1,"n":"a"}]""", """*[id=2].n "b" "c" | ~""")]
    [InlineData("""[{"id":1,"n":"a"},{"id":2,"n":"b"}]""", """[{"id":1,"n":"a"},{"id":3,"n":"b"}]""", """-[id=2] {"id":2,"n":"b"} | +[id=3] {"id":3,"n":"b"}""")]
    // The ids have nothing in common, so they're no use for matching
    [InlineData("""[{"id":1,"n":"a"}]""", """[{"id":5,"n":"a"}]""", "*[0].id 1 5")]
    // Nothing called id, so the first property is used
    [InlineData("""[{"city":"York","n":1},{"city":"Hull","n":2}]""", """[{"city":"York","n":1},{"city":"Bath","n":7},{"city":"Hull","n":3}]""",
        """*[city=Hull].n 2 3 | +[city=Bath] {"city":"Bath","n":7}""")]
    public void TestDataComparer_Lists_MatchItemsUp(string first, string second, string expected)
    {
        Assert.Equal(expected, Summarise(Compare(first, "JSON", second, "JSON")));
    }

    [Theory]
    [InlineData(People, "JSON", "YAML")]
    [InlineData(People, "JSON", "XML")]
    [InlineData(People, "YAML", "XML")]
    [InlineData(People, "JSON", "CSV")]
    [InlineData(People, "JSON", "TSV")]
    [InlineData(People, "JSON", "Markdown")]
    [InlineData("""[{"a":"007","b":12E3,"c":1.50,"d":true},{"a":"x\r\ny","b":-1,"d":false}]""", "JSON", "XML")]
    [InlineData("""[{"a":"007","b":12E3,"c":1.50,"d":true},{"a":"x\r\ny","b":-1,"d":false}]""", "JSON", "CSV")]
    [InlineData("""[{"a":1}]""", "JSON", "XML")]
    [InlineData("[1.5,2,3]", "JSON", "CSV")]
    [InlineData("""{"a":1,"b":2}""", "JSON", "CSV")]
    [InlineData("""{"order":{"@id":7,"#text":"x"}}""", "JSON", "XML")]
    [InlineData("""<people><person id="7"><name>Ann</name></person></people>""", "XML", "JSON")]
    [InlineData("""<people><person id="7"><name>Ann</name></person><person id="8"><name /></person></people>""", "XML", "CSV")]
    [InlineData("name,age\nAnn,007\nBob,", "CSV", "XML")]
    [InlineData("name,age\nAnn,7\nBob,", "CSV", "JSON")]
    public void TestDataComparer_ConvertedCopy_IsTheSame(string text, string from, string to)
    {
        // Arrange
        var converted = FormatConverter.Convert(text, Formats.FindByName(from)!, Formats.FindByName(to)!).Text!;
        // Act & Assert (both ways round)
        Assert.Equal(string.Empty, Summarise(Compare(text, from, converted, to)));
        Assert.Equal(string.Empty, Summarise(Compare(converted, to, text, from)));
    }

    [Theory]
    [InlineData("""[{"name":"Ann","age":7},{"name":"Bob","age":8}]""", "JSON", "<people><person age=\"7\"><name>Ann</name></person><person age=\"9\"><name>Bob</name></person></people>", "XML", "*[name=Bob].age 8 9")]
    [InlineData("""{"people":[{"name":"Ann","age":7}]}""", "JSON", "name,age\nAnn,8", "CSV", "*[name=Ann].age 7 8")]
    [InlineData("a,b\n1,2\n1,3", "CSV", "a,b\n1,2\n1,4", "CSV", "*[row 2].b 3 4")]
    [InlineData("a,b\n1,2", "CSV", "a\n1", "CSV", "-[a=1].b 2")]
    [InlineData("<a><b>1</b></a>", "XML", "<c><b>1</b></c>", "XML", """-a {"b":1} | +c {"b":1}""")]
    [InlineData("a", "CSV", "[1]", "JSON", "+[row 1] 1")]
    [InlineData("a: 1\nb: x", "YAML", """{"b":"x","a":2}""", "JSON", "*a 1 2")]
    [InlineData("""{"a":{"x":1}}""", "JSON", "b:\n  x: 1", "YAML", """-a {"x":1} | +b {"x":1}""")]
    public void TestDataComparer_AcrossFormats_FindsDifferences(string first, string firstFormat, string second, string secondFormat, string expected)
    {
        Assert.Equal(expected, Summarise(Compare(first, firstFormat, second, secondFormat)));
    }

    [Fact]
    public void TestDataComparer_SkippedWrapping_IsReported()
    {
        // Act
        var comparison = Compare("<people><person>Ann</person><person>Bob</person></people>", "XML", """["Ann","Bob"]""", "JSON");
        // Assert
        Assert.Empty(comparison.Differences);
        Assert.Equal(["people", "person"], comparison.SkippedInFirst);
        Assert.Empty(comparison.SkippedInSecond);
        Assert.True(comparison.TypesIgnored);
    }

    [Fact]
    public void TestDataComparer_LongValues_AreCutShortAroundTheDifference()
    {
        // Arrange
        var start = new string('x', 500);
        // Act
        var difference = Assert.Single(Compare($"[\"{start}A\"]", "JSON", $"[\"{start}B\"]", "JSON").Differences);
        // Assert
        Assert.StartsWith("…xxx", difference.First);
        Assert.EndsWith("xA\"", difference.First);
        Assert.EndsWith("xB\"", difference.Second);
        Assert.True(difference.First!.Length < 100);
    }

    [Fact]
    public void TestDataComparer_BigTables_AreQuick()
    {
        // Arrange
        string Table(int changedRow) => "id,name\n" + string.Join('\n', Enumerable.Range(0, 50_000).Select(row => $"{row},{(row == changedRow ? "changed" : "same")}"));
        var timer = System.Diagnostics.Stopwatch.StartNew();
        // Act
        var comparison = Compare(Table(-1), "CSV", Table(40_000), "CSV");
        // Assert (it takes well under a second. Comparing every row with every other would take minutes)
        Assert.Equal("""*[id=40000].name "same" "changed" """.Trim(), Summarise(comparison));
        Assert.True(timer.Elapsed < TimeSpan.FromSeconds(15));
    }
}
