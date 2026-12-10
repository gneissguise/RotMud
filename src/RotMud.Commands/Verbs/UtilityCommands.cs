// Ported from RoT 1.4 (rot14-src/src/act_comm.c, rot14-src/src/fight.c,
// rot14-src/src/act_wiz.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Combat;
using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Commands.MobProg;
using RotMud.Core.Combat;
using RotMud.Core.Domain;

namespace RotMud.Commands.Verbs;

/// <summary>
/// Four small verbs with nothing in common but their size: <c>rent</c> and <c>qui</c> from
/// <c>act_comm.c</c>, <c>surrender</c> from <c>fight.c</c>, and <c>quest</c> from
/// <c>act_wiz.c</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// <c>rent</c> and <c>qui</c> exist to be refused: the first because this engine saves and quits
/// rather than renting, the second because a half-typed <c>quit</c> should not drop a player's
/// connection. Both refusals are the source's.
/// </para>
/// <para>
/// <c>surrender</c> ends the fight and then gives the opponent a free swing, which is the
/// source's way of making cowardice cost something. A mobile with a surrender trigger may spare
/// the player instead; the port has no MobProgs yet, so the swing always lands.
/// </para>
/// <para>
/// <c>quest</c> is a two-sided switch: an immortal turns the world's quest flag on and off, and a
/// player joins the running quest by setting their own flag.
/// </para>
/// </remarks>
public static class UtilityCommands
{
    /// <summary>Refusal printed by <c>rent</c>.</summary>
    public const string NoRentLine = "There is no rent here.  Just save and quit.";

    /// <summary>Refusal printed by <c>qui</c>.</summary>
    public const string SpellItOutLine = "If you want to QUIT, you have to spell it out.";

    /// <summary>Refusal for <c>surrender</c> when not fighting.</summary>
    public const string NotFightingLine = "But you're not fighting!";

    /// <summary>Line an opponent leaves when they ignore a surrender.</summary>
    public const string IgnoredLine = "$N seems to ignore your cowardly act!";

    /// <summary>Runs <c>rent</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored.</param>
    public static void Rent(in CommandContext context, ReadOnlySpan<char> argument)
    {
        _ = argument;

        SendToCharacter.WriteLine(context, NoRentLine);
    }

    /// <summary>Runs <c>qui</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored.</param>
    public static void QuitAbbreviated(in CommandContext context, ReadOnlySpan<char> argument)
    {
        _ = argument;

        SendToCharacter.WriteLine(context, SpellItOutLine);
    }

    /// <summary>Runs <c>surrender</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored, as in the source.</param>
    public static void Surrender(in CommandContext context, ReadOnlySpan<char> argument)
    {
        _ = argument;

        Character actor = context.Character;

        if (actor.Fighting is not Character mobile)
        {
            SendToCharacter.WriteLine(context, NotFightingLine);
            return;
        }

        Act.Write(context, "You surrender to $N!", ActTarget.ToChar, mobile);
        Act.Write(context, "$n surrenders to you!", ActTarget.ToVictim, mobile);
        Act.Write(context, "$n tries to surrender to $N!", ActTarget.ToNotVictim, mobile);

        Fight fight = new(context.World, context.Sink, context.Generator);

        fight.StopFighting(actor, true);

        if (!actor.IsNpc && mobile.IsNpc)
        {
            // A mobile that has a surrender program decides for itself; one that does not, or
            // whose program did not fire, takes a free swing at the coward.
            if (!Triggers.Has(mobile, MobProgTrigger.Surr)
                || !Triggers.Percent(context, mobile, actor, null, null, MobProgTrigger.Surr))
            {
                Act.Write(context, IgnoredLine, ActTarget.ToChar, mobile);
                fight.MultiHit(mobile, actor, AttackTable.TypeUndefined);
            }
        }
    }

    /// <summary>Runs <c>quest</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Nothing, or <c>on</c> and <c>off</c> for an immortal.</param>
    public static void Quest(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;

        ReadOnlySpan<char> word = ArgumentReader.Word(argument, out _);

        if (word.IsEmpty || !actor.IsImmortal)
        {
            Join(context, actor);
            return;
        }

        if (word.Equals("on", StringComparison.OrdinalIgnoreCase))
        {
            if (context.World.GlobalQuest)
            {
                SendToCharacter.WriteLine(context, "The global quest flag is already on.");
                return;
            }

            context.World.GlobalQuest = true;
            SendToCharacter.WriteLine(context, "The global quest flag is now on.");
            return;
        }

        if (word.Equals("off", StringComparison.OrdinalIgnoreCase))
        {
            if (!context.World.GlobalQuest)
            {
                SendToCharacter.WriteLine(context, "The global quest flag is not on.");
                return;
            }

            context.World.GlobalQuest = false;

            foreach (Character other in context.World.Characters)
            {
                other.OnQuest = false;
            }

            SendToCharacter.WriteLine(context, "The global quest flag is now off.");
            return;
        }

        Join(context, actor);
    }

    private static void Join(in CommandContext context, Character actor)
    {
        if (!context.World.GlobalQuest)
        {
            SendToCharacter.WriteLine(context, "There is no quest in progress.");
            return;
        }

        if (actor.OnQuest)
        {
            SendToCharacter.WriteLine(context, "You'll have to wait till the quest is over.");
            return;
        }

        actor.OnQuest = true;
        SendToCharacter.WriteLine(context, "Your quest flag is now on.");
    }
}
