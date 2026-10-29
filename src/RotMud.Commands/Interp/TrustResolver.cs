using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.Interp;

/// <summary>
/// The <c>get_trust</c> port from <c>handler.c:772</c>.
/// </summary>
/// <remarks>
/// ROT lets a staff member park a higher trust value on a character and opt in
/// with <c>COMM_TRUE_TRUST</c>. Mobiles never outrank a hero, which keeps a
/// level 110 mobile from clearing immortal-gated commands. A body that is being
/// puppeted answers with its puppeteer's trust, which is what lets a switched staff
/// member use <c>return</c> and everything else from inside the mobile.
/// </remarks>
public static class TrustResolver
{
    /// <summary>
    /// Trusted level used for command gating and visibility checks.
    /// </summary>
    /// <param name="character">Character to evaluate.</param>
    /// <returns>The character's trust value.</returns>
    public static int Resolve(Character character)
    {
        // The source reads desc->original before anything else.
        if (character.Original is Character puppeteer)
        {
            character = puppeteer;
        }

        if (character.Trust != 0 && (character.Comm & CommFlags.TrueTrust) != 0)
        {
            return character.Trust;
        }

        if (character.IsNpc && character.Level >= Levels.Hero)
        {
            return Levels.Hero - 1;
        }

        return character.Level;
    }
}
