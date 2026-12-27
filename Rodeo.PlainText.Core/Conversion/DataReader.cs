using Rodeo.PlainText.Core.Entities;
using Rodeo.PlainText.Core.Formats;
using Rodeo.PlainText.Core.Markdown;
using Rodeo.PlainText.Core.Xml;

namespace Rodeo.PlainText.Core.Conversion;

/// <summary>
/// Reads the data out of text in any format, for converting it or comparing it.
/// </summary>
public static class DataReader
{
    /// <summary>
    /// Throws a ConversionException, with a message for the user, if the text has an error or there's no data in it.
    /// </summary>
    public static ConversionData Read(string text, PlainTextFormat format)
    {
        var result = format.Parser.Parse(text);
        if (result.Message is not null)
        {
            throw new ConversionException(result.Message);
        }

        return result switch
        {
            TreeResult { Node: { NodeType: DataNodeType.Element } root } => new ConversionData(XmlTreeReader.Read(root)) { IsXml = true },
            TreeResult { Node: { } root } => new ConversionData(root),
            TableResult { Table: { } table } => new ConversionData(table),
            MarkdownResult { Html: not null } => ReadMarkdown(text),
            _ => throw new ConversionException("There's no data here.")
        };
    }

    // Only tables hold data that the other formats have a place for. If there are several, the first one is used
    private static ConversionData ReadMarkdown(string text)
    {
        var tables = MarkdownTableReader.ReadAll(text);
        if (tables.Count == 0)
        {
            throw new ConversionException("There's no table in this Markdown.");
        }

        var data = new ConversionData(MarkdownCell.ReadTable(tables[0]));
        if (tables.Count > 1)
        {
            data.AddNote($"Only the first of the {tables.Count} tables was used.");
        }
        else if (!string.IsNullOrWhiteSpace(text[..tables[0].Start]) || !string.IsNullOrWhiteSpace(text[tables[0].End..]))
        {
            data.AddNote("Only the table was used, not the text around it.");
        }
        return data;
    }
}
