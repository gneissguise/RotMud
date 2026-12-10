// Ported from RoT 1.4 (rot14-src/src/act_wiz.c and rot14-src/src/db.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using System.Text;
using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Core.Combat;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Progression;

namespace RotMud.Commands.Verbs;

/// <summary>
/// The staff inspection verbs: <c>stat</c> with its three dumps, the two world
/// searches <c>mwhere</c> and <c>owhere</c>, the <c>memory</c> report, the
/// <c>dump</c> file, and the <c>string</c> field editor.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// <c>stat</c> is a dispatcher with a fallback: a bare word is tried as an object, then a
/// character, then a room, which is why <c>stat fountain</c> finds the fountain and
/// <c>stat 3001</c> finds the room. Each of the three dumps prints one field per line so a
/// builder can read it on a narrow terminal.
/// </para>
/// <para>
/// <c>dump</c> writes a file in the source and says nothing on screen. The port keeps that
/// shape but routes the write through the queued report channel, because the pulse loop may
/// not touch the disk; the file lands as <c>mem.txt</c> beside the bug and typo reports.
/// </para>
/// </remarks>
public static partial class StaffInspectionCommands
{
    /// <summary>Reply shared by the two world searches when the target is not found.</summary>
    private const string TheyArentHereLine = "They aren't here.";

    // ---- character fields ----

    /// <summary>Runs <c>string</c>: rewrite one field of a character or an object.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Kind, name, field, then the replacement text.</param>
    public static void String(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;
        ReadOnlySpan<char> kind = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);
        ReadOnlySpan<char> name = ArgumentReader.Word(rest, out rest);
        ReadOnlySpan<char> field = ArgumentReader.Word(rest, out rest);
        ReadOnlySpan<char> text = rest;

        if (kind.IsEmpty || name.IsEmpty || field.IsEmpty)
        {
            WriteStringSyntax(context);
            return;
        }

        if (IsPrefix(kind, "character")
            || IsPrefix(kind, "mobile"))
        {
            StringCharacter(context, name, field, text);
            return;
        }

        if (IsPrefix(kind, "object"))
        {
            StringObject(context, actor, name, field, rest);
            return;
        }

        WriteStringSyntax(context);
    }

    private static void StringCharacter(
        in CommandContext context,
        ReadOnlySpan<char> name,
        ReadOnlySpan<char> field,
        ReadOnlySpan<char> text)
    {
        Character actor = context.Character;

        if (WorldSearch.FindCharacter(context, name) is not Character victim)
        {
            SendToCharacter.WriteLine(context, TheyArentHereLine);
            return;
        }

        // A mobile that has been re-stringified belongs to no area any more.
        victim.Zone = null;

        if (victim.Level >= actor.Level && !ReferenceEquals(victim, actor))
        {
            SendToCharacter.WriteLine(context, StringRefusedLine);
            return;
        }

        if (IsPrefix(field, "who"))
        {
            WriteWhoField(context, actor, victim, text);
            return;
        }

        if (text.IsEmpty)
        {
            WriteStringSyntax(context);
            return;
        }

        if (IsPrefix(field, "name"))
        {
            if (!victim.IsNpc)
            {
                SendToCharacter.WriteLine(context, StringNotOnPlayersLine);
                return;
            }

            victim.Name = text.ToString();
            return;
        }

        if (IsPrefix(field, "short"))
        {
            victim.ShortDescription = text.ToString();
            return;
        }

        if (IsPrefix(field, "long"))
        {
            victim.LongDescription = string.Concat(text, "\n\r");
            return;
        }

        if (IsPrefix(field, "title"))
        {
            if (victim.IsNpc)
            {
                SendToCharacter.WriteLine(context, StringNotOnMobilesLine);
                return;
            }

            victim.Title = text.Length == 0 ? "" : string.Concat(" ", text);
            victim.Act |= (ActFlags)PlayerFlags.SetTitle;
            return;
        }

        if (IsPrefix(field, "spec"))
        {
            if (!victim.IsNpc)
            {
                SendToCharacter.WriteLine(context, StringNotOnPlayersLine);
                return;
            }

            if (victim.Prototype is not MobileData prototype || !SpecFuns.TryLookup(text, out SpecFun function))
            {
                SendToCharacter.WriteLine(context, StringNoSpecLine);
                return;
            }

            // The source returns silently on success, so the builder sees nothing.
            prototype.SpecFun = function;
            return;
        }

        WriteStringSyntax(context);
    }

    /// <summary>
    /// Writes the <c>who</c> description, the card the <c>who</c> listing shows.
    /// </summary>
    /// <remarks>
    /// The source builds a ten-column card out of the argument, copies colour tokens through
    /// pair by pair, stops counting at ten visible characters, pads to ten, and appends a
    /// reset. That is what makes a <c>who</c> entry line up whatever colour the writer used.
    /// </remarks>
    private static void WriteWhoField(
        in CommandContext context,
        Character actor,
        Character victim,
        ReadOnlySpan<char> text)
    {
        if (victim.IsNpc)
        {
            SendToCharacter.WriteLine(context, StringNotOnMobilesLine);
            return;
        }

        if (actor.Level < Levels.MaxLevel - 1
            && victim.Level < Levels.Hero
            && victim.Class < Levels.TierClassMinimum)
        {
            SendToCharacter.WriteLine(context, StringFirstTierLine);
            return;
        }

        StringBuilder card = new();
        int counted = 0;

        for (int index = 0; index < text.Length && counted < WhoFieldLength; index++)
        {
            if (text[index] != '{')
            {
                card.Append(text[index]);
                counted++;
                continue;
            }

            if (index + 1 >= text.Length)
            {
                card.Append(text[index]);
                counted++;
                continue;
            }

            // A doubled brace is a literal brace; anything else is a colour token and is
            // carried through without counting toward the visible width.
            card.Append('{').Append(text[index + 1]);
            index++;

            if (text[index] == '{')
            {
                counted++;
            }
        }

        card.Append("{0");

        while (counted < WhoFieldLength)
        {
            card.Append(' ');
            counted++;
        }

        victim.WhoDescription = card.ToString();
    }

    // ---- object fields ----

    private static void StringObject(
        in CommandContext context,
        Character actor,
        ReadOnlySpan<char> name,
        ReadOnlySpan<char> field,
        ReadOnlySpan<char> text)
    {
        if (WorldSearch.FindObject(context, name) is not GameObject item)
        {
            SendToCharacter.WriteLine(context, StatNoObjectLine);
            return;
        }

        if (item.ItemType == ItemTypes.Exit)
        {
            SendToCharacter.WriteLine(context, StringExitObjectLine);
            return;
        }

        if (IsPrefix(field, "name"))
        {
            item.Keywords = text.ToString();
            return;
        }

        if (IsPrefix(field, "short"))
        {
            item.ShortDescription = text.ToString();
            return;
        }

        if (IsPrefix(field, "long"))
        {
            item.Description = text.ToString();
            return;
        }

        if (IsPrefix(field, "ed")
            || IsPrefix(field, "extended"))
        {
            ReadOnlySpan<char> keyword = ArgumentReader.Word(text, out ReadOnlySpan<char> description);

            if (description.IsEmpty)
            {
                SendToCharacter.WriteLine(context, StringExtraDescriptionUsageLine);
                return;
            }

            // Extra descriptions hang off the prototype in this port, so the edit is made on
            // the shared list and the instance reads it from there.
            item.Prototype.ExtraDescriptions.Insert(
                0,
                new ExtraDescription
                {
                    Keywords = keyword.ToString(),
                    Description = string.Concat(description, "\n\r"),
                });

            return;
        }

        _ = actor;
        WriteStringSyntax(context);
    }

    // ---- object dump helpers ----

    private static void WriteObjectExtras(in CommandContext context, GameObject item, ObjectData prototype)
    {
        switch (prototype.ItemType)
        {
            case ItemTypes.Scroll:
            case ItemTypes.Potion:
            case ItemTypes.Pill:
                WriteSpellList(context, $"Level {item.Value[0]} spells of:", item.Value);
                return;

            case ItemTypes.Wand:
            case ItemTypes.Staff:
                SendToCharacter.Write(
                    context,
                    $"Has {item.Value[1]}({item.Value[2]}) charges of level {item.Value[0]}");

                if (IsSkillIndex(item.Value[3]))
                {
                    SendToCharacter.Write(context, $" '{SkillTable.NameOf(item.Value[3]).ToString()}'");
                }

                SendToCharacter.WriteLine(context, ".");
                return;

            case ItemTypes.DrinkContainer:
                SendToCharacter.WriteLine(
                    context,
                    $"It holds {Liquids.ColourOf(item.Value[2])}-colored {Liquids.NameOf(item.Value[2])}.");
                return;

            case ItemTypes.Weapon:
                SendToCharacter.WriteLine(context, $"Weapon type is {WeaponTypeName(item.Value[0])}");
                SendToCharacter.WriteLine(
                    context,
                    prototype.NewFormat
                        ? $"Damage is {item.Value[1]}d{item.Value[2]}"
                            + $" (average {(1 + item.Value[2]) * item.Value[1] / 2})"
                        : $"Damage is {item.Value[1]} to {item.Value[2]}"
                            + $" (average {(item.Value[1] + item.Value[2]) / 2})");
                SendToCharacter.WriteLine(
                    context,
                    $"Damage noun is {AttackTable.NounOf(item.Value[3]).ToString()}.");

                if (item.Value[4] != 0)
                {
                    SendToCharacter.WriteLine(
                        context,
                        $"Weapons flags: {FlagNames.Weapon((WeaponFlags)item.Value[4])}");
                }

                return;

            case ItemTypes.Armor:
                SendToCharacter.WriteLine(
                    context,
                    $"Armor class is {item.Value[0]} pierce, {item.Value[1]} bash,"
                    + $" {item.Value[2]} slash, and {item.Value[3]} vs. magic");
                return;

            case ItemTypes.Container:
            case ItemTypes.Pit:
                SendToCharacter.WriteLine(
                    context,
                    $"Capacity: {item.Value[0]}#  Maximum weight: {item.Value[3]}#"
                    + $"  flags: {FlagNames.Container(item.Value[1])}");

                if (item.Value[4] != 100)
                {
                    SendToCharacter.WriteLine(context, $"Weight multiplier: {item.Value[4]}%");
                }

                return;

            default:
                return;
        }
    }

    private static void WriteStringSyntax(in CommandContext context)
    {
        SendToCharacter.WriteLine(context, StringSyntaxLine);
        SendToCharacter.WriteLine(context, StringCharacterUsageLine);
        SendToCharacter.WriteLine(context, StringCharacterFieldsLine);
        SendToCharacter.WriteLine(context, StringObjectUsageLine);
        SendToCharacter.WriteLine(context, StringObjectFieldsLine);
    }

    private static string ExtraKeywordsLine(string header, List<ExtraDescription> descriptions)
    {
        StringBuilder builder = new();
        builder.Append(header).Append(" '");

        for (int index = 0; index < descriptions.Count; index++)
        {
            if (index > 0)
            {
                builder.Append(' ');
            }

            builder.Append(descriptions[index].Keywords);
        }

        builder.Append("'.");
        return builder.ToString();
    }
}
