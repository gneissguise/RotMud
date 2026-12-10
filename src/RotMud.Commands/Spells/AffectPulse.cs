// Ported from RoT 1.4 (rot14-src/src/update.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Combat;
using RotMud.Commands.Interp;
using RotMud.Commands.Verbs;
using RotMud.Core.Affects;
using RotMud.Core.Combat;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Magic;

namespace RotMud.Commands.Spells;

/// <summary>
/// The affect half of <c>char_update</c> from <c>update.c:698</c>: durations ticking down, the
/// wear-off line, poison, and the slow death of a character left incapacitated.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// The source runs regeneration, the light timer, and the conditions first, then the affects.
/// Those three live in <c>RotMud.Commands.World.CharUpdate</c>, which drives these methods in
/// order; this class is the affect half only. The affected characters are snapshotted there
/// because a poison tick can kill a mobile, and a killed mobile leaves the world list.
/// </para>
/// <para>
/// Plague, poison, and the death of the incapacitated form one <c>else if</c> chain in the
/// source, so each of the three methods answers whether it handled the character and the caller
/// stops at the first yes. A character with both plague and poison only suffers the plague, which
/// is what the source's branch order means.
/// </para>
/// </remarks>
public static class AffectPulse
{
    /// <summary>Counts every affect down and removes the ones that ran out.</summary>
    /// <param name="context">Command context of the affected character.</param>
    /// <param name="actor">Character whose affects tick.</param>
    /// <param name="random">Gameplay generator.</param>
    public static void ExpireAffects(in CommandContext context, Character actor, Random random)
    {
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentNullException.ThrowIfNull(random);

        for (int index = actor.Affects.Count - 1; index >= 0; index--)
        {
            Affect affect = actor.Affects[index];

            if (affect.Duration > 0)
            {
                affect.Duration--;

                // The spell weakens as it ages, one level in five.
                if (Roll.Range(random, 0, 4) == 0 && affect.Level > 0)
                {
                    affect.Level--;
                }

                continue;
            }

            if (affect.Duration < 0)
            {
                continue;
            }

            // Only the last affect of its kind announces itself running out.
            Affect? next = index > 0 ? actor.Affects[index - 1] : null;
            bool announce = next is null || next.Type != affect.Type || next.Duration > 0;

            if (announce && affect.Type > 0)
            {
                ReadOnlySpan<char> message = SkillTable.WearOffMessageOf(affect.Type);

                if (!message.IsEmpty)
                {
                    SendToCharacter.WriteLine(context, message);
                }
            }

            // The loop walks downward and already holds the index, so the affect is removed by
            // position rather than by a reference scan of the whole list.
            AffectEngine.RemoveAt(actor, index);
        }
    }

    /// <summary>Applies one poison tick, the <c>AFF_POISON</c> branch of <c>char_update</c>.</summary>
    /// <param name="context">Command context of the victim.</param>
    /// <param name="fight">Fight engine, for the damage.</param>
    /// <param name="actor">Character to poison.</param>
    /// <returns>Whether the character was poisoned, which ends the tick's damage chain.</returns>
    public static bool ApplyPoison(in CommandContext context, Fight fight, Character actor)
    {
        ArgumentNullException.ThrowIfNull(fight);
        ArgumentNullException.ThrowIfNull(actor);

        if ((actor.AffectedBy & AffectedBy.Poison) == 0 || (actor.AffectedBy & AffectedBy.Slow) != 0)
        {
            return false;
        }

        Affect? poison = AffectEngine.Find(actor, SpellSlots.Poison);

        if (poison is null)
        {
            return false;
        }

        Act.Write(context, "$n shivers and suffers.", ActTarget.ToRoom);
        SendToCharacter.WriteLine(context, "You shiver and suffer.");

        fight.DamageOld(actor, actor, (poison.Level / 10) + 1, SpellSlots.Poison, DamageClass.Poison, false);

        return true;
    }

    /// <summary>
    /// The plague tick, the <c>gsn_plague</c> branch of <c>char_update</c>.
    /// </summary>
    /// <param name="context">Command context of the victim.</param>
    /// <param name="fight">Fight engine, for the damage.</param>
    /// <param name="actor">Character carrying the plague.</param>
    /// <param name="random">Gameplay generator, for the spread rolls and the new duration.</param>
    /// <returns>Whether the character has the plague, which ends the tick's damage chain.</returns>
    /// <remarks>
    /// Everyone in the room has a one in sixteen chance of catching it if they fail a saving
    /// throw at two levels below the carrier's, and the strain weakens by one level each hour, so
    /// a plague burns itself out. The damage costs one mana and one movement per hit point, capped
    /// at the victim's level.
    /// </remarks>
    public static bool ApplyPlague(in CommandContext context, Fight fight, Character actor, Random random)
    {
        ArgumentNullException.ThrowIfNull(fight);
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentNullException.ThrowIfNull(random);

        if (!AffectEngine.IsAffected(actor, SpellSlots.Plague))
        {
            return false;
        }

        if (actor.InRoom is null)
        {
            return true;
        }

        Act.Write(context, "$n writhes in agony as plague sores erupt from $s skin.", ActTarget.ToRoom);
        SendToCharacter.WriteLine(context, "You writhe in agony from the plague.");

        Affect? plague = AffectEngine.Find(actor, SpellSlots.Plague);

        if (plague is null)
        {
            actor.AffectedBy &= ~AffectedBy.Plague;
            return true;
        }

        if (plague.Level <= 1)
        {
            return true;
        }

        int strain = plague.Level - 1;

        for (Character? vch = actor.InRoom.People; vch is not null; vch = vch.NextInRoom)
        {
            if (SpellSave.SavesSpell(strain - 2, vch, DamageClass.Disease, random)
                || vch.IsImmortal
                || (vch.AffectedBy & AffectedBy.Plague) != 0
                || Roll.Bits(random, 4) != 0)
            {
                continue;
            }

            CommandContext feverish = new(vch, context.World, context.Sink, context.Generator);

            SendToCharacter.WriteLine(feverish, "You feel hot and feverish.");
            Act.Write(feverish, "$n shivers and looks very ill.", ActTarget.ToRoom);

            AffectEngine.Join(vch, new Affect
            {
                Where = AffectWhere.Affects,
                Type = SpellSlots.Plague,
                Level = strain,
                Duration = Roll.Range(random, 1, 2 * strain),
                Location = ApplyLocations.Strength,
                Modifier = -5,
                BitVector = (ulong)AffectedBy.Plague,
            });
        }

        int damage = Math.Min(actor.Level, (plague.Level / 5) + 1);

        actor.Vitals.Mana = (short)Math.Max(0, actor.Vitals.Mana - damage);
        actor.Vitals.Move = (short)Math.Max(0, actor.Vitals.Move - damage);

        fight.DamageOld(actor, actor, damage, SpellSlots.Plague, DamageClass.Disease, false);

        return true;
    }

    /// <summary>
    /// The mortal and incapacitated branches: a character who cannot get up keeps losing blood.
    /// </summary>
    /// <param name="context">Command context of the victim.</param>
    /// <param name="fight">Fight engine, for the damage.</param>
    /// <param name="actor">Character to wound.</param>
    /// <param name="random">Gameplay generator, for the coin flip on an incapacitated character.</param>
    public static void ApplyWounds(in CommandContext context, Fight fight, Character actor, Random random)
    {
        ArgumentNullException.ThrowIfNull(fight);
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentNullException.ThrowIfNull(random);

        _ = context;

        if (actor.Position == Positions.Incap && Roll.Range(random, 0, 1) == 0)
        {
            fight.Damage(actor, actor, 1, AttackTable.TypeUndefined, DamageClass.None, false);
        }
        else if (actor.Position == Positions.Mortal)
        {
            fight.Damage(actor, actor, 1, AttackTable.TypeUndefined, DamageClass.None, false);
        }
    }
}
