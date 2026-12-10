using RotMud.Commands.Interp;
using RotMud.Core.Combat;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Progression;

namespace RotMud.Commands.Verbs;

/// <summary>
/// The <c>do_score</c> port from <c>act_info.c:1520</c>, the character sheet.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// Kept: the title line, level and age, trust, race, sex, and class, the vitals, the practice
/// and training counters, the carried count and weight against both caps, the five
/// attributes with their current effective value, the three currency tiers, the experience
/// line with the amount still needed, wimpy, the drunk, thirst, and hunger flags, the position
/// line, all four armour-class ratings with the source's thresholds, the immortal
/// wizinvis block, the hit and damage rolls from level fifteen, the alignment band, the quest
/// point total, and the outstanding clan invitation.
/// </para>
/// <para>
/// A sheet is one line per field, so the text is built with ordinary string
/// concatenation: this runs once per typed command, not once per pulse, and readable
/// source matters more here than saving an allocation.
/// </para>
/// </remarks>
public static class ScoreCommand
{
    private static readonly string[] ArmourNames = ["piercing", "bashing", "slashing", "magic"];

    /// <summary>Runs <c>score</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored, matching <c>do_score</c>.</param>
    public static void Execute(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character character = context.Character;

        string suffix = character.IsNpc ? ", the mobile." : character.Title;

        SendToCharacter.WriteLine(context, "{xYou are {G" + character.Name + "{x" + suffix + "{x");
        SendToCharacter.WriteLine(
            context,
            "{xLevel {B" + VerbText.Number(character.Level) + "{x,  {B"
            + VerbText.Number(PlayerClock.Age(character, context.World.NowSeconds)) + "{x years old.");

        if (character.Trust != character.Level)
        {
            int trust = TrustResolver.Resolve(character);

            if (trust != character.Level)
            {
                SendToCharacter.WriteLine(context, "{xYou are trusted at level {B" + VerbText.Number(trust) + "{x.");
            }
        }

        WriteRaceLine(context, character);
        WriteVitals(context, character);
        WritePractices(context, character);
        WriteCarrying(context, character);
        WriteAttributes(context, character);
        WriteCurrency(context, character);
        WriteExperience(context, character);
        WriteWimpy(context, character);
        WriteConditions(context, character);
        WritePosition(context, character);
        WriteArmour(context, character);
        WriteImmortalFlags(context, character);
        WriteCombatRolls(context, character);
        WriteAlignment(context, character);
        WriteQuestPoints(context, character);
        WriteClanInvitation(context, character);
    }

    private static void WritePractices(in CommandContext context, Character character)
    {
        SendToCharacter.WriteLine(
            context,
            "{xYou have {B" + VerbText.Number(character.Practice)
            + "{x practices and {B" + VerbText.Number(character.Train)
            + "{x training sessions.");
    }

    private static void WriteCarrying(in CommandContext context, Character character)
    {
        // Both sides of the weight comparison are in tenths of a pound in the source, which
        // divides them on the way out.
        SendToCharacter.WriteLine(
            context,
            "{xYou are carrying {G" + VerbText.Number(character.CarryNumber)
            + "{x/{B" + VerbText.Number(character.CarryCapacityNumber)
            + "{x items with weight {G" + VerbText.Number(character.CarryWeight / 10)
            + "{x/{B" + VerbText.Number(character.CarryCapacityWeight / 10)
            + "{x pounds.");
    }

    private static void WriteWimpy(in CommandContext context, Character character)
    {
        if (character.Wimpy != 0)
        {
            SendToCharacter.WriteLine(
                context,
                "Wimpy set to " + VerbText.Number(character.Wimpy) + " hit points.");
        }
    }

    private static void WriteConditions(in CommandContext context, Character character)
    {
        if (character.IsNpc)
        {
            return;
        }

        // The source reads zero as empty for thirst and hunger and anything above ten as drunk,
        // so one unit of slack on either end of a counter is not yet a complaint.
        if (character.Conditions[Conditions.Drunk] > 10)
        {
            SendToCharacter.WriteLine(context, "{yYou are drunk.{x");
        }

        if (character.Conditions[Conditions.Thirst] == 0)
        {
            SendToCharacter.WriteLine(context, "{yYou are thirsty.{x");
        }

        if (character.Conditions[Conditions.Hunger] == 0)
        {
            SendToCharacter.WriteLine(context, "{yYou are hungry.{x");
        }
    }

    private static void WriteImmortalFlags(in CommandContext context, Character character)
    {
        if (!character.IsImmortal)
        {
            return;
        }

        bool holyLight = ((ulong)character.Act & (ulong)PlayerFlags.HolyLight) != 0;
        string line = "Holy Light: " + (holyLight ? "on" : "off");

        if (character.InvisLevel != 0)
        {
            line += "  Invisible: level " + VerbText.Number(character.InvisLevel);
        }

        if (character.IncogLevel != 0)
        {
            line += "  Incognito: level " + VerbText.Number(character.IncogLevel);
        }

        SendToCharacter.WriteLine(context, line);
    }

    private static void WriteCombatRolls(in CommandContext context, Character character)
    {
        if (character.Level < 15)
        {
            return;
        }

        SendToCharacter.WriteLine(
            context,
            "{xHitroll: {G" + VerbText.Number(CombatMath.HitRoll(character))
            + "{x  Damroll: {G" + VerbText.Number(CombatMath.DamRoll(character))
            + "{x.");
    }

    private static void WriteAlignment(in CommandContext context, Character character)
    {
        int alignment = character.Alignment;

        string band = alignment switch
        {
            > 900 => "{Wangelic{x.",
            > 700 => "{Wsaintly{x.",
            > 350 => "{wgood{x.",
            > 100 => "kind.",
            > -100 => "neutral.",
            > -350 => "mean.",
            > -700 => "{revil{x.",
            > -900 => "{Rdemonic{x.",
            _ => "{Rsatanic{x.",
        };

        // The number and the band share one line: the source writes the field without a
        // newline and then opens the sentence right after it.
        if (character.Level >= 10)
        {
            SendToCharacter.WriteLine(
                context,
                "{xAlignment: {B" + VerbText.Number(alignment) + "{x.  {xYou are " + band);
            return;
        }

        SendToCharacter.WriteLine(context, "{xYou are " + band);
    }

    private static void WriteQuestPoints(in CommandContext context, Character character)
    {
        if (character.QuestPoints == 0)
        {
            return;
        }

        SendToCharacter.WriteLine(
            context,
            "{xYou have {M" + VerbText.Number(character.QuestPoints) + "{x quest "
            + (character.QuestPoints == 1 ? "point." : "points."));
    }

    private static void WriteClanInvitation(in CommandContext context, Character character)
    {
        if (character.Invited == 0)
        {
            return;
        }

        ClanData clan = ClanTable.At(character.Invited);
        string colour = clan.PlayerKill ? "B" : "M";

        SendToCharacter.WriteLine(
            context,
            "{RYou have been invited to join clan {x[{" + colour + clan.WhoName + "{x]");
    }

    private static void WriteRaceLine(in CommandContext context, Character character)
    {
        ReadOnlySpan<char> race = RaceTable.At(character.Race)?.Name ?? "unknown";
        string sex = character.Sex switch
        {
            0 => "sexless",
            1 => "male",
            _ => "female",
        };

        ReadOnlySpan<char> className = character.IsNpc ? "mobile" : ClassTable.NameOf(character.Class);

        SendToCharacter.Write(context, "{xRace: {M");
        SendToCharacter.Write(context, race);
        SendToCharacter.Write(context, "{x  Sex: {M");
        SendToCharacter.Write(context, sex);
        SendToCharacter.Write(context, "{x  Class:  {M");
        SendToCharacter.Write(context, className);
        SendToCharacter.WriteLine(context, "{x");
    }

    private static void WriteVitals(in CommandContext context, Character character)
    {
        ref Vitals vitals = ref character.Vitals;

        SendToCharacter.WriteLine(
            context,
            "{xYou have {G" + VerbText.Number(vitals.Hit)
            + "{x/{B" + VerbText.Number(vitals.MaxHit)
            + "{x hit, {G" + VerbText.Number(vitals.Mana)
            + "{x/{B" + VerbText.Number(vitals.MaxMana)
            + "{x mana, {G" + VerbText.Number(vitals.Move)
            + "{x/{B" + VerbText.Number(vitals.MaxMove)
            + "{x movement.");
    }

    private static void WriteAttributes(in CommandContext context, Character character)
    {
        string line = "{xStr: " + Attribute(character, Stats.Strength)
            + "  Int: " + Attribute(character, Stats.Intelligence)
            + "  Wis: " + Attribute(character, Stats.Wisdom)
            + "  Dex: " + Attribute(character, Stats.Dexterity)
            + "  Con: " + Attribute(character, Stats.Constitution)
            + "{x";

        SendToCharacter.WriteLine(context, line);
    }

    private static string Attribute(Character character, int index) =>
        "{R" + VerbText.Number(PermanentStat(character, index))
        + "{x({r" + VerbText.Number(character.GetCurrentStat(index)) + "{x)";

    private static void WriteCurrency(in CommandContext context, Character character)
    {
        SendToCharacter.WriteLine(
            context,
            "{xYou have {Y" + VerbText.Number(character.Currency.Platinum)
            + "{x platinum, {Y" + VerbText.Number(character.Currency.Gold)
            + "{x gold and {Y" + VerbText.Number(character.Currency.Silver)
            + "{x silver coins.");
    }

    private static void WriteExperience(in CommandContext context, Character character)
    {
        if (character.IsNpc)
        {
            return;
        }

        if (character.Level >= Levels.Hero)
        {
            SendToCharacter.WriteLine(context, "{xYou have scored {C" + VerbText.Number(character.Experience) + "{x exp.");
            return;
        }

        long needed = Experience.NextLevelThreshold(character) - character.Experience;

        SendToCharacter.WriteLine(
            context,
            "{xYou have scored {C" + VerbText.Number(character.Experience)
            + "{x exp. You need {C" + VerbText.Number(needed)
            + "{x exp to level.");
    }

    private static void WritePosition(in CommandContext context, Character character)
    {
        string line = character.Position switch
        {
            Positions.Dead => "{RYou are DEAD!!{x",
            Positions.Mortal => "{RYou are mortally wounded.{x",
            Positions.Incap => "{RYou are incapacitated.{x",
            Positions.Stunned => "{RYou are stunned.{x",
            Positions.Sleeping => "{BYou are sleeping.{x",
            Positions.Resting => "{BYou are resting.{x",
            Positions.Fighting => "{RYou are fighting.{x",
            _ => "{BYou are standing.{x",
        };

        SendToCharacter.WriteLine(context, line);
    }

    private static void WriteArmour(in CommandContext context, Character character)
    {
        int[] armour = new int[ArmourNames.Length];

        for (int slot = 0; slot < ArmourNames.Length; slot++)
        {
            armour[slot] = CombatMath.ArmorRating(character, slot);
        }

        if (character.Level >= 25)
        {
            SendToCharacter.WriteLine(
                context,
                "{xArmor: pierce: {G" + VerbText.Number(armour[0])
                + "{x  bash: {G" + VerbText.Number(armour[1])
                + "{x  slash: {G" + VerbText.Number(armour[2])
                + "{x  magic: {G" + VerbText.Number(armour[3])
                + "{x");
        }

        for (int slot = 0; slot < ArmourNames.Length; slot++)
        {
            WriteArmourLine(context, armour[slot], ArmourNames[slot]);
        }
    }

    private static void WriteArmourLine(in CommandContext context, int value, string target)
    {
        (string colour, string phrase) = value switch
        {
            >= 101 => ("{R", "hopelessly vulnerable to "),
            >= 80 => ("{R", "defenseless against "),
            >= 60 => ("{R", "barely protected from "),
            >= 40 => ("{y", "slightly armored against "),
            >= 20 => ("{y", "somewhat armored against "),
            >= 0 => ("{y", "armored against "),
            >= -20 => ("{y", "well-armored against "),
            >= -40 => ("{y", "very well-armored against "),
            >= -60 => ("{B", "heavily armored against "),
            >= -80 => ("{B", "superbly armored against "),
            >= -100 => ("{B", "almost invulnerable to "),
            _ => ("{W", "divinely armored against "),
        };

        SendToCharacter.WriteLine(context, "{xYou are " + colour + phrase + target + ".{x");
    }

    private static int PermanentStat(Character character, int index) =>
        character.PermStats.Length == Stats.Count ? character.PermStats[index] : Stats.Default;
}
