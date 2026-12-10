// Ported from RoT 1.4 (rot14-src/src/act_wiz.c, rot14-src/src/wizlist.c, rot14-src/src/finger.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using System.Globalization;
using System.Text;
using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Commands.World;
using RotMud.Commands.Progression;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Progression;
using RotMud.Core.Serialization;

namespace RotMud.Commands.Verbs;

/// <summary>
/// The record verbs: <c>trust</c>, <c>squire</c>, <c>knight</c>, <c>dupe</c>, <c>finger</c>,
/// <c>wizlist</c>, and <c>randclan</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// These seven rows are not a family; they are the ones left over once the toggles, the
/// editors, and the punishment ladder were taken out. What they have in common is that each
/// one records something about a player rather than changing the world.
/// </para>
/// <para>
/// Two of them are gated on the <c>PLR_KEY</c> bit rather than on trust: <c>squire</c> and
/// <c>knight</c> answer <c>This function is not currently implemented.</c> to everybody else,
/// which is the source's own wording for a switch the operators can leave off.
/// </para>
/// </remarks>
public static class StaffRecordCommands
{
    /// <summary><c>DEMI</c> from <c>merc.h</c>, the level the banner switches to bright green.</summary>
    public const int DemiLevel = Levels.MaxLevel - 6;

    /// <summary>Refusal for a bare or malformed <c>trust</c>.</summary>
    public const string TrustSyntaxLine = "Syntax: trust <char> <level>.";

    /// <summary>Refusal when the trust asked for is outside the ladder.</summary>
    public const string TrustRangeLine = "Level must be 0 (reset) or 1 to 110.";

    /// <summary>Refusal when the trust asked for outranks the speaker.</summary>
    public const string TrustCeilingLine = "Limited to your trust.";

    /// <summary>Reply when <c>get_char_world</c> finds nobody.</summary>
    public const string TheyArentHereLine = "That player is not here.";

    /// <summary>Reply when a player-only record is aimed at a mobile.</summary>
    public const string NotOnNpcsLine = "Not on NPC's.";

    /// <summary>Refusal when the target outranks the speaker.</summary>
    public const string FailedLine = "You failed.";

    /// <summary>What <c>squire</c> and <c>knight</c> answer without <c>PLR_KEY</c>.</summary>
    public const string KeyRequiredLine = "This function is not currently implemented.";

    /// <summary>Refusal for a bare <c>squire</c>.</summary>
    public const string SquireSyntaxLine = "Syntax: squire <char>.";

    /// <summary>Refusal for a bare <c>knight</c>.</summary>
    public const string KnightSyntaxLine = "Syntax: knight <char>.";

    /// <summary>The raise line the level loop prints, with the source's two trailing spaces.</summary>
    public const string RaiseLine = "You raise a level!!  ";

    /// <summary>Refusal for a bare <c>dupe</c>.</summary>
    public const string DupeWhomLine = "Dupe whom?";

    /// <summary>Reply when <c>dupe</c> names nobody in the world.</summary>
    public const string DupeArentHereLine = "They aren't here.";

    /// <summary>Reply when the target has no dupes recorded.</summary>
    public const string DupeNoneLine = "They have no dupes set.";

    /// <summary>Header the dupe listing prints before its rows.</summary>
    public const string DupeListHeaderLine = "They currently have the following dupes:";

    /// <summary>Reply after removing a dupe.</summary>
    public const string DupeRemovedLine = "Dupe removed.";

    /// <summary>Refusal when all seven slots are taken.</summary>
    public const string DupeLimitLine = "Sorry, they've reached the limit for dupes.";

    /// <summary>Header for the <c>wizlist</c> usage block and the two refusals below it.</summary>
    public const string WizListSyntaxLine = "Syntax:";

    /// <summary>The add usage line, as the top-level refusal prints it.</summary>
    public const string WizListAddSyntaxLine = "Syntax: wizlist add <level> <name>";

    /// <summary>The delete usage line, as the top-level refusal prints it.</summary>
    public const string WizListDeleteSyntaxLine = "Syntax: wizlist delete <name>";

    /// <summary>The add usage line, as the routine's own refusal indents it.</summary>
    public const string WizListAddUsageLine = "    wizlist add <level> <name>";

    /// <summary>The delete usage line, as the routine's own refusal indents it.</summary>
    public const string WizListDeleteUsageLine = "    wizlist delete <name>";

    /// <summary>Reply when the roster is empty, which is the shipped state.</summary>
    public const string WizListEmptyLine = "No immortals listed at this time.";

    /// <summary>Refusal for a bare <c>finger</c>.</summary>
    public const string FingerWhomLine = "Finger whom?";

    /// <summary>Reply when the named player is connected.</summary>
    public const string FingerOnlineLine = "$N is on right now!";

    /// <summary>Reply when the store has no record of the name.</summary>
    public const string FingerMissingLine = "No player by that name exists.";

    /// <summary>Reply when the record outranks the reader.</summary>
    public const string FingerRankLine = "The gods wouldn't like that.";

    /// <summary>Reply after <c>randclan</c> moves nothing, which is every case in the shipped table.</summary>
    public const string RandClanLine = "Clan entrances have been moved.";

    /// <summary>The banner's title, which the source centres in its frame.</summary>
    public const string WizListTitle = "The Gods of Realms of Thoth";

    private const string Break = "\n\r";

    /// <summary>Runs <c>trust</c>: park a trust level on a character.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Target name and the level to park.</param>
    /// <remarks>
    /// The value only has an effect when the target also carries <c>COMM_TRUE_TRUST</c>, which
    /// <see cref="TrustResolver"/> reads. That bit is what stops a staff member from granting
    /// themselves rank they were never given, and it is why this verb writes the field and says
    /// nothing: the write may change nothing at all.
    /// </remarks>
    public static void Trust(in CommandContext context, ReadOnlySpan<char> argument)
    {
        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);
        ReadOnlySpan<char> levelText = ArgumentReader.Word(rest, out _);

        if (name.IsEmpty || !IsNumber(levelText))
        {
            SendToCharacter.WriteLine(context, TrustSyntaxLine);
            return;
        }

        if (WorldSearch.FindCharacter(context, name) is not Character victim)
        {
            SendToCharacter.WriteLine(context, TheyArentHereLine);
            return;
        }

        int level = ParseNumber(levelText);

        if (level < 0 || level > Levels.MaxLevel)
        {
            SendToCharacter.WriteLine(context, TrustRangeLine);
            return;
        }

        if (level > TrustResolver.Resolve(context.Character))
        {
            SendToCharacter.WriteLine(context, TrustCeilingLine);
            return;
        }

        victim.Trust = level;
    }

    /// <summary>Runs <c>squire</c>: set a player to the fixed squire level.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Target name.</param>
    public static void Squire(in CommandContext context, ReadOnlySpan<char> argument) =>
        Promote(context, argument, Levels.Immortal, SquireSyntaxLine, "{BSquire's Faith{x");

    /// <summary>Runs <c>knight</c>: set a player to the fixed knight level.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Target name.</param>
    public static void Knight(in CommandContext context, ReadOnlySpan<char> argument) =>
        Promote(context, argument, Levels.Knight, KnightSyntaxLine, "{GKnight's Faith{x");

    /// <summary>Runs <c>dupe</c>: list, add, or remove an alternate account name.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Target name and, optionally, the dupe to add or remove.</param>
    /// <remarks>
    /// The source never saves after a change, so a dupe added here reaches the store only when
    /// something else saves the character. That is left alone rather than corrected.
    /// </remarks>
    public static void Dupe(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;

        if (actor.IsNpc)
        {
            return;
        }

        ReadOnlySpan<char> name = ArgumentReader.Word(SmashTilde(argument), out ReadOnlySpan<char> rest);
        ReadOnlySpan<char> dupe = ArgumentReader.Word(rest, out _);

        if (name.IsEmpty)
        {
            SendToCharacter.WriteLine(context, DupeWhomLine);
            return;
        }

        if (WorldSearch.FindCharacter(context, name) is not Character victim)
        {
            SendToCharacter.WriteLine(context, DupeArentHereLine);
            return;
        }

        if (victim.IsNpc)
        {
            SendToCharacter.WriteLine(context, NotOnNpcsLine);
            return;
        }

        if (TrustResolver.Resolve(victim) >= TrustResolver.Resolve(actor))
        {
            SendToCharacter.WriteLine(context, FailedLine);
            return;
        }

        if (dupe.IsEmpty)
        {
            ListDupes(context, victim);
            return;
        }

        bool found = false;

        for (int index = victim.Dupes.Count - 1; index >= 0; index--)
        {
            if (string.Equals(victim.Dupes[index], dupe.ToString(), StringComparison.OrdinalIgnoreCase))
            {
                victim.Dupes.RemoveAt(index);
                found = true;
                SendToCharacter.WriteLine(context, DupeRemovedLine);
            }
        }

        if (found)
        {
            return;
        }

        if (victim.Dupes.Count >= PlayerLimits.MaxDupes)
        {
            SendToCharacter.WriteLine(context, DupeLimitLine);
            return;
        }

        victim.Dupes.Add(dupe.ToString());
        SendToCharacter.WriteLine(context, victim.Name + " now has the dupe " + dupe.ToString() + " set.");
    }

    /// <summary>Runs <c>finger</c>: report when a stored player last saved.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Player name.</param>
    /// <remarks>
    /// The record read is disk work, so the answer arrives through
    /// <see cref="ICharacterArchive"/> a pulse later rather than inline. A context with no
    /// archive behind it, which is the REPL and the unit-test case, answers as if the store held
    /// nothing.
    /// </remarks>
    public static void Finger(in CommandContext context, ReadOnlySpan<char> argument)
    {
        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out _);

        if (name.IsEmpty)
        {
            SendToCharacter.WriteLine(context, FingerWhomLine);
            return;
        }

        if (WorldSearch.FindCharacter(context, name) is Character online && !online.IsNpc)
        {
            Act.Write(context, FingerOnlineLine, ActTarget.ToChar, online);
            return;
        }

        CommandContext snapshot = context;
        string capitalised = VerbText.Capitalise(name);

        if (context.Archive is not ICharacterArchive archive)
        {
            SendToCharacter.WriteLine(context, FingerMissingLine);
            return;
        }

        archive.LoadRecord(
            CharacterSaveData.NormalizeName(name.ToString()),
            record => ReportRecord(snapshot, capitalised, record));
    }

    /// <summary>Runs <c>wizlist</c>: print the immortal banner, or maintain the roster.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Optional verb, level, and name.</param>
    /// <remarks>
    /// The add and delete halves are gated on a raw level of <c>MAX_LEVEL</c> rather than on
    /// trust, so exactly one character can maintain the roster. Anybody else who types
    /// <c>wizlist add</c> gets the banner, because the argument is only read inside that gate.
    /// </remarks>
    public static void WizList(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;

        ReadOnlySpan<char> verb = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);
        ReadOnlySpan<char> levelText = ArgumentReader.Word(rest, out ReadOnlySpan<char> remaining);
        ReadOnlySpan<char> name = ArgumentReader.Word(remaining, out _);

        if (!verb.IsEmpty && actor.Level == Levels.MaxLevel)
        {
            if (Starts(verb, "add"))
            {
                if (!IsNumber(levelText) || name.IsEmpty)
                {
                    SendToCharacter.WriteLine(context, WizListAddSyntaxLine);
                    return;
                }

                Change(context, add: true, ParseNumber(levelText), name);
                return;
            }

            if (Starts(verb, "delete"))
            {
                if (levelText.IsEmpty)
                {
                    SendToCharacter.WriteLine(context, WizListDeleteSyntaxLine);
                    return;
                }

                Change(context, add: false, level: 0, levelText);
                return;
            }

            SendToCharacter.WriteLine(context, WizListSyntaxLine);
            SendToCharacter.WriteLine(context, WizListDeleteUsageLine);
            SendToCharacter.WriteLine(context, WizListAddUsageLine);
            return;
        }

        if (context.World.Wizards.Count == 0)
        {
            SendToCharacter.WriteLine(context, WizListEmptyLine);
            return;
        }

        WriteBanner(context);
    }

    /// <summary>Runs <c>randclan</c>: reshuffle the clan hall gates.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored.</param>
    /// <remarks>
    /// <c>randomize_entrances(ROOM_VNUM_CLANS)</c> walks the clan table and skips every row whose
    /// entrance is <c>ROOM_VNUM_ALTAR</c>. All fifteen rows of the shipped table are the altar, so
    /// the shuffle still moves nothing and the verb is the line it prints; a builder who gives a
    /// clan a hall of its own gets the real gate pair. The table fact is pinned by
    /// <c>StaffRecordCommandTests</c>.
    /// </remarks>
    public static void RandClan(in CommandContext context, ReadOnlySpan<char> argument)
    {
        _ = argument;

        Entrances.Randomize(context.World, Entrances.ClansCode, context.Generator);
        SendToCharacter.WriteLine(context, RandClanLine);
    }

    /// <summary>
    /// The <c>change_wizlist</c> port: add or remove one roster entry and rewrite the file.
    /// </summary>
    /// <param name="context">Command context.</param>
    /// <param name="add">Whether to add rather than remove.</param>
    /// <param name="level">Level to record when adding.</param>
    /// <param name="name">Character name as typed.</param>
    private static void Change(in CommandContext context, bool add, int level, ReadOnlySpan<char> name)
    {
        if (add && (level <= Levels.Hero || level > Levels.MaxLevel))
        {
            SendToCharacter.WriteLine(context, WizListSyntaxLine);
            SendToCharacter.WriteLine(context, WizListAddUsageLine);
            return;
        }

        string capitalised = VerbText.Capitalise(name);

        if (add)
        {
            context.World.Wizards.Add(capitalised, level);
        }
        else
        {
            context.World.Wizards.Remove(capitalised);
        }

        context.Sink.SaveWizards(context.World.Wizards);
    }

    private static void ListDupes(in CommandContext context, Character victim)
    {
        if (victim.Dupes.Count == 0)
        {
            SendToCharacter.WriteLine(context, DupeNoneLine);
            return;
        }

        SendToCharacter.WriteLine(context, DupeListHeaderLine);

        foreach (string dupe in victim.Dupes)
        {
            SendToCharacter.WriteLine(context, "    " + dupe);
        }
    }

    private static void ReportRecord(in CommandContext context, string name, PlayerRecord? record)
    {
        if (record is not PlayerRecord found)
        {
            SendToCharacter.WriteLine(context, FingerMissingLine);
            return;
        }

        if (found.Level > Levels.Hero && found.Level > context.Character.Level)
        {
            SendToCharacter.WriteLine(context, FingerRankLine);
            return;
        }

        SendToCharacter.WriteLine(context, name + " last logged off on " + CTime(found.LastSaved));
    }

    /// <summary>
    /// The shared body of <c>squire</c> and <c>knight</c>: both raise one player to one fixed
    /// level behind the <c>PLR_KEY</c> gate.
    /// </summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Target name.</param>
    /// <param name="level">Level the verb sets.</param>
    /// <param name="syntaxLine">The verb's own syntax refusal.</param>
    /// <param name="sword">Coloured name of the sword the acts name.</param>
    private static void Promote(
        in CommandContext context,
        ReadOnlySpan<char> argument,
        int level,
        string syntaxLine,
        string sword)
    {
        Character actor = context.Character;

        if ((actor.Act & (ActFlags)PlayerFlags.Key) == 0)
        {
            SendToCharacter.WriteLine(context, KeyRequiredLine);
            return;
        }

        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out _);

        if (name.IsEmpty)
        {
            SendToCharacter.WriteLine(context, syntaxLine);
            return;
        }

        if (FindInRoom(context, name) is not Character victim)
        {
            SendToCharacter.WriteLine(context, TheyArentHereLine);
            return;
        }

        if (victim.IsNpc)
        {
            SendToCharacter.WriteLine(context, NotOnNpcsLine);
            return;
        }

        if (level <= victim.Level)
        {
            return;
        }

        Act.Write(context, "You touch $Ns shoulder with a sword called " + sword + ".", ActTarget.ToChar, victim);
        Act.Write(context, "$n touches your shoulder with a sword called " + sword + ".", ActTarget.ToVictim, victim);
        Act.Write(context, "$n touches $Ns shoulder with a sword called " + sword + ".", ActTarget.ToNotVictim, victim);
        Act.Write(
            context,
            "$N glows with an unearthly light as $S mortality slips away.",
            ActTarget.ToNotVictim,
            victim);

        context.World.Wizards.Update(victim, level);

        while (victim.Level < level)
        {
            SendToCharacter.Write(context, victim, RaiseLine);
            victim.Level++;
            LevelUp.Apply(victim, context.Generator, context.World.NowSeconds);
            victim.Title = CharacterCreation.TitleFor(victim);
        }

        victim.Experience = Experience.Cost(victim) * Math.Max(1, victim.Level);
        victim.Trust = 0;

        context.Sink.SaveCharacter(victim);
    }

    /// <summary>
    /// Prints the <c>do_wizlist</c> banner for the current roster.
    /// </summary>
    /// <param name="context">Command context.</param>
    private static void WriteBanner(in CommandContext context) =>
        SendToCharacter.Write(context, WizListBanner.Build(context.World.Wizards));

    /// <summary>
    /// The <c>get_char_room</c> search, including the speaker, which
    /// <see cref="RoomSearch.FindCharacter"/> deliberately skips.
    /// </summary>
    /// <param name="context">Command context.</param>
    /// <param name="name">Keyword list.</param>
    /// <returns>The matching occupant, or null.</returns>
    private static Character? FindInRoom(in CommandContext context, ReadOnlySpan<char> name)
    {
        Character actor = context.Character;

        if (KeywordResolver.IsName(name, actor.Name))
        {
            return actor;
        }

        return RoomSearch.FindCharacter(context, actor.InRoom, name);
    }

    /// <summary>The <c>ctime</c> format <c>finger</c> prints.</summary>
    /// <param name="moment">Timestamp to print.</param>
    /// <returns>The classic twenty-four character stamp, with the day space padded.</returns>
    /// <remarks>
    /// <c>ctime</c> renders server local time. The store keeps UTC, so the port prints the stamp
    /// it stored rather than reinterpreting it in the host's zone, which keeps the reply the
    /// same on every machine.
    /// </remarks>
    private static string CTime(DateTimeOffset moment)
    {
        DateTime value = moment.UtcDateTime;

        return value.ToString("ddd MMM ", CultureInfo.InvariantCulture)
            + VerbText.PadNumber(value.Day, 2)
            + value.ToString(" HH:mm:ss yyyy", CultureInfo.InvariantCulture);
    }

    private static string SmashTilde(ReadOnlySpan<char> text) =>
        text.IndexOf('~') < 0 ? text.ToString() : text.ToString().Replace('~', '-');

    private static bool Starts(ReadOnlySpan<char> word, ReadOnlySpan<char> candidate) =>
        word.Length <= candidate.Length
        && candidate[..word.Length].Equals(word, StringComparison.OrdinalIgnoreCase);

    /// <summary>Runs <c>wedpost</c>, the switch that gates the weddings board.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Player whose posting right is toggled.</param>
    /// <remarks>
    /// One flag and two lines, and the flag is deliberately not persisted: neither
    /// <c>fwrite_char</c> nor <c>fread_char</c> mentions <c>wedpost</c>, so ROT 1.4 loses it on the
    /// next login and the port does the same. The row sits at <c>ML</c> (<c>MAX_LEVEL</c>), which is
    /// a raw level gate inside the table rather than a trust test in the handler.
    /// </remarks>
    public static void Wedpost(in CommandContext context, ReadOnlySpan<char> argument)
    {
        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out _);

        if (name.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Syntax: wedpost <char>");
            return;
        }

        if (Comm.Comm.FindWorld(context, context.Character, name) is not Character victim)
        {
            SendToCharacter.WriteLine(context, "They aren't playing.");
            return;
        }

        if (victim.Wedpost)
        {
            victim.Wedpost = false;
            SendToCharacter.WriteLine(context, "They are no longer allowed to post wedding announcements.");
            return;
        }

        victim.Wedpost = true;
        SendToCharacter.WriteLine(context, "They are now allowed to post wedding announcements.");
    }

    private static bool IsNumber(ReadOnlySpan<char> text) =>
        !text.IsEmpty && int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out _);

    private static int ParseNumber(ReadOnlySpan<char> text) =>
        int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int value) ? value : 0;
}
