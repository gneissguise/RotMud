// Ported from RoT 1.4 (rot14-src/src/act_info.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Combat;
using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Commands.Progression;
using RotMud.Core.Combat;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.Verbs;

/// <summary>
/// The two awareness skills: <c>do_peek</c> (<c>act_info.c:638</c>) and <c>do_track</c>
/// (<c>act_info.c:3046</c>).
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// <c>peek</c> is a skill roll that reads another character's inventory, and it is deliberately
/// loud about being noticed: a victim who can see the peeker is told somebody is peering at
/// them, which is the only warning the target gets.
/// </para>
/// <para>
/// <c>track</c> reads the ring of rooms every step records. It walks the world twice, players
/// first and then mobiles within the same area, and it charges movement either way: a failed
/// roll still costs half the step, so a hunt is never free.
/// </para>
/// </remarks>
public static class AwarenessCommands
{
    private const int ImprovementMultiplier = 4;

    private const int TrackMultiplier = 1;

    /// <summary><c>gsn_peek</c>.</summary>
    private static readonly int GsnPeek = SkillTable.Lookup("peek");

    /// <summary><c>gsn_track</c>.</summary>
    private static readonly int GsnTrack = SkillTable.Lookup("track");

    /// <summary>Runs <c>peek</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Name of somebody in the room.</param>
    public static void Peek(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;

        if (actor.IsNpc)
        {
            return;
        }

        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out _);

        if (name.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Peek at who?");
            return;
        }

        if (RoomSearch.FindCharacter(context, actor.InRoom, name) is not Character victim)
        {
            SendToCharacter.WriteLine(context, "They aren't here.");
            return;
        }

        if (ReferenceEquals(victim, actor))
        {
            InventoryCommand.Execute(context, []);
            return;
        }

        if (Visibility.CanSee(victim, actor, context.World)
            && TrustResolver.Resolve(victim) >= actor.GhostLevel)
        {
            Act.Write(context, "$n peers intently at you.", ActTarget.ToVictim, victim);
            Act.Write(context, "$n peers intently at $N.", ActTarget.ToNotVictim, victim);
        }

        if (Roll.Percent(context.Generator) < CombatMath.SkillPercent(actor, GsnPeek))
        {
            SendToCharacter.WriteLine(context, "");
            SendToCharacter.WriteLine(context, "{GYou peek at the inventory:{x");

            int shown = 0;

            for (GameObject? item = victim.Carrying; item is not null; item = item.NextContent)
            {
                if (!Visibility.CanSeeObject(actor, item))
                {
                    continue;
                }

                SendToCharacter.WriteLine(context, item.ShortDescription);
                shown++;
            }

            if (shown == 0)
            {
                SendToCharacter.WriteLine(context, "Nothing.");
            }

            SkillImprove.Check(context, actor, GsnPeek, true, ImprovementMultiplier);
            return;
        }

        SendToCharacter.WriteLine(context, "{RYou fail to see anything.{x");
        SkillImprove.Check(context, actor, GsnPeek, false, 2);
    }

    /// <summary>Runs <c>track</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Name of the character to follow.</param>
    public static void Track(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;

        int chance = CombatMath.SkillPercent(actor, GsnTrack);

        if (chance == 0)
        {
            SendToCharacter.WriteLine(context, "You don't know how to track.");
            return;
        }

        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out _);

        if (name.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Track whom?");
            return;
        }

        if (actor.InRoom is not Room room)
        {
            return;
        }

        int step = MovementCost(room);

        if (actor.Vitals.Move < step)
        {
            SendToCharacter.WriteLine(context, "You are too exhausted.");
            return;
        }

        if (Roll.Percent(context.Generator) < 100 - chance)
        {
            WriteNoTracks(context, name);
            SkillImprove.Check(context, actor, GsnTrack, false, TrackMultiplier);
            ChargeForFailure(actor, step);
            return;
        }

        // Players first, then mobiles in the same area, which are two separate passes in the
        // source because a player anywhere in the world is worth reporting and a mobile is only
        // worth reporting from inside its own area.
        foreach (Character victim in context.World.Characters)
        {
            if (victim.IsNpc
                || victim.InRoom is null
                || !Visibility.CanSee(actor, victim, context.World)
                || !KeywordResolver.IsName(name, victim.Name))
            {
                continue;
            }

            Follow(context, actor, room, victim, step);
            return;
        }

        foreach (Character victim in context.World.Characters)
        {
            if (!victim.IsNpc
                || victim.InRoom is null
                || !ReferenceEquals(victim.InRoom.Area, room.Area)
                || !Visibility.CanSee(actor, victim, context.World)
                || !KeywordResolver.IsName(name, victim.Name))
            {
                continue;
            }

            Follow(context, actor, room, victim, step);
            return;
        }

        WriteNoTracks(context, name);
        SkillImprove.Check(context, actor, GsnTrack, false, TrackMultiplier);
        ChargeForFailure(actor, step);
    }

    /// <summary>
    /// Reports where one tracked character went, the shared tail of both passes.
    /// </summary>
    /// <param name="context">Command context.</param>
    /// <param name="actor">Character tracking.</param>
    /// <param name="room">Room the tracker stands in.</param>
    /// <param name="victim">Character being followed.</param>
    /// <param name="step">Movement a full trail costs.</param>
    private static void Follow(
        in CommandContext context,
        Character actor,
        Room room,
        Character victim,
        int step)
    {
        if (victim.InRoom is Room victimRoom && victimRoom.Vnum == room.Vnum)
        {
            Act.Write(context, "The tracks end right under $S feet.", ActTarget.ToChar, victim);
            return;
        }

        for (int index = 0; index < Character.TrackingLength; index++)
        {
            if (victim.TrackFrom[index] != room.Vnum)
            {
                continue;
            }

            foreach (Exit? exit in room.Exits)
            {
                if (exit?.ToRoom is not Room destination)
                {
                    continue;
                }

                if (destination.Vnum == victim.TrackTo[index])
                {
                    SendToCharacter.Write(context, "Some tracks lead off to the ");
                    SendToCharacter.Write(context, Directions.Name(exit.Direction));
                    SendToCharacter.WriteLine(context, ".");

                    SkillImprove.Check(context, actor, GsnTrack, true, TrackMultiplier);
                    actor.Vitals.Move = (short)Math.Max(0, actor.Vitals.Move - step);
                    return;
                }
            }

            Act.Write(context, "$N seems to have vanished here.", ActTarget.ToChar, victim);
            SkillImprove.Check(context, actor, GsnTrack, true, TrackMultiplier);
            actor.Vitals.Move = (short)Math.Max(0, actor.Vitals.Move - step);
            return;
        }

        Act.Write(context, "You can find no recent tracks for $N.", ActTarget.ToChar, victim);
        SkillImprove.Check(context, actor, GsnTrack, false, TrackMultiplier);
        ChargeForFailure(actor, step);
    }

    private static void WriteNoTracks(in CommandContext context, ReadOnlySpan<char> name)
    {
        SendToCharacter.Write(context, "You can find no recent tracks for ");
        SendToCharacter.Write(context, name);
        SendToCharacter.WriteLine(context, ".");
    }

    private static void ChargeForFailure(Character actor, int step) =>
        actor.Vitals.Move = (short)Math.Max(0, actor.Vitals.Move - (step / 2));

    /// <summary>
    /// What one step costs to track, the <c>movement_loss</c> table read by terrain.
    /// </summary>
    /// <param name="room">Room being searched.</param>
    /// <returns>Movement points.</returns>
    private static int MovementCost(Room room) =>
        Sectors.MovementLoss(room.Prototype.SectorType);
}
