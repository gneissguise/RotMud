using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.IO.Lexing;
using Context = RotMud.IO.Area.AreaLoader.LoadContext;

namespace RotMud.IO.Area.Readers;

/// <summary>The areadata section reader.</summary>
internal sealed class AreaDataReader : ISectionReader
{
    /// <inheritdoc />
    public void Read(ReadOnlySpan<char> section, ref AreaSpanLexer lexer, Context context)
    {
        if (section.Equals("AREADATA", StringComparison.OrdinalIgnoreCase))
        {
            ParseAreaData(ref lexer, context);
            return;
        }

        ParseLegacyArea(ref lexer, context);
    }

    private void ParseAreaData(ref AreaSpanLexer lexer, Context context)
    {
        context.RequireNoHeader(ref lexer);
        context._flavor = AreaFlavor.Rot14;

        string name = "New Area";
        string builders = "";
        string credits = "";
        int security = 9;
        int minVnum = 0;
        int maxVnum = 0;

        while (true)
        {
            ReadOnlySpan<char> key = lexer.ReadWordSpan();
            if (key.Equals("End", StringComparison.OrdinalIgnoreCase))
            {
                break;
            }

            if (key.Equals("Name", StringComparison.OrdinalIgnoreCase))
            {
                name = Context.ReadString(ref lexer);
            }
            else if (key.Equals("Builders", StringComparison.OrdinalIgnoreCase))
            {
                builders = Context.ReadString(ref lexer);
            }
            else if (key.Equals("Credits", StringComparison.OrdinalIgnoreCase))
            {
                credits = Context.ReadString(ref lexer);
            }
            else if (key.Equals("Security", StringComparison.OrdinalIgnoreCase))
            {
                security = lexer.ReadNumber();
            }
            else if (key.Equals("VNUMs", StringComparison.OrdinalIgnoreCase))
            {
                minVnum = lexer.ReadNumber();
                maxVnum = lexer.ReadNumber();
            }
            else
            {
                throw context.Error(ref lexer, $"Unknown #AREADATA key '{key.ToString()}'.");
            }
        }

        context._header = new AreaHeader
        {
            FileName = context._sourceName,
            Name = name,
            Builders = builders,
            Credits = credits,
            Security = security,
            MinVnum = minVnum,
            MaxVnum = maxVnum,
        };
    }


    private void ParseLegacyArea(ref AreaSpanLexer lexer, Context context)
    {
        context.RequireNoHeader(ref lexer);

        ReadOnlySpan<char> formatString = lexer.ReadTildeString();
        context._flavor = Rom24Normalizer.DetectFlavor(formatString);
        string fileName = Context.ReadString(ref lexer);
        string name = Context.ReadString(ref lexer);
        string credits = Context.ReadString(ref lexer);
        int minVnum = lexer.ReadNumber();
        int maxVnum = lexer.ReadNumber();

        context._header = new AreaHeader
        {
            FileName = fileName,
            Name = name,
            Builders = "None",
            Credits = credits,
            Security = 9,
            MinVnum = minVnum,
            MaxVnum = maxVnum,
        };
    }
}
