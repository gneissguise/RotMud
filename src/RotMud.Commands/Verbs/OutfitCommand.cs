// Ported from RoT 1.4 (rot14-src/src/act_wiz.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Combat;
using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Core.Combat;
using RotMud.Core.Domain;

namespace RotMud.Commands.Verbs;

/// <summary>
/// The <c>do_outfit</c> port from <c>act_wiz.c:268</c>: the light, the vest, the weapon, and the
/// shield a new player is handed.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// The verb fills the four slots a character would otherwise have to shop for, and it only fills
/// an empty one, so running it twice gives nothing new. The weapon is the school prototype for
/// whichever weapon skill the character has practised most, which is how a mage ends up with a
/// dagger and a warrior with a sword. Every piece is free: the source zeroes the cost so it cannot
/// be sold back for silver.
/// </para>
/// <para>
/// Only a character below level ten is served; anyone else is told to find their own equipment.
/// </para>
/// </remarks>
public static class OutfitCommand
{
    /// <summary>Highest level <c>outfit</c> serves.</summary>
    public const int MaximumLevel = 9;

    /// <summary>The refusal for anyone above the newbie levels.</summary>
    public const string FindItYourselfLine = "Find it yourself!";

    /// <summary>The refusal when the pack is already full.</summary>
    public const string HandsFullLine = "You can't carry any more items.";

    // weapon_table from const.c:102, in its order, so the tie-break matches the source. A staff
    // is practised as a spear there, which is why the vnum and the skill differ.
    private static readonly (int Vnum, int Skill)[] SchoolWeapons =
    [
        (ObjectVnums.SchoolSword, CombatSkills.Sword),
        (ObjectVnums.SchoolMace, CombatSkills.Mace),
        (ObjectVnums.SchoolDagger, CombatSkills.Dagger),
        (ObjectVnums.SchoolAxe, CombatSkills.Axe),
        (ObjectVnums.SchoolStaff, CombatSkills.Spear),
        (ObjectVnums.SchoolFlail, CombatSkills.Flail),
        (ObjectVnums.SchoolWhip, CombatSkills.Whip),
        (ObjectVnums.SchoolPolearm, CombatSkills.Polearm),
    ];

    /// <summary>Runs <c>outfit</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored, as in the source.</param>
    public static void Execute(in CommandContext context, ReadOnlySpan<char> argument)
    {
        _ = argument;

        Character actor = context.Character;

        if (actor.Level > MaximumLevel || actor.IsNpc)
        {
            SendToCharacter.WriteLine(context, FindItYourselfLine);
            return;
        }

        if (actor.GetEquipment(WearSlots.Light) is null)
        {
            Give(context, actor, ObjectVnums.SchoolBanner, WearSlots.Light, "$G gives you a light.");
        }

        if (actor.GetEquipment(WearSlots.Body) is null)
        {
            Give(context, actor, ObjectVnums.SchoolVest, WearSlots.Body, "$G gives you a vest.");
        }

        if (actor.GetEquipment(WearSlots.Wield) is null)
        {
            Give(context, actor, BestWeaponVnum(actor), WearSlots.Wield, "$G gives you a weapon.");
        }

        GameObject? wielded = actor.GetEquipment(WearSlots.Wield);

        bool twoHanded = wielded is not null
            && wielded.ItemType == ItemTypes.Weapon
            && ((WeaponFlags)wielded.Value[4] & WeaponFlags.TwoHands) != 0;

        if (!twoHanded && actor.GetEquipment(WearSlots.Shield) is null)
        {
            Give(context, actor, ObjectVnums.SchoolShield, WearSlots.Shield, "$G gives you a shield.");
        }
    }

    /// <summary>
    /// The school weapon for the weapon skill this character has practised most, the
    /// <c>weapon_table</c> scan.
    /// </summary>
    /// <param name="actor">Character being equipped.</param>
    /// <returns>A vnum, defaulting to the school sword.</returns>
    public static int BestWeaponVnum(Character actor)
    {
        ArgumentNullException.ThrowIfNull(actor);

        int bestSkill = -1;
        int vnum = ObjectVnums.SchoolSword;

        foreach ((int candidateVnum, int skill) in SchoolWeapons)
        {
            if (bestSkill < 0 || actor.GetLearned(bestSkill) < actor.GetLearned(skill))
            {
                bestSkill = skill;
                vnum = candidateVnum;
            }
        }

        return vnum;
    }

    private static void Give(
        in CommandContext context,
        Character actor,
        int vnum,
        int slot,
        string message)
    {
        if (actor.CarryNumber + 1 > actor.CarryCapacityNumber)
        {
            SendToCharacter.WriteLine(context, HandsFullLine);
            return;
        }

        if (context.World.GetObjectPrototype(vnum) is not ObjectData prototype)
        {
            return;
        }

        GameObject item = GameObject.FromPrototype(prototype);

        item.Cost = 0;
        context.World.AddGameObject(item);
        actor.AddCarried(item);
        actor.Wear(item, slot);

        Act.Write(context, message, ActTarget.ToChar);
    }
}
