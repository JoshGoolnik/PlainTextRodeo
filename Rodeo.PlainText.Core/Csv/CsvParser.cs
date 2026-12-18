using Rodeo.PlainText.Core.Entities;
using Rodeo.PlainText.Core.Interfaces;
using System.Text;

namespace Rodeo.PlainText.Core.Csv;

/// <summary>
/// Reads comma-separated (or tab-separated, or any single-character-separated) text into a table, following RFC 4180, the closest thing CSV has to a standard:
/// - fields are separated by the delimiter, and records by a line break (\r\n, \n or \r)
/// - a field that starts with " is quoted, and can then contain delimiters and line breaks; "" inside it is a literal "
/// - the first record is the header row, and every other record must have the same number of fields
/// Two deliberate relaxations, because real files do these all the time: completely empty lines are skipped,
/// and a " in the middle of an unquoted field (e.g. 5'10") is kept as an ordinary character.
/// </summary>
public class CsvParser : IPlainTextDataParser
{
    private const char Quote = '"';

    private readonly char _delimiter;

    public CsvParser(char delimiter = ',')
    {
        if (delimiter is Quote or '\r' or '\n')
        {
            throw new ArgumentException("The delimiter can't be a quote or a line break, because those already mean something in CSV.", nameof(delimiter));
        }
        _delimiter = delimiter;
    }

    public char Delimiter => _delimiter;

    public ParseResult Parse(string csv)
    {
        if (string.IsNullOrWhiteSpace(csv))
        {
            // Empty or whitespace CSV string, return an empty TableResult with no table and no message
            return new TableResult { Table = null, Message = null, LineNumber = null };
        }

        try
        {
            var records = ReadRecords(csv);
            var headers = records[0].Fields;
            var rows = new List<IReadOnlyList<string>>();

            foreach (var record in records.Skip(1))
            {
                if (record.Fields.Count != headers.Count)
                {
                    return new TableResult
                    {
                        Message = $"This row has {CountFields(record.Fields.Count)}, but the header row has {CountFields(headers.Count)}.",
                        LineNumber = record.LineNumber
                    };
                }
                rows.Add(record.Fields);
            }

            return new TableResult { Table = new TableData(headers, rows) };
        }
        catch (CsvFormatException ex)
        {
            return new TableResult { Message = ex.Message, LineNumber = ex.LineNumber };
        }
    }

    // Splits the whole text into records, keeping track of the line each record starts on so errors can point at it.
    // A record isn't always one line: a quoted field can contain line breaks, so line numbers are counted as we go
    private List<CsvRecord> ReadRecords(string text)
    {
        var records = new List<CsvRecord>();
        var position = 0;
        long line = 1;

        while (position < text.Length)
        {
            if (IsLineBreak(text[position]))
            {
                // A completely empty line: skip it rather than treating it as a record with one empty field
                position = SkipLineBreak(text, position);
                line++;
                continue;
            }

            var recordStartLine = line;
            var fields = new List<string>();

            while (true)
            {
                fields.Add(position < text.Length && text[position] == Quote
                    ? ReadQuotedField(text, ref position, ref line)
                    : ReadUnquotedField(text, ref position));

                if (position >= text.Length)
                {
                    // The end of the text also ends the last record (a final line break is optional)
                    break;
                }

                if (text[position] == _delimiter)
                {
                    // Another field follows. If the delimiter is the last thing on the line, that field is empty: "a,b," has three fields
                    position++;
                    continue;
                }

                // Otherwise we're at a line break, which ends this record
                position = SkipLineBreak(text, position);
                line++;
                break;
            }

            records.Add(new CsvRecord(fields, recordStartLine));
        }

        return records;
    }

    private string ReadUnquotedField(string text, ref int position)
    {
        var start = position;
        while (position < text.Length && text[position] != _delimiter && !IsLineBreak(text[position]))
        {
            position++;
        }
        return text[start..position];
    }

    private string ReadQuotedField(string text, ref int position, ref long line)
    {
        var openingQuoteLine = line;
        var value = new StringBuilder();
        position++; // Step past the opening quote

        while (true)
        {
            if (position >= text.Length)
            {
                throw new CsvFormatException("This quoted field is never closed: there's no closing \" before the end of the text.", openingQuoteLine);
            }

            var character = text[position];

            if (character == Quote)
            {
                if (position + 1 < text.Length && text[position + 1] == Quote)
                {
                    // "" inside a quoted field is one literal "
                    value.Append(Quote);
                    position += 2;
                    continue;
                }

                // A single " is the closing quote. It must be followed by a delimiter, a line break or the end of the text
                position++;
                if (position < text.Length && text[position] != _delimiter && !IsLineBreak(text[position]))
                {
                    throw new CsvFormatException(
                        $"Unexpected '{text[position]}' after a closing quote. To put a \" inside a quoted field, write it twice (\"\").", line);
                }
                return value.ToString();
            }

            if (IsLineBreak(character))
            {
                // Line breaks inside quotes are part of the value. Keep them exactly as written, but count the line
                var next = SkipLineBreak(text, position);
                value.Append(text, position, next - position);
                position = next;
                line++;
                continue;
            }

            value.Append(character);
            position++;
        }
    }

    private static bool IsLineBreak(char character) => character is '\r' or '\n';

    // Moves past one line break, treating \r\n as a single break rather than two
    private static int SkipLineBreak(string text, int position) =>
        text[position] == '\r' && position + 1 < text.Length && text[position + 1] == '\n' ? position + 2 : position + 1;

    private static string CountFields(int count) => count == 1 ? "1 field" : $"{count} fields";

    private sealed record CsvRecord(List<string> Fields, long LineNumber);

    // Used only inside this class, to jump straight out of the nested reading loops when the text is malformed
    private sealed class CsvFormatException(string message, long lineNumber) : Exception(message)
    {
        public long LineNumber { get; } = lineNumber;
    }
}
