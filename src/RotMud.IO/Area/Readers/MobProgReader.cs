using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.IO.Lexing;
using Context = RotMud.IO.Area.AreaLoader.LoadContext;

namespace RotMud.IO.Area.Readers;

/// <summary>The mobprog section reader.</summary>
internal sealed class MobProgReader : ISectionReader
{
    /// <inheritdoc />
    public void Read(ReadOnlySpan<char> section, ref AreaSpanLexer lexer, Context context)
    {
        ParseMobProgs(ref lexer, context);
    }

    private void ParseMobProgs(ref AreaSpanLexer lexer, Context context)
    {
        context.RequireHeader(ref lexer);

        while (true)
        {
            context.ExpectHash(ref lexer);
            int vnum = lexer.ReadNumber();
            if (vnum == 0)
            {
                break;
            }

            if (context._mobProgsByVnum.ContainsKey(vnum))
            {
                throw context.Error(ref lexer, $"Duplicate MobProg vnum {vnum}.");
            }

            var prog = new MobProgData { Vnum = vnum, Source = Context.ReadString(ref lexer) };
            context._mobProgs.Add(prog);
            context._mobProgsByVnum.Add(vnum, prog);
        }
    }


    internal static void ResolveMobProgs(Context context)
    {
        foreach (MobileData mob in context._mobiles)
        {
            for (int i = 0; i < mob.MobProgs.Count; i++)
            {
                MobProgBinding binding = mob.MobProgs[i];
                if (context._mobProgsByVnum.TryGetValue(binding.Vnum, out MobProgData? code))
                {
                    mob.MobProgs[i] = binding with { Code = code };
                }
            }
        }
    }
}
