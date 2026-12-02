using RotMud.Core.Domain;

namespace RotMud.Core.Progression;

/// <summary>
/// The finishing steps of the new-character path in <c>nanny</c>
/// (<c>rot14-src/src/comm.c:2602</c>).
/// </summary>
/// <remarks>
/// <para>
/// ROT bakes a handful of values into a brand new character after the last creation
/// prompt: three points on the class prime attribute, one level's experience, the
/// vital maxima, twenty-five practices, twenty-three training sessions, and the
/// level-one title.
/// </para>
/// <para>
/// The survival pack, its contents, the three map objects, and the move to
/// <c>ROOM_VNUM_SCHOOL</c> are given by <see cref="NewbieEquipment"/> when the session
/// that just registered enters play, so nothing about the pack is finished here. The
/// customization branch of <c>nanny</c> is the part this path still skips: an
/// uncustomized character takes the class base group and no default group.
/// </para>
/// </remarks>
public static class CharacterCreation
{
    /// <summary>Practices a new character starts with, <c>ch-&gt;practice</c>.</summary>
    public const int StartingPractice = 25;

    /// <summary>Training sessions a new character starts with, <c>ch-&gt;train</c>.</summary>
    public const int StartingTrain = 23;

    /// <summary>Bonus applied to the class prime attribute.</summary>
    public const int PrimeAttributeBonus = 3;

    /// <summary>Applies the finishing bonuses to a finished character.</summary>
    /// <param name="character">Character leaving creation.</param>
    /// <exception cref="ArgumentNullException"><paramref name="character"/> is null.</exception>
    public static void Finish(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);

        int prime = ClassTable.PrimeAttribute(character.Class);

        if ((uint)prime < Stats.Count && prime < character.PermStats.Length)
        {
            character.PermStats[prime] += PrimeAttributeBonus;
        }

        character.Level = 1;
        character.Experience = Experience.Cost(character);
        character.Vitals.Hit = character.Vitals.MaxHit;
        character.Vitals.Mana = character.Vitals.MaxMana;
        character.Vitals.Move = character.Vitals.MaxMove;
        character.Practice = StartingPractice;
        character.Train = StartingTrain;
        character.Title = TitleFor(character);

        // nanny grants the basic group, the class base group, and recall before it
        // offers the customization branch, so an uncustomized character gets exactly
        // this much.
        SkillGrants.GrantStartingSkills(character);
    }

    /// <summary>
    /// The <c>set_title</c> form of a character's current class title.
    /// </summary>
    /// <param name="character">Character to title.</param>
    /// <returns>
    /// <c>" the &lt;title&gt;"</c>, or an empty string when the class or level has no
    /// title. <c>set_title</c> prepends a space so the name reads as one phrase.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="character"/> is null.</exception>
    public static string TitleFor(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);

        if (character.IsNpc)
        {
            return "";
        }

        string title = TitleTable.TitleOf(character.Class, character.Level, character.Sex == 2);

        return title.Length == 0 ? "" : " the " + title;
    }
}
