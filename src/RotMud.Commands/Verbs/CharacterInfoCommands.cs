// Ported from RoT 1.4 (rot14-src/src/act_info.c and rot14-src/src/skills.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using System.Text;
using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Money;
using RotMud.Core.Progression;

namespace RotMud.Commands.Verbs;

/// <summary>
/// The four verbs that describe the character rather than the room: <c>do_where</c>
/// (<c>act_info.c:2983</c>), <c>do_worth</c> (<c>act_info.c:1674</c>), <c>do_spells</c>
/// (<c>skills.c:281</c>), and <c>do_socials</c> (<c>act_info.c:760</c>).
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// `where` is the only one of the four that looks outside the room. With no argument it lists the
/// players in the same area who are visible, reachable, and not hiding in a private room; with a
/// name it walks the world until it finds that one character. The source drives both loops off
/// <c>descriptor_list</c> and <c>char_list</c>; the port reads
/// <see cref="MudWorld.Characters"/>, which holds the same set for a single-process server.
/// </para>
/// <para>
/// `worth` reports the purse, and for a player also the experience and what the next level costs.
/// `spells` is the learned spell list by level, two to a line, with the mana each one costs and
/// `n/a` for a spell learned ahead of the character's level. `socials` is the six-column index of
/// every social the area files loaded.
/// </para>
/// <para>
/// Both loops of `where` skip a character whose <see cref="Character.GhostLevel"/> is above the
/// reader's trust, which is the <c>ghost_level</c> clause, and `scan` applies the same gate.
/// </para>
/// </remarks>
public static class CharacterInfoCommands
{
    /// <summary>Column width of a name in a `where` line, the source's <c>%-28s</c>.</summary>
    private const int WhereNameColumn = 28;

    /// <summary>Column width of a spell name, the source's <c>%-18s</c>.</summary>
    private const int SpellNameColumn = 18;

    /// <summary>Socials per line in the `socials` index, the source's six.</summary>
    private const int SocialsPerRow = 6;

    /// <summary>Column width of a social name, the source's <c>%-12s</c>.</summary>
    private const int SocialColumn = 12;

    /// <summary>Runs <c>where</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Empty to list nearby players, or a character name.</param>
    public static void Where(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;

        if (actor.InRoom is not Room room)
        {
            return;
        }

        int trust = TrustResolver.Resolve(actor);
        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out _);

        if (name.IsEmpty)
        {
            WherePlayers(context, actor, room);
            return;
        }

        foreach (Character other in context.World.Characters)
        {
            if (other.InRoom is not Room place
                || !ReferenceEquals(place.Area, room.Area)
                || (other.AffectedBy & (AffectedBy.Hide | AffectedBy.Sneak)) != 0
                || trust < other.GhostLevel
                || !Visibility.CanSee(actor, other, context.World)
                || !KeywordResolver.IsName(name, other.Name))
            {
                continue;
            }

            SendToCharacter.WriteLine(
                context,
                VerbText.Pad(SendToCharacter.Pers(other), WhereNameColumn) + " " + place.Name);
            return;
        }

        Act.Write(context, "You didn't find any $T.", ActTarget.ToChar, text: name);
    }

    /// <summary>Runs <c>worth</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored.</param>
    public static void Worth(in CommandContext context, ReadOnlySpan<char> argument)
    {
        _ = argument;

        Character actor = context.Character;
        Currency purse = actor.Currency;

        if (actor.IsNpc)
        {
            SendToCharacter.WriteLine(
                context,
                $"You have {purse.Platinum} platinum, {purse.Gold} gold and {purse.Silver} silver.");
            return;
        }

        long needed = Experience.NextLevelThreshold(actor) - actor.Experience;

        SendToCharacter.Write(context, $"You have {purse.Platinum} platinum, {purse.Gold} gold, ");
        SendToCharacter.Write(context, $"{purse.Silver} silver,\n");
        SendToCharacter.Write(
            context,
            $"and {actor.Experience} experience ({needed} exp to level).\n");
    }

    /// <summary>Runs <c>spells</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored.</param>
    public static void Spells(in CommandContext context, ReadOnlySpan<char> argument)
    {
        _ = argument;

        Character actor = context.Character;

        if (actor.IsNpc)
        {
            return;
        }

        string?[] lines = new string?[Levels.Hero];
        int[] columns = new int[Levels.Hero];
        bool found = false;

        for (int skill = 0; skill < SkillTable.Count; skill++)
        {
            int level = SkillTable.LevelOf(skill, actor.Class);

            if (level >= Levels.Hero || !SkillTable.IsSpell(skill) || actor.GetLearned(skill) == 0)
            {
                continue;
            }

            found = true;

            string entry = actor.Level < level
                ? VerbText.Pad(SkillTable.NameOf(skill), SpellNameColumn) + "  n/a      "
                : VerbText.Pad(SkillTable.NameOf(skill), SpellNameColumn)
                    + "  " + VerbText.PadNumber(ManaCost(actor, skill, level), 3) + " mana  ";

            if (lines[level] is null)
            {
                lines[level] = "\nLevel " + VerbText.PadNumber(level, 2) + ": " + entry;
                continue;
            }

            if (++columns[level] % 2 == 0)
            {
                lines[level] += "\n          ";
            }

            lines[level] += entry;
        }

        if (!found)
        {
            SendToCharacter.WriteLine(context, "You know no spells.");
            return;
        }

        for (int level = 0; level < lines.Length; level++)
        {
            if (lines[level] is string line)
            {
                SendToCharacter.Write(context, line);
            }
        }

        SendToCharacter.Write(context, "\n");
    }

    /// <summary>Runs <c>socials</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored.</param>
    public static void Socials(in CommandContext context, ReadOnlySpan<char> argument)
    {
        _ = argument;

        int column = 0;

        foreach (SocialData social in context.World.Socials)
        {
            SendToCharacter.Write(context, VerbText.Pad(social.Name, SocialColumn));

            if (++column % SocialsPerRow == 0)
            {
                SendToCharacter.Write(context, "\n");
            }
        }

        if (column % SocialsPerRow != 0)
        {
            SendToCharacter.Write(context, "\n");
        }
    }

    /// <summary>Lists the visible players of the character's own area.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="actor">Character looking.</param>
    /// <param name="room">Room the character stands in.</param>
    private static void WherePlayers(in CommandContext context, Character actor, Room room)
    {
        SendToCharacter.Write(context, "Players near you:\n");

        bool found = false;
        int trust = TrustResolver.Resolve(actor);

        foreach (Character other in context.World.Characters)
        {
            if (other.IsNpc
                || other.InRoom is not Room place
                || (place.Flags & RoomFlags.Nowhere) != 0
                || Visibility.RoomIsPrivate(actor, place)
                || !ReferenceEquals(place.Area, room.Area)
                || trust < other.GhostLevel
                || !Visibility.CanSee(actor, other, context.World))
            {
                continue;
            }

            found = true;
            SendToCharacter.Write(
                context,
                VerbText.Pad(other.Name, WhereNameColumn) + " " + place.Name + "\n");
        }

        if (!found)
        {
            SendToCharacter.Write(context, "None\n");
        }
    }

    /// <summary>The <c>UMAX(min_mana, 100/(2 + level - lev))</c> mana cost of a spell.</summary>
    /// <param name="actor">Character casting.</param>
    /// <param name="skill">Skill slot, which carries the table's minimum.</param>
    /// <param name="level">Level the class learns the spell at.</param>
    /// <returns>Mana the spell costs at the character's level.</returns>
    private static int ManaCost(Character actor, int skill, int level) =>
        Math.Max(SkillTable.MinimumManaOf(skill), 100 / (2 + actor.Level - level));
}
