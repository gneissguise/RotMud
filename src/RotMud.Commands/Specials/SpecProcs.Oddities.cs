// Ported from RoT 1.4 (rot14-src/src/special.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using SpellBook = RotMud.Commands.Spells.Spells;
using RotMud.Commands.Combat;
using RotMud.Commands.Comm;
using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Commands.Spells;
using RotMud.Commands.Verbs;
using RotMud.Core.Combat;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Money;

namespace RotMud.Commands.Specials;

/// <summary>
/// The twenty five mobile special procedures of <c>special.c</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// A procedure is offered the mobile once per <c>PULSE_MOBILE</c>, after the charmed and
/// empty-area checks and before the scavenge and wander rolls, and answers whether the mobile
/// is done for the pulse. Returning true is what stops a dragon from wandering off mid-fight:
/// the breath itself does not touch the mobile's position.
/// </para>
/// <para>
/// The families are as the source wrote them. Six breed of dragon share one body
/// (<see cref="Dragon"/>) and five casters share one shape (pick a roll, pick a spell, mind the
/// level floor). The rest are one-off oddities: a mayor walking a hard-coded route, a dog
/// relieving itself, a troll and an ogre goading each other into a brawl.
/// </para>
/// </remarks>
public static partial class SpecProcs
{
    /// <summary>Runs <c>spec_patrolman</c>: break up the fight, or blow the whistle.</summary>
    /// <param name="context">Ambient state.</param>
    /// <returns>Whether the patrolman acted.</returns>
    /// <remarks>
    /// The mobile's own kind is spared, so two patrolmen in one room do not arrest each other.
    /// The whistle is a neck slot and sends its line to everybody elsewhere in the area, which
    /// is the only proc in the file that talks to a different room.
    /// </remarks>
    private static bool Patrolman(in SpecContext context)
    {
        Character actor = context.Mobile;

        if (!IsFree(actor))
        {
            return false;
        }

        Character? victim = null;
        int count = 0;

        for (Character? other = actor.InRoom!.People; other is not null; other = other.NextInRoom)
        {
            if (ReferenceEquals(other, actor))
            {
                continue;
            }

            if (other.Fighting is not null)
            {
                if (Roll.Range(context.Random, 0, count) == 0)
                {
                    victim = other.Level > other.Fighting.Level ? other : other.Fighting;
                }

                count++;
            }
        }

        if (victim is null
            || (victim.IsNpc && victim.Prototype?.SpecFun == actor.Prototype?.SpecFun))
        {
            return false;
        }

        // Both neck slots are searched, so a scarf in the first does not hide the whistle in
        // the second, which is what the source's two term test does.
        GameObject? whistle = FindWhistle(actor);

        if (whistle is not null)
        {
            Act.Write(context.Commands, "You blow down hard on $p.", ActTarget.ToChar, null, whistle);
            Act.Write(context.Commands, "$n blows on $p, ***WHEEEEEEEEEEEET***", ActTarget.ToRoom, null, whistle);

            Room room = actor.InRoom;

            foreach (Character other in context.World.Characters)
            {
                if (other.InRoom is not Room here)
                {
                    continue;
                }

                if (!ReferenceEquals(here, room) && ReferenceEquals(here.Area, room.Area))
                {
                    SendToCharacter.WriteLine(context.Commands.For(other), "You hear a shrill whistling sound.");
                }
            }
        }

        switch (Roll.Range(context.Random, 0, 6))
        {
            case 0:
                Act.Write(context.Commands, "$n yells '{aAll roit! All roit! break it up!{x'", ActTarget.ToAll, victim);
                break;

            case 1:
                Act.Write(
                    context.Commands,
                    "$n says '{aSociety's to blame, but what's a bloke to do?{x'",
                    ActTarget.ToAll,
                    victim);
                break;

            case 2:
                Act.Write(
                    context.Commands,
                    "$n mumbles '{abloody kids will be the death of us all.{x'",
                    ActTarget.ToAll,
                    victim);
                break;

            case 3:
                Act.Write(context.Commands, "$n shouts '{aStop that! Stop that!{T' and attacks.", ActTarget.ToAll, victim);
                break;

            case 4:
                Act.Write(context.Commands, "$n pulls out his billy and goes to work.", ActTarget.ToAll, victim);
                break;

            case 5:
                Act.Write(
                    context.Commands,
                    "$n sighs in resignation and proceeds to break up the fight.",
                    ActTarget.ToAll,
                    victim);
                break;

            case 6:
                Act.Write(context.Commands, "$n says '{aSettle down, you hooligans!{x'", ActTarget.ToAll, victim);
                break;

            default:
                break;
        }

        Brawl(context, victim);
        return true;
    }

    /// <summary>Runs <c>spec_dog_pee</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <returns>Whether the dog relieved itself on somebody.</returns>
    private static bool DogPee(in SpecContext context)
    {
        Character actor = context.Mobile;

        if (!actor.IsAwake)
        {
            return false;
        }

        Character? victim = null;

        for (Character? other = actor.InRoom?.People; other is not null; other = other.NextInRoom)
        {
            if (!ReferenceEquals(other, actor)
                && Visibility.CanSee(actor, other, context.World)
                && Roll.Bits(context.Random, 1) == 0
                && !other.IsNpc)
            {
                victim = other;
                break;
            }
        }

        if (victim is null)
        {
            return false;
        }

        if (Roll.Bits(context.Random, 3) != 2)
        {
            return false;
        }

        Act.Write(
            context.Commands,
            "$n lifts $s hind leg, and pees on $N's feet.",
            ActTarget.ToNotVictim,
            victim);

        Act.Write(
            context.Commands,
            "$n lifts $s hind leg, and pees on your feet.",
            ActTarget.ToVictim,
            victim);

        return true;
    }

    /// <summary>Runs <c>spec_nasty</c>: backstab the strongest player near, then rob and run.</summary>
    /// <param name="context">Ambient state.</param>
    /// <returns>Whether the mobile acted.</returns>
    private static bool Nasty(in SpecContext context)
    {
        Character actor = context.Mobile;

        if (!actor.IsAwake)
        {
            return false;
        }

        if (actor.Position != Positions.Fighting)
        {
            for (Character? other = actor.InRoom?.People; other is not null; other = other.NextInRoom)
            {
                if (!other.IsNpc
                    && other.Level > actor.Level
                    && other.Level < actor.Level + 10)
                {
                    context.Fight.Backstab(actor, other.Name);

                    if (actor.Position != Positions.Fighting)
                    {
                        MurderCommand.Execute(context.Commands, other.Name);
                    }

                    return true;
                }
            }

            return false;
        }

        if (actor.Fighting is not Character victim)
        {
            return false;
        }

        switch (Roll.Bits(context.Random, 2))
        {
            case 0:
                Act.Write(
                    context.Commands,
                    "$n rips apart your coin purse, spilling your gold!",
                    ActTarget.ToVictim,
                    victim);

                Act.Write(
                    context.Commands,
                    "You slash apart $N's coin purse and gather his gold.",
                    ActTarget.ToChar,
                    victim);

                Act.Write(
                    context.Commands,
                    "$N's coin purse is ripped apart!",
                    ActTarget.ToNotVictim,
                    victim);

                long gold = victim.Currency.Gold / 10;

                victim.Currency = victim.Currency with { Gold = victim.Currency.Gold - gold };
                actor.Currency = actor.Currency with { Gold = actor.Currency.Gold + gold };
                return true;

            case 1:
                context.Fight.Flee(actor);
                return true;

            default:
                return false;
        }
    }

    /// <summary>Runs <c>spec_executioner</c>: yell at the twitted and attack.</summary>
    /// <param name="context">Ambient state.</param>
    /// <returns>Whether the executioner acted.</returns>
    private static bool Executioner(in SpecContext context)
    {
        Character actor = context.Mobile;

        if (!actor.IsAwake || actor.Fighting is not null || actor.InRoom is not Room room)
        {
            return false;
        }

        Character? victim = null;

        for (Character? other = room.People; other is not null; other = other.NextInRoom)
        {
            if (!other.IsNpc
                && (other.Act & (ActFlags)PlayerFlags.Twit) != 0
                && Visibility.CanSee(actor, other, context.World))
            {
                victim = other;
                break;
            }
        }

        if (victim is null)
        {
            return false;
        }

        string cry = $"{{a{victim.Name} is a TWIT!  PROTECT THE INNOCENT!  MORE BLOOOOD!!!{{x";

        actor.Comm &= ~CommFlags.NoShout;
        SpeakCommands.Yell(context.Commands, cry);
        Brawl(context, victim);
        return true;
    }

    /// <summary>Runs <c>spec_guard</c>: the twit first, then the most evil fighter.</summary>
    /// <param name="context">Ambient state.</param>
    /// <returns>Whether the guard acted.</returns>
    /// <remarks>
    /// The source keeps two candidates in one loop and reads the loop variable afterwards to
    /// tell them apart: the walk ends null unless the twit branch broke out of it. The port
    /// keeps the two variables separate and says so.
    /// </remarks>
    private static bool Guard(in SpecContext context)
    {
        Character actor = context.Mobile;

        if (!actor.IsAwake || actor.Fighting is not null || actor.InRoom is not Room room)
        {
            return false;
        }

        Character? criminal = null;
        Character? worst = null;
        int worstAlignment = GuardWorstAlignment;

        for (Character? other = room.People; other is not null; other = other.NextInRoom)
        {
            if (!other.IsNpc
                && (other.Act & (ActFlags)PlayerFlags.Twit) != 0
                && Visibility.CanSee(actor, other, context.World))
            {
                criminal = other;
                break;
            }

            if (other.Fighting is not null
                && !ReferenceEquals(other.Fighting, actor)
                && other.Alignment < worstAlignment)
            {
                worstAlignment = other.Alignment;
                worst = other;
            }
        }

        if (criminal is not null)
        {
            string cry = $"{{a{criminal.Name} is a TWIT!  PROTECT THE INNOCENT!!  BANZAI!!{{x";

            actor.Comm &= ~CommFlags.NoShout;
            SpeakCommands.Yell(context.Commands, cry);
            Brawl(context, criminal);
            return true;
        }

        if (worst is not null)
        {
            Act.Write(context.Commands, "$n screams '{aPROTECT THE INNOCENT!!  BANZAI!!{x", ActTarget.ToRoom);
            Brawl(context, worst);
            return true;
        }

        return false;
    }

    /// <summary>Runs <c>spec_fido</c>: eat one non-player corpse and spill what it held.</summary>
    /// <param name="context">Ambient state.</param>
    /// <returns>Whether a corpse was eaten.</returns>
    private static bool Fido(in SpecContext context)
    {
        Character actor = context.Mobile;

        if (!actor.IsAwake || actor.InRoom is not Room room)
        {
            return false;
        }

        List<GameObject> corpses = [];

        for (GameObject? item = room.Contents; item is not null; item = item.NextContent)
        {
            corpses.Add(item);
        }

        foreach (GameObject corpse in corpses)
        {
            if (corpse.ItemType != ItemTypes.CorpseNpc)
            {
                continue;
            }

            Act.Write(context.Commands, "$n savagely devours a corpse.", ActTarget.ToRoom);

            List<GameObject> contents = [];

            for (GameObject? item = corpse.Contains; item is not null; item = item.NextContent)
            {
                contents.Add(item);
            }

            foreach (GameObject item in contents)
            {
                item.Detach();
                room.AddObject(item);
            }

            SpellBook.Extract(context.World, actor, corpse);
            return true;
        }

        return false;
    }

    /// <summary>Runs <c>spec_janitor</c>: pick up one piece of junk.</summary>
    /// <param name="context">Ambient state.</param>
    /// <returns>Whether anything was picked up.</returns>
    private static bool Janitor(in SpecContext context)
    {
        Character actor = context.Mobile;

        if (!actor.IsAwake || actor.InRoom is not Room room)
        {
            return false;
        }

        List<GameObject> floor = [];

        for (GameObject? item = room.Contents; item is not null; item = item.NextContent)
        {
            floor.Add(item);
        }

        foreach (GameObject trash in floor)
        {
            if (!trash.IsTakeable || !LootRights.CanLoot(actor, trash, context.World))
            {
                continue;
            }

            if (trash.ItemType is ItemTypes.DrinkContainer or ItemTypes.Trash
                || trash.Cost < 10)
            {
                Act.Write(context.Commands, "$n picks up some trash.", ActTarget.ToRoom);
                trash.MoveToCharacter(actor);
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Runs <c>spec_mayor</c>: the walk that opens and closes the city gate at six and twenty.
    /// </summary>
    /// <param name="context">Ambient state.</param>
    /// <returns>Always false, except when the mayor is fighting and casts instead.</returns>
    /// <remarks>
    /// One character of the route is spent per pulse, and the route ends on a full stop. The
    /// state is shared by every mayor in the world, which is what the source's statics do.
    /// </remarks>
    private static bool Mayor(in SpecContext context)
    {
        Character actor = context.Mobile;
        MayorRoute route = context.World.Mayor;

        if (!route.Moving)
        {
            if (context.World.Time.Hour == MayorRoute.OpenHour)
            {
                route.Path = MayorRoute.OpenRoute;
                route.Moving = true;
                route.Position = 0;
            }

            if (context.World.Time.Hour == MayorRoute.CloseHour)
            {
                route.Path = MayorRoute.CloseRoute;
                route.Moving = true;
                route.Position = 0;
            }
        }

        if (actor.Fighting is not null)
        {
            return CastMage(context);
        }

        if (!route.Moving || actor.Position < Positions.Sleeping)
        {
            return false;
        }

        char step = route.Position < route.Path.Length ? route.Path[route.Position] : '.';

        switch (step)
        {
            case >= '0' and <= '3':
                MovementCommands.Move(context.Commands, step - '0', quiet: false);
                break;

            case 'W':
                actor.Position = Positions.Standing;
                Act.Write(context.Commands, "$n awakens and groans loudly.", ActTarget.ToRoom);
                break;

            case 'S':
                actor.Position = Positions.Sleeping;
                Act.Write(context.Commands, "$n lies down and falls asleep.", ActTarget.ToRoom);
                break;

            case 'a':
                Act.Write(context.Commands, "{x$n says '{aHello Honey!{x'", ActTarget.ToRoom);
                break;

            case 'b':
                Act.Write(
                    context.Commands,
                    "{x$n says '{aWhat a view!  I must do something about that dump!{x'",
                    ActTarget.ToRoom);
                break;

            case 'c':
                Act.Write(
                    context.Commands,
                    "{x$n says '{aVandals!  Youngsters have no respect for anything!{x'",
                    ActTarget.ToRoom);
                break;

            case 'd':
                Act.Write(context.Commands, "{x$n says '{aGood day, citizens!{x'", ActTarget.ToRoom);
                break;

            case 'e':
                Act.Write(
                    context.Commands,
                    "{x$n says '{aI hereby declare the city of Midgaard open!{x'",
                    ActTarget.ToRoom);
                break;

            case 'E':
                Act.Write(
                    context.Commands,
                    "{x$n says '{aI hereby declare the city of Midgaard closed!{x'",
                    ActTarget.ToRoom);
                break;

            case 'O':
                DoorCommands.Open(context.Commands, "gate");
                break;

            case 'C':
                DoorCommands.Close(context.Commands, "gate");
                break;

            case '.':
                route.Moving = false;
                break;

            default:
                break;
        }

        route.Position++;
        return false;
    }

    /// <summary>Runs <c>spec_poison</c>: bite the opponent and poison it.</summary>
    /// <param name="context">Ambient state.</param>
    /// <returns>Whether the bite landed.</returns>
    private static bool Poison(in SpecContext context)
    {
        Character actor = context.Mobile;

        if (actor.Position != Positions.Fighting
            || actor.Fighting is not Character victim
            || Roll.Percent(context.Random) > 2 * actor.Level)
        {
            return false;
        }

        if (IsStunned(actor))
        {
            return false;
        }

        Act.Write(context.Commands, "You bite $N!", ActTarget.ToChar, victim);
        Act.Write(context.Commands, "$n bites $N!", ActTarget.ToNotVictim, victim);
        Act.Write(context.Commands, "$n bites you!", ActTarget.ToVictim, victim);
        context.Cast(SpellSlots.Poison, victim);
        return true;
    }

    /// <summary>Runs <c>spec_thief</c>: lift a purse, or be caught trying.</summary>
    /// <param name="context">Ambient state.</param>
    /// <returns>Whether the thief acted.</returns>
    /// <remarks>
    /// One player in thirty two is a candidate, and an awake one notices on a roll against the
    /// thief's level. Every attempt costs the mark something, caught or not, and the caps are
    /// square in the thief's level rather than in the mark's purse.
    /// </remarks>
    private static bool Thief(in SpecContext context)
    {
        Character actor = context.Mobile;

        if (actor.Position != Positions.Standing || actor.InRoom is not Room room)
        {
            return false;
        }

        for (Character? other = room.People; other is not null; other = other.NextInRoom)
        {
            if (other.IsNpc
                || other.Level >= Levels.Immortal
                || Roll.Bits(context.Random, 5) != 0
                || !Visibility.CanSee(actor, other, context.World))
            {
                continue;
            }

            Character victim = other;

            if (victim.IsAwake && Roll.Range(context.Random, 0, actor.Level) == 0)
            {
                Act.Write(
                    context.Commands,
                    "You discover $n's hands in your {zwallet!{x",
                    ActTarget.ToVictim,
                    victim);

                Act.Write(
                    context.Commands,
                    "$N discovers $n's hands in $S {zwallet!{x",
                    ActTarget.ToNotVictim,
                    victim);

                return true;
            }

            long gold = victim.Currency.Gold
                * Math.Min(Roll.Range(context.Random, 1, 20), actor.Level / 2) / 100;

            gold = Math.Min(gold, actor.Level * actor.Level * 10);

            long silver = victim.Currency.Silver
                * Math.Min(Roll.Range(context.Random, 1, 20), actor.Level / 2) / 100;

            silver = Math.Min(silver, actor.Level * actor.Level * 25);

            actor.Currency = actor.Currency with
            {
                Gold = actor.Currency.Gold + gold,
                Silver = actor.Currency.Silver + silver,
            };

            victim.Currency = victim.Currency with
            {
                Gold = victim.Currency.Gold - gold,
                Silver = victim.Currency.Silver - silver,
            };

            return true;
        }

        return false;
    }
}
