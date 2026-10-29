// Ported from RoT 1.4 (ROT1_4Src/src/update.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Combat;
using RotMud.Commands.Interp;
using RotMud.Commands.Spells;
using RotMud.Commands.Verbs;
using RotMud.Core.Domain;
using RotMud.Core.Progression;

namespace RotMud.Commands.World;

/// <summary>
/// The whole <c>char_update</c> from <c>update.c:698</c>: regeneration, standing back up, a
/// burning torch, the four condition counters, and then the affect half that
/// <see cref="AffectPulse"/> owns.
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
/// Deferred, all of them needing the connection lifecycle or object decay: the wander-home
/// branch for a mobile whose area has reset away, the five-tick decay of a <c>hastimer</c>
/// mobile, the void timer for a link-dead player, and the autoquit sweep that follows it.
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
        Character[] characters = [.. world.Characters];

        foreach (Character character in characters)
        {
            CommandContext context = new(character, world, sink, random);

            Regenerate(character, random);

            if (character.Position == Positions.Stunned)
            {
                Fight.UpdatePosition(character);
            }

            if (!character.IsNpc && character.Level < Levels.Immortal)
            {
                BurnLight(context, world, character);
                DriftConditions(context, character);
            }

            AffectPulse.ExpireAffects(context, character, random);

            // Plague, poison, and the death of the incapacitated are one else-if chain in the
            // source, so the first branch that applies ends the character's damage for the hour.
            if (!AffectPulse.ApplyPlague(context, fight, character, random)
                && !AffectPulse.ApplyPoison(context, fight, character))
            {
                AffectPulse.ApplyWounds(context, fight, character, random);
            }
        }
    }

    /// <summary>
    /// Tops up hit points, mana, and movement, the three <c>*_gain</c> calls in the source.
    /// </summary>
    /// <remarks>
    /// A character below the stunned position is unconscious or worse and regenerates nothing;
    /// one already at their maximum is pinned to it rather than allowed to drift over.
    /// </remarks>
    /// <param name="character">Character to regenerate.</param>
    /// <param name="random">Gameplay generator, rolled against fast healing and meditation.</param>
    /// <exception cref="ArgumentNullException"><paramref name="character"/> is null.</exception>
    public static void Regenerate(Character character, Random random)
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
                character.Vitals.Hit + Regeneration.HitGain(character, random),
                character.Vitals.MaxHit);
        }
        else
        {
            character.Vitals.Hit = character.Vitals.MaxHit;
        }

        if (character.Vitals.Mana < character.Vitals.MaxMana)
        {
            character.Vitals.Mana = (short)Math.Min(
                character.Vitals.Mana + Regeneration.ManaGain(character, random),
                character.Vitals.MaxMana);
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
            || light.Prototype.ItemType != ItemTypes.Light
            || light.Value[2] <= 0)
        {
            return;
        }

        light.Value[2]--;

        if (light.Value[2] == 0 && character.InRoom is not null)
        {
            character.InRoom.Light--;
            Act.Write(context, "$p goes out.", ActTarget.ToRoom, obj: light);
            Act.Write(context, "$p flickers and goes out.", ActTarget.ToChar, obj: light);
            Extract(world, character, light);
        }
        else if (light.Value[2] <= 5 && character.InRoom is not null)
        {
            Act.Write(context, "$p flickers.", ActTarget.ToChar, obj: light);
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
}
