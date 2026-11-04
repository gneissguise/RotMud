using System.Text;
using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Core.Domain;
using RotMud.Core.Progression;

namespace RotMud.Commands.Verbs;

/// <summary>
/// Runs <c>remort</c>: change an immortal's class in place, keeping level and experience and
/// adding the new class's skills.
/// </summary>
/// <remarks>
/// <para>
/// ROT 1.4 has no remort command, so this row is a port addition. The source's only class
/// change is <c>set class</c>, which writes the field and leaves the skill table alone. A
/// character who uses it keeps the old class's spells and never receives the new class's
/// groups, which is the gap this command fills.
/// </para>
/// <para>
/// The remort is additive on purpose. <see cref="SkillGrants.Add"/> adds the base and default
/// groups of the new class at one percent per unknown member, so every skill the character
/// already had keeps its percentage and every group it already knew stays known. A character
/// therefore ends up with the union of the two classes rather than a replacement, which is what
/// an immortal remort is for. The class weapon is raised to the creation value of forty only
/// when the character is below it.
/// </para>
/// <para>
/// Nothing that costs the player progress is touched: level, experience, practices, training
/// sessions, statistics, vitals, money, alignment, and carried objects are left exactly as they
/// were. The new class's prime attribute and level gates apply immediately because both are
/// computed from <see cref="Character.Class"/>.
/// </para>
/// </remarks>
public static class RemortCommand
{
    /// <summary>Learned percentage the class weapon receives, from <c>comm.c:2528</c>.</summary>
    private const int CreationWeaponSkill = 40;

    /// <summary>What a bare <c>remort</c> prints.</summary>
    public const string Usage = "Syntax: remort <class>";

    /// <summary>Refusal when the class name does not resolve.</summary>
    public const string UnknownClassLine = "That is not a valid class.";

    /// <summary>Refusal while a fight is in progress.</summary>
    public const string FightingLine = "You cannot remort while fighting.";

    /// <summary>Runs <c>remort</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Class name or prefix.</param>
    public static void Execute(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character ch = context.Character;

        if (ch.IsNpc)
        {
            return;
        }

        ReadOnlySpan<char> word = ArgumentReader.Word(argument, out _);

        if (word.IsEmpty)
        {
            SendToCharacter.WriteLine(context, Usage);
            SendToCharacter.WriteLine(context, PossibleClasses());
            return;
        }

        int newClass = ClassTable.Lookup(word);

        if (newClass < 0)
        {
            SendToCharacter.WriteLine(context, UnknownClassLine + " " + PossibleClasses());
            return;
        }

        if (newClass == ch.Class)
        {
            SendToCharacter.WriteLine(
                context,
                "You are already " + ClassTable.NameOf(ch.Class).ToString() + ".");
            return;
        }

        if (ch.Fighting is not null)
        {
            SendToCharacter.WriteLine(context, FightingLine);
            return;
        }

        int oldClass = ch.Class;
        ch.Class = newClass;

        SkillGrants.Add(ch, ClassTable.BaseGroupOf(newClass));
        SkillGrants.Add(ch, ClassTable.DefaultGroupOf(newClass));
        GrantClassWeapon(ch, newClass);

        SendToCharacter.WriteLine(
            context,
            "You remort from " + ClassTable.NameOf(oldClass).ToString()
            + " to " + ClassTable.NameOf(newClass).ToString()
            + ". Your level and experience are unchanged, and the "
            + ClassTable.NameOf(newClass).ToString() + " skills are now yours.");
        Act.Write(context, "$n is remade in a shimmer of silver light.", ActTarget.ToRoom);

        context.Sink.SaveCharacter(ch);
    }

    /// <summary>Raises the new class's weapon skill to the creation value when it is lower.</summary>
    /// <param name="ch">Character being remorted.</param>
    /// <param name="classIndex">Class being entered.</param>
    private static void GrantClassWeapon(Character ch, int classIndex)
    {
        ReadOnlySpan<char> weapon = ClassTable.WeaponSkillOf(classIndex);
        int skill = SkillTable.Lookup(weapon);

        if (skill > 0 && ch.GetLearned(skill) < CreationWeaponSkill)
        {
            ch.SetLearned(skill, CreationWeaponSkill);
        }
    }

    private static string PossibleClasses()
    {
        StringBuilder builder = new("Possible classes are: ");

        for (int index = 0; index < ClassTable.Count; index++)
        {
            if (index > 0)
            {
                builder.Append(' ');
            }

            builder.Append(ClassTable.NameOf(index));
        }

        builder.Append('.');

        return builder.ToString();
    }
}
