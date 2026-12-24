using Rodeo.PlainText.Core.Entities;
using Rodeo.PlainText.Core.Formats;
using Rodeo.PlainText.Core.Markdown;
using Rodeo.PlainText.Core.Xml;

namespace Rodeo.PlainText.Core.Conversion;

/// <summary>
/// Text is null if the conversion couldn't be done, and Message says why. When it worked, Message is anything the user should know about the result.
/// </summary>
public sealed record ConversionResult(string? Text, string? Message);

/// <summary>
/// Converts text from one format to another: reads it with the old format's parser, then writes it with the new format's writer.
/// </summary>
public static class FormatConverter
{
    public static ConversionResult Convert(string text, PlainTextFormat from, PlainTextFormat to)
    {
        if (to.Writer is null)
        {
            return new ConversionResult(null, $"Converting to {to.Name} isn't supported.");
        }

        try
        {
            var data = Read(text, from);
            var converted = to.Writer.Write(data, LineEndings.Detect(text));
            return new ConversionResult(converted, data.Notes.Count > 0 ? string.Join(" ", data.Notes) : null);
        }
        catch (ConversionException ex)
        {
            return new ConversionResult(null, ex.Message);
        }
    }

    private static ConversionData Read(string text, PlainTextFormat format)
    {
        var result = format.Parser.Parse(text);
        if (result.Message is not null)
        {
            throw new ConversionException(result.Message);
        }

        return result switch
        {
            TreeResult { Node: { NodeType: DataNodeType.Element } root } => new ConversionData(XmlTreeReader.Read(root)),
            TreeResult { Node: { } root } => new ConversionData(root),
            TableResult { Table: { } table } => new ConversionData(table),
            MarkdownResult { Html: not null } => ReadMarkdown(text),
            _ => throw new ConversionException("There's nothing to convert.")
        };
    }

    // Only tables hold data that the other formats have a place for. If there are several, the first one is converted
    private static ConversionData ReadMarkdown(string text)
    {
        var tables = MarkdownTableReader.ReadAll(text);
        if (tables.Count == 0)
        {
            throw new ConversionException("There's no table in this Markdown to convert.");
        }

        var data = new ConversionData(MarkdownCell.ReadTable(tables[0]));
        if (tables.Count > 1)
        {
            data.AddNote($"Only the first of the {tables.Count} tables was converted.");
        }
        else if (!string.IsNullOrWhiteSpace(text[..tables[0].Start]) || !string.IsNullOrWhiteSpace(text[tables[0].End..]))
        {
            data.AddNote("Only the table was converted, not the text around it.");
        }
        return data;
    }
}
