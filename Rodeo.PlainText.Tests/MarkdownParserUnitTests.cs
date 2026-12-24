using Rodeo.PlainText.Core.Entities;
using Rodeo.PlainText.Core.Markdown;

namespace Rodeo.PlainText.Tests;

public class MarkdownParserUnitTests
{
    // Unit tests for the Markdown Parser
    [Fact]
    public void TestMarkdownParser_Heading_ReturnsHeadingHtml()
    {
        // Arrange
        var markdown = "# Hello";
        var markdownParser = new MarkdownParser();
        // Act
        var result = Assert.IsType<MarkdownResult>(markdownParser.Parse(markdown));
        // Assert
        Assert.NotNull(result.Html);
        Assert.Contains("<h1", result.Html);
        Assert.Contains("Hello</h1>", result.Html);
        Assert.Null(result.Message);
    }

    [Fact]
    public void TestMarkdownParser_Emphasis_ReturnsEmphasisHtml()
    {
        // Arrange
        var markdown = "Some *emphasis* and **strong** text";
        var markdownParser = new MarkdownParser();
        // Act
        var result = Assert.IsType<MarkdownResult>(markdownParser.Parse(markdown));
        // Assert
        Assert.NotNull(result.Html);
        Assert.Contains("<em>emphasis</em>", result.Html);
        Assert.Contains("<strong>strong</strong>", result.Html);
    }

    [Fact]
    public void TestMarkdownParser_PlainText_ReturnsParagraphAndNoMessage()
    {
        // Arrange
        var markdown = "Just some text";
        var markdownParser = new MarkdownParser();
        // Act
        var result = Assert.IsType<MarkdownResult>(markdownParser.Parse(markdown));
        // Assert
        Assert.NotNull(result.Html);
        Assert.Contains("<p>Just some text</p>", result.Html);
        Assert.Null(result.Message);
        Assert.Null(result.LineNumber);
    }

    [Fact]
    public void TestMarkdownParser_PipeTable_ReturnsTableHtml()
    {
        // Arrange (needs the advanced extensions: plain CommonMark has no tables)
        var markdown = "| Name | Role |\n| --- | --- |\n| Josh | Developer |";
        var markdownParser = new MarkdownParser();
        // Act
        var result = Assert.IsType<MarkdownResult>(markdownParser.Parse(markdown));
        // Assert
        Assert.NotNull(result.Html);
        Assert.Contains("<table>", result.Html);
        Assert.Contains("Josh", result.Html);
    }

    [Fact]
    public void TestMarkdownParser_TaskList_ReturnsCheckboxHtml()
    {
        // Arrange (also needs the advanced extensions)
        var markdown = "- [x] Done\n- [ ] Not done";
        var markdownParser = new MarkdownParser();
        // Act
        var result = Assert.IsType<MarkdownResult>(markdownParser.Parse(markdown));
        // Assert
        Assert.NotNull(result.Html);
        Assert.Contains("type=\"checkbox\"", result.Html);
    }

    [Fact]
    public void TestMarkdownParser_YamlFrontMatter_IsNotRendered()
    {
        // Arrange
        var markdown = "---\ntitle: Front matter title\n---\n# Body";
        var markdownParser = new MarkdownParser();
        // Act
        var result = Assert.IsType<MarkdownResult>(markdownParser.Parse(markdown));
        // Assert
        Assert.NotNull(result.Html);
        Assert.DoesNotContain("Front matter title", result.Html);
        Assert.Contains("Body</h1>", result.Html);
    }

    [Fact]
    public void TestMarkdownParser_RawHtml_IsPassedThrough()
    {
        // Arrange (raw HTML is allowed in Markdown, so keeping the preview safe is the UI's job, not the parser's)
        var markdown = "Some <b>bold</b> text";
        var markdownParser = new MarkdownParser();
        // Act
        var result = Assert.IsType<MarkdownResult>(markdownParser.Parse(markdown));
        // Assert
        Assert.NotNull(result.Html);
        Assert.Contains("<b>bold</b>", result.Html);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\r\n\t")]
    public void TestMarkdownParser_EmptyOrWhitespaceMarkdown_ReturnsEmptyMarkdownResult(string markdown)
    {
        // Arrange
        var markdownParser = new MarkdownParser();
        // Act
        var result = Assert.IsType<MarkdownResult>(markdownParser.Parse(markdown));
        // Assert
        Assert.NotNull(result);
        Assert.Null(result.Html);
        Assert.Null(result.Message);
        Assert.Null(result.LineNumber);
    }

    [Fact]
    public void TestMarkdownParser_MermaidBlock_ReturnsElementThatThePreviewLooksFor()
    {
        // Act
        var result = Assert.IsType<MarkdownResult>(new MarkdownParser().Parse("```mermaid\ngraph TD\n  A --> B\n```"));
        // Assert (the preview only loads Mermaid if it finds exactly this, so a Markdig update that changed it would stop diagrams from being drawn)
        Assert.Contains("<pre class=\"mermaid\"", result.Html);
    }
}
