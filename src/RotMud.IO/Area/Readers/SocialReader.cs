using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.IO.Lexing;
using Context = RotMud.IO.Area.AreaLoader.LoadContext;

namespace RotMud.IO.Area.Readers;

/// <summary>The social section reader.</summary>
internal sealed class SocialReader : ISectionReader
{
    /// <inheritdoc />
    public void Read(ReadOnlySpan<char> section, ref AreaSpanLexer lexer, Context context)
    {
        LoadSocials(ref lexer, context);
    }

    private void LoadSocials(ref AreaSpanLexer lexer, Context context)
    {
        while (true)
        {
            ReadOnlySpan<char> name = lexer.ReadWordSpan();

            if (name.SequenceEqual("#0"))
            {
                break;
            }

            // Anything after the name on its line is discarded, matching the
            // fread_to_eol in load_socials.
            lexer.ReadToEol();

            string[] messages = new string[Context.SocialFieldCount];
            bool truncated = false;

            for (int field = 0; field < Context.SocialFieldCount; field++)
            {
                messages[field] = "";

                if (truncated)
                {
                    continue;
                }

                ReadOnlySpan<char> line = lexer.ReadLineSpan().TrimEnd();

                if (line.SequenceEqual("#"))
                {
                    truncated = true;
                    continue;
                }

                if (!line.IsEmpty && !line.SequenceEqual("$"))
                {
                    messages[field] = line.ToString();
                }
            }

            context._socials.Add(new SocialData
            {
                Name = name.ToString(),
                CharNoArg = messages[0],
                OthersNoArg = messages[1],
                CharFound = messages[2],
                OthersFound = messages[3],
                VictFound = messages[4],
                CharNotFound = messages[5],
                CharAuto = messages[6],
                OthersAuto = messages[7],
            });
        }
    }
}
