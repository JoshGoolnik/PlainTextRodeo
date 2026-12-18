using System.Diagnostics;
using System.Xml;
using ICSharpCode.AvalonEdit.Highlighting;
using ICSharpCode.AvalonEdit.Highlighting.Xshd;

namespace Rodeo.PlainText.Wpf.Highlighting;

/// <summary>
/// Picks the syntax colouring for each format. JSON, YAML, CSV and TSV use the .xshd files in this folder (embedded in the .exe);
/// XML and Markdown use the definitions that ship with AvalonEdit.
/// </summary>
/// <remarks>
/// This lives in the WPF project rather than in the format registry, because colouring is a UI concern and Core has no UI types.
/// The link is the format's name, so a new format with no entry here simply gets plain text.
/// </remarks>
internal static class FormatHighlighting
{
    // Embedded resources get the name given by LogicalName in the .csproj, e.g. "Rodeo.Highlighting.Json.xshd"
    private const string ResourcePrefix = "Rodeo.Highlighting.";

    // Loading a definition parses its XML and compiles its regular expressions, so each one is loaded once and then reused
    private static readonly Dictionary<string, IHighlightingDefinition?> Cache = new(StringComparer.OrdinalIgnoreCase);

    public static IHighlightingDefinition? ForFormat(string? formatName)
    {
        if (string.IsNullOrEmpty(formatName))
        {
            return null;
        }

        if (!Cache.TryGetValue(formatName, out var definition))
        {
            definition = Load(formatName);
            Cache[formatName] = definition;
        }
        return definition;
    }

    private static IHighlightingDefinition? Load(string formatName) => formatName.ToUpperInvariant() switch
    {
        "JSON" => LoadEmbedded("Json.xshd"),
        "YAML" => LoadEmbedded("Yaml.xshd"),
        "CSV" => LoadEmbedded("Csv.xshd"),
        "TSV" => LoadEmbedded("Tsv.xshd"),
        // GetDefinition returns null rather than throwing if AvalonEdit doesn't have a definition by that name
        "XML" => HighlightingManager.Instance.GetDefinition("XML"),
        "MARKDOWN" => HighlightingManager.Instance.GetDefinition("MarkDown"),
        _ => null
    };

    private static IHighlightingDefinition? LoadEmbedded(string fileName)
    {
        var resourceName = ResourcePrefix + fileName;
        try
        {
            using var stream = typeof(FormatHighlighting).Assembly.GetManifestResourceStream(resourceName);
            if (stream == null)
            {
                Debug.WriteLine($"Syntax highlighting: no embedded resource called {resourceName}");
                return null;
            }

            using var reader = XmlReader.Create(stream);
            return HighlightingLoader.Load(reader, HighlightingManager.Instance);
        }
        catch (Exception ex)
        {
            // A broken definition should cost us the colours for that format, not crash the app. The details go to Visual Studio's Output window
            Debug.WriteLine($"Syntax highlighting: couldn't load {resourceName}: {ex}");
            return null;
        }
    }
}
