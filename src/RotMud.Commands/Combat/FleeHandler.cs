// Ported from RoT 1.4 (rot14-src/src/fight.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Interp;
using RotMud.Commands.Progression;
using RotMud.Commands.Verbs;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Progression;

namespace RotMud.Commands.Combat;

/// <summary>The <c>do_flee</c> step and the danger it leaves behind.</summary>
internal sealed class FleeHandler
{
    private readonly Fight _fight;
    private readonly Random _random;

    internal FleeHandler(Fight fight, Random random)
    {
        ArgumentNullException.ThrowIfNull(fight);
        ArgumentNullException.ThrowIfNull(random);

        _fight = fight;
        _random = random;
    }

    /// <summary>
    /// Runs away, the <c>do_flee</c> body from <c>fight.c:4619</c>.
    /// </summary>
    /// <param name="actor">Character fleeing.</param>
    /// <exception cref="ArgumentNullException"><paramref name="actor"/> is null.</exception>
    /// <remarks>
    /// Up to six doors are tried; a closed door, a dazed character, or a room mobiles may not
    /// enter all fail the attempt. A successful escape costs a tenth of experience, and a
    /// player fight that the fleeing side started costs a quarter of their hit points to the
    /// wrath of Thoth instead.
    /// </remarks>
    public void Flee(Character actor)
    {
        ArgumentNullException.ThrowIfNull(actor);

        CommandContext context = _fight.ContextFor(actor);

        if (actor.Fighting is not Character victim)
        {
            if (actor.Position == Positions.Fighting)
            {
                actor.Position = Positions.Standing;
            }

            SendToCharacter.WriteLine(context, "You aren't fighting anyone.");
            return;
        }

        if (actor.InRoom is not Room from)
        {
            return;
        }

        for (int attempt = 0; attempt < 6; attempt++)
        {
            int door = Roll.Bits(_random, 3);
            Exit? exit = from.Exits[door];

            if (exit?.ToRoom is not Room destination
                || (exit.Flags & ExitFlags.Closed) != 0
                || Roll.Range(_random, 0, actor.Daze) != 0
                || (actor.IsNpc && (destination.Flags & RoomFlags.NoMob) != 0))
            {
                continue;
            }

            MovementCommands.Move(context, door, quiet: false);

            if (ReferenceEquals(actor.InRoom, from))
            {
                continue;
            }

            Act.WriteToRoom(context, from, "$n has {Yfled{x!", ActTarget.ToRoom);

            if (!actor.IsNpc)
            {
                SendToCharacter.WriteLine(context, "{BYou {Yflee{B from combat!{x");

                bool thief = actor.Class == 2 || actor.Class == Levels.TierClassMinimum + 1;

                if (thief && Roll.Percent(_random) < 3 * (actor.Level / 2))
                {
                    if (victim.IsNpc || !actor.Attacker)
                    {
                        SendToCharacter.WriteLine(context, "You {Ysnuck away{x safely.");
                    }
                    else
                    {
                        SendToCharacter.WriteLine(
                            context,
                            "You feel something singe your butt on the way out.");
                        Act.Write(
                            context,
                            "$n is nearly {Yzapped{x in the butt by a lightning bolt from above!",
                            ActTarget.ToRoom);
                        actor.Vitals.Hit = (short)Math.Max(0, actor.Vitals.Hit - (actor.Vitals.Hit / 8));
                    }
                }
                else
                {
                    if (!victim.IsNpc && actor.Attacker)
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

                    SendToCharacter.WriteLine(context, "You lost 10 exp.");
                    Experience.Grant(actor, -10, _random);
                }
            }

            _fight.StopFighting(actor, true);
            return;
        }

        SendToCharacter.WriteLine(context, "{z{CPANIC!{x{B You couldn't escape!{x");
    }
}
