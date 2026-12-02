// Ported from RoT 1.4 (rot14-src/src/magic.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Core.Combat;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Core.Magic;

/// <summary>
/// The saving throws from <c>magic.c</c>: <c>saves_spell</c>, <c>saves_dispel</c>, and the
/// mana cost helper.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// A saving throw gets better with the victim's level, worse with the caster's, and better
/// with a lower <see cref="Character.SavingThrow"/>, which is why the field is subtracted
/// twice. A berserk character shakes off magic more easily. An immunity is not a roll at
/// all, it just succeeds; a resistance adds two to the chance and a vulnerability takes two
/// away. The result is clamped to five and ninety-five percent, so nothing is ever certain.
/// </para>
/// </remarks>
public static class SpellSave
{
    private const int BaseSave = 50;
    private const int LevelStep = 5;
    private const int ThrowStep = 2;
    private const int MinimumChance = 5;
    private const int MaximumChance = 95;

    /// <summary>
    /// Whether a victim shakes off a spell, the <c>saves_spell</c> port
    /// (<c>magic.c:225</c>).
    /// </summary>
    /// <param name="level">Level of the effect.</param>
    /// <param name="victim">Character saving.</param>
    /// <param name="damageClass">Damage class the effect deals, for immunity.</param>
    /// <param name="random">Gameplay generator.</param>
    /// <returns>Whether the victim saved.</returns>
    /// <exception cref="ArgumentNullException">The victim or generator is null.</exception>
    public static bool SavesSpell(int level, Character victim, int damageClass, Random random)
    {
        ArgumentNullException.ThrowIfNull(victim);
        ArgumentNullException.ThrowIfNull(random);

        int save = BaseSave
            + ((victim.Level - level) * LevelStep)
            - (victim.SavingThrow * ThrowStep);

        if ((victim.AffectedBy & AffectedBy.Berserk) != 0)
        {
            save += victim.Level / 2;
        }

        switch (CombatMath.CheckImmunity(victim, damageClass))
        {
            case DamageResponse.Immune:
                return true;

            case DamageResponse.Resistant:
                save += 2;
                break;

            case DamageResponse.Vulnerable:
                save -= 2;
                break;

            default:
                break;
        }

        if (!victim.IsNpc && ClassTable.GainsMana(victim.Class))
        {
            save = 9 * save / 10;
        }

        save = Math.Clamp(save, MinimumChance, MaximumChance);

        return Roll.Percent(random) < save;
    }

    /// <summary>
    /// Whether a spell resists being dispelled, the <c>saves_dispel</c> port
    /// (<c>magic.c:249</c>).
    /// </summary>
    /// <param name="dispelLevel">Level of the dispelling effect.</param>
    /// <param name="spellLevel">Level of the effect being dispelled.</param>
    /// <param name="duration">Duration of the effect being dispelled.</param>
    /// <param name="random">Gameplay generator.</param>
    /// <returns>Whether the effect survived.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="random"/> is null.</exception>
    /// <remarks>
    /// A permanent effect, one with a negative duration, counts as five levels stronger, which
    /// is what keeps a blessed object blessed.
    /// </remarks>
    public static bool SavesDispel(int dispelLevel, int spellLevel, int duration, Random random)
    {
        ArgumentNullException.ThrowIfNull(random);

        if (duration == -1)
        {
            spellLevel += 5;
        }

        int save = BaseSave + ((spellLevel - dispelLevel) * LevelStep);
        save = Math.Clamp(save, MinimumChance, MaximumChance);

        return Roll.Percent(random) < save;
    }

    /// <summary>
    /// What a spell costs to cast, the mana formula in <c>do_cast</c>.
    /// </summary>
    /// <param name="minimumMana">The skill's own minimum, the <c>min_mana</c> column.</param>
    /// <param name="casterLevel">Caster's level.</param>
    /// <param name="spellLevel">Level the caster's class learns the spell at.</param>
    /// <returns>The mana cost.</returns>
    /// <remarks>
    /// The one level below the class rate costs fifty, which is the source's way of making the
    /// first level of a spell expensive; after that the cost falls off as the caster outgrows
    /// it.
    /// </remarks>
    public static int ManaCost(int minimumMana, int casterLevel, int spellLevel)
    {
        if (casterLevel + 2 == spellLevel)
        {
            return 50;
        }

        return Math.Max(minimumMana, 100 / (2 + casterLevel - spellLevel));
    }
}
