// Ported from RoT 1.4 (rot14-src/src/act_comm.c and rot14-src/src/act_info.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Commands.Verbs;
using RotMud.Core.Combat;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.Comm;

/// <summary>
/// The three commands that build a party: <c>follow</c>, <c>order</c>, and <c>group</c>, plus
/// the <c>nofollow</c> toggle and the <c>report</c> line.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// A group is a star, not a tree: every member but the leader points at the leader through
/// <see cref="Character.Leader"/>, and <c>is_same_group</c> compares the resolved leader of both
/// sides. That is what the kill reward, <c>gtell</c>, <c>mass invis</c>, and the auto-split have
/// been reading since they landed.
/// </para>
/// <para>
/// The fourteen level spread is the source's own limit, and it applies both ways: a leader may
/// not add anyone more than fourteen levels above or below themselves.
/// </para>
/// </remarks>
public static class GroupCommands
{
    /// <summary>Largest level difference between a leader and a member.</summary>
    public const int LevelSpread = 14;

    /// <summary>Runs <c>follow</c>, the <c>do_follow</c> port from <c>act_comm.c:2658</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Name of the character to follow.</param>
    public static void Follow(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;
        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out _);

        if (name.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Follow whom?");
            return;
        }

        Character? victim = KeywordResolver.IsName(name, actor.Name)
            ? actor
            : RoomSearch.FindCharacter(context, actor.InRoom, name);

        if (victim is null)
        {
            SendToCharacter.WriteLine(context, "They aren't here.");
            return;
        }

        if ((actor.AffectedBy & AffectedBy.Charm) != 0 && actor.Master is Character master)
        {
            Act.Write(context, "But you'd rather follow $N!", ActTarget.ToChar, master);
            return;
        }

        if (ReferenceEquals(victim, actor))
        {
            if (actor.Master is null)
            {
                SendToCharacter.WriteLine(context, "You already follow yourself.");
                return;
            }

            Followers.Stop(context, actor);
            return;
        }

        if (!victim.IsNpc
            && (victim.Act & (ActFlags)PlayerFlags.NoFollow) != 0
            && !Visibility.IsImmortal(actor))
        {
            Act.Write(context, "$N doesn't seem to want any followers.", ActTarget.ToChar, victim);
            return;
        }

        if (!victim.IsNpc
            && !actor.IsNpc
            && !Visibility.IsImmortal(actor)
            && !Visibility.IsImmortal(victim))
        {
            Act.Write(context, "You can't seem to follow $N.", ActTarget.ToChar, victim);
            return;
        }

        actor.Act &= ~(ActFlags)PlayerFlags.NoFollow;

        if (actor.Master is not null)
        {
            Followers.Stop(context, actor);
        }

        Followers.Add(context, actor, victim);
    }

    /// <summary>Runs <c>order</c>, the <c>do_order</c> port from <c>act_comm.c:2819</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Target, then the command to pass on.</param>
    /// <remarks>
    /// Only a charmed follower takes orders, and only from its own master. The order is
    /// re-interpreted as the follower, so its own permissions and its own lag apply, and the
    /// giver pays a round of lag if anything obeyed.
    /// </remarks>
    public static void Order(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;
        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);
        ReadOnlySpan<char> second = ArgumentReader.Word(rest, out _);

        if (EqualsIgnoreCase(second, "delete") || EqualsIgnoreCase(second, "mob"))
        {
            SendToCharacter.WriteLine(context, "That will NOT be done.");
            return;
        }

        if (EqualsIgnoreCase(second, "reroll"))
        {
            SendToCharacter.WriteLine(context, "That will NOT be done.");
            return;
        }

        if (name.IsEmpty || rest.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Order whom to do what?");
            return;
        }

        if ((actor.AffectedBy & AffectedBy.Charm) != 0)
        {
            SendToCharacter.WriteLine(context, "You feel like taking, not giving, orders.");
            return;
        }

        bool everyone = EqualsIgnoreCase(name, "all");
        Character? victim = null;

        if (!everyone)
        {
            victim = RoomSearch.FindCharacter(context, actor.InRoom, name);

            if (victim is null)
            {
                SendToCharacter.WriteLine(context, "They aren't here.");
                return;
            }

            if (ReferenceEquals(victim, actor))
            {
                SendToCharacter.WriteLine(context, "Aye aye, right away!");
                return;
            }

            bool charmed = (victim.AffectedBy & AffectedBy.Charm) != 0;

            if (!charmed
                || !ReferenceEquals(victim.Master, actor)
                || (Visibility.IsImmortal(victim) && victim.Trust >= actor.Trust))
            {
                SendToCharacter.WriteLine(context, "Do it yourself!");
                return;
            }
        }

        bool found = false;

        for (Character? och = actor.InRoom?.People; och is not null; och = och.NextInRoom)
        {
            if ((och.AffectedBy & AffectedBy.Charm) == 0
                || !ReferenceEquals(och.Master, actor)
                || (!everyone && !ReferenceEquals(och, victim)))
            {
                continue;
            }

            found = true;
            Act.Write(
                context.For(actor),
                "$n orders you to '$t'.",
                ActTarget.ToVictim,
                och,
                text: rest);
            new Interpreter().Execute(context.For(och), rest);
        }

        if (!found)
        {
            SendToCharacter.WriteLine(context, "You have no followers here.");
            return;
        }

        actor.Wait = Math.Max(actor.Wait, PulseConstants.PulseViolence);
        SendToCharacter.WriteLine(context, "Ok.");
    }

    /// <summary>Runs <c>group</c>, the <c>do_group</c> port from <c>act_comm.c:2910</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Empty to list the group, otherwise the character to add or drop.</param>
    public static void Group(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;
        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out _);

        if (name.IsEmpty)
        {
            List(context, actor);
            return;
        }
        if (RoomSearch.FindCharacter(context, actor.InRoom, name) is not Character victim)
        {
            SendToCharacter.WriteLine(context, "They aren't here.");
            return;
        }

        if (actor.Master is not null
            || (actor.Leader is not null && !ReferenceEquals(actor.Leader, actor)))
        {
            SendToCharacter.WriteLine(context, "But you are following someone else!");
            return;
        }

        if (!ReferenceEquals(victim.Master, actor) && !ReferenceEquals(actor, victim))
        {
            Act.Write(context, "$N isn't following you.", ActTarget.ToChar, victim);
            return;
        }

        if ((victim.AffectedBy & AffectedBy.Charm) != 0)
        {
            SendToCharacter.WriteLine(context, "You can't remove charmed mobs from your group.");
            return;
        }

        if ((actor.AffectedBy & AffectedBy.Charm) != 0)
        {
            Act.Write(context.For(actor), "You like your master too much to leave $m!", ActTarget.ToVictim, victim);
            return;
        }

        if (victim.Level - actor.Level > LevelSpread)
        {
            SendToCharacter.WriteLine(context, "They are to high of a level for your group.");
            return;
        }

        if (victim.Level - actor.Level < -LevelSpread)
        {
            SendToCharacter.WriteLine(context, "They are to low of a level for your group.");
            return;
        }

        if (CombatMath.IsSameGroup(victim, actor) && !ReferenceEquals(actor, victim))
        {
            victim.Leader = null;
            Act.Write(context, "$n removes $N from $s group.", ActTarget.ToNotVictim, victim);
            Act.Write(context.For(actor), "$n removes you from $s group.", ActTarget.ToVictim, victim);
            Act.Write(context, "You remove $N from your group.", ActTarget.ToChar, victim);
            return;
        }

        if (!actor.IsNpc && !victim.IsNpc && !Visibility.IsImmortal(actor) && !Visibility.IsImmortal(victim))
        {
            SendToCharacter.WriteLine(context, "They are unable to join your group.");
            return;
        }

        victim.Leader = actor;
        Act.Write(context, "$N joins $n's group.", ActTarget.ToNotVictim, victim);
        Act.Write(context.For(actor), "You join $n's group.", ActTarget.ToVictim, victim);
        Act.Write(context, "$N joins your group.", ActTarget.ToChar, victim);
    }

    /// <summary>Runs <c>nofollow</c>, the <c>do_nofollow</c> port from <c>act_info.c:1150</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored.</param>
    /// <remarks>
    /// Turning followers off releases everyone attached to the character straight away, which is
    /// the source's call to <c>die_follower</c> and not just a flag change.
    /// </remarks>
    public static void NoFollow(in CommandContext context, ReadOnlySpan<char> argument)
    {
        _ = argument;

        Character actor = context.Character;

        if (actor.IsNpc)
        {
            return;
        }

        if ((actor.Act & (ActFlags)PlayerFlags.NoFollow) != 0)
        {
            SendToCharacter.WriteLine(context, "You now accept followers.");
            actor.Act &= ~(ActFlags)PlayerFlags.NoFollow;
            return;
        }

        SendToCharacter.WriteLine(context, "You no longer accept followers.");
        actor.Act |= (ActFlags)PlayerFlags.NoFollow;

        Followers.Die(context, actor);
    }

    /// <summary>Runs <c>report</c>, the <c>do_report</c> port from <c>act_info.c:3380</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored.</param>
    public static void Report(in CommandContext context, ReadOnlySpan<char> argument)
    {
        _ = argument;

        Character actor = context.Character;

        string state = "I have "
            + VerbText.Number(actor.Vitals.Hit) + "/" + VerbText.Number(actor.Vitals.MaxHit) + " hp "
            + VerbText.Number(actor.Vitals.Mana) + "/" + VerbText.Number(actor.Vitals.MaxMana) + " mana "
            + VerbText.Number(actor.Vitals.Move) + "/" + VerbText.Number(actor.Vitals.MaxMove) + " mv "
            + VerbText.Number(actor.Experience) + " xp.";

        SendToCharacter.WriteLine(context, "You say '{S" + state + "{x'");
        Act.Write(context, "$n says '{S" + state + "{x'", ActTarget.ToRoom);
    }

    /// <summary>Lists a group in the source's column format.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="actor">Character asking.</param>
    private static void List(in CommandContext context, Character actor)
    {
        Character leader = actor.Leader ?? actor;

        SendToCharacter.WriteLine(context, SendToCharacter.Pers(leader) + "'s group:");

        foreach (Character member in context.World.Characters)
        {
            if (!CombatMath.IsSameGroup(member, actor))
            {
                continue;
            }

            string code = member.IsNpc ? "Mob" : ClassTable.ShortNameOf(member.Class).ToString();

            SendToCharacter.WriteLine(
                context,
                "["
                + VerbText.PadNumber(member.Level, 2) + " " + code + "] "
                + VerbText.Pad(Capitalize(SendToCharacter.Pers(member)), 16) + " "
                + VerbText.PadNumber(member.Vitals.Hit, 4) + "/" + VerbText.PadNumber(member.Vitals.MaxHit, 4) + " hp "
                + VerbText.PadNumber(member.Vitals.Mana, 4) + "/" + VerbText.PadNumber(member.Vitals.MaxMana, 4) + " mana "
                + VerbText.PadNumber(member.Vitals.Move, 4) + "/" + VerbText.PadNumber(member.Vitals.MaxMove, 4) + " mv "
                + VerbText.PadNumber((int)member.Experience, 5) + " xp");
        }
    }

    private static string Capitalize(string text) =>
        text.Length == 0 ? text : string.Concat(char.ToUpperInvariant(text[0]).ToString(), text.AsSpan(1));

    private static bool EqualsIgnoreCase(ReadOnlySpan<char> value, string expected) =>
        value.Equals(expected, StringComparison.OrdinalIgnoreCase);
}
