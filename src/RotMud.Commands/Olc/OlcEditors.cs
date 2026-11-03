// Ported from RoT 1.4 (ROT1_4Src/src/olc.c and ROT1_4Src/src/olc.h).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Commands.Verbs;
using RotMud.Core.Domain;
using RotMud.Core.Resets;

namespace RotMud.Commands.Olc;

/// <summary>
/// The five editor entry points and the builder gate they all share, the
/// <c>do_aedit</c>, <c>do_redit</c>, <c>do_oedit</c>, <c>do_medit</c>, <c>do_mpedit</c>, and
/// <c>IS_BUILDER</c> ports.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// An entry point does three things: work out which record to edit, refuse a character who
/// may not build in its area, and open the editor. The editing itself belongs to the editor
/// interpreters in <see cref="ModalInterpreters"/>, which is why an entry point never touches
/// a record's fields.
/// </para>
/// <para>
/// One path is refused rather than ported because it needs work another milestone owns:
/// <c>redit reset</c> needs the reset walk at area scope. The refusal is a plain line rather than
/// the source's silence, so a builder is never left wondering whether the command worked.
/// </para>
/// </remarks>
public static class OlcEditors
{
    /// <summary>One editor's entry point: work out the record, check the builder, open it.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Text after the editor word.</param>
    private delegate void EditorEntry(in CommandContext context, ReadOnlySpan<char> argument);

    /// <summary>The source's <c>editor_table</c>, in its order (<c>olc.c:676</c>).</summary>
    private static readonly EntryPoint[] EntryPoints =
    [
        new("area", Area),
        new("room", Room),
        new("object", Object),
        new("mobile", Mobile),
        new("mpcode", MpCode),
    ];

    /// <summary>
    /// Whether a character may build in an area, the <c>IS_BUILDER</c> port
    /// (<c>olc.h:273</c>).
    /// </summary>
    /// <param name="character">Character asking.</param>
    /// <param name="area">Area being edited.</param>
    /// <returns><see langword="true"/> when the character may edit it.</returns>
    /// <remarks>
    /// The source tests <c>!IS_SWITCHED(ch)</c>, the security column, a substring of the
    /// builder list, and the literal <c>All</c>. Both string tests are case sensitive
    /// <c>strstr</c> calls, so <c>All</c> opens an area to everybody while <c>all</c> does
    /// not, and a builder named <c>Jo</c> matches a list holding <c>John</c>. The port adds
    /// the mobile test the C only avoids by accident: a mobile has no <c>pcdata</c>, so
    /// <c>IS_BUILDER</c> would dereference null there.
    /// </remarks>
    public static bool IsBuilder(Character character, Area area)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(area);

        if (character.Original is not null || character.IsNpc)
        {
            return false;
        }

        string builders = area.Header.Builders;

        return character.Security >= area.Header.Security
            || builders.Contains(character.Name, StringComparison.Ordinal)
            || builders.Contains("All", StringComparison.Ordinal);
    }

    /// <summary>Finds the editor an <c>edit</c> argument names, the <c>do_olc</c> dispatch.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="word">First word after <c>edit</c>, matched by prefix.</param>
    /// <param name="argument">The rest of the line.</param>
    /// <returns><see langword="true"/> when a row matched and ran.</returns>
    /// <remarks>
    /// <c>str_prefix</c> matches case-insensitively on a prefix, in table order, so
    /// <c>edit r</c> reaches the room editor and <c>edit o</c> the object editor. <c>edit</c>
    /// with no argument, and an argument that matches nothing, both answer the <c>olc</c>
    /// help entry, which is the source's own handling.
    /// </remarks>
    public static bool TryDispatch(
        in CommandContext context,
        ReadOnlySpan<char> word,
        ReadOnlySpan<char> argument)
    {
        foreach (EntryPoint entry in EntryPoints)
        {
            if (word.StartsWith(entry.Name, StringComparison.OrdinalIgnoreCase))
            {
                entry.Handler(context, argument);
                return true;
            }
        }

        return false;
    }

    /// <summary>Entry point for the area editor, the <c>do_aedit</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Text after the editor word.</param>
    public static void Area(in CommandContext context, ReadOnlySpan<char> argument)
    {
        if (SessionOf(context) is not OlcSession session)
        {
            return;
        }

        Character character = context.Character;
        ReadOnlySpan<char> word = ArgumentReader.Word(argument, out _);
        Area? area = character.InRoom?.Area;

        if (IsNumber(word))
        {
            area = FindAreaByVnum(context.World, ParseNumber(word));

            if (area is null)
            {
                SendToCharacter.WriteLine(context, "That area vnum does not exist.");
                return;
            }
        }
        else if (word.Equals("create", StringComparison.OrdinalIgnoreCase))
        {
            // new_area links the area onto the list and sets AREA_ADDED; the port's AddArea does
            // the linking and Create sets the bit.
            AreaEditor.Create(context, session, default);
            return;
        }

        if (area is null || !IsBuilder(character, area))
        {
            SendToCharacter.WriteLine(context, "Insufficient security to edit areas.");
            return;
        }

        session.Open(OlcState.Area, area.Vnum);
    }

    /// <summary>Entry point for the room editor, the <c>do_redit</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Text after the editor word.</param>
    public static void Room(in CommandContext context, ReadOnlySpan<char> argument)
    {
        if (SessionOf(context) is not OlcSession session)
        {
            return;
        }

        Character character = context.Character;
        ReadOnlySpan<char> word = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);

        if (word.Equals("reset", StringComparison.OrdinalIgnoreCase))
        {
            // do_redit's own reset word, which no redit_table row names, so it is reachable only
            // from outside the editor, which is where this handler sits.
            if (character.InRoom is not Room live
                || live.Area is not Area resetArea
                || !IsBuilder(character, resetArea))
            {
                SendToCharacter.WriteLine(context, "Insufficient security to modify rooms.");
                return;
            }

            AreaReset.ResetRoom(context.World, live, context.Generator);
            SendToCharacter.WriteLine(context, "Room reset.");
            return;
        }

        if (word.Equals("create", StringComparison.OrdinalIgnoreCase))
        {
            if (!IsNumber(rest) || ParseNumber(rest) == 0)
            {
                SendToCharacter.WriteLine(context, "Syntax:  edit room create [vnum]");
                return;
            }

            if (!RoomEditor.Create(context, session, rest))
            {
                return;
            }

            // do_redit walks the builder into the room it just created.
            if (context.World.GetRoom(ParseNumber(rest)) is Room created)
            {
                character.MoveToRoom(created);
            }

            return;
        }

        if (IsNumber(word))
        {
            int vnum = ParseNumber(word);
            Room? target = context.World.GetRoom(vnum);

            if (target?.Area is Area destination && IsBuilder(character, destination))
            {
                character.MoveToRoom(target);
            }
            else if (vnum != 0)
            {
                SendToCharacter.WriteLine(
                    context,
                    "Insufficient security to edit the room, or that room does not exist.");
                return;
            }
        }

        if (character.InRoom is not Room room || room.Area is not Area area || !IsBuilder(character, area))
        {
            SendToCharacter.WriteLine(context, "Insufficient security to modify rooms.");
            return;
        }

        session.Open(OlcState.Room, room.Vnum);
    }

    /// <summary>Entry point for the object editor, the <c>do_oedit</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Text after the editor word.</param>
    public static void Object(in CommandContext context, ReadOnlySpan<char> argument)
    {
        if (SessionOf(context) is not OlcSession session)
        {
            return;
        }

        Character character = context.Character;

        if (character.IsNpc)
        {
            return;
        }

        ReadOnlySpan<char> word = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);

        if (IsNumber(word))
        {
            OpenPrototype(context, session, OlcState.Object, ParseNumber(word), "OEdit:  That vnum does not exist.",
                "Insufficient security to modify objects.");
            return;
        }

        if (word.Equals("create", StringComparison.OrdinalIgnoreCase))
        {
            if (!IsNumber(rest) || ParseNumber(rest) == 0)
            {
                SendToCharacter.WriteLine(context, "Syntax:  edit object create [vnum]");
                return;
            }

            ObjectEditor.Create(context, session, rest);
            return;
        }

        SendToCharacter.WriteLine(context, "OEdit:  There is no default object to edit.");
    }

    /// <summary>Entry point for the mobile editor, the <c>do_medit</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Text after the editor word.</param>
    public static void Mobile(in CommandContext context, ReadOnlySpan<char> argument)
    {
        if (SessionOf(context) is not OlcSession session)
        {
            return;
        }

        Character character = context.Character;
        ReadOnlySpan<char> word = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);

        if (IsNumber(word))
        {
            OpenPrototype(context, session, OlcState.Mobile, ParseNumber(word), "MEdit:  That vnum does not exist.",
                "Insufficient security to modify mobs.");
            return;
        }

        if (word.Equals("create", StringComparison.OrdinalIgnoreCase))
        {
            if (!IsNumber(rest) || ParseNumber(rest) == 0)
            {
                SendToCharacter.WriteLine(context, "Syntax:  edit mobile create [vnum]");
                return;
            }

            // medit_create builds the prototype and points pEdit at it, which is what opens the
            // editor on the record just created.
            MobileEditor.Create(context, session, rest);
            return;
        }

        SendToCharacter.WriteLine(context, "MEdit:  There is no default mobile to edit.");
    }

    /// <summary>
    /// Entry point for the MobProg editor, the <c>do_mpedit</c> port.
    /// </summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Text after the editor word.</param>
    public static void MpCode(in CommandContext context, ReadOnlySpan<char> argument) =>
        MpEditor.Execute(context, argument);

    /// <summary>Resolves the caller's editor slot, or answers that there is none.</summary>
    /// <param name="context">Command context.</param>
    /// <returns>The session, or null after the refusal has been sent.</returns>
    private static OlcSession? SessionOf(in CommandContext context)
    {
        if (context.Editor is OlcSession session)
        {
            return session;
        }

        SendToCharacter.WriteLine(context, "There is no editor to open here.");
        return null;
    }

    /// <summary>Opens a prototype editor once the record and its area are known.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="state">Editor to open.</param>
    /// <param name="vnum">Prototype vnum.</param>
    /// <param name="missing">Line for a vnum nothing owns.</param>
    /// <param name="refused">Line for a builder who may not edit that area.</param>
    private static void OpenPrototype(
        in CommandContext context,
        OlcSession session,
        OlcState state,
        int vnum,
        string missing,
        string refused)
    {
        bool exists = state == OlcState.Object
            ? context.World.GetObjectPrototype(vnum) is not null
            : context.World.GetMobilePrototype(vnum) is not null;

        if (!exists)
        {
            SendToCharacter.WriteLine(context, missing);
            return;
        }

        Area? area = context.World.GetAreaForVnum(vnum);

        if (area is null || !IsBuilder(context.Character, area))
        {
            SendToCharacter.WriteLine(context, refused);
            return;
        }

        session.Open(state, vnum);
    }

    /// <summary>Finds an area by its OLC number, the <c>get_area_data</c> port.</summary>
    /// <param name="world">World to search.</param>
    /// <param name="vnum">Area number.</param>
    /// <returns>The area, or null.</returns>
    public static Area? FindAreaByVnum(MudWorld world, int vnum)
    {
        ArgumentNullException.ThrowIfNull(world);

        foreach (Area area in world.Areas)
        {
            if (area.Vnum == vnum)
            {
                return area;
            }
        }

        return null;
    }

    /// <summary>Whether a word is an optionally signed run of digits, the <c>is_number</c> port.</summary>
    /// <param name="word">Word to test.</param>
    /// <returns><see langword="true"/> when <c>atoi</c> would read a number.</returns>
    private static bool IsNumber(ReadOnlySpan<char> word)
    {
        int start = !word.IsEmpty && word[0] == '-' ? 1 : 0;

        if (start == word.Length)
        {
            return false;
        }

        for (int index = start; index < word.Length; index++)
        {
            if (!char.IsAsciiDigit(word[index]))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Reads a word already accepted by <see cref="IsNumber"/>, the <c>atoi</c> port.</summary>
    /// <param name="word">Digit run, with an optional leading sign.</param>
    /// <returns>The value, or 0 when it overflows.</returns>
    private static int ParseNumber(ReadOnlySpan<char> word) =>
        int.TryParse(word, out int value) ? value : 0;

    /// <summary>One row of the source's <c>editor_table</c>.</summary>
    /// <param name="Name">Word that selects the editor.</param>
    /// <param name="Handler">Entry point that opens it.</param>
    private readonly record struct EntryPoint(string Name, EditorEntry Handler);
}
