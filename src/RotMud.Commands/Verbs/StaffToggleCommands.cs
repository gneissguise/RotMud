// Ported from RoT 1.4 (rot14-src/src/act_wiz.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Comm;
using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.Verbs;

/// <summary>
/// The immortality toggles: <c>ghost</c>, <c>incognito</c>, <c>invis</c>, <c>wizinvis</c>,
/// <c>holylight</c>, and <c>protect</c>, plus the five penalty bits and <c>notitle</c>, all
/// from <c>act_wiz.c</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// Eleven handlers cover twelve rows, because <c>wizinvis</c> is the same function as
/// <c>invis</c>: <c>interp.c:397</c> points both rows at <c>do_invis</c>.
/// </para>
/// <para>
/// The source is not uniform here, and the differences are kept rather than tidied. Three
/// commands hide the speaker at a level they choose (<c>ghost</c>, <c>incognito</c>, and
/// <c>invis</c>), and all three drop the pending reply when a level is given, because a
/// cloaked immortal does not want a stray tell landing on the wrong body. <c>nochannels</c>
/// compares raw levels instead of trust, which is the one place in the family that does.
/// <c>protect</c> has no trust check at all, and <c>norestore</c> and <c>notitle</c> save the
/// victim because their bit reaches the save document.
/// </para>
/// </remarks>
public static class StaffToggleCommands
{
    /// <summary>Refusal for a bare <c>nochannels</c>.</summary>
    public const string NoChannelWhomLine = "Nochannel whom?";

    /// <summary>Refusal for a bare <c>noemote</c>.</summary>
    public const string NoEmoteWhomLine = "Noemote whom?";

    /// <summary>Refusal for a bare <c>norestore</c>.</summary>
    public const string NoRestoreWhomLine = "Norestore whom?";

    /// <summary>Refusal for a bare <c>noshout</c>.</summary>
    public const string NoShoutWhomLine = "Noshout whom?";

    /// <summary>Refusal for a bare <c>notell</c>.</summary>
    public const string NoTellWhomLine = "Notell whom?";

    /// <summary>Refusal for a bare <c>notitle</c>.</summary>
    public const string NoTitleWhomLine = "Notitle whom?";

    /// <summary>Refusal for a bare <c>protect</c>.</summary>
    public const string ProtectWhomLine = "Protect whom from snooping?";

    /// <summary>Reply when <c>protect</c> cannot find its target.</summary>
    public const string ProtectNotFoundLine = "You can't find them.";

    /// <summary>Reply when the named target is not in the world or is not visible.</summary>
    public const string TheyArentHereLine = "They aren't here.";

    /// <summary>Refusal when the target outranks the speaker.</summary>
    public const string FailedLine = "You failed.";

    /// <summary>Refusal when a player-only bit is aimed at a mobile.</summary>
    public const string NotOnNpcsLine = "Not on NPC's.";

    /// <summary>Refusal when a hide level falls outside the two-to-trust window.</summary>
    public const string GhostLevelLine = "Ghost level must be between 2 and your level.";

    /// <summary>Refusal when an incognito level falls outside the same window.</summary>
    public const string IncogLevelLine = "Incog level must be between 2 and your level.";

    /// <summary>Refusal when an invisibility level falls outside the same window.</summary>
    public const string InvisLevelLine = "Invis level must be between 2 and your level.";

    /// <summary>Runs <c>ghost</c>: hide from everyone below the speaker's trust.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Empty to toggle, or a level to hide at.</param>
    public static void Ghost(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;
        ReadOnlySpan<char> word = ArgumentReader.Word(argument, out _);

        if (word.IsEmpty)
        {
            if (actor.GhostLevel != 0)
            {
                actor.GhostLevel = 0;
                Act.Write(context, "$n steps out from the mist.", ActTarget.ToRoom);
                SendToCharacter.WriteLine(context, "You step out from the mist.");
            }
            else
            {
                actor.GhostLevel = TrustResolver.Resolve(actor);
                actor.IncogLevel = 0;
                Act.Write(context, "$n vanishes into a mist.", ActTarget.ToRoom);
                SendToCharacter.WriteLine(context, "You vanish into a mist.");
            }

            return;
        }

        if (!LevelInRange(context, word, GhostLevelLine, out int level))
        {
            return;
        }

        actor.Reply = null;
        actor.GhostLevel = level;
        actor.IncogLevel = 0;
        Act.Write(context, "$n vanishes into a mist.", ActTarget.ToRoom);
        SendToCharacter.WriteLine(context, "You vanish into a mist.");
    }

    /// <summary>Runs <c>incognito</c>: hide from everyone outside the speaker's room.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Empty to toggle, or a level to hide at.</param>
    public static void Incognito(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;
        ReadOnlySpan<char> word = ArgumentReader.Word(argument, out _);

        if (word.IsEmpty)
        {
            if (actor.IncogLevel != 0)
            {
                actor.IncogLevel = 0;
                Act.Write(context, "$n is no longer cloaked.", ActTarget.ToRoom);
                SendToCharacter.WriteLine(context, "You are no longer cloaked.");
            }
            else
            {
                actor.IncogLevel = TrustResolver.Resolve(actor);
                actor.GhostLevel = 0;
                Act.Write(context, "$n cloaks $s presence.", ActTarget.ToRoom);
                SendToCharacter.WriteLine(context, "You cloak your presence.");
            }

            return;
        }

        if (!LevelInRange(context, word, IncogLevelLine, out int level))
        {
            return;
        }

        actor.Reply = null;
        actor.IncogLevel = level;
        actor.GhostLevel = 0;
        Act.Write(context, "$n cloaks $s presence.", ActTarget.ToRoom);
        SendToCharacter.WriteLine(context, "You cloak your presence.");
    }

    /// <summary>Runs <c>invis</c>, and therefore <c>wizinvis</c> too.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Empty to toggle, or a level to hide at.</param>
    public static void Invis(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;
        ReadOnlySpan<char> word = ArgumentReader.Word(argument, out _);

        if (word.IsEmpty)
        {
            if (actor.InvisLevel != 0)
            {
                actor.InvisLevel = 0;
                Act.Write(context, AppearLine(actor), ActTarget.ToRoom);
                SendToCharacter.WriteLine(context, "You slowly fade back into existence.");
            }
            else
            {
                Act.Write(context, VanishLine(actor), ActTarget.ToRoom);
                SendToCharacter.WriteLine(context, "You slowly vanish into thin air.");
                actor.InvisLevel = TrustResolver.Resolve(actor);
            }

            return;
        }

        if (!LevelInRange(context, word, InvisLevelLine, out int level))
        {
            return;
        }

        Act.Write(context, VanishLine(actor), ActTarget.ToRoom);
        SendToCharacter.WriteLine(context, "You slowly vanish into thin air.");
        actor.Reply = null;
        actor.InvisLevel = level;
    }

    /// <summary>Runs <c>holylight</c>: see every room as though it were lit.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored.</param>
    public static void Holylight(in CommandContext context, ReadOnlySpan<char> argument)
    {
        _ = argument;

        Character actor = context.Character;

        if (actor.IsNpc)
        {
            return;
        }

        if ((actor.Act & (ActFlags)(ulong)PlayerFlags.HolyLight) != 0)
        {
            actor.Act &= ~(ActFlags)(ulong)PlayerFlags.HolyLight;
            SendToCharacter.WriteLine(context, "Holy light mode off.");
        }
        else
        {
            actor.Act |= (ActFlags)(ulong)PlayerFlags.HolyLight;
            SendToCharacter.WriteLine(context, "Holy light mode on.");
        }
    }

    /// <summary>Runs <c>protect</c>: make a character immune to snooping.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Target name.</param>
    /// <remarks>
    /// The source has no trust check here, so any immortal who can see the target can flip the
    /// bit. That is kept as it stands.
    /// </remarks>
    public static void Protect(in CommandContext context, ReadOnlySpan<char> argument)
    {
        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out _);

        if (name.IsEmpty)
        {
            SendToCharacter.WriteLine(context, ProtectWhomLine);
            return;
        }

        if (WorldSearch.FindCharacter(context, name) is not Character victim)
        {
            SendToCharacter.WriteLine(context, ProtectNotFoundLine);
            return;
        }

        if ((victim.Comm & CommFlags.SnoopProof) != 0)
        {
            Act.Write(context, "$N is no longer snoop-proof.", ActTarget.ToChar, victim);
            SendToCharacter.WriteLine(
                context,
                victim,
                "Your snoop-proofing was just removed.");
            victim.Comm &= ~CommFlags.SnoopProof;
        }
        else
        {
            Act.Write(context, "$N is now snoop-proof.", ActTarget.ToChar, victim);
            SendToCharacter.WriteLine(context, victim, "You are now immune to snooping.");
            victim.Comm |= CommFlags.SnoopProof;
        }
    }

    /// <summary>Runs <c>nochannels</c>: take away every gossip channel.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Target name.</param>
    /// <remarks>
    /// This is the one command in the family that compares raw levels rather than trust, so it
    /// also refuses a target whose level merely equals the speaker's.
    /// </remarks>
    public static void NoChannels(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;

        if (FindTarget(context, argument, NoChannelWhomLine) is not Character victim)
        {
            return;
        }

        if (victim.Level >= actor.Level)
        {
            SendToCharacter.WriteLine(context, FailedLine);
            return;
        }

        if ((victim.Comm & CommFlags.NoChannels) != 0)
        {
            victim.Comm &= ~CommFlags.NoChannels;
            SendToCharacter.WriteLine(
                context,
                victim,
                "The gods have restored your channel priviliges.");
            SendToCharacter.WriteLine(context, "NOCHANNELS removed.");
            Announce(context, $"$N restores channels to {victim.Name}");
        }
        else
        {
            victim.Comm |= CommFlags.NoChannels;
            SendToCharacter.WriteLine(
                context,
                victim,
                "The gods have revoked your channel priviliges.");
            SendToCharacter.WriteLine(context, "NOCHANNELS set.");
            Announce(context, $"$N revokes {victim.Name}'s channels.");
        }
    }

    /// <summary>Runs <c>noemote</c>: take away the target's emotes.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Target name.</param>
    public static void NoEmote(in CommandContext context, ReadOnlySpan<char> argument)
    {
        if (FindTarget(context, argument, NoEmoteWhomLine) is not Character victim
            || !Outranks(context, victim))
        {
            return;
        }

        if ((victim.Comm & CommFlags.NoEmote) != 0)
        {
            victim.Comm &= ~CommFlags.NoEmote;
            SendToCharacter.WriteLine(context, victim, "You can emote again.");
            SendToCharacter.WriteLine(context, "NOEMOTE removed.");
            Announce(context, $"$N restores emotes to {victim.Name}.");
        }
        else
        {
            victim.Comm |= CommFlags.NoEmote;
            SendToCharacter.WriteLine(context, victim, "You can't emote!");
            SendToCharacter.WriteLine(context, "NOEMOTE set.");
            Announce(context, $"$N revokes {victim.Name}'s emotes.");
        }
    }

    /// <summary>Runs <c>noshout</c>: take away the target's shouts.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Target name.</param>
    public static void NoShout(in CommandContext context, ReadOnlySpan<char> argument)
    {
        if (FindTarget(context, argument, NoShoutWhomLine) is not Character victim
            || !NotOnNpcOutranking(context, victim))
        {
            return;
        }

        if ((victim.Comm & CommFlags.NoShout) != 0)
        {
            victim.Comm &= ~CommFlags.NoShout;
            SendToCharacter.WriteLine(context, victim, "You can shout again.");
            SendToCharacter.WriteLine(context, "NOSHOUT removed.");
            Announce(context, $"$N restores shouts to {victim.Name}.");
        }
        else
        {
            victim.Comm |= CommFlags.NoShout;
            SendToCharacter.WriteLine(context, victim, "You can't shout!");
            SendToCharacter.WriteLine(context, "NOSHOUT set.");
            Announce(context, $"$N revokes {victim.Name}'s shouts.");
        }
    }

    /// <summary>Runs <c>notell</c>: take away the target's tells.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Target name.</param>
    public static void NoTell(in CommandContext context, ReadOnlySpan<char> argument)
    {
        if (FindTarget(context, argument, NoTellWhomLine) is not Character victim
            || !NotOnNpcOutranking(context, victim))
        {
            return;
        }

        if ((victim.Comm & CommFlags.NoTell) != 0)
        {
            victim.Comm &= ~CommFlags.NoTell;
            SendToCharacter.WriteLine(context, victim, "You can tell again.");
            SendToCharacter.WriteLine(context, "NOTELL removed.");
            Announce(context, $"$N restores tells to {victim.Name}.");
        }
        else
        {
            victim.Comm |= CommFlags.NoTell;
            SendToCharacter.WriteLine(context, victim, "You can't tell!");
            SendToCharacter.WriteLine(context, "NOTELL set.");
            Announce(context, $"$N revokes {victim.Name}'s tells.");
        }
    }

    /// <summary>Runs <c>norestore</c>: bar a player from staff restores.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Target name.</param>
    public static void NoRestore(in CommandContext context, ReadOnlySpan<char> argument)
    {
        if (FindTarget(context, argument, NoRestoreWhomLine) is not Character victim
            || !NotOnNpcOutranking(context, victim))
        {
            return;
        }

        ActFlags bit = (ActFlags)(ulong)PlayerFlags.NoRestore;

        if ((victim.Act & bit) != 0)
        {
            victim.Act &= ~bit;
            SendToCharacter.WriteLine(context, "NORESTORE removed.");
            Announce(context, $"$N allows {victim.Name} restores.");
        }
        else
        {
            victim.Act |= bit;
            SendToCharacter.WriteLine(context, "NORESTORE set.");
            Announce(context, $"$N denys {victim.Name} restores.");
        }

        context.Sink.SaveCharacter(victim);
    }

    /// <summary>Runs <c>notitle</c>: bar a player from setting a title.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Target name.</param>
    public static void NoTitle(in CommandContext context, ReadOnlySpan<char> argument)
    {
        if (FindTarget(context, argument, NoTitleWhomLine) is not Character victim
            || !NotOnNpcOutranking(context, victim))
        {
            return;
        }

        ActFlags bit = (ActFlags)(ulong)PlayerFlags.NoTitle;

        if ((victim.Act & bit) != 0)
        {
            victim.Act &= ~bit;
            SendToCharacter.WriteLine(context, "NOTITLE removed.");
            Announce(context, $"$N allows {victim.Name} title.");
        }
        else
        {
            victim.Act |= bit;
            SendToCharacter.WriteLine(context, "NOTITLE set.");
            Announce(context, $"$N denys {victim.Name} title.");
        }

        context.Sink.SaveCharacter(victim);
    }

    /// <summary>The line the room sees when an implementor stops being invisible.</summary>
    private static ReadOnlySpan<char> AppearLine(Character actor) =>
        TrustResolver.Resolve(actor) < Levels.Implementor
            ? "$n slowly fades into existence."
            : "$n appears in a blinding {z{Wflash{x!";

    /// <summary>The line the room sees when an implementor becomes invisible.</summary>
    private static ReadOnlySpan<char> VanishLine(Character actor) =>
        TrustResolver.Resolve(actor) < Levels.Implementor
            ? "$n slowly fades into thin air."
            : "A {Wblinding white light{x envelops $n, then {z{Dvanishes{x.";

    /// <summary>Applies the source's two-to-trust window to a hide level.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="word">The level word.</param>
    /// <param name="refusal">Message to send when the level is out of range.</param>
    /// <param name="level">The parsed level.</param>
    /// <returns>Whether the level may be used.</returns>
    /// <remarks>
    /// The source uses <c>atoi</c>, so a word that is not a number reads as zero and is refused
    /// for the same reason an out-of-range one is. A token that merely starts with digits
    /// (<c>12x</c>) would parse as twelve in C and is refused here.
    /// </remarks>
    private static bool LevelInRange(
        in CommandContext context,
        ReadOnlySpan<char> word,
        ReadOnlySpan<char> refusal,
        out int level)
    {
        if (!int.TryParse(
                word,
                System.Globalization.NumberStyles.Integer,
                System.Globalization.CultureInfo.InvariantCulture,
                out level))
        {
            level = 0;
        }

        if (level >= 2 && level <= TrustResolver.Resolve(context.Character))
        {
            return true;
        }

        SendToCharacter.WriteLine(context, refusal);
        return false;
    }

    /// <summary>Reads the first word and resolves it to a character.</summary>
    private static Character? FindTarget(
        in CommandContext context,
        ReadOnlySpan<char> argument,
        ReadOnlySpan<char> whomLine)
    {
        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out _);

        if (name.IsEmpty)
        {
            SendToCharacter.WriteLine(context, whomLine);
            return null;
        }

        if (WorldSearch.FindCharacter(context, name) is not Character victim)
        {
            SendToCharacter.WriteLine(context, TheyArentHereLine);
            return null;
        }

        return victim;
    }

    /// <summary>Refuses a target that outranks the speaker.</summary>
    private static bool Outranks(in CommandContext context, Character victim)
    {
        if (TrustResolver.Resolve(victim) < TrustResolver.Resolve(context.Character))
        {
            return true;
        }

        SendToCharacter.WriteLine(context, FailedLine);
        return false;
    }

    /// <summary>Refuses a mobile, then refuses a target that outranks the speaker.</summary>
    private static bool NotOnNpcOutranking(in CommandContext context, Character victim)
    {
        if (victim.IsNpc)
        {
            SendToCharacter.WriteLine(context, NotOnNpcsLine);
            return false;
        }

        return Outranks(context, victim);
    }

    /// <summary>Broadcasts a penalty line to the staff who asked for it.</summary>
    /// <remarks>
    /// The highest trust is skipped, matching the guard the rest of the staff verbs use so an
    /// implementor's own actions are not announced back to the staff.
    /// </remarks>
    private static void Announce(in CommandContext context, string format)
    {
        int trust = TrustResolver.Resolve(context.Character);

        if (trust >= Levels.MaxLevel)
        {
            return;
        }

        WiznetBroadcast.Send(
            context,
            format,
            context.Character,
            WiznetFlags.Penalties,
            WiznetFlags.Secure,
            trust);
    }
}
