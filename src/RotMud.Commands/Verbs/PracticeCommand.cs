using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Progression;

namespace RotMud.Commands.Verbs;

/// <summary>
/// The <c>do_practice</c> port from <c>act_info.c:3406</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// With no argument it lists every skill the character can already see, three to a
/// line, and the practices left. With one it needs a mob carrying
/// <see cref="ActFlags.Practice"/> in the room, an awake character, and a practice
/// session to spend, then raises the skill by the intelligence learn rate divided by
/// the class rating, capped at the class skill adept.
/// </para>
/// <para>
/// The gain is the source's integer division with no floor, so a low-intelligence
/// character practising a high-rating skill can spend a session for nothing. That is
/// what the C code does; the port keeps it rather than inventing a minimum.
/// </para>
/// <para>
/// The room and room-mate lines are the source's own <c>act</c> calls. They are built
/// here instead of through the act engine because the engine has no <c>$T</c> token yet,
/// which is what <c>act("You practice $T.")</c> relies on.
/// </para>
/// </remarks>
public static class PracticeCommand
{
    private const int NameColumn = 18;
    private const int PercentColumn = 3;

    private const string NoPracticesMessage = "You have no practice sessions left.";
    private const string CannotPracticeMessage = "You can't practice that.";
    private const string NotAwakeMessage = "In your dreams, or what?";
    private const string NoTrainerMessage = "You can't do that here.";

    /// <summary>Runs <c>practice</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Skill name, or empty to list.</param>
    public static void Execute(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character character = context.Character;

        if (character.IsNpc)
        {
            return;
        }

        // do_practice hands the whole argument to find_spell, so a quoted multi-word name is
        // not the same as the unquoted one.
        ReadOnlySpan<char> name = argument.Trim();

        if (name.IsEmpty)
        {
            WriteList(context, character);
            return;
        }

        if (!character.IsAwake)
        {
            SendToCharacter.WriteLine(context, NotAwakeMessage);
            return;
        }

        if (!RoomSearch.HasMobileWithAct(character.InRoom, ActFlags.Practice))
        {
            SendToCharacter.WriteLine(context, NoTrainerMessage);
            return;
        }

        if (character.Practice <= 0)
        {
            SendToCharacter.WriteLine(context, NoPracticesMessage);
            return;
        }

        int skill = SkillTable.FindSpell(name, character);

        if (skill <= 0
            || character.Level < SkillTable.LevelOf(skill, character.Class)
            || !character.KnowsSkill(skill)
            || SkillTable.RatingOf(skill, character.Class) == 0)
        {
            SendToCharacter.WriteLine(context, CannotPracticeMessage);
            return;
        }

        int learned = character.GetLearned(skill);
        string skillName = SkillTable.NameOf(skill).ToString();

        if (learned >= SkillGrants.SkillAdept)
        {
            SendToCharacter.WriteLine(context, "You are already learned at " + skillName + ".");
            return;
        }

        character.Practice--;

        int gain = AttributeTables.LearnRate(character.GetCurrentStat(Stats.Intelligence))
            / SkillTable.RatingOf(skill, character.Class);

        learned = Math.Min(learned + gain, SkillGrants.SkillAdept);
        character.SetLearned(skill, learned);

        if (learned < SkillGrants.SkillAdept)
        {
            SendToCharacter.WriteLine(context, "You practice " + skillName + ".");
            Act.Write(context, "$n practices " + skillName + ".", ActTarget.ToRoom);
        }
        else
        {
            SendToCharacter.WriteLine(context, "You are now learned at " + skillName + ".");
            Act.Write(context, "$n is now learned at " + skillName + ".", ActTarget.ToRoom);
        }
    }

    private static void WriteList(in CommandContext context, Character character)
    {
        int column = 0;

        for (int skill = 0; skill < SkillTable.Count; skill++)
        {
            if (character.Level < SkillTable.LevelOf(skill, character.Class)
                || !character.KnowsSkill(skill))
            {
                continue;
            }

            SendToCharacter.Write(
                context,
                VerbText.Pad(SkillTable.NameOf(skill), NameColumn)
                + " "
                + VerbText.PadNumber(character.GetLearned(skill), PercentColumn)
                + "%  ");

            if (++column % 3 == 0)
            {
                SendToCharacter.WriteLine(context, "");
            }
        }

        if (column % 3 != 0)
        {
            SendToCharacter.WriteLine(context, "");
        }

        SendToCharacter.WriteLine(
            context,
            "You have " + VerbText.Number(character.Practice) + " practice sessions left.");
    }
}
