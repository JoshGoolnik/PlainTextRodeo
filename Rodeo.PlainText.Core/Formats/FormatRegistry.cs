using Rodeo.PlainText.Core.Csv;
using Rodeo.PlainText.Core.Json;
using Rodeo.PlainText.Core.Markdown;
using Rodeo.PlainText.Core.Xml;
using Rodeo.PlainText.Core.Yaml;

namespace Rodeo.PlainText.Core.Formats;

/// <summary>
/// The list of formats the app knows about, with lookups by name and by file extension.
/// Adding a new format means adding one line to CreateDefault, rather than another case in a switch somewhere in the UI.
/// </summary>
public class FormatRegistry
{
    private readonly List<PlainTextFormat> _formats;

    public FormatRegistry(IEnumerable<PlainTextFormat> formats)
    {
        _formats = formats.ToList();

        // Two formats with the same name, or both claiming ".json", would make the lookups below ambiguous, so refuse them up front
        ThrowIfDuplicated(_formats.Select(format => format.Name), "name");
        ThrowIfDuplicated(_formats.SelectMany(format => format.FileExtensions).Select(NormaliseExtension), "file extension");
    }

    // The formats in the order they were registered, which is also the order the UI lists them in
    public IReadOnlyList<PlainTextFormat> Formats => _formats;

    // YAML has no beautifier because YamlDotNet drops comments when it writes YAML back out.
    // CSV and TSV have none because spaces are part of the data there, so padding the columns would change the values
    public static FormatRegistry CreateDefault() => new FormatRegistry(
    [
        new PlainTextFormat("JSON", [".json"], new JsonParser(), new JsonBeautifier(), new JsonDataWriter()),
        new PlainTextFormat("YAML", [".yaml", ".yml"], new YamlParser(), Writer: new YamlDataWriter()),
        new PlainTextFormat("XML", [".xml"], new XmlParser(), new XmlBeautifier(), new XmlDataWriter()),
        new PlainTextFormat("Markdown", [".md", ".markdown"], new MarkdownParser(), new MarkdownBeautifier(), new MarkdownDataWriter()),
        new PlainTextFormat("CSV", [".csv"], new CsvParser(','), Writer: new CsvDataWriter(',')),
        new PlainTextFormat("TSV", [".tsv", ".tab"], new CsvParser('\t'), Writer: new CsvDataWriter('\t')),
    ]);

    public PlainTextFormat? FindByName(string name) =>
        _formats.FirstOrDefault(format => string.Equals(format.Name, name, StringComparison.OrdinalIgnoreCase));

    // Accepts ".json", "json" or ".JSON", so callers don't have to tidy the extension up first
    public PlainTextFormat? FindByExtension(string extension)
    {
        if (string.IsNullOrWhiteSpace(extension))
        {
            return null;
        }

        var normalised = NormaliseExtension(extension);
        return _formats.FirstOrDefault(format =>
            format.FileExtensions.Any(candidate => string.Equals(NormaliseExtension(candidate), normalised, StringComparison.OrdinalIgnoreCase)));
    }

    // For opening files: "C:\Docs\readme.md" finds Markdown. A path with no extension finds nothing
    public PlainTextFormat? FindByFilePath(string filePath) => FindByExtension(Path.GetExtension(filePath));

    private static string NormaliseExtension(string extension)
    {
        var trimmed = extension.Trim();
        return trimmed.StartsWith('.') ? trimmed : "." + trimmed;
    }

    private static void ThrowIfDuplicated(IEnumerable<string> values, string description)
    {
        var duplicate = values.GroupBy(value => value, StringComparer.OrdinalIgnoreCase).FirstOrDefault(group => group.Count() > 1);
        if (duplicate != null)
        {
            throw new ArgumentException($"More than one format uses the {description} '{duplicate.Key}'.");
        }
    }
}
