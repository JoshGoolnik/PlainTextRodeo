using Rodeo.PlainText.Core.Entities;

namespace Rodeo.PlainText.Core.Interfaces
{
    public interface IPlainTextDataParser
    {
        ParseResult Parse(string input);
    }
}
