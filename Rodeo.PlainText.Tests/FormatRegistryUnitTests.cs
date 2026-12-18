using Rodeo.PlainText.Core.Entities;
using Rodeo.PlainText.Core.Formats;
using Rodeo.PlainText.Core.Json;

namespace Rodeo.PlainText.Tests;

public class FormatRegistryUnitTests
{
    // Unit tests for the Format Registry
    [Fact]
    public void TestFormatRegistry_CreateDefault_ContainsBuiltInFormatsInOrder()
    {
        // Arrange & Act
        var registry = FormatRegistry.CreateDefault();
        // Assert
        Assert.Equal(new[] { "JSON", "YAML", "XML", "Markdown", "CSV", "TSV" }, registry.Formats.Select(format => format.Name));
    }

    [Theory]
    [InlineData(".json", "JSON")]
    [InlineData("json", "JSON")]
    [InlineData(".yaml", "YAML")]
    [InlineData(".YML", "YAML")]
    [InlineData(".xml", "XML")]
    [InlineData(".md", "Markdown")]
    [InlineData(".markdown", "Markdown")]
    [InlineData(".csv", "CSV")]
    [InlineData(".tsv", "TSV")]
    [InlineData(".tab", "TSV")]
    public void TestFormatRegistry_FindByKnownExtension_ReturnsFormat(string extension, string expectedName)
    {
        // Arrange
        var registry = FormatRegistry.CreateDefault();
        // Act
        var format = registry.FindByExtension(extension);
        // Assert
        Assert.NotNull(format);
        Assert.Equal(expectedName, format.Name);
    }

    [Theory]
    [InlineData(".txt")]
    [InlineData("")]
    [InlineData("   ")]
    public void TestFormatRegistry_FindByUnknownExtension_ReturnsNull(string extension)
    {
        // Arrange
        var registry = FormatRegistry.CreateDefault();
        // Act
        var format = registry.FindByExtension(extension);
        // Assert
        Assert.Null(format);
    }

    [Fact]
    public void TestFormatRegistry_FindByFilePath_UsesTheFileExtension()
    {
        // Arrange
        var registry = FormatRegistry.CreateDefault();
        // Act
        var markdown = registry.FindByFilePath(@"C:\Documents\readme.MD");
        var noExtension = registry.FindByFilePath(@"C:\Documents\notes");
        // Assert
        Assert.Equal("Markdown", markdown?.Name);
        Assert.Null(noExtension);
    }

    [Fact]
    public void TestFormatRegistry_FindByName_IgnoresCase()
    {
        // Arrange
        var registry = FormatRegistry.CreateDefault();
        // Act
        var json = registry.FindByName("json");
        var unknown = registry.FindByName("INI");
        // Assert
        Assert.Equal("JSON", json?.Name);
        Assert.Null(unknown);
    }

    [Fact]
    public void TestFormatRegistry_DefaultFormats_ParseWithTheRightParser()
    {
        // Arrange
        var registry = FormatRegistry.CreateDefault();
        var json = registry.FindByName("JSON");
        var markdown = registry.FindByName("Markdown");
        // Act & Assert
        Assert.NotNull(json);
        Assert.NotNull(markdown);
        Assert.IsType<TreeResult>(json.Parser.Parse("{\"name\":\"Josh\"}"));
        Assert.IsType<MarkdownResult>(markdown.Parser.Parse("# Hello"));
    }

    [Fact]
    public void TestFormatRegistry_DuplicateName_Throws()
    {
        // Arrange, Act & Assert (names are compared ignoring case)
        Assert.Throws<ArgumentException>(() => new FormatRegistry(
        [
            new PlainTextFormat("JSON", [".json"], new JsonParser()),
            new PlainTextFormat("json", [".other"], new JsonParser()),
        ]));
    }

    [Fact]
    public void TestFormatRegistry_DuplicateExtension_Throws()
    {
        // Arrange, Act & Assert (".json" and "JSON" are the same extension once tidied up)
        Assert.Throws<ArgumentException>(() => new FormatRegistry(
        [
            new PlainTextFormat("JSON", [".json"], new JsonParser()),
            new PlainTextFormat("Other", ["JSON"], new JsonParser()),
        ]));
    }

    [Fact]
    public void TestFormatRegistry_FormatToString_ReturnsName()
    {
        // Arrange
        var format = new PlainTextFormat("JSON", [".json"], new JsonParser());
        // Act & Assert
        Assert.Equal("JSON", format.ToString());
    }
}
