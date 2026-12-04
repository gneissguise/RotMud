using RotMud.Commands.Interp;
using RotMud.Core.Domain;

namespace RotMud.Commands.Verbs;

/// <summary>
/// The weapon check at the end of <c>affect_modify</c> (<c>handler.c:1078</c>): when a strength
/// change leaves a character holding a weapon heavier than they can lift, the weapon lands on
/// the floor.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// The check belongs to <c>affect_modify</c>, which <see cref="RotMud.Core.Affects.AffectEngine"/>
/// owns, but the two lines it writes need a sink and Core has none. The state change lives on
/// <see cref="Character.DropOverweightWeapon"/> and the verbs that can speak call it: wearing or
/// removing a piece, a spell that moves strength, and the tick that expires a strength affect.
/// </para>
/// <para>
/// The source needs a guard here because dropping a weapon unapplies whatever affects it carried,
/// which can re-enter this check. The port keeps that guard on
/// <see cref="Character.SuppressWeaponDrop"/> so it follows the character rather than the thread,
/// and clears it in a <c>finally</c> on every path.
/// </para>
/// </remarks>
internal static class WeaponCheck
{
    /// <summary>Drops the wielded weapon when it is now too heavy, and says so.</summary>
    /// <param name="context">Command context of the character holding it.</param>
    /// <param name="character">Character to check.</param>
    internal static void DropIfTooHeavy(in CommandContext context, Character character)
    {
        if (character.SuppressWeaponDrop)
        {
            return;
        }

        character.SuppressWeaponDrop = true;

        try
        {
            if (character.DropOverweightWeapon() is not GameObject weapon)
            {
                return;
            }

            Act.Write(context, "You drop $p.", ActTarget.ToChar, null, weapon);
            Act.Write(context, "$n drops $p.", ActTarget.ToRoom, null, weapon);
        }
        finally
        {
            character.SuppressWeaponDrop = false;
        }
    }
}
