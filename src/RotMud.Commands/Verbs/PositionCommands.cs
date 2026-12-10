// Ported from RoT 1.4 (rot14-src/src/act_move.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.Verbs;

/// <summary>
/// The five position verbs from <c>act_move.c</c>: <c>do_stand</c> (1189),
/// <c>do_rest</c> (1293), <c>do_sit</c> (1422), <c>do_sleep</c> (1536), and
/// <c>do_wake</c> (1613).
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// Each verb takes an optional furniture argument. A named piece must be in the room and must
/// carry the bit for that verb and preposition, and a piece already occupied to its
/// <c>value[0]</c> capacity refuses another body unless the character is already on it. The
/// occupied piece is remembered in <see cref="Character.On"/>, which is what
/// <c>hit_gain</c> and <c>mana_gain</c> read for their rate and what keeps the capacity check
/// honest.
/// </para>
/// <para>
/// Two source quirks are kept rather than corrected, both noted where they appear: the room
/// line of one <c>stand</c> branch says <c>on</c> where the actor's line says <c>in</c>, and one
/// <c>sit</c> room line says <c>at</c> where the actor's line says <c>on</c>.
/// </para>
/// <para>
/// Deferred: nothing of the five. The furniture itself is only honoured, never created, so an
/// area with no chairs simply takes the bare-ground branches.
/// </para>
/// </remarks>
public static class PositionCommands
{
    /// <summary>Runs <c>stand</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Optional furniture to stand at, on, or in.</param>
    public static void Stand(in CommandContext context, ReadOnlySpan<char> argument) =>
        StandUp(context, context.Character, argument);

    /// <summary>Runs <c>rest</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Optional furniture to rest at, on, or in.</param>
    public static void Rest(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;

        if (actor.Position == Positions.Fighting)
        {
            SendToCharacter.WriteLine(context, "You are already fighting!");
            return;
        }

        GameObject? furniture = FindFurniture(context, actor, argument, useCurrent: true);

        if (!argument.IsEmpty && furniture is null)
        {
            SendToCharacter.WriteLine(context, "You don't see that here.");
            return;
        }

        if (furniture is not null)
        {
            if ((furniture.ItemType & ItemTypes.Furniture) == 0
                || (furniture.Value[2]
                    & (FurnitureFlags.RestAt | FurnitureFlags.RestOn | FurnitureFlags.RestIn)) == 0)
            {
                SendToCharacter.WriteLine(context, "You can't rest on that.");
                return;
            }

            if (!ReferenceEquals(actor.On, furniture) && furniture.CountUsers() >= furniture.Value[0])
            {
                Act.Write(context, "There's no more room on $p.", ActTarget.ToChar, item: furniture);
                return;
            }

            actor.On = furniture;
        }

        switch (actor.Position)
        {
            case Positions.Sleeping:
                if (furniture is null)
                {
                    SendToCharacter.WriteLine(context, "You wake up and start resting.");
                    Act.Write(context, "$n wakes up and starts resting.", ActTarget.ToRoom);
                }
                else if ((furniture.Value[2] & FurnitureFlags.RestAt) != 0)
                {
                    Say(context, "You wake up and rest at $p.", "$n wakes up and rests at $p.", furniture);
                }
                else if ((furniture.Value[2] & FurnitureFlags.RestOn) != 0)
                {
                    Say(context, "You wake up and rest on $p.", "$n wakes up and rests on $p.", furniture);
                }
                else
                {
                    Say(context, "You wake up and rest in $p.", "$n wakes up and rests in $p.", furniture);
                }

                actor.Position = Positions.Resting;
                break;

            case Positions.Resting:
                SendToCharacter.WriteLine(context, "You are already resting.");
                break;

            case Positions.Standing:
                if (furniture is null)
                {
                    SendToCharacter.WriteLine(context, "You rest.");
                    Act.Write(context, "$n sits down and rests.", ActTarget.ToRoom);
                }
                else if ((furniture.Value[2] & FurnitureFlags.RestAt) != 0)
                {
                    Say(context, "You sit down at $p and rest.", "$n sits down at $p and rests.", furniture);
                }
                else if ((furniture.Value[2] & FurnitureFlags.RestOn) != 0)
                {
                    Say(context, "You sit on $p and rest.", "$n sits on $p and rests.", furniture);
                }
                else
                {
                    Say(context, "You rest in $p.", "$n rests in $p.", furniture);
                }

                actor.Position = Positions.Resting;
                break;

            case Positions.Sitting:
                if (furniture is null)
                {
                    SendToCharacter.WriteLine(context, "You rest.");
                    Act.Write(context, "$n rests.", ActTarget.ToRoom);
                }
                else if ((furniture.Value[2] & FurnitureFlags.RestAt) != 0)
                {
                    Say(context, "You rest at $p.", "$n rests at $p.", furniture);
                }
                else if ((furniture.Value[2] & FurnitureFlags.RestOn) != 0)
                {
                    Say(context, "You rest on $p.", "$n rests on $p.", furniture);
                }
                else
                {
                    Say(context, "You rest in $p.", "$n rests in $p.", furniture);
                }

                actor.Position = Positions.Resting;
                break;

            default:
                break;
        }
    }

    /// <summary>Runs <c>sit</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Optional furniture to sit at, on, or in.</param>
    public static void Sit(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;

        if (actor.Position == Positions.Fighting)
        {
            SendToCharacter.WriteLine(context, "Maybe you should finish this fight first?");
            return;
        }

        GameObject? furniture = FindFurniture(context, actor, argument, useCurrent: true);

        if (!argument.IsEmpty && furniture is null)
        {
            SendToCharacter.WriteLine(context, "You don't see that here.");
            return;
        }

        if (furniture is not null)
        {
            if ((furniture.ItemType & ItemTypes.Furniture) == 0
                || (furniture.Value[2]
                    & (FurnitureFlags.SitAt | FurnitureFlags.SitOn | FurnitureFlags.SitIn)) == 0)
            {
                SendToCharacter.WriteLine(context, "You can't sit on that.");
                return;
            }

            if (!ReferenceEquals(actor.On, furniture) && furniture.CountUsers() >= furniture.Value[0])
            {
                Act.Write(context, "There's no more room on $p.", ActTarget.ToChar, item: furniture);
                return;
            }

            actor.On = furniture;
        }

        switch (actor.Position)
        {
            case Positions.Sleeping:
                if (furniture is null)
                {
                    SendToCharacter.WriteLine(context, "You wake and sit up.");
                    Act.Write(context, "$n wakes and sits up.", ActTarget.ToRoom);
                }
                else if ((furniture.Value[2] & FurnitureFlags.SitAt) != 0)
                {
                    Say(context, "You wake and sit at $p.", "$n wakes and sits at $p.", furniture);
                }
                else if ((furniture.Value[2] & FurnitureFlags.SitOn) != 0)
                {
                    // The source's room line says "at" while the actor's says "on".
                    Say(context, "You wake and sit on $p.", "$n wakes and sits at $p.", furniture);
                }
                else
                {
                    Say(context, "You wake and sit in $p.", "$n wakes and sits in $p.", furniture);
                }

                actor.Position = Positions.Sitting;
                break;

            case Positions.Resting:
                if (furniture is null)
                {
                    SendToCharacter.WriteLine(context, "You stop resting.");
                }
                else if ((furniture.Value[2] & FurnitureFlags.SitAt) != 0)
                {
                    Say(context, "You sit at $p.", "$n sits at $p.", furniture);
                }
                else if ((furniture.Value[2] & FurnitureFlags.SitOn) != 0)
                {
                    Say(context, "You sit on $p.", "$n sits on $p.", furniture);
                }

                // The source has no "sit in" branch here, so standing up from a bed is silent.
                actor.Position = Positions.Sitting;
                break;

            case Positions.Sitting:
                SendToCharacter.WriteLine(context, "You are already sitting down.");
                break;

            case Positions.Standing:
                if (furniture is null)
                {
                    SendToCharacter.WriteLine(context, "You sit down.");
                    Act.Write(context, "$n sits down on the ground.", ActTarget.ToRoom);
                }
                else if ((furniture.Value[2] & FurnitureFlags.SitAt) != 0)
                {
                    Say(context, "You sit down at $p.", "$n sits down at $p.", furniture);
                }
                else if ((furniture.Value[2] & FurnitureFlags.SitOn) != 0)
                {
                    Say(context, "You sit on $p.", "$n sits on $p.", furniture);
                }
                else
                {
                    Say(context, "You sit down in $p.", "$n sits down in $p.", furniture);
                }

                actor.Position = Positions.Sitting;
                break;

            default:
                break;
        }
    }

    /// <summary>Runs <c>sleep</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Optional furniture to sleep at, on, or in.</param>
    public static void Sleep(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;

        switch (actor.Position)
        {
            case Positions.Sleeping:
                SendToCharacter.WriteLine(context, "You are already sleeping.");
                break;

            case Positions.Resting:
            case Positions.Sitting:
            case Positions.Standing:
                if (argument.IsEmpty && actor.On is null)
                {
                    SendToCharacter.WriteLine(context, "You go to sleep.");
                    Act.Write(context, "$n goes to sleep.", ActTarget.ToRoom);
                    actor.Position = Positions.Sleeping;
                    break;
                }

                GameObject? furniture = FindFurniture(context, actor, argument, useCurrent: true);

                if (furniture is null)
                {
                    SendToCharacter.WriteLine(context, "You don't see that here.");
                    return;
                }

                if (furniture.ItemType != ItemTypes.Furniture
                    || (furniture.Value[2]
                        & (FurnitureFlags.SleepOn | FurnitureFlags.SleepIn | FurnitureFlags.SleepAt)) == 0)
                {
                    SendToCharacter.WriteLine(context, "You can't sleep on that!");
                    return;
                }

                if (!ReferenceEquals(actor.On, furniture) && furniture.CountUsers() >= furniture.Value[0])
                {
                    Act.Write(context, "There is no room on $p for you.", ActTarget.ToChar, item: furniture);
                    return;
                }

                actor.On = furniture;

                if ((furniture.Value[2] & FurnitureFlags.SleepAt) != 0)
                {
                    Say(context, "You go to sleep at $p.", "$n goes to sleep at $p.", furniture);
                }
                else if ((furniture.Value[2] & FurnitureFlags.SleepOn) != 0)
                {
                    Say(context, "You go to sleep on $p.", "$n goes to sleep on $p.", furniture);
                }
                else
                {
                    Say(context, "You go to sleep in $p.", "$n goes to sleep in $p.", furniture);
                }

                actor.Position = Positions.Sleeping;
                break;

            case Positions.Fighting:
                SendToCharacter.WriteLine(context, "You are already fighting!");
                break;

            default:
                break;
        }
    }

    /// <summary>Runs <c>wake</c>, which stands the actor up when aimed at nobody.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Optional character to wake.</param>
    public static void Wake(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;
        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out _);

        if (name.IsEmpty)
        {
            StandUp(context, actor, default);
            return;
        }

        if (!actor.IsAwake)
        {
            SendToCharacter.WriteLine(context, "You are asleep yourself!");
            return;
        }

        Character? victim = RoomSearch.FindCharacter(context, actor.InRoom, name);

        if (victim is null)
        {
            SendToCharacter.WriteLine(context, "They aren't here.");
            return;
        }

        if (victim.IsAwake)
        {
            Act.Write(context, "$N is already awake.", ActTarget.ToChar, victim);
            return;
        }

        if ((victim.AffectedBy & AffectedBy.Sleep) != 0)
        {
            Act.Write(context, "You can't wake $M!", ActTarget.ToChar, victim);
            return;
        }

        Act.Write(context, "$n wakes you.", ActTarget.ToVictim, victim);
        StandUp(context.For(victim), victim, default);
    }

    /// <summary>
    /// The <c>do_stand</c> body, shared with <c>do_wake</c>, which stands the sleeper up.
    /// </summary>
    /// <param name="context">Context of the character standing.</param>
    /// <param name="actor">Character standing.</param>
    /// <param name="argument">Optional furniture to stand at, on, or in.</param>
    private static void StandUp(in CommandContext context, Character actor, ReadOnlySpan<char> argument)
    {
        GameObject? furniture = null;

        if (!argument.IsEmpty)
        {
            if (actor.Position == Positions.Fighting)
            {
                SendToCharacter.WriteLine(context, "Maybe you should finish fighting first?");
                return;
            }

            furniture = FindFurniture(context, actor, argument, useCurrent: false);

            if (furniture is null)
            {
                SendToCharacter.WriteLine(context, "You don't see that here.");
                return;
            }

            if (furniture.ItemType != ItemTypes.Furniture
                || (furniture.Value[2]
                    & (FurnitureFlags.StandAt | FurnitureFlags.StandOn | FurnitureFlags.StandIn)) == 0)
            {
                SendToCharacter.WriteLine(context, "You can't seem to find a place to stand.");
                return;
            }

            if (!ReferenceEquals(actor.On, furniture) && furniture.CountUsers() >= furniture.Value[0])
            {
                Act.Write(context, "There's no room to stand on $p.", ActTarget.ToChar, item: furniture);
                return;
            }

            actor.On = furniture;
        }

        switch (actor.Position)
        {
            case Positions.Sleeping:
                if ((actor.AffectedBy & AffectedBy.Sleep) != 0)
                {
                    SendToCharacter.WriteLine(context, "You can't wake up!");
                    return;
                }

                if (furniture is null)
                {
                    SendToCharacter.WriteLine(context, "You wake and stand up.");
                    Act.Write(context, "$n wakes and stands up.", ActTarget.ToRoom);
                    actor.On = null;
                }
                else if ((furniture.Value[2] & FurnitureFlags.StandAt) != 0)
                {
                    Say(context, "You wake and stand at $p.", "$n wakes and stands at $p.", furniture);
                }
                else if ((furniture.Value[2] & FurnitureFlags.StandOn) != 0)
                {
                    Say(context, "You wake and stand on $p.", "$n wakes and stands on $p.", furniture);
                }
                else
                {
                    Say(context, "You wake and stand in $p.", "$n wakes and stands in $p.", furniture);
                }

                actor.Position = Positions.Standing;
                LookCommand.Execute(context, "auto");
                break;

            case Positions.Resting:
            case Positions.Sitting:
                if (furniture is null)
                {
                    SendToCharacter.WriteLine(context, "You stand up.");
                    Act.Write(context, "$n stands up.", ActTarget.ToRoom);
                    actor.On = null;
                }
                else if ((furniture.Value[2] & FurnitureFlags.StandAt) != 0)
                {
                    Say(context, "You stand at $p.", "$n stands at $p.", furniture);
                }
                else if ((furniture.Value[2] & FurnitureFlags.StandOn) != 0)
                {
                    Say(context, "You stand on $p.", "$n stands on $p.", furniture);
                }
                else
                {
                    // The source's room line says "on" while the actor's says "in".
                    Say(context, "You stand in $p.", "$n stands on $p.", furniture);
                }

                actor.Position = Positions.Standing;
                break;

            case Positions.Standing:
                SendToCharacter.WriteLine(context, "You are already standing.");
                break;

            case Positions.Fighting:
                SendToCharacter.WriteLine(context, "You are already fighting!");
                break;

            default:
                break;
        }
    }

    /// <summary>
    /// Resolves the furniture argument, the <c>get_obj_list</c> call each of these verbs makes.
    /// </summary>
    /// <param name="context">Command context.</param>
    /// <param name="actor">Character acting.</param>
    /// <param name="argument">Word the player typed, or empty.</param>
    /// <param name="useCurrent">
    /// Whether an empty argument falls back to the piece already occupied, which
    /// <c>rest</c>, <c>sit</c>, and <c>sleep</c> do and <c>stand</c> does not.
    /// </param>
    /// <returns>The named object, the occupied one, or null.</returns>
    /// <remarks>
    /// An empty argument is not an error here: the caller prints
    /// <c>You don't see that here.</c> only when a name was given, so this returns null for
    /// both "nothing named and nothing occupied" and "named but absent" and lets each caller
    /// decide.
    /// </remarks>
    private static GameObject? FindFurniture(
        in CommandContext context,
        Character actor,
        ReadOnlySpan<char> argument,
        bool useCurrent)
    {
        if (!argument.IsEmpty)
        {
            return ObjectSearch.FindInList(actor, actor.InRoom?.Contents, argument);
        }

        return useCurrent ? actor.On : null;
    }

    /// <summary>Writes the actor's line and the room's line for one furniture branch.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="toChar">Line the actor reads.</param>
    /// <param name="toRoom">Line the room reads.</param>
    /// <param name="furniture">Furniture named by <c>$p</c>.</param>
    private static void Say(
        in CommandContext context,
        ReadOnlySpan<char> toChar,
        ReadOnlySpan<char> toRoom,
        GameObject furniture)
    {
        Act.Write(context, toChar, ActTarget.ToChar, item: furniture);
        Act.Write(context, toRoom, ActTarget.ToRoom, item: furniture);
    }
}
