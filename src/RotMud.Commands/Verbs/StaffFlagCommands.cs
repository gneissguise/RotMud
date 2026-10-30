// Ported from RoT 1.4 (ROT1_4Src/src/flags.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.Verbs;

/// <summary>
/// <c>flag</c>, the four-kind flag editor from <c>flags.c</c>, driving the
/// <c>flag_type</c> tables through <see cref="FlagTables"/>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// Three operations, chosen by the first character of the word list: <c>+</c> adds, <c>-</c>
/// removes, <c>=</c> replaces, and no marker at all toggles each named bit. The apply loop
/// runs over the whole table rather than over the marked bits, because it has to preserve
/// every bit the speaker may not set: an unsettable bit that is already on is copied into the
/// new vector and skipped, which is what keeps a builder from stripping a bit the game needs.
/// </para>
/// <para>
/// One deliberate superset. The source requires the marker to be its own word (<c>+ fly</c>),
/// because it reads one word into a discarded buffer and then walks the rest; a glued
/// <c>+fly</c> therefore marks nothing at all. The port drops only the marker character, so
/// both spellings work and the spaced form behaves exactly as before.
/// </para>
/// <para>
/// The <c>weapon</c> word is ported as written and is broken in the source: <c>item_weapon</c>
/// is a stat table, so its entries carry values rather than bits, and writing those values
/// through <c>SET_BIT</c> into <c>value[4]</c> produces a mask no weapon class matches. The
/// editor is kept faithful rather than quietly corrected, because <c>set obj v4</c> is the
/// word that actually sets a weapon class.
/// </para>
/// </remarks>
public static class StaffFlagCommands
{
    /// <summary>Reply when the flag list is missing.</summary>
    public const string NeedAFlagLine = "You need to specify a flag to set.";

    /// <summary>Reply for a field word the chosen kind does not carry.</summary>
    public const string NotAcceptableLine = "That's not an acceptable flag.";

    /// <summary>Reply for a flag word the table does not hold.</summary>
    public const string NoSuchFlagLine = "That flag doesn't exist!";

    /// <summary>Reply when a character cannot be found.</summary>
    public const string CantFindThemLine = "You can't find them.";

    /// <summary>Reply when an object cannot be found.</summary>
    public const string CantFindThatLine = "You can't find that.";

    /// <summary>Reply when a room cannot be resolved.</summary>
    public const string NoSuchLocationLine = "No such location.";

    /// <summary>Reply for the shared <c>act</c> field aimed at the wrong kind of character.</summary>
    public const string UsePlrLine = "Use plr for PCs.";

    /// <summary>The same, the other way round.</summary>
    public const string UseActLine = "Use act for NPCs.";

    /// <summary>Reply for a mobile-only vector aimed at a player.</summary>
    public const string FormOnPcLine = "Form can't be set on PCs.";

    /// <summary>Reply for the parts vector aimed at a player.</summary>
    public const string PartsOnPcLine = "Parts can't be set on PCs.";

    /// <summary>Reply for the comm vector aimed at a mobile.</summary>
    public const string CommOnNpcLine = "Comm can't be set on NPCs.";

    /// <summary>Header printed before the flag list.</summary>
    public const string WhichFlagsLine = "Which flags do you wish to change?";

    /// <summary>Legend for the two colours of the flag list.</summary>
    public const string LegendLine = "  {Bchangeable  {Runchangeable{x";

    /// <summary>Highest entry index the source lists, because its loop stops at thirty.</summary>
    private const int ListedEntries = 30;

    /// <summary>Width of one name in the flag list, the source's <c>%-20s</c>.</summary>
    private const int NameWidth = 20;

    /// <summary>Runs <c>flag</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Kind, target, field, then the flag words.</param>
    public static void Flag(in CommandContext context, ReadOnlySpan<char> argument)
    {
        ReadOnlySpan<char> kind = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);
        ReadOnlySpan<char> target = ArgumentReader.Word(rest, out rest);
        ReadOnlySpan<char> field = ArgumentReader.Word(rest, out rest);

        if (kind.IsEmpty)
        {
            FullUsage(context);
            return;
        }

        if (target.IsEmpty)
        {
            KindSyntax(context, kind);
            return;
        }

        if (field.IsEmpty)
        {
            SendToCharacter.WriteLine(context, NeedAFlagLine);
            KindFlagList(context, kind);
            return;
        }

        rest = rest.TrimStart();

        char operation = rest.IsEmpty ? ' ' : rest[0];

        if (operation is '=' or '-' or '+')
        {
            rest = rest[1..];
        }
        else
        {
            operation = ' ';
        }

        if (Matches(kind, "mob") || Matches(kind, "char"))
        {
            FlagCharacter(context, target, field, rest, operation);
            return;
        }

        if (Matches(kind, "obj"))
        {
            FlagObject(context, target, field, rest, operation);
            return;
        }

        if (Matches(kind, "room"))
        {
            FlagRoom(context, target, field, rest, operation);
            return;
        }

        FullUsage(context);
    }

    /// <summary>The character and mobile half of the editor.</summary>
    private static void FlagCharacter(
        in CommandContext context,
        ReadOnlySpan<char> target,
        ReadOnlySpan<char> field,
        ReadOnlySpan<char> words,
        char operation)
    {
        if (WorldSearch.FindCharacter(context, target) is not Character victim)
        {
            SendToCharacter.WriteLine(context, CantFindThemLine);
            return;
        }

        FlagTable table;
        bool actField = false;

        if (Matches(field, "act"))
        {
            if (!victim.IsNpc)
            {
                SendToCharacter.WriteLine(context, UsePlrLine);
                return;
            }

            table = FlagTable.Act;
            actField = true;
        }
        else if (Matches(field, "plr"))
        {
            if (victim.IsNpc)
            {
                SendToCharacter.WriteLine(context, UseActLine);
                return;
            }

            table = FlagTable.Player;
            actField = true;
        }
        else if (Matches(field, "aff"))
        {
            table = FlagTable.Affect;
        }
        else if (Matches(field, "shd") || Matches(field, "shield"))
        {
            table = FlagTable.Shield;
        }
        else if (Matches(field, "immunity"))
        {
            table = FlagTable.Immunity;
        }
        else if (Matches(field, "resist"))
        {
            table = FlagTable.Immunity;
        }
        else if (Matches(field, "vuln"))
        {
            table = FlagTable.Immunity;
        }
        else if (Matches(field, "form"))
        {
            if (!victim.IsNpc)
            {
                SendToCharacter.WriteLine(context, FormOnPcLine);
                return;
            }

            table = FlagTable.Form;
        }
        else if (Matches(field, "parts"))
        {
            if (!victim.IsNpc)
            {
                SendToCharacter.WriteLine(context, PartsOnPcLine);
                return;
            }

            table = FlagTable.Part;
        }
        else if (Matches(field, "comm"))
        {
            if (victim.IsNpc)
            {
                SendToCharacter.WriteLine(context, CommOnNpcLine);
                return;
            }

            table = FlagTable.Comm;
        }
        else
        {
            SendToCharacter.WriteLine(context, NotAcceptableLine);
            return;
        }

        if (words.IsEmpty)
        {
            SendToCharacter.WriteLine(context, WhichFlagsLine);
            SendToCharacter.WriteLine(context, LegendLine);
            ListFlags(context, table);
            return;
        }

        // "clear zones for mobs": the source drops the cached zone pointer on every edit.
        victim.Zone = null;

        if (!TryMark(context, table, words, out ulong marked))
        {
            return;
        }

        ulong old = actField
            ? (ulong)victim.Act
            : table switch
            {
                FlagTable.Affect => (ulong)victim.AffectedBy,
                FlagTable.Shield => (ulong)victim.ShieldedBy,
                FlagTable.Immunity => (ulong)victim.Immunity,
                FlagTable.Form => (ulong)victim.Form,
                FlagTable.Part => (ulong)victim.Parts,
                _ => (ulong)victim.Comm,
            };

        ulong edited = Apply(table, old, marked, operation);

        if (actField)
        {
            victim.Act = (ActFlags)edited;
            return;
        }

        switch (table)
        {
            case FlagTable.Affect:
                victim.AffectedBy = (AffectedBy)edited;
                break;

            case FlagTable.Shield:
                victim.ShieldedBy = (ShieldFlags)edited;
                break;

            case FlagTable.Immunity:
                victim.Immunity = (ImmunityFlags)edited;
                break;

            case FlagTable.Form:
                victim.Form = (FormFlags)edited;
                break;

            case FlagTable.Part:
                victim.Parts = (PartFlags)edited;
                break;

            default:
                victim.Comm = (CommFlags)edited;
                break;
        }
    }

    /// <summary>The object half of the editor.</summary>
    private static void FlagObject(
        in CommandContext context,
        ReadOnlySpan<char> target,
        ReadOnlySpan<char> field,
        ReadOnlySpan<char> words,
        char operation)
    {
        if (WorldSearch.FindObject(context, target) is not GameObject item)
        {
            SendToCharacter.WriteLine(context, CantFindThatLine);
            return;
        }

        if (item.Prototype.ItemType == ItemTypes.Exit)
        {
            SendToCharacter.WriteLine(context, "You can not flag exit objects.");
            return;
        }

        FlagTable table;

        if (Matches(field, "extra"))
        {
            table = FlagTable.ObjectExtra;
        }
        else if (Matches(field, "wear"))
        {
            table = FlagTable.ObjectWear;
        }
        else if (Matches(field, "weapon"))
        {
            table = FlagTable.ObjectWeapon;
        }
        else
        {
            SendToCharacter.WriteLine(context, NotAcceptableLine);
            return;
        }

        if (!TryMark(context, table, words, out ulong marked))
        {
            return;
        }

        bool weapon = table == FlagTable.ObjectWeapon;
        ulong old = table switch
        {
            FlagTable.ObjectWeapon => (ulong)item.Value[4],
            FlagTable.ObjectWear => (ulong)item.WearFlags,
            _ => (ulong)item.ExtraFlags,
        };

        ulong edited = Apply(table, old, marked, operation);

        if (weapon)
        {
            item.Value[4] = (int)edited;
            return;
        }

        if (table == FlagTable.ObjectWear)
        {
            item.WearFlags = (WearFlags)edited;
            return;
        }

        item.ExtraFlags = (ExtraFlags)edited;
    }

    /// <summary>The room half of the editor.</summary>
    private static void FlagRoom(
        in CommandContext context,
        ReadOnlySpan<char> target,
        ReadOnlySpan<char> field,
        ReadOnlySpan<char> words,
        char operation)
    {
        if (ImmortalTravelCommands.FindLocation(context, target) is not Room room)
        {
            SendToCharacter.WriteLine(context, NoSuchLocationLine);
            return;
        }

        if (!Matches(field, "room"))
        {
            SendToCharacter.WriteLine(context, NotAcceptableLine);
            return;
        }

        if (!TryMark(context, FlagTable.AreaRoom, words, out ulong marked))
        {
            return;
        }

        room.Flags = (RoomFlags)Apply(FlagTable.AreaRoom, (ulong)room.Flags, marked, operation);
    }

    /// <summary>Turns the flag words into a mask, in the source's <c>flag_lookup</c> terms.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="table">Table the words are checked against.</param>
    /// <param name="words">Words typed after the marker, if any.</param>
    /// <param name="marked">The mask of named bits.</param>
    /// <returns><see langword="true"/> when every word resolved.</returns>
    private static bool TryMark(
        in CommandContext context,
        FlagTable table,
        ReadOnlySpan<char> words,
        out ulong marked)
    {
        marked = 0;

        while (!words.IsEmpty)
        {
            ReadOnlySpan<char> word = ArgumentReader.Word(words, out words);

            if (word.IsEmpty)
            {
                break;
            }

            if (!FlagTables.TryMatch(table, word, out ulong bit))
            {
                SendToCharacter.WriteLine(context, NoSuchFlagLine);
                return false;
            }

            marked |= bit;
        }

        return true;
    }

    /// <summary>
    /// Applies the marked bits to a vector, the source's apply loop.
    /// </summary>
    /// <param name="table">Table being edited.</param>
    /// <param name="old">Vector before the edit.</param>
    /// <param name="marked">Bits the builder named.</param>
    /// <param name="operation">One of <c>+</c>, <c>-</c>, <c>=</c>, or a space to toggle.</param>
    /// <returns>The edited vector.</returns>
    private static ulong Apply(FlagTable table, ulong old, ulong marked, char operation)
    {
        ulong edited = operation == '=' ? 0 : old;

        foreach (FlagEntry entry in FlagTables.EntriesOf(table))
        {
            if (!entry.Settable && (old & entry.Bit) != 0)
            {
                edited |= entry.Bit;
                continue;
            }

            if ((marked & entry.Bit) == 0)
            {
                continue;
            }

            edited = operation switch
            {
                '=' or '+' => edited | entry.Bit,
                '-' => edited & ~entry.Bit,
                _ => edited ^ entry.Bit,
            };
        }

        return edited;
    }

    /// <summary>Prints up to thirty names, three to a line, in the source's two colours.</summary>
    private static void ListFlags(in CommandContext context, FlagTable table)
    {
        ReadOnlySpan<FlagEntry> entries = FlagTables.EntriesOf(table);
        int count = Math.Min(entries.Length, ListedEntries);
        Span<char> row = stackalloc char[((NameWidth + 2) * 3) + 2];
        int length = 0;
        int column = 0;

        for (int index = 0; index < count; index++)
        {
            FlagEntry entry = entries[index];
            ReadOnlySpan<char> colour = entry.Settable ? "{B" : "{R";

            colour.CopyTo(row[length..]);
            length += colour.Length;

            ReadOnlySpan<char> name = entry.Name;
            int padded = Math.Min(name.Length, NameWidth);

            name[..padded].CopyTo(row[length..]);
            length += padded;

            for (int space = padded; space < NameWidth; space++)
            {
                row[length++] = ' ';
            }

            if (++column % 3 == 0)
            {
                SendToCharacter.WriteLine(context, Row(row, ref length));
            }
        }

        if (length > 0)
        {
            SendToCharacter.WriteLine(context, Row(row, ref length));
        }
    }

    /// <summary>Closes a listing row with the reset token.</summary>
    private static ReadOnlySpan<char> Row(Span<char> row, ref int length)
    {
        "{x".CopyTo(row[length..]);
        length += 2;

        ReadOnlySpan<char> line = row[..length];
        length = 0;

        return line;
    }

    /// <summary>The four-line syntax block per kind.</summary>
    private static void KindSyntax(in CommandContext context, ReadOnlySpan<char> kind)
    {
        if (Matches(kind, "mob"))
        {
            SendToCharacter.WriteLine(context, "Syntax:");
            SendToCharacter.WriteLine(context, "  flag mob <name> <field> <flags>");
            SendToCharacter.WriteLine(
                context,
                "  mob flags: act,aff,shd,off,imm,res,vuln,form,part");
            return;
        }

        if (Matches(kind, "char"))
        {
            SendToCharacter.WriteLine(context, "Syntax:");
            SendToCharacter.WriteLine(context, "  flag char <name> <field> <flags>");
            SendToCharacter.WriteLine(context, "  char flags: plr,comm,aff,shd,imm,res,vuln");
            return;
        }

        if (Matches(kind, "obj"))
        {
            SendToCharacter.WriteLine(context, "Syntax:");
            SendToCharacter.WriteLine(context, "  flag obj <name> <field> <flags>");
            SendToCharacter.WriteLine(context, "  obj flags: extra,wear,weap");
            return;
        }

        if (Matches(kind, "room"))
        {
            SendToCharacter.WriteLine(context, "Syntax:");
            SendToCharacter.WriteLine(context, "  flag room <room> <field> <flags>");
            SendToCharacter.WriteLine(context, "  room flags: room");
            return;
        }

        SendToCharacter.WriteLine(context, "Syntax:");
        SendToCharacter.WriteLine(context, "  flag mob  <name> <field> <flags>");
        SendToCharacter.WriteLine(context, "  flag char <name> <field> <flags>");
        SendToCharacter.WriteLine(context, "  flag obj  <name> <field> <flags>");
        SendToCharacter.WriteLine(context, "  flag room <room> <field> <flags>");
    }

    /// <summary>The one-line field reminder per kind.</summary>
    private static void KindFlagList(in CommandContext context, ReadOnlySpan<char> kind)
    {
        if (Matches(kind, "mob"))
        {
            SendToCharacter.WriteLine(
                context,
                "  mob flags: act,aff,shd,off,imm,res,vuln,form,part");
            return;
        }

        if (Matches(kind, "char"))
        {
            SendToCharacter.WriteLine(context, "  char flags: plr,comm,aff,shd,imm,res,vuln");
            return;
        }

        if (Matches(kind, "obj"))
        {
            SendToCharacter.WriteLine(context, "  obj flags: extra,wear,weap");
            return;
        }

        if (Matches(kind, "room"))
        {
            SendToCharacter.WriteLine(context, "  room flags: room");
        }
    }

    /// <summary>The ten-line usage block printed when nothing else fits.</summary>
    private static void FullUsage(in CommandContext context)
    {
        SendToCharacter.WriteLine(context, "Syntax:");
        SendToCharacter.WriteLine(context, "  flag mob  <name> <field> <flags>");
        SendToCharacter.WriteLine(context, "  flag char <name> <field> <flags>");
        SendToCharacter.WriteLine(context, "  flag obj  <name> <field> <flags>");
        SendToCharacter.WriteLine(context, "  flag room <room> <field> <flags>");
        SendToCharacter.WriteLine(
            context,
            "  mob  flags: act,aff,shd,off,imm,res,vuln,form,part");
        SendToCharacter.WriteLine(
            context,
            "  char flags: plr,comm,aff,shd,imm,res,vuln");
        SendToCharacter.WriteLine(context, "  obj  flags: extra,wear,weap");
        SendToCharacter.WriteLine(context, "  room flags: room");
        SendToCharacter.WriteLine(context, "  +: add flag, -: remove flag, = set equal to");
        SendToCharacter.WriteLine(context, "  otherwise flag toggles the flags listed.");
    }

    /// <summary>Case-insensitive prefix test, the source's <c>str_prefix</c>.</summary>
    private static bool Matches(ReadOnlySpan<char> word, ReadOnlySpan<char> table) =>
        !word.IsEmpty && table.StartsWith(word, StringComparison.OrdinalIgnoreCase);
}
