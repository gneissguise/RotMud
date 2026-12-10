using System.Text;
using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Core.Domain;
using RotMud.Core.Progression;

namespace RotMud.Commands.Verbs;

/// <summary>
/// Runs <c>remort</c>: change a character's class in place, keeping level and experience and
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
/// <para>
/// A god or higher may name a mortal after the class, and the same change is applied to that
/// character. The target must be online, below hero level, and not fighting. The remote form
/// exists so staff can give a mortal another class's base and default groups without editing
/// the class field by hand and leaving the skill table behind.
/// </para>
/// </remarks>
public static class RemortCommand
{
    /// <summary>Learned percentage the class weapon receives, from <c>comm.c:2528</c>.</summary>
    private const int CreationWeaponSkill = 40;

    /// <summary>What a bare <c>remort</c> prints.</summary>
    public const string Usage = "Syntax: remort <class> [character]";

    /// <summary>Refusal when the class name does not resolve.</summary>
    public const string UnknownClassLine = "That is not a valid class.";

    /// <summary>Refusal while a fight is in progress.</summary>
    public const string FightingLine = "You cannot remort while fighting.";

    /// <summary>Refusal when a lower rank tries to remort somebody else.</summary>
    public const string RemoteRefusalLine = "Only a god may remort another character.";

    /// <summary>Refusal when the named character is not in the world.</summary>
    public const string TheyArentHereLine = "They aren't here.";

    /// <summary>Refusal when the named character is a mobile.</summary>
    public const string NotOnNpcsLine = "Not on NPC's.";

    /// <summary>Refusal when the named character is a hero or an immortal.</summary>
    public const string NotMortalLine = "Only a mortal may be remorted by another.";

    /// <summary>Refusal when the target is in a fight.</summary>
    public const string TargetFightingLine = "They cannot remort while fighting.";

    /// <summary>Runs <c>remort</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Class name or prefix, then an optional character.</param>
    public static void Execute(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;

        if (actor.IsNpc)
        {
            return;
        }

        ReadOnlySpan<char> word = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);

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

        ReadOnlySpan<char> targetName = ArgumentReader.Word(rest, out _);
        bool remote = !targetName.IsEmpty;
        Character target = actor;

        if (remote)
        {
            if (WorldSearch.FindCharacter(context, targetName) is not Character found)
            {
                SendToCharacter.WriteLine(context, TheyArentHereLine);
                return;
            }

            if (ReferenceEquals(found, actor))
            {
                // Naming yourself is the self form, so the rank gate does not apply.
                remote = false;
            }
            else
            {
                if (TrustResolver.Resolve(actor) < Levels.God)
                {
                    SendToCharacter.WriteLine(context, RemoteRefusalLine);
                    return;
                }

                if (found.IsNpc)
                {
                    SendToCharacter.WriteLine(context, NotOnNpcsLine);
                    return;
                }

                if (found.Level >= Levels.Hero)
                {
                    SendToCharacter.WriteLine(context, NotMortalLine);
                    return;
                }

                target = found;
            }
        }

        if (newClass == target.Class)
        {
            SendToCharacter.WriteLine(
                context,
                remote
                    ? target.Name + " is already "
                        + ClassTable.NameOf(target.Class).ToString() + "."
                    : "You are already "
                        + ClassTable.NameOf(actor.Class).ToString() + ".");
            return;
        }

        if (target.Fighting is not null)
        {
            SendToCharacter.WriteLine(context, remote ? TargetFightingLine : FightingLine);
            return;
        }

        int oldClass = target.Class;
        ApplyRemort(target, newClass);

        string oldName = ClassTable.NameOf(oldClass).ToString();
        string newName = ClassTable.NameOf(newClass).ToString();

        if (remote)
        {
            SendToCharacter.WriteLine(
                context,
                "You remort " + target.Name + " from " + oldName + " to " + newName
                + ". Their level and experience are unchanged, and the " + newName
                + " skills are now theirs.");
            SendToCharacter.WriteLine(
                context,
                target,
                actor.Name + " remorts you from " + oldName + " to " + newName
                + ". Your level and experience are unchanged, and the " + newName
                + " skills are now yours.");
            Act.Write(context, "$N is remade in a shimmer of silver light.", ActTarget.ToNotVictim, target);
        }
        else
        {
            SendToCharacter.WriteLine(
                context,
                "You remort from " + oldName + " to " + newName
                + ". Your level and experience are unchanged, and the " + newName
                + " skills are now yours.");
            Act.Write(context, "$n is remade in a shimmer of silver light.", ActTarget.ToRoom);
        }

        context.Sink.SaveCharacter(target);
    }

    /// <summary>Changes the class and adds the new class's base and default groups.</summary>
    /// <param name="target">Character being remorted.</param>
    /// <param name="newClass">Class being entered.</param>
    private static void ApplyRemort(Character target, int newClass)
    {
        target.Class = newClass;
        SkillGrants.Add(target, ClassTable.BaseGroupOf(newClass));
        SkillGrants.Add(target, ClassTable.DefaultGroupOf(newClass));
        GrantClassWeapon(target, newClass);
    }

    /// <summary>Raises the new class's weapon skill to the creation value when it is lower.</summary>
    /// <param name="character">Character being remorted.</param>
    /// <param name="classIndex">Class being entered.</param>
    private static void GrantClassWeapon(Character character, int classIndex)
    {
        ReadOnlySpan<char> weapon = ClassTable.WeaponSkillOf(classIndex);
        int skill = SkillTable.Lookup(weapon);

        if (skill > 0 && character.GetLearned(skill) < CreationWeaponSkill)
        {
            character.SetLearned(skill, CreationWeaponSkill);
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
