// Ported from RoT 1.4 (rot14-src/src/act_move.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Combat;
using RotMud.Commands.Comm;
using RotMud.Commands.Interp;
using RotMud.Commands.Progression;
using RotMud.Core.Combat;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.Verbs;

/// <summary>
/// The <c>do_recall</c> port from <c>act_move.c:1708</c>: the prayer that takes a character
/// home.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// Three destinations, in this order of precedence: a clan hall for a clanned character whose
/// hall is not the altar, the evil temple for an evil character, and the ordinary temple for
/// everybody else. The prayer is public, so the room sees the character leave whether or not it
/// works.
/// </para>
/// <para>
/// Recalling out of a fight costs experience and, for a player who was the aggressor against
/// another player, a quarter of their hit points: the source's lightning bolt from Thoth. The
/// skill roll only decides whether the escape works at all.
/// </para>
/// </remarks>
public static class RecallCommand
{
    /// <summary>Experience lost for recalling out of a fight with a live connection.</summary>
    public const int LinkedExperienceLoss = 25;

    /// <summary>Experience lost when a linkless character recalls out of a fight.</summary>
    public const int UnlinkedExperienceLoss = 50;

    /// <summary>Skill percentage under which a recall out of combat fails.</summary>
    public const int FailurePercent = 80;

    /// <summary>Improvement chance for a failed attempt.</summary>
    private const int FailureImprovement = 6;

    /// <summary>Improvement chance for a successful attempt.</summary>
    private const int SuccessImprovement = 4;

    /// <summary><c>gsn_recall</c>.</summary>
    private static readonly int GsnRecall = SkillTable.Lookup("recall");

    /// <summary>Runs <c>recall</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored, as in the source.</param>
    public static void Execute(in CommandContext context, ReadOnlySpan<char> argument)
    {
        _ = argument;

        Character actor = context.Character;

        if (actor.IsNpc && (actor.Act & ActFlags.Pet) == 0)
        {
            SendToCharacter.WriteLine(context, "Only players can recall.");
            return;
        }

        Act.Write(context, "$n prays for transportation!", ActTarget.ToRoom);

        Room? location = Destination(context, actor);

        if (location is null)
        {
            SendToCharacter.WriteLine(context, "You are completely lost.");
            return;
        }

        if (ReferenceEquals(actor.InRoom, location))
        {
            return;
        }

        bool barred = actor.InRoom is Room current
            && ((current.Flags & RoomFlags.NoRecall) != 0 || (actor.AffectedBy & AffectedBy.Curse) != 0);

        if (barred && actor.Level <= Levels.Hero)
        {
            Act.Write(context, "$G has forsaken you.", ActTarget.ToChar);
            return;
        }

        if (actor.Fighting is Character victim)
        {
            int skill = CombatMath.SkillPercent(actor, GsnRecall);

            if (Roll.Percent(context.Generator) < (FailurePercent * skill / 100))
            {
                SkillImprove.Check(context, actor, GsnRecall, false, FailureImprovement);
                RotMud.Commands.Comm.Comm.WaitState(actor, 4);
                SendToCharacter.WriteLine(context, "You failed!.");
                return;
            }

            int loss = LinkedExperienceLoss;

            actor.Experience -= loss;
            SkillImprove.Check(context, actor, GsnRecall, true, SuccessImprovement);

            SendToCharacter.Write(context, "You recall from combat!  You lose ");
            SendToCharacter.Write(context, VerbText.Number(loss));
            SendToCharacter.WriteLine(context, " exps.");

            if (!actor.IsNpc && !victim.IsNpc && actor.Attacker)
            {
                SendToCharacter.WriteLine(
                    context,
                    "The {RWrath of Thoth {YZAPS{x your butt on the way out!");
                Act.Write(
                    context,
                    "$n is {Yzapped{x in the butt by a lightning bolt from above!",
                    ActTarget.ToRoom);

                actor.Vitals.Hit = (short)Math.Max(0, actor.Vitals.Hit - (actor.Vitals.Hit / 4));
            }

            new Fight(context.World, context.Sink, context.Generator).StopFighting(actor, true);
        }

        actor.Vitals.Move = (short)(actor.Vitals.Move * 3 / 4);

        Act.Write(context, "$n disappears.", ActTarget.ToRoom);

        if (actor.InRoom is Room origin)
        {
            // A recall is not a step through an exit, so the trail records no destination: the
            // source stores a bare zero there, which is what makes `track` report a vanished
            // trail instead of a direction.
            actor.RecordTrack(origin.Vnum, 0, flying: false);
        }

        actor.LeaveRoom();
        location.AddCharacter(actor);
        Act.Write(context, "$n appears in the room.", ActTarget.ToRoom);
        LookCommand.Execute(context, "auto");

        if (actor.Pet is Character pet)
        {
            // The source calls itself with the pet as the actor, so the pet prays, moves, and
            // looks through exactly the same code.
            Execute(context.For(pet), []);
        }
    }

    internal static Room? Destination(in CommandContext context, Character actor)
    {
        int fallen = actor.Alignment < 0 ? RoomVnums.TempleEvil : RoomVnums.Temple;

        // A pet inherits its master's hall, which is the one extra destination the source adds.
        int clan = actor.IsNpc ? actor.Master?.Clan ?? 0 : actor.Clan;
        int twitOwner = actor.IsNpc ? actor.Master?.Level ?? 0 : actor.Level;

        bool twit = actor.IsNpc
            ? actor.Master is Character master && (master.Act & (ActFlags)PlayerFlags.Twit) != 0
            : (actor.Act & (ActFlags)PlayerFlags.Twit) != 0;

        if (clan > 0
            && !twit
            && ClanTable.At(clan).Hall != RoomVnums.Altar
            && context.World.GetRoom(ClanTable.At(clan).Hall) is Room hall)
        {
            return hall;
        }

        return context.World.GetRoom(fallen);
    }

}
