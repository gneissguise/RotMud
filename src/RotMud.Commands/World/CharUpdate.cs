// Ported from RoT 1.4 (rot14-src/src/update.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Combat;
using RotMud.Commands.Interp;
using RotMud.Commands.Progression;
using RotMud.Commands.Spells;
using RotMud.Commands.Verbs;
using RotMud.Core.Domain;
using RotMud.Core.Progression;

namespace RotMud.Commands.World;

/// <summary>
/// The whole <c>char_update</c> from <c>update.c:698</c>: the decay of an abandoned pet,
/// regeneration, standing back up, a burning torch, the idle timer with the void it opens,
/// the four condition counters, and then the affect half that <see cref="AffectPulse"/>
/// owns, with the forced quit at the end.
/// </summary>
/// <remarks>
/// <para>
/// One tick is sixty seconds, the game's hour, so everything here happens once a game hour per
/// character.
/// </para>
/// <para>
/// The order matters and follows the source. Hit, mana, and movement come back before the
/// affects are aged, so a poison introduced by a spell this hour bites at the end of the hour it
/// was cast. A character who cannot act still does not regenerate, which is why the stunned and
/// worse positions skip the gains and then get a chance to stand up once their hit points are
/// back above zero.
/// </para>
/// <para>
/// The idle timer is what empties the world of players who stopped typing. Twelve hours of
/// silence opens the void, which parks them in limbo; thirty runs the <c>quit</c> handler on
/// them, which is the source's <c>do_quit(ch, "")</c>. Every input line calls
/// <see cref="StopIdling"/> first, so a player who comes back is returned to the room they
/// left before their line is even parsed.
/// </para>
/// <para>
/// One branch of the source is not here. The wander-home test in <c>char_update</c> reads
/// <c>ch-&gt;zone</c>, and nothing in ROT 1.4 ever assigns that field anything but NULL:
/// <c>char_to_room</c> does not touch it, <c>alloc_perm</c> hands out zeroed memory, and the
/// only three writers (<c>flags.c:428</c>, <c>act_wiz.c:4317</c>, <c>act_wiz.c:4743</c>) clear
/// it, so <c>ch-&gt;zone != NULL</c> can never hold. The branch is dead code and is deliberately
/// unported rather than given a home-zone concept the source does not have.
/// </para>
/// </remarks>
public static class CharUpdate
{
    /// <summary>How much drink is lost per tick.</summary>
    public const int DrunkLossPerTick = -1;

    /// <summary>How much water is lost per tick.</summary>
    public const int ThirstLossPerTick = -1;

    /// <summary>How much food is lost per tick for a medium or smaller character.</summary>
    public const int HungerLossPerTick = -1;

    /// <summary>How much food is lost per tick for a character above medium size.</summary>
    public const int LargeHungerLossPerTick = -2;

    /// <summary>How much fullness is lost per tick for a medium or smaller character.</summary>
    public const int FullLossPerTick = -2;

    /// <summary>How much fullness is lost per tick for a character above medium size.</summary>
    public const int LargeFullLossPerTick = -4;

    /// <summary>Idle hours before the void opens, the source's <c>timer &gt;= 12</c>.</summary>
    public const int VoidAfter = 12;

    /// <summary>Idle hours before the character is forced to quit, the <c>timer &gt; 30</c>.</summary>
    public const int AutoQuitAfter = 30;

    /// <summary>Ticks an abandoned pet survives, the <c>++timer &gt; 5</c> test.</summary>
    public const int DustAfter = 5;

    /// <summary>
    /// The <c>8</c> that <c>hit_gain</c> and <c>mana_gain</c> pass to <c>check_improve</c>, which
    /// makes a regeneration tick one of the slower ways to learn the skill.
    /// </summary>
    public const int RegenLearnMultiplier = 8;

    /// <summary>Runs one tick for every character in the world.</summary>
    /// <param name="world">Live world.</param>
    /// <param name="sink">Text sink.</param>
    /// <param name="random">Gameplay generator.</param>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    public static void Tick(MudWorld world, ICommandSink sink, Random random)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(sink);
        ArgumentNullException.ThrowIfNull(random);

        Fight fight = new(world, sink, random);
        using EntitySnapshot<Character> characters = new(world.Characters);
        Character? quitting = null;

        foreach (Character character in characters.Span)
        {
            CommandContext context = new(character, world, sink, random);

            // The source remembers the last character past the limit and runs do_quit on it
            // after the whole loop, which is why only one is collected per hour.
            if (character.Timer > AutoQuitAfter)
            {
                quitting = character;
            }

            if (Decay(context, world, character))
            {
                continue;
            }

            Regenerate(context, character, random);

            if (character.Position == Positions.Stunned)
            {
                Fight.UpdatePosition(character);
            }

            if (!character.IsNpc && character.Level < Levels.Immortal)
            {
                BurnLight(context, world, character);
                Idle(context, fight, character);
                DriftConditions(context, character);
            }

            AffectPulse.ExpireAffects(context, character, random);

            // A strength affect that just wore off can leave the weapon too heavy to hold, which
            // affect_modify answers by dropping it on the floor.
            WeaponCheck.DropIfTooHeavy(context, character);

            // Plague, poison, and the death of the incapacitated are one else-if chain in the
            // source, so the first branch that applies ends the character's damage for the hour.
            if (!AffectPulse.ApplyPlague(context, fight, character, random)
                && !AffectPulse.ApplyPoison(context, fight, character))
            {
                AffectPulse.ApplyWounds(context, fight, character, random);
            }
        }

        if (quitting is not null)
        {
            QuitCommand.Execute(new CommandContext(quitting, world, sink, random), default);
        }
    }

    /// <summary>
    /// Ages an abandoned pet, the <c>hastimer</c> branch at the top of <c>char_update</c>.
    /// </summary>
    /// <param name="context">Command context of the character.</param>
    /// <param name="world">World the character leaves.</param>
    /// <param name="character">Character to test.</param>
    /// <returns><see langword="true"/> when the character was extracted.</returns>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    /// <remarks>
    /// <c>stop_follower</c> stamps the flag when it clears <c>ACT_PET</c>, and the countdown
    /// reuses the idle timer, so a pet is not saved by its master standing still. Nothing sets
    /// the flag until the pet half of <c>stop_follower</c> lands; the branch is ported now
    /// because it shares the timer with the void below.
    /// </remarks>
    public static bool Decay(in CommandContext context, MudWorld world, Character character)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(character);

        if (!character.IsNpc || !character.Hastimer)
        {
            return false;
        }

        if (++character.Timer <= DustAfter)
        {
            return false;
        }

        Act.Write(context, "$n decays into dust.", ActTarget.ToRoom);
        Extract(character, world);
        return true;
    }

    /// <summary>
    /// Advances a player's idle timer and opens the void, the <c>timer</c> block of
    /// <c>char_update</c>.
    /// </summary>
    /// <param name="context">Command context of the player.</param>
    /// <param name="fight">Combat engine used to release a fight the player had started.</param>
    /// <param name="character">Player to age.</param>
    /// <returns><see langword="true"/> when the void swallowed the player this hour.</returns>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    /// <remarks>
    /// The source guards the counter with <c>level &lt; LEVEL_IMMORTAL</c> and then pins it to
    /// zero with a second <c>IS_IMMORTAL</c> test that can never fire from inside that guard.
    /// The dead pin is not reproduced: an immortal simply never reaches here, which is the same
    /// answer and keeps staff from being collected.
    /// </remarks>
    public static bool Idle(in CommandContext context, Fight fight, Character character)
    {
        ArgumentNullException.ThrowIfNull(fight);
        ArgumentNullException.ThrowIfNull(character);

        character.Timer++;

        if (character.Timer < VoidAfter
            || character.WasInRoom is not null
            || character.InRoom is not Room here
            || context.World.GetRoom(RoomVnums.Limbo) is not Room limbo)
        {
            return false;
        }

        // The room is remembered before the move, because that is the only record of where a
        // link-dead player goes back to.
        character.WasInRoom = here;

        if (character.Fighting is not null)
        {
            fight.StopFighting(character, true);
        }

        Act.Write(context, "$n disappears into the void.", ActTarget.ToRoom);
        SendToCharacter.WriteLine(context, "You disappear into the void.");

        if (character.Level > 1)
        {
            context.Sink.SaveCharacter(character);
        }

        character.MoveToRoom(limbo);
        return true;
    }

    /// <summary>
    /// Brings a player back out of the void, the <c>stop_idling</c> port from
    /// <c>comm.c:2871</c>.
    /// </summary>
    /// <param name="context">Command context of the player.</param>
    /// <param name="character">Player who just typed something.</param>
    /// <returns><see langword="true"/> when the player was returned to their room.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="character"/> is null.</exception>
    /// <remarks>
    /// The source also demands an open descriptor in <c>CON_PLAYING</c>; the caller owns that
    /// test, because only the transport knows the state, and it runs before the pager and the
    /// credential prompts so a page or a password prompt wakes the player too.
    /// </remarks>
    public static bool StopIdling(in CommandContext context, Character character)
    {
        ArgumentNullException.ThrowIfNull(character);

        if (character.WasInRoom is not Room origin
            || !ReferenceEquals(character.InRoom, context.World.GetRoom(RoomVnums.Limbo)))
        {
            return false;
        }

        character.Timer = 0;
        character.MoveToRoom(origin);

        // char_from_room stamps was_in_room again, so it is cleared after the move, exactly as
        // stop_idling does.
        character.WasInRoom = null;
        Act.Write(context, "$n has returned from the void.", ActTarget.ToRoom);
        return true;
    }

    /// <summary>
    /// Tops up hit points, mana, and movement, the three <c>*_gain</c> calls in the source.
    /// </summary>
    /// <remarks>
    /// A character below the stunned position is unconscious or worse and regenerates nothing;
    /// one already at their maximum is pinned to it rather than allowed to drift over. A fast
    /// healing or meditation roll that comes off trains the skill it came from, which is the
    /// <c>check_improve</c> pair inside <c>hit_gain</c> and <c>mana_gain</c>.
    /// </remarks>
    /// <param name="context">Command context of the character being regenerated.</param>
    /// <param name="character">Character to regenerate.</param>
    /// <param name="random">Gameplay generator, rolled against fast healing and meditation.</param>
    /// <exception cref="ArgumentNullException"><paramref name="character"/> is null.</exception>
    public static void Regenerate(in CommandContext context, Character character, Random random)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(random);

        if (character.Position < Positions.Stunned)
        {
            return;
        }

        if (character.Vitals.Hit < character.Vitals.MaxHit)
        {
            character.Vitals.Hit = (short)Math.Min(
                character.Vitals.Hit + Regeneration.HitGain(character, random, out bool healed),
                character.Vitals.MaxHit);

            if (healed)
            {
                SkillImprove.Check(context, character, RegenSkills.FastHealing, true, RegenLearnMultiplier);
            }
        }
        else
        {
            character.Vitals.Hit = character.Vitals.MaxHit;
        }

        if (character.Vitals.Mana < character.Vitals.MaxMana)
        {
            character.Vitals.Mana = (short)Math.Min(
                character.Vitals.Mana + Regeneration.ManaGain(character, random, out bool meditated),
                character.Vitals.MaxMana);

            if (meditated)
            {
                SkillImprove.Check(context, character, RegenSkills.Meditation, true, RegenLearnMultiplier);
            }
        }
        else
        {
            character.Vitals.Mana = character.Vitals.MaxMana;
        }

        if (character.Vitals.Move < character.Vitals.MaxMove)
        {
            character.Vitals.Move = (short)Math.Min(
                character.Vitals.Move + Regeneration.MoveGain(character),
                character.Vitals.MaxMove);
        }
        else
        {
            character.Vitals.Move = character.Vitals.MaxMove;
        }
    }

    /// <summary>
    /// Burns one hour off a lit torch, the <c>WEAR_LIGHT</c> branch of <c>char_update</c>.
    /// </summary>
    /// <param name="context">Command context of the holder.</param>
    /// <param name="world">World the expired object leaves.</param>
    /// <param name="character">Character whose light slot is read.</param>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    public static void BurnLight(in CommandContext context, MudWorld world, Character character)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(character);

        if (character.GetEquipment(WearSlots.Light) is not { } light
            || light.ItemType != ItemTypes.Light
            || light.Value[2] <= 0)
        {
            return;
        }

        light.Value[2]--;

        if (light.Value[2] == 0 && character.InRoom is not null)
        {
            character.InRoom.Light--;
            Act.Write(context, "$p goes out.", ActTarget.ToRoom, item: light);
            Act.Write(context, "$p flickers and goes out.", ActTarget.ToChar, item: light);
            Extract(world, character, light);
        }
        else if (light.Value[2] <= 5 && character.InRoom is not null)
        {
            Act.Write(context, "$p flickers.", ActTarget.ToChar, item: light);
        }
    }

    /// <summary>
    /// Moves the four condition counters one tick closer to empty, announcing the ones that reach
    /// zero.
    /// </summary>
    /// <param name="context">Command context of the character.</param>
    /// <param name="character">Character whose conditions drift.</param>
    /// <exception cref="ArgumentNullException"><paramref name="character"/> is null.</exception>
    public static void DriftConditions(in CommandContext context, Character character)
    {
        ArgumentNullException.ThrowIfNull(character);

        bool large = character.Size > Sizes.Medium;

        Announce(context, character, Conditions.Drunk, DrunkLossPerTick);
        Announce(context, character, Conditions.Full, large ? LargeFullLossPerTick : FullLossPerTick);
        Announce(context, character, Conditions.Thirst, ThirstLossPerTick);
        Announce(context, character, Conditions.Hunger, large ? LargeHungerLossPerTick : HungerLossPerTick);
    }

    /// <summary>Applies one condition drift and sends its line when it reaches zero.</summary>
    /// <param name="context">Command context of the character.</param>
    /// <param name="character">Character whose condition moves.</param>
    /// <param name="condition">Slot from <see cref="Conditions"/>.</param>
    /// <param name="value">Signed change to apply.</param>
    private static void Announce(in CommandContext context, Character character, int condition, int value)
    {
        if (!Regeneration.GainCondition(character, condition, value))
        {
            return;
        }

        switch (condition)
        {
            case Conditions.Hunger:
                SendToCharacter.Write(context, "You are hungry.\n\r");
                break;

            case Conditions.Thirst:
                SendToCharacter.Write(context, "You are thirsty.\n\r");
                break;

            case Conditions.Drunk:
                SendToCharacter.Write(context, "You are sober.\n\r");
                break;

            default:
                break;
        }
    }

    /// <summary>Takes an expired object out of the character's equipment and out of the world.</summary>
    /// <param name="world">World the object leaves.</param>
    /// <param name="character">Character wearing the object.</param>
    /// <param name="item">Object to remove.</param>
    private static void Extract(MudWorld world, Character character, GameObject item)
    {
        character.Unwear(item);
        item.Detach();
        world.RemoveGameObject(item);
    }

    /// <summary>
    /// Removes a character from the world and destroys what it carried, the <c>extract_char</c>
    /// half of the source's decay branches.
    /// </summary>
    /// <param name="character">Character to remove.</param>
    /// <param name="world">World the character leaves.</param>
    /// <remarks>
    /// The source pulls the inventory with <c>fPull</c>, so a mobile that turns to dust does not
    /// leave its loot on the floor. The instances also leave the world's object index, which is
    /// what keeps a scavenger's hoard from outliving it.
    /// </remarks>
    private static void Extract(Character character, MudWorld world)
    {
        character.LeaveRoom();
        world.RemoveCharacter(character);

        while (character.Carrying is GameObject item)
        {
            character.RemoveCarried(item);
            Extract(world, item);
        }
    }

    /// <summary>Drops an object tree from the world's object list.</summary>
    /// <param name="world">World the objects leave.</param>
    /// <param name="item">Head of the tree.</param>
    private static void Extract(MudWorld world, GameObject? item)
    {
        while (item is not null)
        {
            GameObject? next = item.NextContent;

            if (item.Contains is GameObject contained)
            {
                Extract(world, contained);
            }

            item.Detach();
            world.RemoveGameObject(item);
            item = next;
        }
    }
}
