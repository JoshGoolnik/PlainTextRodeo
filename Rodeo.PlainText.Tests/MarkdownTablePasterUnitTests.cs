using Rodeo.PlainText.Core.Markdown;

namespace Rodeo.PlainText.Tests;

// Unit tests for pasting spreadsheet cells into Markdown. Excel ends every row with \r\n, including the last
public class MarkdownTablePasterUnitTests
{
    private const string Cells = "Name\tAge\r\nAnn\t7\r\n";
    private const string Table = "|Name |Age |\r\n|-----|----|\r\n|Ann  |7   |";

    [Theory]
    // An empty line is added on each side, unless there's one already
    [InlineData("", "", Table)]
    [InlineData("Text", "", "\r\n\r\n" + Table)]
    [InlineData("Text\r\n", "More", "\r\n" + Table + "\r\n\r\n")]
    [InlineData("Text\r\n\r\n", "\r\n\r\nMore", Table)]
    [InlineData("", "\r\nMore", Table + "\r\n")]
    [InlineData("Text\r\n\r\n      ", "", "\r\n" + Table)]
    [InlineData("    ", "", "\r\n" + Table)]
    // After a table is fine. It's only inside one that it would break something
    [InlineData("|a|b|\r\n|-|-|\r\n|1|2|", "", "\r\n\r\n" + Table)]
    [InlineData("```\r\ncode\r\n```\r\n", "", "\r\n" + Table)]
    public void TestMarkdownTablePaster_Cells_BecomeTable(string before, string after, string expected)
    {
        Assert.Equal(expected, MarkdownTablePaster.GetTable(before, after, Cells, isFromSpreadsheet: true));
    }

    [Theory]
    [InlineData("", "", "just text")]
    [InlineData("", "", "one\r\ntwo\r\n")]
    // One row
    [InlineData("", "", "a\tb\r\n")]
    // Not the same number of cells in each row
    [InlineData("", "", "a\tb\r\nc\r\n")]
    // Inside a block of code, YAML front matter or another table
    [InlineData("```\r\n", "\r\n```", Cells)]
    [InlineData("```\r\n", "", Cells)]
    [InlineData("---\r\n", "\r\n---\r\n", Cells)]
    [InlineData("|a|b|\r\n|-|-|\r\n|1|2|\r\n", "|3|4|", Cells)]
    public void TestMarkdownTablePaster_NotSuitable_ReturnsNull(string before, string after, string pasted)
    {
        Assert.Null(MarkdownTablePaster.GetTable(before, after, pasted, isFromSpreadsheet: true));
    }

    [Theory]
    // The empty corner of a table with headings down the side as well as along the top
    [InlineData("\tJan\tFeb\r\nAnn\t1\t2\r\n", true, "|    |Jan |Feb |\r\n|----|----|----|\r\n|Ann |1   |2   |")]
    [InlineData("\tif (a)\r\n\treturn;\r\n", false, null)]
    [InlineData(Cells, false, Table)]
    public void TestMarkdownTablePaster_EmptyFirstCell_NeedsToBeFromSpreadsheet(string pasted, bool isFromSpreadsheet, string? expected)
    {
        Assert.Equal(expected, MarkdownTablePaster.GetTable(string.Empty, string.Empty, pasted, isFromSpreadsheet));
    }

    [Fact]
    public void TestMarkdownTablePaster_AwkwardCells_AreEscaped()
    {
        // Arrange (Excel puts quotes round a cell with a line break in it, and doubles any quotes inside)
        var pasted = "a|b\tc\r\n\"one\ntwo \"\"2\"\"\"\t\r\n";
        // Act
        var table = MarkdownTablePaster.GetTable(string.Empty, string.Empty, pasted, isFromSpreadsheet: true);
        // Assert
        Assert.Equal("|a\\|b           |c  |\r\n|---------------|---|\r\n|one<br>two \"2\" |   |", table);
    }

    [Fact]
    public void TestMarkdownTablePaster_DocumentWithUnixLineEndings_KeepsThem()
    {
        Assert.Equal("\n" + Table.Replace("\r\n", "\n"), MarkdownTablePaster.GetTable("Text\n", string.Empty, Cells, isFromSpreadsheet: true));
    }
}
