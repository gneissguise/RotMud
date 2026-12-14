using RotMud.Core.Domain;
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

    private static void ParseAreaData(ref AreaSpanLexer lexer, Context context)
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
                throw context.Error(ref lexer, $"Unknown #AREADATA key '{key}'.");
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


    private static void ParseLegacyArea(ref AreaSpanLexer lexer, Context context)
    {
        context.RequireNoHeader(ref lexer);

        string first = Context.ReadString(ref lexer);
        string second = Context.ReadString(ref lexer);
        string third = Context.ReadString(ref lexer);
        AreaSpanLexer lookahead = lexer;
        char next = lookahead.ReadLetter();
        bool unmarkedRom = first.EndsWith(".are", StringComparison.OrdinalIgnoreCase)
            && (char.IsAsciiDigit(next) || next is '-' or '+');

        context._romMobileLayout = unmarkedRom;
        context._flavor = unmarkedRom ? AreaFlavor.Rom24 : Rom24Normalizer.DetectFlavor(first);
        string fileName = unmarkedRom ? first : second;
        string name = unmarkedRom ? second : third;
        string credits = unmarkedRom ? third : Context.ReadString(ref lexer);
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
