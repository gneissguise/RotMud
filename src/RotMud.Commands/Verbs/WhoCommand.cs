using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.Verbs;

/// <summary>
/// The <c>do_who</c> port from <c>act_info.c:2291</c>, the player list.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// Arguments are the two level bounds in order, then any mix of <c>immortals</c>, a
/// class name, or a race name, matching the source parser. A word that is none of
/// those is refused with the source's message. The list has a mortal section and,
/// when any immortal matches, an immortal section above it.
/// </para>
/// <para>
/// Each line is <c>[level race class] quest flags name title</c>. The level badge shortens
/// to three letters near the top of the table, the class code is red for the first
/// tier and blue for the second, and <c>(Wizi)</c>, <c>(Incog)</c>, <c>[AFK]</c>, and
/// <c>(TWIT)</c> flags appear exactly where the source puts them. A character with a
/// <c>who_descr</c> set replaces its race and class columns with that string, which is the
/// source's own swap rather than an addition.
/// </para>
/// <para>
/// The clan bracket sits between the quest marker and the flags, and is written only for a
/// character who has a clan, because row zero of the clan table holds seven blanks. The listing
/// is written whole rather than paged, which is the port's standing choice for its long reports:
/// the browser terminal carries scrollback, and <c>help</c> and the OLC record dumps are the two
/// callers of <see cref="ICommandSink.Page"/>.
/// </para>
/// </remarks>
public static class WhoCommand
{
    /// <summary>Three-letter badge used for the top immortal levels.</summary>
    private static readonly (int Level, string Badge)[] LevelBadges =
    [
        (Levels.MaxLevel, "{GIMP{x"),
        (Levels.MaxLevel - 1, "{GCRE{x"),
        (Levels.MaxLevel - 2, "{GSUP{x"),
        (Levels.MaxLevel - 3, "{GDEI{x"),
        (Levels.MaxLevel - 4, "{GGOD{x"),
        (Levels.MaxLevel - 5, "{GIMM{x"),
        (Levels.MaxLevel - 6, "{GDEM{x"),
        (Levels.MaxLevel - 7, "{CKNI{x"),
        (Levels.MaxLevel - 8, "{CSQU{x"),
        (Levels.MaxLevel - 9, "{BHRO{x"),
    ];

    /// <summary>Runs <c>who</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Filters, as typed.</param>
    public static void Execute(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character viewer = context.Character;

        if (!TryParseFilters(argument, out WhoFilter filter))
        {
            SendToCharacter.WriteLine(context, filter.Error ?? "That's not a valid race, class, or clan.");
            return;
        }

        List<string> immortals = [];
        List<string> mortals = [];
        int matches = 0;
        int visible = 0;

        foreach (Character candidate in context.World.Characters)
        {
            // The source walks the descriptor list, so a mobile is never listed and never
            // counted.
            if (candidate.IsNpc)
            {
                continue;
            }

            if (!ReferenceEquals(candidate, viewer) && !Visibility.CanSee(viewer, candidate, context.World))
            {
                continue;
            }

            visible++;

            bool immortal = candidate.Level > Levels.Hero;

            if (!Matches(candidate, filter))
            {
                continue;
            }

            matches++;

            string line = Format(viewer, candidate);

            if (immortal)
            {
                immortals.Add(line);
            }
            else
            {
                mortals.Add(line);
            }
        }

        if (immortals.Count > 0)
        {
            SendToCharacter.WriteLine(context, "{xVisible {GImmortals{x:");
            WriteLines(context, immortals);
            SendToCharacter.WriteLine(context, "");
        }

        SendToCharacter.WriteLine(context, "{xVisible {GMortals{x:");
        WriteLines(context, mortals);
        SendToCharacter.WriteLine(context, "");

        int total = immortals.Count + mortals.Count;

        // do_who carries the same host-clock housekeeping as do_count, so a staff member who
        // never types count still rolls the day over by reading the list.
        InformationCommands.RollOverAtNoon(context);

        if (visible > context.World.PeakPlayers)
        {
            context.World.PeakPlayers = visible;
        }

        if (context.World.GlobalQuest)
        {
            SendToCharacter.WriteLine(context, "{GThe global quest flag is on.{x");
        }

        if (matches != visible || filter.IsRestricted)
        {
            SendToCharacter.WriteLine(
                context,
                "{BMatches found: {W" + VerbText.Number(matches) + "{x");
            return;
        }

        SendToCharacter.WriteLine(
            context,
            "{BPlayers found: {W" + VerbText.Number(total)
            + "   {BMost on today: {W" + VerbText.Number(context.World.PeakPlayers) + "{x");
    }

    private static void WriteLines(in CommandContext context, List<string> lines)
    {
        foreach (string line in lines)
        {
            SendToCharacter.WriteLine(context, line);
        }
    }

    private static bool Matches(Character candidate, WhoFilter filter)
    {
        if (candidate.Level < filter.LevelLower || candidate.Level > filter.LevelUpper)
        {
            return false;
        }

        if (filter.ImmortalsOnly && candidate.Level < Levels.Immortal)
        {
            return false;
        }

        if (filter.ClassIndex >= 0 && candidate.Class != filter.ClassIndex)
        {
            return false;
        }

        if (filter.ClanOnly && !ClanTable.IsClan(candidate))
        {
            return false;
        }

        if (filter.ClanIndex >= 0 && candidate.Clan != filter.ClanIndex)
        {
            return false;
        }

        return filter.RaceIndex < 0 || candidate.Race == filter.RaceIndex;
    }

    private static string Format(Character viewer, Character candidate)
    {
        string level = LevelColumn(candidate.Level);
        string race = RaceTable.At(candidate.Race)?.WhoName ?? "     ";
        string className = ClassCode(candidate.Class);

        // The quest marker sits between the bracket and the flags, and the clan column follows
        // it, which is the order the source builds. A character in no clan adds nothing at all,
        // because the source only writes the column inside its clan branch.
        string quest = candidate.OnQuest ? "[{GQ{x] " : "";
        string clan = candidate.Clan != 0 ? InformationCommands.ClanColumn(candidate) : "";

        // The ghost tag is the only badge that depends on who is reading: a character hidden in
        // the mist shows a tag to a reader at or above their own level, and to nobody else.
        string flags =
            (candidate.GhostLevel >= Levels.Hero && viewer.Level >= candidate.Level ? "(Ghost) " : "")
            + (candidate.IncogLevel >= Levels.Hero ? "(Incog) " : "")
            + (candidate.InvisLevel >= Levels.Hero ? "(Wizi) " : "")
            + ((candidate.Comm & CommFlags.Afk) != 0 ? "[{yAFK{x] " : "")
            + (((ulong)candidate.Act & (ulong)PlayerFlags.Twit) != 0 ? "({RTWIT{x) " : "");

        string title = candidate.IsNpc ? "" : candidate.Title;

        // A player-set who description stands in for the race and class columns, which is the
        // source's [%s %s] branch rather than a suffix on the title.
        if (candidate.WhoDescription.Length > 0)
        {
            return "[" + level + " " + candidate.WhoDescription + "] "
                + quest + clan + flags + candidate.Name + title;
        }

        // [%3d %-6s %s] from the source: the level is right aligned and the race left aligned.
        return "[" + level + " " + race.PadRight(6, ' ') + " " + className + "] "
            + quest + clan + flags + candidate.Name + title;
    }

    /// <summary>
    /// The level column, the source's <c>%3d</c> field or a three letter badge in its place.
    /// </summary>
    /// <param name="level">Character level.</param>
    /// <returns>The column, right aligned to three characters when it is a number.</returns>
    private static string LevelColumn(int level)
    {
        string text = LevelBadge(level);

        return text.Length >= 3 ? text : text.PadLeft(3, ' ');
    }

    internal static string LevelBadge(int level)
    {
        foreach ((int badgeLevel, string badge) in LevelBadges)
        {
            if (level == badgeLevel)
            {
                return badge;
            }
        }

        return VerbText.Number(level);
    }

    internal static string ClassCode(int classIndex)
    {
        ReadOnlySpan<char> name = ClassTable.ShortNameOf(classIndex);

        if (name.IsEmpty)
        {
            return "???";
        }

        // First-tier classes are red, second-tier blue, as in the source.
        string colour = classIndex < ClassTable.Count / 2 ? "{R" : "{B";
        string body = classIndex < ClassTable.Count / 2 ? "{r" : "{b";

        return colour + name[..1].ToString() + body + name[1..].ToString() + "{x";
    }

    private static bool TryParseFilters(ReadOnlySpan<char> argument, out WhoFilter filter)
    {
        filter = new WhoFilter();
        int numbers = 0;
        ReadOnlySpan<char> remaining = argument;

        while (true)
        {
            ReadOnlySpan<char> word = ArgumentReader.Word(remaining, out remaining);

            if (word.IsEmpty)
            {
                return true;
            }

            if (IsNumber(word))
            {
                numbers++;

                if (numbers > 2)
                {
                    filter = filter with { Error = "Only two level numbers allowed." };
                    return false;
                }

                int value = ParseNumber(word);

                filter = numbers == 1
                    ? filter with { LevelLower = value }
                    : filter with { LevelUpper = value };

                continue;
            }

            if (word.StartsWith("immortals", StringComparison.OrdinalIgnoreCase))
            {
                filter = filter with { ImmortalsOnly = true };
                continue;
            }

            int classIndex = LookupClass(word);

            if (classIndex >= 0)
            {
                filter = filter with { ClassIndex = classIndex, IsRestricted = true };
                continue;
            }

            PlayerRace? race = RaceTable.Lookup(word);

            if (race is not null)
            {
                filter = filter with { RaceIndex = race.Index, IsRestricted = true };
                continue;
            }

            // The source tests the bare word "clan" for the unfiltered clan list before it
            // tries a clan name, so `who clan` is not a prefix match on a clan called clan.
            if (word.StartsWith("clan", StringComparison.OrdinalIgnoreCase))
            {
                filter = filter with { ClanOnly = true };
                continue;
            }

            int clan = ClanTable.Lookup(word);

            if (clan != 0)
            {
                filter = filter with { ClanIndex = clan, IsRestricted = true };
                continue;
            }

            filter = filter with { Error = "That's not a valid race, class, or clan." };
            return false;
        }
    }

    private static int LookupClass(ReadOnlySpan<char> word)
    {
        int prefixMatch = -1;
        int prefixMatches = 0;

        for (int index = 0; index < ClassTable.Count; index++)
        {
            ReadOnlySpan<char> name = ClassTable.NameOf(index);

            if (name.Equals(word, StringComparison.OrdinalIgnoreCase))
            {
                return index;
            }

            if (name.StartsWith(word, StringComparison.OrdinalIgnoreCase))
            {
                prefixMatch = index;
                prefixMatches++;
            }
        }

        return prefixMatches == 1 ? prefixMatch : -1;
    }

    private static bool IsNumber(ReadOnlySpan<char> word)
    {
        if (word.IsEmpty)
        {
            return false;
        }

        foreach (char character in word)
        {
            if (!char.IsAsciiDigit(character))
            {
                return false;
            }
        }

        return true;
    }

    private static int ParseNumber(ReadOnlySpan<char> word)
    {
        int value = 0;

        foreach (char character in word)
        {
            value = (value * 10) + (character - '0');

            if (value > Levels.MaxLevel)
            {
                return Levels.MaxLevel;
            }
        }

        return value;
    }

    private readonly record struct WhoFilter
    {
        /// <summary>Creates the default filter: every level, every class and race.</summary>
        public WhoFilter()
        {
        }

        public int LevelLower { get; init; }
        public int LevelUpper { get; init; } = Levels.MaxLevel;
        public bool ImmortalsOnly { get; init; }
        public int ClassIndex { get; init; } = -1;
        public int RaceIndex { get; init; } = -1;
        public bool ClanOnly { get; init; }
        public int ClanIndex { get; init; } = -1;
        public bool IsRestricted { get; init; }
        public string? Error { get; init; }
    }
}
