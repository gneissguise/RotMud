using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.IO.Lexing;
using Context = RotMud.IO.Area.AreaLoader.LoadContext;

namespace RotMud.IO.Area.Readers;

/// <summary>The help section reader.</summary>
internal sealed class HelpReader : ISectionReader
{
    /// <inheritdoc />
    public void Read(ReadOnlySpan<char> section, ref AreaSpanLexer lexer, Context context)
    {
        LoadHelps(ref lexer, context);
    }

    private void LoadHelps(ref AreaSpanLexer lexer, Context context)
    {
        while (true)
        {
            int level = lexer.ReadNumber();
            string keywords = lexer.ReadTildeString().ToString();

            if (keywords.Length > 0 && keywords[0] == '$')
            {
                break;
            }

            string text = lexer.ReadTildeString().ToString();
            context._helps.Add(new HelpData { Level = level, Keywords = keywords, Text = text });
        }
    }
}
