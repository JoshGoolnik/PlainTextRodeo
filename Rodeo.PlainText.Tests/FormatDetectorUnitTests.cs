using Rodeo.PlainText.Core.Formats;

namespace Rodeo.PlainText.Tests;

// Unit tests for the Format Detector
public class FormatDetectorUnitTests
{
    private static string? Detect(string text) => new FormatDetector(FormatRegistry.CreateDefault()).Detect(text)?.Name;

    [Theory]
    [InlineData("{\"a\": 1}", "JSON")]
    [InlineData("\n  [1, 2, 3]\n", "JSON")]
    [InlineData("{}", "JSON")]
    [InlineData("<items><item>1</item></items>", "XML")]
    [InlineData("<?xml version=\"1.0\"?>\n<a/>", "XML")]
    [InlineData("name,age\nJosh,40\nRoy,17", "CSV")]
    [InlineData("name,age,city\n\"Smith, Jo\",40,Leeds", "CSV")]
    [InlineData("name\tage\nJosh\t40", "TSV")]
    [InlineData("name: Josh\nage: 40", "YAML")]
    [InlineData("# Settings\nserver:\n  port: 80\n  host: x", "YAML")]
    [InlineData("- name: Josh\n  age: 40\n- name: Roy", "YAML")]
    [InlineData("---\na: 1\n---\nb: 2", "YAML")]
    [InlineData("# Title\n\nSome text.\n\n## Part\n\nMore text.", "Markdown")]
    [InlineData("|a|b|\n|-|-|\n|1|2|", "Markdown")]
    [InlineData("See [the docs](https://example.com) for more.", "Markdown")]
    [InlineData("Run this:\n\n```\ndotnet run\n```", "Markdown")]
    [InlineData("---\ntitle: Notes\n---\n\nJust some text.", "Markdown")]
    [InlineData("<p align=\"center\">Logo</p>\n\n# Title\n\n- [x] done\n", "Markdown")]
    public void TestFormatDetector_DistinctiveText_IsRecognised(string text, string expected)
    {
        // Act & Assert
        Assert.Equal(expected, Detect(text));
    }

    [Theory]
    [InlineData("{\"a\": 1,\n\"b\": }", "JSON")]
    [InlineData("[{\"a\": 1}, {\"a\": 2}", "JSON")]
    [InlineData("<items>\n<item>1</itm>\n</items>", "XML")]
    [InlineData("<?xml version=\"1.0\"?>\n<a>", "XML")]
    public void TestFormatDetector_JsonOrXmlWithAnError_IsStillRecognised(string text, string expected)
    {
        // Act & Assert
        Assert.Equal(expected, Detect(text));
    }

    [Theory]
    [InlineData("")]
    [InlineData("Hello, World!")]
    [InlineData("12345")]
    [InlineData("\"quoted\"")]
    // Ordinary text that happens to have a comma or a colon on every line
    [InlineData("Dear Josh, thanks for this\nI liked it, a lot\nBest, Claude")]
    [InlineData("Remember: buy milk")]
    [InlineData("The thing you need to remember is this: it works\nThe other thing to remember is this: test it")]
    // Bullet points could be Markdown or YAML
    [InlineData("- milk\n- eggs\n- bread")]
    // One heading could be a comment
    [InlineData("# Title")]
    // Code, a log file and a settings file, which aren't formats the app knows
    [InlineData("add(a,b)\nsub(c,d)\nmul(e,f)")]
    [InlineData("2026-12-24 10:00:01,123 INFO Started\n2026-12-24 10:00:02,456 INFO Ready\n2026-12-24 10:00:03,789 INFO Done")]
    [InlineData("[section]\nkey=value")]
    [InlineData("<!DOCTYPE html>\n<html><body><br></body></html>")]
    [InlineData("SELECT a,b\nFROM t")]
    [InlineData("# Set up\nimport os\n\n## Paths\nroot = os.getcwd()\nprint(f\"`{root}`\")")]
    [InlineData("Release notes\n~~~~~~~~~~~~~\nNothing much changed.")]
    [InlineData("#!/bin/sh\n# Uses `curl` and `tar`\n# - downloads\n# - unpacks\ncurl example.com")]
    [InlineData("m := Map[K](`a`)\nn := Map[V](`b`)")]
    [InlineData("// See [the docs](https://example.com)\nconst a = 1;\nconst b = `x`;")]
    public void TestFormatDetector_UnclearText_ReturnsNull(string text)
    {
        // Act & Assert
        Assert.Null(Detect(text));
    }
}
