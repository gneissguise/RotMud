// Ported from RoT 1.4 (rot14-src/src/magic.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Core.Affects;
using RotMud.Core.Domain;

namespace RotMud.Core.Magic;

/// <summary>
/// The <c>check_dispel</c> port from <c>magic.c</c>: the one test every removal spell runs.
/// </summary>
/// <remarks>
/// A dispel that fails still weakens what it tried to remove, one level at a time, so a
/// stubborn affect eventually falls to a persistent caster. That is why the routine returns
/// whether the affect is gone rather than whether the roll succeeded.
/// </remarks>
public static class Dispel
{
    /// <summary>
    /// Tries to strip one spell's affect from a character, the <c>check_dispel</c> port.
    /// </summary>
    /// <param name="victim">Character carrying the affect.</param>
    /// <param name="skill">Skill slot to strip.</param>
    /// <param name="dispelLevel">Level the dispel is cast at.</param>
    /// <param name="random">Gameplay generator for the saving throw.</param>
    /// <returns><see langword="true"/> when the affect was removed.</returns>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    public static bool Check(Character victim, int skill, int dispelLevel, Random random)
    {
        ArgumentNullException.ThrowIfNull(victim);
        ArgumentNullException.ThrowIfNull(random);

        // Every affect of that spell gets its own saving throw, and a spell that put two on
        // the character has to beat both of them.
        foreach (Affect affect in victim.Affects)
        {
            if (affect.Type != skill)
            {
                continue;
            }

            if (!SpellSave.SavesDispel(dispelLevel, affect.Level, affect.Duration, random))
            {
                AffectEngine.Strip(victim, skill);
                return true;
            }

            affect.Level--;
        }

        return false;
    }
}
