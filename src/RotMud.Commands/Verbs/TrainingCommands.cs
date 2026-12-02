// Ported from RoT 1.4 (rot14-src/src/skills.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Commands.Progression;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Progression;

namespace RotMud.Commands.Verbs;

/// <summary>
/// The trainer trio: <c>gain</c>, <c>groups</c>, and <c>class</c> from
/// <c>skills.c</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// <c>gain</c> is the only verb that spends training sessions on knowledge, and it
/// needs a mobile carrying <see cref="ActFlags.Gain"/>. Its four fixed words
/// convert between practices and sessions, or buy creation points back;
/// everything else is a group or a single skill, priced by the
/// <c>rating</c> column for the character's class.
/// </para>
/// <para>
/// <c>groups</c> and <c>class</c> are the same three views of the same table: what
/// the character holds, everything the table names, and the members of one group.
/// <c>groups</c> leaves the member listing to <c>class</c>, and <c>class</c> prices
/// each member by the level the character's class learns it.
/// </para>
/// </remarks>
public static class TrainingCommands
{
    /// <summary>Refusal when no trainer is in the room.</summary>
    public const string NoTrainerLine = "You can't do that here.";

    /// <summary>Refusal when a session or a practice is missing.</summary>
    public const string NotReadyLine = "$N tells you '{aYou are not yet ready.{x'";

    /// <summary>Reply from <c>groups</c> pointing at the friendlier listing.</summary>
    public const string ClassHintLine = "Use the class command (help class) for a listing";

    private const string AlreadyKnownGroupLine = "$N tells you '{aYou already know that group!{x'";

    private const string AlreadyKnownSkillLine = "$N tells you '{aYou already know that skill!{x'";

    private const string GroupBeyondPowersLine = "$N tells you '{aThat group is beyond your powers.{x'";

    private const string SkillBeyondPowersLine = "$N tells you '{aThat skill is beyond your powers.{x'";

    private const string GroupNotReadyLine = "$N tells you '{aYou are not yet ready for that group.{x'";

    private const string SkillNotReadyLine = "$N tells you '{aYou are not yet ready for that skill.{x'";

    private const string FullGroupLine = "$N tells you '{aYou must learn the full group.{x'";

    private const string NoPointLine = "$N tells you '{aThere would be no point in that.{x'";

    private const string NotUnderstoodLine = "$N tells you '{aI do not understand...{x'";

    private const string TrainedLine = "$N trains you in the art of $t";

    /// <summary>Sessions a <c>convert</c> spends, and practices a <c>study</c> yields.</summary>
    public const int SessionsPerPractice = 6;

    /// <summary>Sessions a <c>points</c> purchase costs.</summary>
    public const int SessionsPerPoint = 2;

    /// <summary>Creation points below which buying more back is pointless.</summary>
    public const int MinimumPointsToBuy = 40;

    /// <summary>Names one row of a three column listing.</summary>
    public const int ListingWidth = 20;

    /// <summary>Runs <c>gain</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Fixed word, group name, or skill name.</param>
    public static void Gain(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character ch = context.Character;

        if (ch.IsNpc)
        {
            return;
        }

        if (RoomSearch.FindMobileWithAct(ch.InRoom, ActFlags.Gain) is not Character trainer)
        {
            SendToCharacter.WriteLine(context, NoTrainerLine);
            return;
        }

        ReadOnlySpan<char> word = ArgumentReader.Word(argument, out _);

        if (word.IsEmpty)
        {
            Act.Write(context, "$N says '{aPardon me?{x'", ActTarget.ToChar, trainer);
            return;
        }

        if (Starts(word, "list"))
        {
            WriteGainList(context, ch);
            return;
        }

        if (Starts(word, "convert"))
        {
            if (ch.Practice < SessionsPerPractice)
            {
                Act.Write(context, NotReadyLine, ActTarget.ToChar, trainer);
                return;
            }

            Act.Write(
                context,
                "$N helps you apply your practice to training",
                ActTarget.ToChar,
                trainer);

            ch.Practice -= SessionsPerPractice;
            ch.Train++;
            return;
        }

        if (Starts(word, "study"))
        {
            if (ch.Train < 1)
            {
                Act.Write(context, NotReadyLine, ActTarget.ToChar, trainer);
                return;
            }

            Act.Write(
                context,
                "$N helps you apply your training to practice",
                ActTarget.ToChar,
                trainer);

            ch.Train--;
            ch.Practice += SessionsPerPractice;
            return;
        }

        if (Starts(word, "points"))
        {
            if (ch.Train < SessionsPerPoint)
            {
                Act.Write(context, NotReadyLine, ActTarget.ToChar, trainer);
                return;
            }

            if (ch.CreationPoints <= MinimumPointsToBuy)
            {
                Act.Write(context, NoPointLine, ActTarget.ToChar, trainer);
                return;
            }

            Act.Write(
                context,
                "$N trains you, and you feel more at ease with your skills.",
                ActTarget.ToChar,
                trainer);

            ch.Train -= SessionsPerPoint;
            ch.CreationPoints--;
            ch.Experience = Experience.Cost(ch) * ch.Level;
            return;
        }

        int group = GroupTable.Lookup(argument);

        if (group >= 0)
        {
            BuyGroup(context, ch, trainer, group);
            return;
        }

        int skill = SkillTable.Lookup(word);

        if (skill >= 0)
        {
            BuySkill(context, ch, trainer, skill);
            return;
        }

        Act.Write(context, NotUnderstoodLine, ActTarget.ToChar, trainer);
    }

    /// <summary>Runs <c>groups</c>, and the <c>info</c> row that shares its handler.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Empty for what is held, <c>all</c>, or a group name.</param>
    public static void Groups(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character ch = context.Character;

        if (ch.IsNpc)
        {
            return;
        }

        SendToCharacter.WriteLine(context, ClassHintLine);
        SendToCharacter.WriteLine(context, "more in tune with your current character.");
        SendToCharacter.WriteLine(context, "");

        if (argument.IsEmpty)
        {
            WriteHeldGroups(context, ch);
            WriteCreationPoints(context, ch);
            return;
        }

        if (argument.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            WriteEveryGroup(context);
            return;
        }

        int group = GroupTable.Lookup(argument);

        if (group < 0)
        {
            SendToCharacter.WriteLine(context, "No group of that name exist.");
            SendToCharacter.WriteLine(
                context,
                "Type 'groups all' or 'info all' for a full listing.");
            return;
        }

        WriteGroupMembers(context, group);
    }

    /// <summary>Runs <c>class</c>, the class-aware view of the same table.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Empty for what is held, <c>all</c>, or a group name.</param>
    public static void Class(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character ch = context.Character;

        if (ch.IsNpc)
        {
            return;
        }

        if (argument.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Groups you currently have:");
            SendToCharacter.WriteLine(context, "--------------------------");
            WriteHeldGroups(context, ch);
            WriteCreationPoints(context, ch);
            return;
        }

        if (argument.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            SendToCharacter.WriteLine(context, "Groups available to your class:");
            SendToCharacter.WriteLine(context, "-------------------------------");
            WriteClassGroups(context, ch);
            return;
        }

        int group = GroupTable.Lookup(argument);

        if (group < 0)
        {
            SendToCharacter.WriteLine(context, "No group of that name exist.");
            SendToCharacter.WriteLine(context, "Type 'class all' for a full listing.");
            return;
        }

        SendToCharacter.WriteLine(context, "Spells available in this group:");
        SendToCharacter.WriteLine(context, "-------------------------------");
        SendToCharacter.WriteLine(
            context,
            "{BLevel{x-{GSpell{x--------------- {BLevel{x-{GSpell{x---------------");

        int col = 0;

        foreach (string member in GroupTable.MembersOf(group))
        {
            if (SpellAvailable(ch, member) is not int slot)
            {
                continue;
            }

            SendToCharacter.Write(
                context,
                "{B" + VerbText.Pad(VerbText.Number(SkillTable.LevelOf(slot, ch.Class)), 5)
                + " {G" + member.PadRight(ListingWidth, ' ') + " ");

            if (++col % 2 == 0)
            {
                SendToCharacter.WriteLine(context, "{x");
            }
        }

        if (col % 2 != 0)
        {
            SendToCharacter.WriteLine(context, "{x");
        }
    }

    private static void BuyGroup(
        in CommandContext context,
        Character ch,
        Character trainer,
        int group)
    {
        if (ch.KnowsGroup(group))
        {
            Act.Write(context, AlreadyKnownGroupLine, ActTarget.ToChar, trainer);
            return;
        }

        int rating = GroupTable.RatingOf(group, ch.Class);

        if (rating <= 0)
        {
            Act.Write(context, GroupBeyondPowersLine, ActTarget.ToChar, trainer);
            return;
        }

        if (ch.Train < rating)
        {
            Act.Write(context, GroupNotReadyLine, ActTarget.ToChar, trainer);
            return;
        }

        SkillGrants.Add(ch, GroupTable.NameOf(group));
        Act.Write(
            context,
            TrainedLine,
            ActTarget.ToChar,
            trainer,
            text: GroupTable.NameOf(group).ToString());

        ch.Train -= rating;
    }

    private static void BuySkill(
        in CommandContext context,
        Character ch,
        Character trainer,
        int skill)
    {
        if (SkillTable.IsSpell(skill))
        {
            Act.Write(context, FullGroupLine, ActTarget.ToChar, trainer);
            return;
        }

        if (ch.KnowsSkill(skill))
        {
            Act.Write(context, AlreadyKnownSkillLine, ActTarget.ToChar, trainer);
            return;
        }

        int rating = SkillTable.RatingOf(skill, ch.Class);

        if (rating <= 0)
        {
            Act.Write(context, SkillBeyondPowersLine, ActTarget.ToChar, trainer);
            return;
        }

        if (ch.Train < rating)
        {
            Act.Write(context, SkillNotReadyLine, ActTarget.ToChar, trainer);
            return;
        }

        ch.SetLearned(skill, 1);
        Act.Write(
            context,
            TrainedLine,
            ActTarget.ToChar,
            trainer,
            text: SkillTable.NameOf(skill).ToString());

        ch.Train -= rating;
    }

    private static void WriteGainList(in CommandContext context, Character ch)
    {
        SendToCharacter.WriteLine(
            context,
            "group              cost  group              cost  group              cost");

        int col = 0;

        for (int group = 0; group < GroupTable.Count; group++)
        {
            int rating = GroupTable.RatingOf(group, ch.Class);

            if (ch.KnowsGroup(group) || rating <= 0)
            {
                continue;
            }

            SendToCharacter.Write(
                context,
                GroupTable.NameOf(group).ToString().PadRight(ListingWidth, ' ')
                + " " + VerbText.Number(rating).PadRight(5, ' ') + " ");

            if (++col % 3 == 0)
            {
                SendToCharacter.WriteLine(context, "");
            }
        }

        if (col % 3 != 0)
        {
            SendToCharacter.WriteLine(context, "");
        }

        SendToCharacter.WriteLine(context, "");
        SendToCharacter.WriteLine(
            context,
            "skill              cost  skill              cost  skill              cost");

        col = 0;

        for (int skill = 0; skill < SkillTable.Count; skill++)
        {
            if (ch.KnowsSkill(skill)
                || SkillTable.IsSpell(skill)
                || SkillTable.RatingOf(skill, ch.Class) <= 0)
            {
                continue;
            }

            SendToCharacter.Write(
                context,
                SkillTable.NameOf(skill).ToString().PadRight(ListingWidth, ' ')
                + " " + VerbText.Number(SkillTable.RatingOf(skill, ch.Class)).PadRight(5, ' ')
                + " ");

            if (++col % 3 == 0)
            {
                SendToCharacter.WriteLine(context, "");
            }
        }

        if (col % 3 != 0)
        {
            SendToCharacter.WriteLine(context, "");
        }
    }

    private static void WriteHeldGroups(in CommandContext context, Character ch)
    {
        int col = 0;

        for (int group = 0; group < GroupTable.Count; group++)
        {
            if (!ch.KnowsGroup(group))
            {
                continue;
            }

            SendToCharacter.Write(
                context,
                GroupTable.NameOf(group).ToString().PadRight(ListingWidth, ' ') + " ");

            if (++col % 3 == 0)
            {
                SendToCharacter.WriteLine(context, "");
            }
        }

        if (col % 3 != 0)
        {
            SendToCharacter.WriteLine(context, "");
        }
    }

    private static void WriteEveryGroup(in CommandContext context)
    {
        int col = 0;

        for (int group = 0; group < GroupTable.Count; group++)
        {
            SendToCharacter.Write(
                context,
                GroupTable.NameOf(group).ToString().PadRight(ListingWidth, ' ') + " ");

            if (++col % 3 == 0)
            {
                SendToCharacter.WriteLine(context, "");
            }
        }

        if (col % 3 != 0)
        {
            SendToCharacter.WriteLine(context, "");
        }
    }

    private static void WriteClassGroups(in CommandContext context, Character ch)
    {
        int col = 0;

        for (int group = 0; group < GroupTable.Count; group++)
        {
            if (GroupTable.RatingOf(group, ch.Class) <= 0)
            {
                continue;
            }

            SendToCharacter.Write(
                context,
                GroupTable.NameOf(group).ToString().PadRight(ListingWidth, ' ') + " ");

            if (++col % 3 == 0)
            {
                SendToCharacter.WriteLine(context, "");
            }
        }

        if (col % 3 != 0)
        {
            SendToCharacter.WriteLine(context, "");
        }
    }

    private static void WriteGroupMembers(in CommandContext context, int group)
    {
        int col = 0;

        foreach (string member in GroupTable.MembersOf(group))
        {
            SendToCharacter.Write(context, member.PadRight(ListingWidth, ' ') + " ");

            if (++col % 3 == 0)
            {
                SendToCharacter.WriteLine(context, "");
            }
        }

        if (col % 3 != 0)
        {
            SendToCharacter.WriteLine(context, "");
        }
    }

    private static void WriteCreationPoints(in CommandContext context, Character ch) =>
        SendToCharacter.WriteLine(
            context,
            "Creation points: " + VerbText.Number(ch.CreationPoints));

    /// <summary>
    /// The <c>spell_avail</c> port: the skill slot a group member names, when the
    /// character's class can learn it.
    /// </summary>
    /// <param name="ch">Character whose class gates the check.</param>
    /// <param name="name">Member name from the group table.</param>
    /// <returns>The slot, or -1 when the class cannot learn it.</returns>
    private static int? SpellAvailable(Character ch, string name)
    {
        int slot = SkillTable.Lookup(name);

        if (slot < 0)
        {
            return null;
        }

        return SkillTable.LevelOf(slot, ch.Class) <= Levels.Hero ? slot : null;
    }

    /// <summary>The source's <c>!str_prefix</c>: the input must be a prefix of a keyword.</summary>
    private static bool Starts(ReadOnlySpan<char> word, ReadOnlySpan<char> candidate) =>
        word.Length <= candidate.Length
        && candidate[..word.Length].Equals(word, StringComparison.OrdinalIgnoreCase);
}
