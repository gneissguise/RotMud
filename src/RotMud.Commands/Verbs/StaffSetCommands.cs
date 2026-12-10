// Ported from RoT 1.4 (rot14-src/src/act_wiz.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using System.Text;
using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Core.Combat;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Money;

namespace RotMud.Commands.Verbs;

/// <summary>
/// <c>set</c>, the builder's field editor, dispatching to the source's <c>do_mset</c>,
/// <c>do_sset</c>, <c>do_oset</c>, and <c>do_rset</c> from <c>act_wiz.c</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// The four editors are kept separate rather than folded into one table because their
/// prologues disagree: <c>mset</c> and <c>rset</c> and <c>oset</c> take the value as the whole
/// remainder of the line while <c>sset</c> takes one word, and each has its own opening
/// refusal. Field words keep the source's exact-versus-prefix split, which is why
/// <c>set char X str</c> must be spelled out while <c>set char X lev</c> works.
/// </para>
/// <para>
/// Two source bugs are not reproduced. <c>oset level</c> ends with
/// <c>obj-&gt;level = UMIN(0, obj-&gt;level)</c>, which forces every object to level zero; the
/// port clamps to the same range without the collapse. <c>oset guild</c> compares
/// <c>class_lookup</c> against zero, which is the mage slot rather than a failure, so a bad
/// name would set the guild to -1; the port refuses the unknown name instead.
/// </para>
/// </remarks>
public static class StaffSetCommands
{
    /// <summary>Reply when a target character cannot be found.</summary>
    public const string TheyArentHereLine = "They aren't here.";

    /// <summary>Reply when <c>set room</c> cannot resolve its location.</summary>
    public const string NoSuchLocationLine = "No such location.";

    /// <summary>Reply when <c>set obj</c> cannot resolve its object.</summary>
    public const string NoSuchObjectLine = "Nothing like that in heaven or earth.";

    /// <summary>Reply when a value word is not a number.</summary>
    public const string NotNumericLine = "Value must be numeric.";

    /// <summary>Reply when a player-only field is aimed at a mobile.</summary>
    public const string NotOnNpcsLine = "Not on NPC's.";

    /// <summary>Reply when a mobile-only field is aimed at a player.</summary>
    public const string NotOnPcsLine = "Not on PC's.";

    /// <summary>Reply when a flag field is used through the value editor.</summary>
    public const string UseFlagLine = "Use the flag command instead.";

    /// <summary>Runs <c>set</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Kind word, target, field, and value.</param>
    public static void Set(in CommandContext context, ReadOnlySpan<char> argument)
    {
        ReadOnlySpan<char> kind = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);

        if (kind.IsEmpty)
        {
            SetUsage(context);
            return;
        }

        if (Matches(kind, "mobile") || Matches(kind, "character"))
        {
            MSet(context, rest);
            return;
        }

        if (Matches(kind, "skill") || Matches(kind, "spell"))
        {
            SSet(context, rest);
            return;
        }

        if (Matches(kind, "object"))
        {
            OSet(context, rest);
            return;
        }

        if (Matches(kind, "room"))
        {
            RSet(context, rest);
            return;
        }

        SetUsage(context);
    }

    /// <summary>The <c>set</c> usage block, the fallback for every unroutable kind word.</summary>
    private static void SetUsage(in CommandContext context)
    {
        SendToCharacter.WriteLine(context, "Syntax:");
        SendToCharacter.WriteLine(context, "  set mob   <name> <field> <value>");
        SendToCharacter.WriteLine(context, "  set obj   <name> <field> <value>");
        SendToCharacter.WriteLine(context, "  set room  <room> <field> <value>");
        SendToCharacter.WriteLine(context, "  set skill <name> <spell or skill> <value>");
        SendToCharacter.WriteLine(context, "  set char  <name> <field> <value>");
    }

    /// <summary>Runs <c>set char</c>, the <c>do_mset</c> editor.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Target name, field, and value.</param>
    private static void MSet(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;
        ReadOnlySpan<char> target = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);
        ReadOnlySpan<char> field = ArgumentReader.Word(rest, out ReadOnlySpan<char> valueWord);

        if (target.IsEmpty || field.IsEmpty || valueWord.IsEmpty)
        {
            MSetUsage(context);
            return;
        }

        if (WorldSearch.FindCharacter(context, target) is not Character victim
            || (victim.Level > actor.Level && victim.Level == Levels.MaxLevel))
        {
            SendToCharacter.WriteLine(context, TheyArentHereLine);
            return;
        }

        // "clear zones for mobs": the source drops the cached zone pointer on every edit.
        victim.Zone = null;

        int value = ParseValue(valueWord);

        if (field.Equals("str", StringComparison.Ordinal))
        {
            SetStat(context, victim, Stats.Strength, value, "Strength range is 3 to {0}.");
            return;
        }

        if (field.Equals("security", StringComparison.Ordinal))
        {
            if (victim.IsNpc)
            {
                SendToCharacter.WriteLine(context, NotOnNpcsLine);
                return;
            }

            if (value > actor.Security || value < 0)
            {
                SendToCharacter.WriteLine(
                    context,
                    actor.Security != 0
                        ? $"Valid security is 0-{actor.Security}."
                        : "Valid security is 0 only.");
                return;
            }

            victim.Security = value;
            return;
        }

        if (field.Equals("int", StringComparison.Ordinal))
        {
            SetStat(context, victim, Stats.Intelligence, value, "Intelligence range is 3 to {0}");
            return;
        }

        if (field.Equals("wis", StringComparison.Ordinal))
        {
            SetStat(context, victim, Stats.Wisdom, value, "Wisdom range is 3 to {0}");
            return;
        }

        if (field.Equals("dex", StringComparison.Ordinal))
        {
            SetStat(context, victim, Stats.Dexterity, value, "Dexterity ranges is 3 to {0}");
            return;
        }

        if (field.Equals("con", StringComparison.Ordinal))
        {
            SetStat(context, victim, Stats.Constitution, value, "Constitution range is 3 to {0}");
            return;
        }

        if (Matches(field, "sex"))
        {
            if (value < 0 || value > 2)
            {
                SendToCharacter.WriteLine(context, "Sex range is 0 to 2.");
                return;
            }

            victim.Sex = value;

            if (!victim.IsNpc)
            {
                victim.TrueSex = value;
            }

            return;
        }

        if (Matches(field, "class"))
        {
            if (victim.IsNpc)
            {
                SendToCharacter.WriteLine(context, "Mobiles have no class.");
                return;
            }

            int classIndex = ClassTable.Lookup(valueWord);

            if (classIndex < 0)
            {
                SendToCharacter.WriteLine(context, PossibleClasses());
                return;
            }

            victim.Class = classIndex;
            return;
        }

        if (Matches(field, "level"))
        {
            if (!victim.IsNpc)
            {
                SendToCharacter.WriteLine(context, NotOnPcsLine);
                return;
            }

            if (value < 0 || value > actor.Level)
            {
                SendToCharacter.WriteLine(context, $"Level range is 0 to {actor.Level}.");
                return;
            }

            victim.Level = value;
            return;
        }

        if (Matches(field, "platinum"))
        {
            victim.Currency = victim.Currency with { Platinum = value };
            return;
        }

        if (Matches(field, "gold"))
        {
            victim.Currency = victim.Currency with { Gold = value };
            return;
        }

        if (Matches(field, "silver"))
        {
            victim.Currency = victim.Currency with { Silver = value };
            return;
        }

        if (Matches(field, "hp"))
        {
            if (value < -10 || value > 30000)
            {
                SendToCharacter.WriteLine(context, "Hp range is -10 to 30,000 hit points.");
                return;
            }

            victim.Vitals.MaxHit = (short)value;
            return;
        }

        if (Matches(field, "mana"))
        {
            if (value < 0 || value > 30000)
            {
                SendToCharacter.WriteLine(context, "Mana range is 0 to 30,000 mana points.");
                return;
            }

            victim.Vitals.MaxMana = (short)value;
            return;
        }

        if (Matches(field, "move"))
        {
            if (value < 0 || value > 30000)
            {
                SendToCharacter.WriteLine(context, "Move range is 0 to 30,000 move points.");
                return;
            }

            victim.Vitals.MaxMove = (short)value;
            return;
        }

        if (Matches(field, "practice"))
        {
            if (value < 0 || value > 250)
            {
                SendToCharacter.WriteLine(context, "Practice range is 0 to 250 sessions.");
                return;
            }

            victim.Practice = value;
            return;
        }

        if (Matches(field, "train"))
        {
            if (value < 0 || value > 50)
            {
                SendToCharacter.WriteLine(context, "Training session range is 0 to 50 sessions.");
                return;
            }

            victim.Train = value;
            return;
        }

        if (Matches(field, "align"))
        {
            if (value < -1000 || value > 1000)
            {
                SendToCharacter.WriteLine(context, "Alignment range is -1000 to 1000.");
                return;
            }

            victim.Alignment = value;

            if (victim.Pet is Character pet)
            {
                pet.Alignment = value;
            }

            return;
        }

        if (Matches(field, "thirst"))
        {
            SetCondition(context, victim, Conditions.Thirst, value, "Thirst");
            return;
        }

        if (Matches(field, "drunk"))
        {
            SetCondition(context, victim, Conditions.Drunk, value, "Drunk");
            return;
        }

        if (Matches(field, "full"))
        {
            SetCondition(context, victim, Conditions.Full, value, "Full");
            return;
        }

        if (Matches(field, "hunger"))
        {
            // The source prints "Full range" here too; the wording is kept as it stands.
            SetCondition(context, victim, Conditions.Hunger, value, "Full");
            return;
        }

        if (Matches(field, "quest"))
        {
            if (victim.IsNpc)
            {
                SendToCharacter.WriteLine(context, "NPC's don't need quest points.");
                return;
            }

            victim.QuestPoints = value;
            return;
        }

        if (Matches(field, "race"))
        {
            if (RaceTable.Lookup(valueWord) is not PlayerRace race)
            {
                SendToCharacter.WriteLine(context, "That is not a valid race.");
                return;
            }

            victim.Race = race.Index;
            return;
        }

        if (Matches(field, "group"))
        {
            if (!victim.IsNpc)
            {
                SendToCharacter.WriteLine(context, "Only on NPCs.");
                return;
            }

            victim.Group = value;
            return;
        }

        MSetUsage(context);
    }

    /// <summary>The <c>do_mset</c> usage block.</summary>
    private static void MSetUsage(in CommandContext context)
    {
        SendToCharacter.WriteLine(context, "Syntax:");
        SendToCharacter.WriteLine(context, "  set char <name> <field> <value>");
        SendToCharacter.WriteLine(context, "  Field being one of:");
        SendToCharacter.WriteLine(context, "    str int wis dex con sex class level");
        SendToCharacter.WriteLine(context, "    race group platinum gold silver hp");
        SendToCharacter.WriteLine(context, "    mana move prac align train thirst");
        SendToCharacter.WriteLine(context, "    hunger drunk full quest");
        SendToCharacter.WriteLine(context, "    security");
    }

    /// <summary>Runs <c>set skill</c>, the <c>do_sset</c> editor.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Target name, skill name or <c>all</c>, and value.</param>
    private static void SSet(in CommandContext context, ReadOnlySpan<char> argument)
    {
        ReadOnlySpan<char> target = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);
        ReadOnlySpan<char> skillWord = ArgumentReader.Word(rest, out ReadOnlySpan<char> valueWord);
        valueWord = ArgumentReader.Word(valueWord, out _);

        if (target.IsEmpty || skillWord.IsEmpty || valueWord.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Syntax:");
            SendToCharacter.WriteLine(context, "  set skill <name> <spell or skill> <value>");
            SendToCharacter.WriteLine(context, "  set skill <name> all <value>");
            SendToCharacter.WriteLine(context, "   (use the name of the skill, not the number)");
            return;
        }

        if (WorldSearch.FindCharacter(context, target) is not Character victim)
        {
            SendToCharacter.WriteLine(context, TheyArentHereLine);
            return;
        }

        if (victim.IsNpc)
        {
            SendToCharacter.WriteLine(context, NotOnNpcsLine);
            return;
        }

        bool all = skillWord.Equals("all", StringComparison.OrdinalIgnoreCase);
        int skill = -1;

        if (!all)
        {
            skill = SkillTable.Lookup(skillWord);

            if (skill < 0)
            {
                SendToCharacter.WriteLine(context, "No such skill or spell.");
                return;
            }
        }

        if (!IsNumber(valueWord))
        {
            SendToCharacter.WriteLine(context, NotNumericLine);
            return;
        }

        int value = ParseValue(valueWord);

        if (value < 0 || value > 100)
        {
            SendToCharacter.WriteLine(context, "Value range is 0 to 100.");
            return;
        }

        if (all)
        {
            for (int slot = 0; slot < SkillTable.Count; slot++)
            {
                victim.SetLearned(slot, value);
            }

            return;
        }

        victim.SetLearned(skill, value);
    }

    /// <summary>Runs <c>set obj</c>, the <c>do_oset</c> editor.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Object keyword, field, and value.</param>
    private static void OSet(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;
        ReadOnlySpan<char> target = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);
        ReadOnlySpan<char> field = ArgumentReader.Word(rest, out ReadOnlySpan<char> valueWord);

        if (target.IsEmpty || field.IsEmpty || valueWord.IsEmpty)
        {
            OSetUsage(context);
            return;
        }

        if (WorldSearch.FindObject(context, target) is not GameObject item)
        {
            SendToCharacter.WriteLine(context, NoSuchObjectLine);
            return;
        }

        if (item.ItemType == ItemTypes.Exit)
        {
            SendToCharacter.WriteLine(context, "You cannot modify exit objects.");
            return;
        }

        if (Matches(field, "clan"))
        {
            if (Matches(valueWord, "none"))
            {
                item.Clan = 0;
                return;
            }

            int clan = ClanTable.Lookup(valueWord);

            if (clan == 0)
            {
                SendToCharacter.WriteLine(context, "No such clan exists.");
                return;
            }

            item.Clan = clan;
            return;
        }

        if (Matches(field, "guild"))
        {
            if (Matches(valueWord, "none"))
            {
                item.Class = 0;
                return;
            }

            int classIndex = ClassTable.Lookup(valueWord);

            if (classIndex < 0)
            {
                SendToCharacter.WriteLine(context, "No such guild exists.");
                return;
            }

            item.Class = classIndex;
            return;
        }

        int value = ParseValue(valueWord);

        if (field.Equals("value0", StringComparison.Ordinal) || field.Equals("v0", StringComparison.Ordinal))
        {
            item.Value[0] = item.ItemType switch
            {
                ItemTypes.Weapon => Clamp(value, 0, MaxWeapon),
                ItemTypes.Wand or ItemTypes.Staff or ItemTypes.Potion or ItemTypes.Scroll
                    or ItemTypes.Pill => Clamp(value, 0, Levels.MaxLevel),
                _ => value,
            };

            return;
        }

        if (field.Equals("value1", StringComparison.Ordinal) || field.Equals("v1", StringComparison.Ordinal))
        {
            item.Value[1] = value;
            return;
        }

        if (field.Equals("value2", StringComparison.Ordinal) || field.Equals("v2", StringComparison.Ordinal))
        {
            item.Value[2] = item.ItemType is ItemTypes.Fountain or ItemTypes.DrinkContainer
                ? Clamp(value, 0, Liquids.Count - 1)
                : value;

            return;
        }

        if (field.Equals("value3", StringComparison.Ordinal) || field.Equals("v3", StringComparison.Ordinal))
        {
            item.Value[3] = item.ItemType == ItemTypes.Weapon
                ? Clamp(value, 0, AttackTable.MaxDamageMessage)
                : value;

            return;
        }

        if (field.Equals("value4", StringComparison.Ordinal) || field.Equals("v4", StringComparison.Ordinal))
        {
            item.Value[4] = value;
            return;
        }

        if (Matches(field, "extra") || Matches(field, "wear"))
        {
            SendToCharacter.WriteLine(context, UseFlagLine);
            return;
        }

        if (Matches(field, "level"))
        {
            int trust = TrustResolver.Resolve(actor);
            int prototypeLevel = item.Prototype.Level;

            if (trust < Levels.Creator
                && (prototypeLevel - 5) > value
                && (actor.Act & (ActFlags)(ulong)PlayerFlags.Key) == 0)
            {
                SendToCharacter.WriteLine(context, "You may not lower an item more than 5 levels!");
                return;
            }

            if (trust == Levels.Creator
                && (prototypeLevel - 10) > value
                && (actor.Act & (ActFlags)(ulong)PlayerFlags.Key) == 0)
            {
                SendToCharacter.WriteLine(context, "You may not lower an item more than 10 levels!");
                return;
            }

            item.Level = Clamp(value, 0, Levels.MaxLevel);
            return;
        }

        if (Matches(field, "weight"))
        {
            item.Weight = value;
            return;
        }

        if (Matches(field, "cost"))
        {
            item.Cost = value;
            return;
        }

        if (Matches(field, "timer"))
        {
            item.Timer = value;
            return;
        }

        OSetUsage(context);
    }

    /// <summary>The <c>do_oset</c> usage block.</summary>
    private static void OSetUsage(in CommandContext context)
    {
        SendToCharacter.WriteLine(context, "Syntax:");
        SendToCharacter.WriteLine(context, "  set obj <object> <field> <value>");
        SendToCharacter.WriteLine(context, "  Field being one of:");
        SendToCharacter.WriteLine(context, "    value0 value1 value2 value3 value4 (v1-v4)");
        SendToCharacter.WriteLine(context, "    level weight cost timer clan guild");
    }

    /// <summary>Runs <c>set room</c>, the <c>do_rset</c> editor.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Location, field, and value.</param>
    private static void RSet(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;
        ReadOnlySpan<char> location = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);
        ReadOnlySpan<char> field = ArgumentReader.Word(rest, out ReadOnlySpan<char> valueWord);

        if (location.IsEmpty || field.IsEmpty || valueWord.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Syntax:");
            SendToCharacter.WriteLine(context, "  set room <location> <field> <value>");
            SendToCharacter.WriteLine(context, "  Field being one of:");
            SendToCharacter.WriteLine(context, "    sector");
            return;
        }

        if (ImmortalTravelCommands.FindLocation(context, location) is not Room room)
        {
            SendToCharacter.WriteLine(context, NoSuchLocationLine);
            return;
        }

        if (!IsRoomOwner(actor, room)
            && !ReferenceEquals(actor.InRoom, room)
            && Visibility.RoomIsPrivate(actor, room)
            && TrustResolver.Resolve(actor) < Levels.Implementor)
        {
            SendToCharacter.WriteLine(context, "That room is private right now.");
            return;
        }

        if (!IsNumber(valueWord))
        {
            SendToCharacter.WriteLine(context, NotNumericLine);
            return;
        }

        int value = ParseValue(valueWord);

        if (Matches(field, "flags"))
        {
            SendToCharacter.WriteLine(context, UseFlagLine);
            return;
        }

        if (Matches(field, "sector"))
        {
            room.Prototype.SectorType = value;
            return;
        }

        SendToCharacter.WriteLine(context, "Syntax:");
        SendToCharacter.WriteLine(context, "  set room <location> <field> <value>");
        SendToCharacter.WriteLine(context, "  Field being one of:");
        SendToCharacter.WriteLine(context, "    sector");
    }

    /// <summary>The highest weapon type the source lets <c>value0</c> reach.</summary>
    private const int MaxWeapon = 8;

    /// <summary>Writes a permanent stat after checking the race ceiling.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="victim">Character being edited.</param>
    /// <param name="stat">Stat index.</param>
    /// <param name="value">Value typed by the builder.</param>
    /// <param name="refusal">
    /// Refusal format with one slot for the ceiling. Each field keeps its own wording, including
    /// the source's <c>Dexterity ranges</c> typo.
    /// </param>
    private static void SetStat(
        in CommandContext context,
        Character victim,
        int stat,
        int value,
        string refusal)
    {
        int maximum = MaxTrain(victim, stat);

        if (value < Stats.Minimum || value > maximum)
        {
            SendToCharacter.WriteLine(
                context,
                string.Format(
                    System.Globalization.CultureInfo.InvariantCulture,
                    refusal,
                    maximum));

            return;
        }

        victim.PermStats[stat] = value;
    }

    /// <summary>Writes one of the four condition gauges.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="victim">Character being edited.</param>
    /// <param name="condition">Condition index.</param>
    /// <param name="value">Value typed by the builder.</param>
    /// <param name="label">Field name used in the refusal.</param>
    private static void SetCondition(
        in CommandContext context,
        Character victim,
        int condition,
        int value,
        string label)
    {
        if (victim.IsNpc)
        {
            SendToCharacter.WriteLine(context, NotOnNpcsLine);
            return;
        }

        if (value < -1 || value > 100)
        {
            SendToCharacter.WriteLine(context, $"{label} range is -1 to 100.");
            return;
        }

        victim.Conditions[condition] = value;
    }

    /// <summary>The <c>get_max_train</c> ceiling for one stat.</summary>
    /// <param name="victim">Character being edited.</param>
    /// <param name="stat">Stat index.</param>
    /// <returns>Twenty-five for a mobile or a high immortal, else the race ceiling.</returns>
    private static int MaxTrain(Character victim, int stat)
    {
        if (victim.IsNpc || victim.Level > Levels.Immortal)
        {
            return Stats.Maximum;
        }

        int maximum = RaceTable.At(victim.Race)?.MaxStats[stat] ?? Stats.Maximum;

        if (ClassTable.PrimeAttribute(victim.Class) == stat)
        {
            maximum += RaceTable.Lookup("human") is PlayerRace human && human.Index == victim.Race
                ? 3
                : 2;
        }

        return Math.Min(maximum, Stats.Maximum);
    }

    /// <summary>The refusal that lists every class name, the <c>do_mset</c> tail.</summary>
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

    /// <summary>Whether the character owns the room, the <c>is_room_owner</c> test.</summary>
    private static bool IsRoomOwner(Character actor, Room room) =>
        !string.IsNullOrEmpty(room.Prototype.Owner)
        && !actor.IsNpc
        && string.Equals(actor.Name, room.Prototype.Owner, StringComparison.OrdinalIgnoreCase);

    /// <summary>The source's <c>is_number</c>: an optional sign then digits.</summary>
    private static bool IsNumber(ReadOnlySpan<char> word)
    {
        if (word.IsEmpty)
        {
            return false;
        }

        if (word[0] is '-' or '+')
        {
            word = word[1..];
        }

        if (word.IsEmpty)
        {
            return false;
        }

        foreach (char letter in word)
        {
            if (!char.IsAsciiDigit(letter))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>The source's value snarf: a number, or -1 when the word is not one.</summary>
    private static int ParseValue(ReadOnlySpan<char> word) =>
        int.TryParse(
            word,
            System.Globalization.NumberStyles.Integer,
            System.Globalization.CultureInfo.InvariantCulture,
            out int value)
            ? value
            : -1;

    /// <summary>Clamps a value into a closed range.</summary>
    private static int Clamp(int value, int minimum, int maximum) =>
        value < minimum ? minimum : value > maximum ? maximum : value;

    /// <summary>Case-insensitive prefix test, the source's <c>str_prefix</c>.</summary>
    private static bool Matches(ReadOnlySpan<char> word, ReadOnlySpan<char> table) =>
        !word.IsEmpty && table.StartsWith(word, StringComparison.OrdinalIgnoreCase);
}
