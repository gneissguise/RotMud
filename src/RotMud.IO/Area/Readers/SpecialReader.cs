using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.IO.Lexing;
using Context = RotMud.IO.Area.AreaLoader.LoadContext;

namespace RotMud.IO.Area.Readers;

/// <summary>The special section reader.</summary>
internal sealed class SpecialReader : ISectionReader
{
    /// <inheritdoc />
    public void Read(ReadOnlySpan<char> section, ref AreaSpanLexer lexer, Context context)
    {
        ParseSpecials(ref lexer, context);
    }

    private void ParseSpecials(ref AreaSpanLexer lexer, Context context)
    {
        context.RequireHeader(ref lexer);

        while (true)
        {
            char letter = lexer.ReadLetter();

            if (letter == 'S')
            {
                break;
            }

            if (letter == '*')
            {
                lexer.ReadToEol();
                continue;
            }

            if (letter != 'M')
            {
                throw context.Error(ref lexer, $"'#SPECIALS' has unknown letter '{letter}'.");
            }

            int vnum = lexer.ReadNumber();
            string procedure = Context.ReadWord(ref lexer);
            lexer.ReadToEol();
            context._specials[vnum] = procedure;
        }
    }
}
