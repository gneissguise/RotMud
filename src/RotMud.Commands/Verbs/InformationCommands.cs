// Ported from RoT 1.4 (rot14-src/src/act_info.c, rot14-src/src/db.c,
// rot14-src/src/interp.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Commands.World;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.Verbs;

/// <summary>
/// The listings a player can ask for: the four help wrappers from
/// <c>act_info.c</c>, the area credits from <c>db.c</c>, the two command table
/// dumps from <c>interp.c</c>, and <c>whois</c> and <c>count</c> from
/// <c>act_info.c</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// <c>motd</c>, <c>imotd</c>, <c>rules</c>, and <c>story</c> are one line each
/// in the source because ROM replaced its own file readers with help entries,
/// and the port keeps them as aliases rather than as four copies of a file
/// reader. The content lives in the area files, which is where a builder can
/// edit it.
/// </para>
/// <para>
/// <c>commands</c> and <c>wizhelp</c> are the same walk over the ordered command
/// table with different gates: <c>commands</c> shows the mortal rows a character
/// may use, <c>wizhelp</c> the immortal and second-tier rows. Both read the
/// <c>show</c> column, which is why that column is part of
/// <see cref="CommandDef"/>.
/// </para>
/// </remarks>
public static class InformationCommands
{
    /// <summary>Columns of the two command dumps, six names to a row.</summary>
    public const int CommandColumns = 6;

    /// <summary>Column width of a command name in the two dumps.</summary>
    public const int CommandWidth = 12;

    /// <summary>Column width of one area credit column.</summary>
    public const int AreaColumnWidth = 39;

    /// <summary>Refusal for <c>areas</c> when it is given an argument.</summary>
    public const string AreasNoArgumentLine = "No argument is used with this command.";

    /// <summary>Refusal for <c>whois</c> when it is given no name.</summary>
    public const string WhoIsNoNameLine = "You must provide a name.";

    /// <summary>Reply for <c>whois</c> when nobody in play matches.</summary>
    public const string WhoIsNotFoundLine = "No one of that name is playing.";

    /// <summary>Runs <c>motd</c>, which the source defines as <c>help motd</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored.</param>
    public static void Motd(in CommandContext context, ReadOnlySpan<char> argument)
    {
        _ = argument;

        HelpCommand.Execute(context, "motd");
    }

    /// <summary>Runs <c>imotd</c>, which the source defines as <c>help imotd</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored.</param>
    public static void ImmortalMotd(in CommandContext context, ReadOnlySpan<char> argument)
    {
        _ = argument;

        HelpCommand.Execute(context, "imotd");
    }

    /// <summary>Runs <c>rules</c>, which the source defines as <c>help rules</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored.</param>
    public static void Rules(in CommandContext context, ReadOnlySpan<char> argument)
    {
        _ = argument;

        HelpCommand.Execute(context, "rules");
    }

    /// <summary>Runs <c>story</c>, which the source defines as <c>help story</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored.</param>
    public static void Story(in CommandContext context, ReadOnlySpan<char> argument)
    {
        _ = argument;

        HelpCommand.Execute(context, "story");
    }

    /// <summary>Runs <c>areas</c>: the credits of every loaded area in two columns.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Must be empty.</param>
    /// <remarks>
    /// The source halves the list and prints index <c>i</c> beside index
    /// <c>i + half</c>, so the reading order runs down each column rather than
    /// across. It also rewrites every brace in the formatted line to a bracket,
    /// which is how a credit string that carries colour tokens ends up printed
    /// literally; the port does the same rewrite on the assembled line.
    /// </remarks>
    public static void Areas(in CommandContext context, ReadOnlySpan<char> argument)
    {
        if (!argument.IsEmpty)
        {
            SendToCharacter.WriteLine(context, AreasNoArgumentLine);
            return;
        }

        IReadOnlyList<Area> areas = context.World.Areas;
        int half = areas.Count / 2;

        for (int index = 0; index < half; index++)
        {
            string left = areas[index].Header.Credits;
            string right = index + half < areas.Count ? areas[index + half].Header.Credits : "";

            SendToCharacter.WriteLine(context, BracesToBrackets(FormatTwoColumns(left, right)));
        }
    }

    /// <summary>Runs <c>commands</c>: the mortal rows this character may use.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored.</param>
    public static void Commands(in CommandContext context, ReadOnlySpan<char> argument)
    {
        _ = argument;

        Character actor = context.Character;
        int trust = TrustResolver.Resolve(actor);
        int col = 0;

        foreach (CommandDef entry in CommandTable.Entries)
        {
            if (entry.Level >= Levels.Hero || entry.Level > trust || !entry.Show)
            {
                continue;
            }

            if (entry.Tier != 1 && actor.Class < Levels.TierClassMinimum && actor.Level < Levels.Hero)
            {
                continue;
            }

            SendToCharacter.Write(context, VerbText.Pad(entry.Name, CommandWidth));

            if (++col % CommandColumns == 0)
            {
                SendToCharacter.WriteLine(context, "");
            }
        }

        if (col % CommandColumns != 0)
        {
            SendToCharacter.WriteLine(context, "");
        }
    }

    /// <summary>Runs <c>wizhelp</c>: the immortal and second-tier rows.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored.</param>
    /// <remarks>
    /// The row is silent for a character who is neither a classed second-tier
    /// member nor a hero, which is the source's early return rather than a
    /// refusal line.
    /// </remarks>
    public static void WizardHelp(in CommandContext context, ReadOnlySpan<char> argument)
    {
        _ = argument;

        Character actor = context.Character;
        int trust = TrustResolver.Resolve(actor);

        if (actor.Class < Levels.TierClassMinimum && trust < Levels.Hero)
        {
            return;
        }

        int col = 0;

        foreach (CommandDef entry in CommandTable.Entries)
        {
            if (!entry.Show || entry.Level > trust)
            {
                continue;
            }

            bool immortal = entry.Level >= Levels.Hero;
            bool secondTier = entry.Tier == 2;

            if (!immortal && !secondTier)
            {
                continue;
            }

            SendToCharacter.Write(context, VerbText.Pad(entry.Name, CommandWidth));

            if (++col % CommandColumns == 0)
            {
                SendToCharacter.WriteLine(context, "");
            }
        }

        if (col % CommandColumns != 0)
        {
            SendToCharacter.WriteLine(context, "");
        }
    }

    /// <summary>Runs <c>whois</c>: one line about each character whose name matches.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Name, or a prefix of one.</param>
    /// <remarks>
    /// The line is the source's own, which differs from <c>who</c>'s: a sex
    /// column inside the brackets, no quest column, and the clan column after
    /// the visibility flags rather than before them. The ghost column is the one
    /// field the port cannot print, because nothing grants a ghost level yet.
    /// </remarks>
    public static void WhoIs(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;
        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out _);

        if (name.IsEmpty)
        {
            SendToCharacter.WriteLine(context, WhoIsNoNameLine);
            return;
        }

        bool found = false;

        foreach (Character candidate in context.World.Characters)
        {
            if (candidate.IsNpc
                || candidate.InRoom is null
                || !candidate.Name.AsSpan().StartsWith(name, StringComparison.OrdinalIgnoreCase)
                || !Visibility.CanSee(actor, candidate, context.World))
            {
                continue;
            }

            found = true;
            SendToCharacter.WriteLine(context, WhoIsLine(actor, candidate));
        }

        if (!found)
        {
            SendToCharacter.WriteLine(context, WhoIsNotFoundLine);
        }
    }

    /// <summary>Runs <c>count</c>: how many characters are on, and the day's peak.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored.</param>
    /// <remarks>
    /// The report is a side effect. <c>do_count</c> is also the only thing in ROT 1.4 that watches
    /// the host clock cross noon, and on that one crossing it rolls the peak over, expires the
    /// stale notes, and reshuffles the clan gates. It reads the host clock rather than the game's
    /// own hour, which is why the port reads <see cref="MudWorld.Clock"/> here.
    /// </remarks>
    public static void Count(in CommandContext context, ReadOnlySpan<char> argument)
    {
        _ = argument;

        Character actor = context.Character;

        RollOverAtNoon(context);

        int count = 0;

        foreach (Character candidate in context.World.Characters)
        {
            if (candidate.IsNpc
                || candidate.InRoom is null
                || !Visibility.CanSee(actor, candidate, context.World))
            {
                continue;
            }

            count++;
        }

        if (count > context.World.PeakPlayers)
        {
            context.World.PeakPlayers = count;
        }

        string line = context.World.PeakPlayers == count
            ? "{BThere are {W" + VerbText.Number(count)
                + " {Bcharacters on, the most so far today.{x"
            : "{BThere are {W" + VerbText.Number(count)
                + " {Bcharacters on, the most on today was {W"
                + VerbText.Number(context.World.PeakPlayers) + "{x.";

        SendToCharacter.WriteLine(context, line);
    }

    /// <summary>
    /// The morning half of <c>do_count</c>: the one moment the host clock crosses back past
    /// noon runs the day's housekeeping.
    /// </summary>
    /// <param name="context">Command context.</param>
    /// <remarks>
    /// Afternoon only sets the flag, so the housekeeping runs once per day rather than on every
    /// <c>count</c> an afternoon produces. A server that starts in the afternoon never sees the
    /// rollover for that first day, which is the source's behaviour too. <c>do_who</c> carries the
    /// same code, which is why this is shared rather than private.
    /// </remarks>
    internal static void RollOverAtNoon(in CommandContext context)
    {
        MudWorld world = context.World;

        if (world.Clock.GetLocalNow().Hour >= 12)
        {
            world.IsPm = true;
            return;
        }

        if (!world.IsPm)
        {
            return;
        }

        world.IsPm = false;
        world.PeakPlayers = 0;

        if (NoteCommands.Expire(world, world.Clock.GetUtcNow().ToUnixTimeSeconds()) > 0)
        {
            context.Sink.SaveBoards(world.Boards);
        }

        Entrances.Randomize(world, Entrances.ClansCode, context.Generator);
    }

    /// <summary>
    /// Builds one <c>whois</c> line, the source's
    /// <c>[%3d %-6s %s %s] %s%s%s%s%s%s%s%s</c> format.
    /// </summary>
    /// <param name="viewer">Character reading the line.</param>
    /// <param name="candidate">Character being described.</param>
    /// <returns>The formatted line.</returns>
    internal static string WhoIsLine(Character viewer, Character candidate)
    {
        _ = viewer;

        string badge = WhoCommand.LevelBadge(candidate.Level);
        string race = RaceTable.At(candidate.Race)?.WhoName ?? "     ";

        return "[" + VerbText.Pad(badge, 3)
            + " " + race.PadRight(6, ' ')
            + " " + WhoCommand.ClassCode(candidate.Class)
            + " " + SexMark(candidate.Sex) + "] "
            + (candidate.IncogLevel >= Levels.Hero ? "(Incog) " : "")
            + (candidate.InvisLevel >= Levels.Hero ? "(Wizi) " : "")
            + ClanColumn(candidate)
            + ((candidate.Comm & CommFlags.Afk) != 0 ? "[{yAFK{x] " : "")
            + (((ulong)candidate.Act & (ulong)PlayerFlags.Twit) != 0 ? "({RTWIT{x) " : "")
            + candidate.Name
            + (candidate.IsNpc ? "" : candidate.Title);
    }

    /// <summary>
    /// The <c>clandat</c> column: a bare clan name for an unaffiliated
    /// character, and a bracketed, coloured one for a member.
    /// </summary>
    /// <remarks>
    /// <c>who</c> and <c>whois</c> share it because the source builds the column once, and the
    /// colour says the same thing in both places: red for an independent clan, bright and dim
    /// blue for a player-killing one, and bright and dim magenta for a peaceful one, with the
    /// brighter shade marking the clan leader.
    /// </remarks>
    /// <param name="candidate">Character being described.</param>
    /// <returns>The column, which is empty for a character in no clan.</returns>
    internal static string ClanColumn(Character candidate)
    {
        ClanData clan = ClanTable.At(candidate.Clan);

        if (!ClanTable.IsClan(candidate))
        {
            return clan.WhoName;
        }

        string colour;

        if (clan.Independent)
        {
            colour = "{R";
        }
        else if (candidate.Clead != 0 && ClanTable.IsPlayerKill(candidate))
        {
            colour = "{B";
        }
        else if (candidate.Clead != 0)
        {
            colour = "{M";
        }
        else if (ClanTable.IsPlayerKill(candidate))
        {
            colour = "{b";
        }
        else
        {
            colour = "{m";
        }

        return "[" + colour + clan.WhoName + "{x] ";
    }

    /// <summary>The three letter sex column: neutral, male, female.</summary>
    /// <param name="sex">Sex index.</param>
    /// <returns>The coloured mark.</returns>
    private static string SexMark(int sex) => sex switch
    {
        0 => "{6N{x",
        1 => "{4M{x",
        _ => "{mF{x",
    };

    private static string FormatTwoColumns(string left, string right) =>
        left.PadRight(AreaColumnWidth, ' ') + right.PadRight(AreaColumnWidth, ' ');

    /// <summary>
    /// Rewrites every brace in a line to a bracket, which is what
    /// <c>do_areas</c> does to the formatted row before it is paged.
    /// </summary>
    /// <param name="line">Formatted line.</param>
    /// <returns>The line with no brace left in it.</returns>
    private static string BracesToBrackets(string line)
    {
        if (!line.Contains('{', StringComparison.Ordinal)
            && !line.Contains('}', StringComparison.Ordinal))
        {
            return line;
        }

        char[] buffer = line.ToCharArray();

        for (int index = 0; index < buffer.Length; index++)
        {
            buffer[index] = buffer[index] switch
            {
                '{' => '[',
                '}' => ']',
                char other => other,
            };
        }

        return new string(buffer);
    }
}
