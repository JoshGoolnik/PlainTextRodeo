using Rodeo.PlainText.Core.Csv;
using Rodeo.PlainText.Core.Entities;

namespace Rodeo.PlainText.Tests;

public class CsvParserUnitTests
{
    // Unit tests for the CSV Parser
    [Fact]
    public void TestCsvParser_SimpleCsv_ReturnsHeadersAndRows()
    {
        // Arrange
        var csv = "name,role\nJosh,Developer";
        var csvParser = new CsvParser();
        // Act
        var result = Assert.IsType<TableResult>(csvParser.Parse(csv));
        // Assert
        Assert.NotNull(result.Table);
        Assert.Equal(new[] { "name", "role" }, result.Table.Headers);
        Assert.Single(result.Table.Rows);
        Assert.Equal(new[] { "Josh", "Developer" }, result.Table.Rows[0]);
        Assert.Null(result.Message);
    }

    [Theory]
    [InlineData("a,b\r\n1,2\r\n")]
    [InlineData("a,b\n1,2\n")]
    [InlineData("a,b\r1,2")]
    [InlineData("a,b\n\n1,2\n\n")]
    public void TestCsvParser_LineBreakStylesAndBlankLines_ReturnOneRow(string csv)
    {
        // Arrange (Windows, Unix and old Mac line breaks, a trailing line break, and empty lines, which are skipped)
        var csvParser = new CsvParser();
        // Act
        var result = Assert.IsType<TableResult>(csvParser.Parse(csv));
        // Assert
        Assert.NotNull(result.Table);
        Assert.Single(result.Table.Rows);
        Assert.Equal(new[] { "1", "2" }, result.Table.Rows[0]);
    }

    [Fact]
    public void TestCsvParser_QuotedFieldWithDelimiter_KeepsDelimiterInValue()
    {
        // Arrange
        var csv = "a,b\n\"Smith, John\",2";
        var csvParser = new CsvParser();
        // Act
        var result = Assert.IsType<TableResult>(csvParser.Parse(csv));
        // Assert
        Assert.NotNull(result.Table);
        Assert.Equal("Smith, John", result.Table.Rows[0][0]);
    }

    [Fact]
    public void TestCsvParser_DoubledQuoteInQuotedField_ReturnsOneQuote()
    {
        // Arrange
        var csv = "a\n\"She said \"\"hi\"\"\"";
        var csvParser = new CsvParser();
        // Act
        var result = Assert.IsType<TableResult>(csvParser.Parse(csv));
        // Assert
        Assert.NotNull(result.Table);
        Assert.Equal("She said \"hi\"", result.Table.Rows[0][0]);
    }

    [Fact]
    public void TestCsvParser_LineBreakInQuotedField_KeepsLineBreakInValue()
    {
        // Arrange
        var csv = "a,b\n\"line one\nline two\",2";
        var csvParser = new CsvParser();
        // Act
        var result = Assert.IsType<TableResult>(csvParser.Parse(csv));
        // Assert
        Assert.NotNull(result.Table);
        Assert.Single(result.Table.Rows);
        Assert.Equal("line one\nline two", result.Table.Rows[0][0]);
    }

    [Theory]
    [InlineData("a,b,c\n1,,3", "1", "", "3")]
    [InlineData("a,b,c\n1,2,", "1", "2", "")]
    [InlineData("a,b,c\n\"\",2,3", "", "2", "3")]
    public void TestCsvParser_EmptyFields_ReturnEmptyStrings(string csv, string first, string second, string third)
    {
        // Arrange (an empty field in the middle, a trailing delimiter, and an empty quoted field)
        var csvParser = new CsvParser();
        // Act
        var result = Assert.IsType<TableResult>(csvParser.Parse(csv));
        // Assert
        Assert.NotNull(result.Table);
        Assert.Equal(new[] { first, second, third }, result.Table.Rows[0]);
    }

    [Fact]
    public void TestCsvParser_QuoteInsideUnquotedField_IsKeptAsText()
    {
        // Arrange
        var csv = "height\n5'10\"";
        var csvParser = new CsvParser();
        // Act
        var result = Assert.IsType<TableResult>(csvParser.Parse(csv));
        // Assert
        Assert.NotNull(result.Table);
        Assert.Equal("5'10\"", result.Table.Rows[0][0]);
    }

    [Fact]
    public void TestCsvParser_HeaderOnly_ReturnsTableWithNoRows()
    {
        // Arrange
        var csv = "a,b,c";
        var csvParser = new CsvParser();
        // Act
        var result = Assert.IsType<TableResult>(csvParser.Parse(csv));
        // Assert
        Assert.NotNull(result.Table);
        Assert.Equal(3, result.Table.Headers.Count);
        Assert.Empty(result.Table.Rows);
    }

    [Fact]
    public void TestCsvParser_TabDelimiter_SplitsOnTabsOnly()
    {
        // Arrange
        var tsv = "name\trole\nJosh\tDeveloper, Lead";
        var tsvParser = new CsvParser('\t');
        // Act
        var result = Assert.IsType<TableResult>(tsvParser.Parse(tsv));
        // Assert
        Assert.NotNull(result.Table);
        Assert.Equal(new[] { "Josh", "Developer, Lead" }, result.Table.Rows[0]);
    }

    [Fact]
    public void TestCsvParser_RowWithTooFewFields_ReturnsErrorWithLineNumber()
    {
        // Arrange
        var csv = "a,b,c\n1,2,3\n4,5";
        var csvParser = new CsvParser();
        // Act
        var result = Assert.IsType<TableResult>(csvParser.Parse(csv));
        // Assert
        Assert.Null(result.Table);
        Assert.NotNull(result.Message);
        Assert.Equal(3, result.LineNumber);
    }

    [Fact]
    public void TestCsvParser_WrongFieldCountAfterMultiLineField_CountsTheExtraLine()
    {
        // Arrange (the quoted field spans lines 2 and 3, so the short row is on line 4)
        var csv = "a,b\n\"multi\nline\",2\n3";
        var csvParser = new CsvParser();
        // Act
        var result = Assert.IsType<TableResult>(csvParser.Parse(csv));
        // Assert
        Assert.NotNull(result.Message);
        Assert.Equal(4, result.LineNumber);
    }

    [Fact]
    public void TestCsvParser_UnclosedQuote_ReturnsErrorOnLineWhereQuoteOpened()
    {
        // Arrange
        var csv = "a,b\n1,\"oops\n2,3";
        var csvParser = new CsvParser();
        // Act
        var result = Assert.IsType<TableResult>(csvParser.Parse(csv));
        // Assert
        Assert.Null(result.Table);
        Assert.NotNull(result.Message);
        Assert.Equal(2, result.LineNumber);
    }

    [Fact]
    public void TestCsvParser_TextAfterClosingQuote_ReturnsError()
    {
        // Arrange
        var csv = "a,b\n\"x\"y,2";
        var csvParser = new CsvParser();
        // Act
        var result = Assert.IsType<TableResult>(csvParser.Parse(csv));
        // Assert
        Assert.Null(result.Table);
        Assert.NotNull(result.Message);
        Assert.Equal(2, result.LineNumber);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\r\n")]
    public void TestCsvParser_EmptyOrWhitespaceCsv_ReturnsEmptyTableResult(string csv)
    {
        // Arrange
        var csvParser = new CsvParser();
        // Act
        var result = Assert.IsType<TableResult>(csvParser.Parse(csv));
        // Assert
        Assert.Null(result.Table);
        Assert.Null(result.Message);
        Assert.Null(result.LineNumber);
    }

    [Theory]
    [InlineData('"')]
    [InlineData('\n')]
    [InlineData('\r')]
    public void TestCsvParser_InvalidDelimiter_Throws(char delimiter)
    {
        // Arrange, Act & Assert
        Assert.Throws<ArgumentException>(() => new CsvParser(delimiter));
    }
}
