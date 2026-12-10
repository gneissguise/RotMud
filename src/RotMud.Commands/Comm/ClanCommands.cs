// Ported from RoT 1.4 (rot14-src/src/clans.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Commands.Verbs;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.Comm;

/// <summary>
/// The clan verbs of <c>clans.c</c>: <c>clan</c>, <c>cgossip</c>, <c>clead</c>, <c>guild</c>,
/// <c>member</c>, and <c>noclan</c>, with <c>do_clanlist</c> behind <c>clan list</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// Two channels and four pieces of administration. The channels are the clan's own
/// <c>{F</c> talk channel and the <c>{E</c> gossip channel that clan members and immortals
/// share; the administration is an immortal setting a leader or a membership, and a leader
/// inviting, accepting, and expelling.
/// </para>
/// <para>
/// The runtime roster of <c>clans.c</c> is dead weight in ROT 1.4. <c>load_clanlist</c>,
/// <c>save_clanlist</c>, and <c>update_clanlist</c> all skip a clan whose extended name reads
/// <c>Unused</c>, and every row of <c>clan_table</c> carries exactly that, so no roster is ever
/// built, no <c>.cln</c> file is ever written, and the member counts and leader names
/// <c>do_clanlist</c> prints do not exist. The port therefore keeps no roster either:
/// membership lives on <see cref="Character.Clan"/>, leadership on
/// <see cref="Character.Clead"/>, and <c>clan list</c> prints its frame and nothing else,
/// which is what the source prints.
/// </para>
/// </remarks>
public static class ClanCommands
{
    /// <summary>The two header lines <c>do_clanlist</c> always emits.</summary>
    public const string ListHeader = "{x\n\r{B* = Pkill Clans    {M = Non-Pkill Clans{x\n\r";

    /// <summary>The rule <c>do_clanlist</c> closes with.</summary>
    public const string ListFooter =
        "{x----------------------------------------"
        + "-----------------------------------\n\r\n\r";

    /// <summary>The line a screened message earns, shared with the public channels.</summary>
    public const string ProfanityRefusal = "Don't let the IMM's catch you talking like that!";

    /// <summary>How many levels below the invitation floor a lower tier class may not be.</summary>
    public const int LowTierMinimumLevel = 25;

    /// <summary>The lowest level a higher tier class may be invited at.</summary>
    public const int HighTierMinimumLevel = 15;

    /// <summary>The highest level a character may be invited at, whatever their tier.</summary>
    public const int MemberMaximumLevel = 70;

    /// <summary>Runs <c>clan</c>, the <c>do_clantalk</c> port from <c>clans.c:493</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Message, empty to toggle, or <c>list</c> for the roster.</param>
    /// <remarks>
    /// The clan channel is the only one of the six that costs no lag and applies no profanity
    /// screen, which is why it does not go through <see cref="Comm"/>'s channel body. A
    /// clanless character and a loner are both refused.
    /// </remarks>
    public static void ClanTalk(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;
        ReadOnlySpan<char> text = argument.TrimStart();

        if (text.StartsWith("list", StringComparison.OrdinalIgnoreCase))
        {
            _ = ArgumentReader.Word(text, out ReadOnlySpan<char> rest);
            ClanList(context, rest);
            return;
        }

        if (!ClanTable.IsClan(actor) || ClanTable.At(actor.Clan).Independent)
        {
            SendToCharacter.WriteLine(context, "You aren't in a clan.");
            return;
        }

        if (text.IsEmpty)
        {
            if ((actor.Comm & CommFlags.NoClan) != 0)
            {
                SendToCharacter.WriteLine(context, "Clan channel is now ON.");
                actor.Comm &= ~CommFlags.NoClan;
            }
            else
            {
                SendToCharacter.WriteLine(context, "Clan channel is now OFF.");
                actor.Comm |= CommFlags.NoClan;
            }

            return;
        }

        if (Comm.RefuseRevoked(context, actor))
        {
            return;
        }

        actor.Comm &= ~CommFlags.NoClan;

        Act.Write(context, "You clan '{F$t{x'", ActTarget.ToChar, text: text);

        foreach (Character other in context.World.Characters)
        {
            if (other.IsNpc
                || ReferenceEquals(other, actor)
                || !ClanTable.IsSameClan(actor, other)
                || (other.Comm & (CommFlags.NoClan | CommFlags.Quiet)) != 0)
            {
                continue;
            }

            Act.Write(context, "$n clans '{F$t{x'", ActTarget.ToVictim, other, text: text);
        }
    }

    /// <summary>Runs <c>cgossip</c> and <c>=</c>, the <c>do_cgossip</c> port from <c>clans.c:394</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Message, or empty to toggle.</param>
    /// <remarks>
    /// Unlike <c>clan</c>, the gossip channel screens two words and refuses a quiet speaker,
    /// but it has no corner refusal: an immortal or a clan member may talk from the corner.
    /// </remarks>
    public static void ClanGossip(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;
        ReadOnlySpan<char> text = argument.Trim();

        if (!ClanTable.IsClan(actor) && !actor.IsImmortal)
        {
            SendToCharacter.WriteLine(context, "You are not in a clan!");
            return;
        }

        if (text.IsEmpty)
        {
            if ((actor.Comm & CommFlags.NoCGossip) != 0)
            {
                SendToCharacter.WriteLine(context, "Clan gossip channel is now ON.");
                actor.Comm &= ~CommFlags.NoCGossip;
            }
            else
            {
                SendToCharacter.WriteLine(context, "Clan gossip channel is now OFF.");
                actor.Comm |= CommFlags.NoCGossip;
            }

            Comm.WaitState(actor, Comm.ChannelWait(actor.Level));
            return;
        }

        if (Comm.RefuseQuiet(context, actor) || Comm.RefuseRevoked(context, actor))
        {
            return;
        }

        if (!actor.IsImmortal && Comm.IsProfane(text))
        {
            SendToCharacter.WriteLine(context, ProfanityRefusal);
            return;
        }

        actor.Comm &= ~CommFlags.NoCGossip;

        Act.Write(context, "You cgossip '{E$t{x'", ActTarget.ToChar, text: text);

        foreach (Character other in context.World.Characters)
        {
            if (other.IsNpc
                || ReferenceEquals(other, actor)
                || (!ClanTable.IsClan(other) && !other.IsImmortal)
                || (other.Comm & (CommFlags.NoCGossip | CommFlags.Quiet)) != 0)
            {
                continue;
            }

            Act.Write(context, "$n cgossips '{E$t{x'", ActTarget.ToVictim, other, text: text);
        }

        Comm.WaitState(actor, Comm.ChannelWait(actor.Level));
    }

    /// <summary>Runs <c>clan list</c>, the <c>do_clanlist</c> port from <c>clans.c:565</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored, as in the source.</param>
    /// <remarks>
    /// The frame and nothing else. Every row of <c>clan_table</c> has an extended name of
    /// <c>Unused</c>, and the source skips a row on exactly that string, so no clan is ever
    /// listed and no member or leader counts are ever printed.
    /// </remarks>
    public static void ClanList(in CommandContext context, ReadOnlySpan<char> argument)
    {
        _ = argument;

        SendToCharacter.Write(context, ListHeader);
        SendToCharacter.Write(context, ListFooter);
    }

    /// <summary>Runs <c>clead</c>, the <c>do_clead</c> port from <c>clans.c:144</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Name of the character to promote or demote.</param>
    public static void ClanLead(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;
        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out _);

        if (name.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Syntax: clead <char>");
            return;
        }

        if (Comm.FindWorld(context, actor, name) is not Character victim)
        {
            SendToCharacter.WriteLine(context, "They aren't playing.");
            return;
        }

        if (!ClanTable.IsClan(victim))
        {
            SendToCharacter.WriteLine(context, "This person is not in a clan.");
            return;
        }

        ClanData row = ClanTable.At(victim.Clan);

        if (row.Independent)
        {
            SendToCharacter.WriteLine(context, "This person is a " + row.Name + ".");
            return;
        }

        string clan = Capitalize(row.Name);

        if (victim.Clead != 0)
        {
            SendToCharacter.WriteLine(context, "They are no longer leader of clan " + clan + ".");
            SendToCharacter.WriteLine(context.For(victim), "You are no longer leader of clan " + clan + ".");
            victim.Clead = 0;
            return;
        }

        SendToCharacter.WriteLine(context, "They are now leader of clan " + clan + ".");
        SendToCharacter.WriteLine(context.For(victim), "You are now leader of clan " + clan + ".");
        victim.Clead = victim.Clan;
    }

    /// <summary>Runs <c>guild</c>, the <c>do_guild</c> port from <c>clans.c:201</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Name of the character, then a clan name or <c>none</c>.</param>
    public static void Guild(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;
        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);
        ReadOnlySpan<char> clanName = ArgumentReader.Word(rest, out _);

        if (name.IsEmpty || clanName.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Syntax: guild <char> <cln name>");
            return;
        }

        if (Comm.FindWorld(context, actor, name) is not Character victim
            || (victim.Level > actor.Level && victim.Level == Levels.MaxLevel))
        {
            SendToCharacter.WriteLine(context, "They aren't playing.");
            return;
        }

        if (clanName.StartsWith("none", StringComparison.OrdinalIgnoreCase))
        {
            SendToCharacter.WriteLine(context, "They are now clanless.");
            SendToCharacter.WriteLine(context.For(victim), "You are now a member of no clan!");
            victim.Clan = 0;
            victim.Clead = 0;
            return;
        }

        int clan = ClanTable.Lookup(clanName);

        if (clan == 0)
        {
            SendToCharacter.WriteLine(context, "No such clan exists.");
            return;
        }

        ClanData row = ClanTable.At(clan);

        if ((victim.Act & (ActFlags)PlayerFlags.NoClan) != 0 && row.PlayerKill)
        {
            SendToCharacter.WriteLine(context, "This player is banned from pkill clans.");
            return;
        }

        if (row.Independent)
        {
            SendToCharacter.WriteLine(context, "They are now a " + row.Name + ".");
            SendToCharacter.WriteLine(context.For(victim), "You are now a " + row.Name + ".");
        }
        else
        {
            string capitalized = Capitalize(row.Name);
            SendToCharacter.WriteLine(context, "They are now a member of clan " + capitalized + ".");
            SendToCharacter.WriteLine(context.For(victim), "You are now a member of clan " + capitalized + ".");
        }

        victim.Clead = 0;
        victim.Clan = clan;
    }

    /// <summary>Runs <c>member</c>, the <c>do_member</c> port from <c>clans.c:279</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">
    /// A name for a clan leader to invite or expel, or <c>accept</c> and <c>deny</c> for an
    /// invited character.
    /// </param>
    /// <remarks>
    /// One verb for both halves of the invitation, because that is what the source does: the
    /// leader types a name and the invited player types the answer, and which one a character
    /// is follows from <see cref="Character.Clead"/>.
    /// </remarks>
    public static void Member(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;
        ReadOnlySpan<char> first = ArgumentReader.Word(argument, out _);

        if (actor.IsNpc)
        {
            return;
        }

        if (actor.Clead == 0)
        {
            Answer(context, actor, first);
            return;
        }

        if (first.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Syntax: member <char>");
            return;
        }

        if (Comm.FindWorld(context, actor, first) is not Character victim)
        {
            SendToCharacter.WriteLine(context, "They aren't playing.");
            return;
        }

        if (victim.IsNpc)
        {
            SendToCharacter.WriteLine(context, "NPC's cannot join clans.");
            return;
        }

        ClanData own = ClanTable.At(actor.Clan);

        if ((victim.Act & (ActFlags)PlayerFlags.NoClan) != 0 && own.PlayerKill)
        {
            SendToCharacter.WriteLine(context, "This player is banned from pkill clans.");
            return;
        }

        if (ReferenceEquals(victim, actor))
        {
            SendToCharacter.WriteLine(context, "You're stuck...only a god can help you now!");
            return;
        }

        if (ClanTable.IsClan(victim) && !ClanTable.IsSameClan(actor, victim))
        {
            SendToCharacter.WriteLine(context, "They are in another clan already.");
            return;
        }

        if (ClanTable.IsClan(victim))
        {
            if (victim.Clead != 0)
            {
                SendToCharacter.WriteLine(context, "You can't kick out another clan leader.");
                return;
            }

            SendToCharacter.WriteLine(context, "They are now clanless.");
            SendToCharacter.WriteLine(context.For(victim), "Your clan leader has kicked you out!");
            victim.Clan = 0;
            return;
        }

        if (victim.Invited != 0)
        {
            SendToCharacter.WriteLine(context, "They have already been invited to join a clan.");
            return;
        }

        if (victim.Class < Levels.TierClassMinimum
            && (victim.Level < LowTierMinimumLevel || victim.Level > MemberMaximumLevel))
        {
            SendToCharacter.WriteLine(
                context,
                "They must be between levels "
                + VerbText.Number(LowTierMinimumLevel) + " -> "
                + VerbText.Number(MemberMaximumLevel) + ".");

            return;
        }

        if (victim.Class >= Levels.TierClassMinimum
            && (victim.Level < HighTierMinimumLevel || victim.Level > MemberMaximumLevel))
        {
            SendToCharacter.WriteLine(
                context,
                "They must be between levels "
                + VerbText.Number(HighTierMinimumLevel) + " -> "
                + VerbText.Number(MemberMaximumLevel) + ".");

            return;
        }

        SendToCharacter.WriteLine(context, victim.Name + " has been invited to join your clan.");
        SendToCharacter.WriteLine(context.For(victim), Invitation(own));
        SendToCharacter.WriteLine(context.For(victim), "{YUse {Gmember accept{Y to join this clan,{x");
        SendToCharacter.WriteLine(context.For(victim), "{Yor {Gmember deny{Y to turn down the invitation.{x");
        victim.Invited = actor.Clan;
    }

    /// <summary>Runs <c>noclan</c>, the <c>do_noclan</c> port from <c>clans.c:645</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Name of the character to ban or unban.</param>
    public static void NoClan(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;
        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out _);

        if (name.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Noclan whom?");
            return;
        }

        if (Comm.FindWorld(context, actor, name) is not Character victim)
        {
            SendToCharacter.WriteLine(context, "They aren't here.");
            return;
        }

        if (victim.IsNpc)
        {
            SendToCharacter.WriteLine(context, "Not on NPC's.");
            return;
        }

        if (TrustResolver.Resolve(victim) >= TrustResolver.Resolve(actor))
        {
            SendToCharacter.WriteLine(context, "You failed.");
            return;
        }

        if ((victim.Act & (ActFlags)PlayerFlags.NoClan) != 0)
        {
            victim.Act &= ~(ActFlags)PlayerFlags.NoClan;
            SendToCharacter.WriteLine(context, "NOCLAN removed.");
            WiznetBroadcast.Send(
                context,
                "$N allows " + victim.Name + " to join pkill clans.",
                actor,
                WiznetFlags.Penalties,
                WiznetFlags.Secure,
                0);
        }
        else
        {
            victim.Act |= (ActFlags)PlayerFlags.NoClan;
            victim.Clan = 0;
            victim.Clead = 0;
            SendToCharacter.WriteLine(context, "NOCLAN set.");
            WiznetBroadcast.Send(
                context,
                "$N forbids " + victim.Name + " to join pkill clans.",
                actor,
                WiznetFlags.Penalties,
                WiznetFlags.Secure,
                0);
        }

        context.Sink.SaveCharacter(victim);
    }

    /// <summary>The invited character's answer, the second half of <c>do_member</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="actor">Character answering.</param>
    /// <param name="first">The word they typed.</param>
    private static void Answer(in CommandContext context, Character actor, ReadOnlySpan<char> first)
    {
        if (ClanTable.IsClan(actor))
        {
            SendToCharacter.WriteLine(context, "You are not a clan leader.");
            return;
        }

        if (actor.Invited == 0)
        {
            SendToCharacter.WriteLine(context, "You have not been invited to join a clan.");
            return;
        }

        ClanData row = ClanTable.At(actor.Invited);

        if (first.Equals("accept", StringComparison.OrdinalIgnoreCase))
        {
            SendToCharacter.WriteLine(context, "{RYou are now a member of clan {x[" + Badge(row) + "{x]");
            actor.Clan = actor.Invited;
            actor.Invited = 0;
            return;
        }

        if (first.Equals("deny", StringComparison.OrdinalIgnoreCase))
        {
            SendToCharacter.WriteLine(context, "You turn down the invitation.");
            actor.Invited = 0;
            return;
        }

        SendToCharacter.WriteLine(context, "Syntax: member <accept|deny>");
    }

    /// <summary>The invitation line, which names the clan by its coloured badge.</summary>
    /// <param name="row">Clan being joined.</param>
    /// <returns>The formatting, ready for a line.</returns>
    private static string Invitation(ClanData row) =>
        "{RYou have been invited to join clan {x[" + Badge(row) + "{x]";

    /// <summary>A clan's badge: the kill colour then the who column.</summary>
    /// <param name="row">Clan being named.</param>
    /// <returns>Two or more characters, still carrying their colour tokens.</returns>
    private static string Badge(ClanData row) => (row.PlayerKill ? "{B" : "{M") + row.WhoName;

    /// <summary>The <c>capitalize</c> port: the first letter only, in place.</summary>
    /// <param name="text">Clan name.</param>
    /// <returns>The name with its first letter upper case.</returns>
    private static string Capitalize(string text) =>
        text.Length == 0
            ? text
            : string.Concat(char.ToUpperInvariant(text[0]).ToString(), text.AsSpan(1));
}
