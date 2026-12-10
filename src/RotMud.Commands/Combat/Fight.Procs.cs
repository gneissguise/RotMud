// Ported from RoT 1.4 (rot14-src/src/fight.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Interp;
using RotMud.Commands.Spells;
using RotMud.Commands.Verbs;
using RotMud.Core.Affects;
using RotMud.Core.Combat;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Magic;

namespace RotMud.Commands.Combat;

/// <summary>
/// The weapon procs: what a flagged weapon does beyond its dice, the block at the end of
/// <c>one_hit</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// Five bits of the weapon's <c>value[4]</c>, each with its own shape. Poison is the only one
/// that changes the weapon itself: it envenoms the victim and wears the charge on the blade
/// down, so a poisoned weapon is a resource that runs out. Vampiric drains the attacker one
/// point of alignment, drags the attacker's pet along with it, and hands them half the damage
/// back. The three elemental bits hand off to
/// <see cref="Effects"/>, which is where the blindness, the chill, the daze, and the burning
/// belongings live.
/// </para>
/// <para>
/// All five are gated on the attacker still fighting the same victim, because a proc that lands
/// in the same round as a kill must not fire on somebody the attacker has already left.
/// </para>
/// </remarks>
public sealed partial class Fight
{
    /// <summary>
    /// Runs every weapon proc the wielder's weapon carries, the block at <c>fight.c:770</c>.
    /// </summary>
    /// <param name="actor">Attacker.</param>
    /// <param name="victim">Character struck.</param>
    /// <param name="wield">Weapon that landed the blow.</param>
    internal void ApplyWeaponProcs(Character actor, Character victim, GameObject wield)
    {
        WeaponFlags stats = wield.Value.Length > 4 ? (WeaponFlags)wield.Value[4] : WeaponFlags.None;

        if (ReferenceEquals(actor.Fighting, victim) && (stats & WeaponFlags.Poison) != 0)
        {
            PoisonProc(actor, victim, wield);
        }

        if (ReferenceEquals(actor.Fighting, victim) && (stats & WeaponFlags.Vampiric) != 0)
        {
            VampiricProc(actor, victim, wield);
        }

        if (ReferenceEquals(actor.Fighting, victim) && (stats & WeaponFlags.Flaming) != 0)
        {
            int damage = Roll.Range(_random, 1, (wield.Level / 4) + 1);

            Act.Write(ContextFor(victim), "{k$n is {rburned{k by $p.{x", ActTarget.ToRoom, null, wield);
            Act.Write(ContextFor(victim), "{i$p {rsears{i your flesh.{x", ActTarget.ToChar, null, wield);

            Effects.FireOnCharacter(ContextFor(victim), wield.Level / 2, damage);
            Damage(actor, victim, damage, 0, DamageClass.Fire, false);
        }

        if (ReferenceEquals(actor.Fighting, victim) && (stats & WeaponFlags.Frost) != 0)
        {
            int damage = Roll.Range(_random, 1, (wield.Level / 6) + 2);

            Act.Write(ContextFor(victim), "{k$p {cfreezes{k $n.{x", ActTarget.ToRoom, null, wield);
            Act.Write(
                ContextFor(victim),
                "{iThe {Ccold{i touch of $p surrounds you with {Cice.{x",
                ActTarget.ToChar,
                null,
                wield);

            Effects.ColdOnCharacter(ContextFor(victim), wield.Level / 2, damage);
            Damage(actor, victim, damage, 0, DamageClass.Cold, false);
        }

        if (ReferenceEquals(actor.Fighting, victim) && (stats & WeaponFlags.Shocking) != 0)
        {
            int damage = Roll.Range(_random, 1, (wield.Level / 5) + 2);

            Act.Write(ContextFor(victim), "{k$n is struck by {Ylightning{k from $p.{x", ActTarget.ToRoom, null, wield);
            Act.Write(ContextFor(victim), "{iYou are {Yshocked{i by $p.{x", ActTarget.ToChar, null, wield);

            Effects.ShockOnCharacter(ContextFor(victim), wield.Level / 2, damage);
            Damage(actor, victim, damage, 0, DamageClass.Lightning, false);
        }
    }

    /// <summary>
    /// The envenomed blade, <c>fight.c:773</c>.
    /// </summary>
    /// <param name="actor">Attacker.</param>
    /// <param name="victim">Character struck.</param>
    /// <param name="wield">Weapon carrying the venom.</param>
    /// <remarks>
    /// A weapon with its own poison affect draws its level from that affect and spends it: two
    /// levels and one hour of duration per hit, announced when it finally runs out. A weapon
    /// flagged without an affect uses its own level and never wears off, which is the source's
    /// split between an envenomed blade and an intrinsically poisonous one.
    /// </remarks>
    private void PoisonProc(Character actor, Character victim, GameObject wield)
    {
        Affect? poison = AffectEngine.FindOnObject(wield, SpellSlots.Poison);
        int level = poison?.Level ?? wield.Level;

        if (!SpellSave.SavesSpell(level / 2, victim, DamageClass.Poison, _random))
        {
            SendToCharacter.WriteLine(
                ContextFor(victim),
                "{cYou feel {ypoison{c coursing through your veins.{x");

            Act.Write(ContextFor(victim), "$n is {ypoisoned{x by the venom on $p.", ActTarget.ToRoom, null, wield);

            AffectEngine.Join(victim, new Affect
            {
                Where = AffectWhere.Affects,
                Type = SpellSlots.Poison,
                Level = level * 3 / 4,
                Duration = level / 2,
                Location = ApplyLocations.Strength,
                Modifier = -1,
                BitVector = (ulong)AffectedBy.Poison,
            });
        }

        if (poison is null)
        {
            return;
        }

        poison.Level = Math.Max(0, poison.Level - 2);
        poison.Duration = Math.Max(0, poison.Duration - 1);

        if (poison.Level == 0 || poison.Duration == 0)
        {
            Act.Write(ContextFor(actor), "The {ypoison{x on $p has worn off.", ActTarget.ToChar, null, wield);
        }
    }

    /// <summary>
    /// The life-drinking blade, <c>fight.c:806</c>.
    /// </summary>
    /// <param name="actor">Attacker.</param>
    /// <param name="victim">Character struck.</param>
    /// <param name="wield">Weapon that drained.</param>
    /// <remarks>
    /// The extra damage goes through <c>damage_old</c> quietly, and the attacker takes half of
    /// it back as hit points with no ceiling, as the source does. The alignment cost is what
    /// keeps the weapon from being free.
    /// </remarks>
    private void VampiricProc(Character actor, Character victim, GameObject wield)
    {
        int damage = Roll.Range(_random, 1, (wield.Level / 5) + 1);

        Act.Write(ContextFor(victim), "{k$p draws life from $n.{x", ActTarget.ToRoom, null, wield);
        Act.Write(ContextFor(victim), "{iYou feel $p drawing your life away.{x", ActTarget.ToChar, null, wield);

        DamageOld(actor, victim, damage, 0, DamageClass.Negative, false);

        actor.Alignment = Math.Max(-1000, actor.Alignment - 1);

        if (actor.Pet is Character pet)
        {
            pet.Alignment = actor.Alignment;
        }

        actor.Vitals.Hit = (short)Math.Clamp(actor.Vitals.Hit + (damage / 2), Vitals.MinValue, Vitals.MaxValue);
    }
}
