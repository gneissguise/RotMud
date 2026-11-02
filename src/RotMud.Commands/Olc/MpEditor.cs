// Ported from RoT 1.4 (ROT1_4Src/src/olc_mpcode.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Commands.MobCmds;
using RotMud.Commands.Verbs;
using RotMud.Core.Domain;

namespace RotMud.Commands.Olc;

/// <summary>
/// The MobProg code editor: <c>do_mpedit</c>, <c>mpedit</c>, and the four rows of
/// <c>mpedit_table</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// A program is a <see cref="MobProgData"/> in its area's list rather than a node in a global
/// chain, so <c>get_mprog_index</c> walks the loaded areas and <c>get_vnum_area</c> is
/// <see cref="MudWorld.GetAreaForVnum"/>. Editing the code replaces the record in the list, which
/// is what the C's in-place <c>char *code</c> edit amounts to for a writer that reads the list.
/// </para>
/// <para>
/// The editor refuses anybody below security seven, which is stricter than the <c>IS_BUILDER</c>
/// gate every other editor uses: a program runs with the engine's own privileges, so the source
/// keeps it away from area builders. Two of its messages were Spanish in the source and are
/// translated here, as every other translated line in this port is.
/// </para>
/// </remarks>
public static class MpEditor
{
    /// <summary>Security a character needs to open the editor.</summary>
    public const int SecurityRequired = 7;

    /// <summary>The <c>MPEdit: Insufficient security to modify code.</c> line.</summary>
    public const string InsufficientSecurityLine = "MPEdit: Insufficient security to modify code.";

    /// <summary>Runs <c>do_mpedit</c>, the <c>mpedit</c> and <c>edit mpcode</c> row.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Program vnum, or <c>create</c> and a vnum.</param>
    public static void Execute(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character character = context.Character;

        if (character.IsNpc
            || character.Security < SecurityRequired
            || context.Editor is not OlcSession session)
        {
            SendToCharacter.WriteLine(context, InsufficientSecurityLine);
            return;
        }

        ReadOnlySpan<char> word = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);

        if (MobProgRuntime.IsNumber(word))
        {
            int vnum = (int)MobProgRuntime.ParseNumber(word);

            if (MobStatements.FindProgram(context.World, vnum) is null)
            {
                SendToCharacter.WriteLine(context, "MPEdit: That vnum does not exist.");
                return;
            }

            session.Open(OlcState.MpCode, vnum);
            return;
        }

        if (!word.Equals("create", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        if (rest.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Syntax: edit code create [vnum]");
            return;
        }

        Create(context, session, rest);
    }

    /// <summary>Builds a new, empty program, the <c>mpedit_create</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">Program vnum.</param>
    /// <returns>Whether the program was created.</returns>
    public static bool Create(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        ReadOnlySpan<char> word = ArgumentReader.Word(argument, out _);
        int vnum = word.IsEmpty ? 0 : (int)MobProgRuntime.ParseNumber(word);

        if (vnum == 0)
        {
            SendToCharacter.WriteLine(context, "Syntax: mpedit create [vnum]");
            return false;
        }

        if (context.Character.Security < SecurityRequired)
        {
            SendToCharacter.WriteLine(
                context,
                "MPEdit: Insufficient security to create MobProgs.");
            return false;
        }

        if (MobStatements.FindProgram(context.World, vnum) is not null)
        {
            SendToCharacter.WriteLine(context, "MPEdit: Code vnum already exists.");
            return false;
        }

        if (context.World.GetAreaForVnum(vnum) is not Area area)
        {
            SendToCharacter.WriteLine(context, "MPEdit: That vnum is not in any area.");
            return false;
        }

        area.MobProgs.Add(new MobProgData { Vnum = vnum, Source = "" });

        session.Open(OlcState.MpCode, vnum);

        SendToCharacter.WriteLine(context, "MobProgram Code Created.");
        return true;
    }

    /// <summary>Appends to the program's source, the <c>mpedit_code</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">Unused; a bare <c>code</c> starts the capture.</param>
    /// <returns>Whether the program changed.</returns>
    public static bool Code(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (!argument.IsEmpty)
        {
            SendToCharacter.WriteLine(context, " Syntax: code");
            return false;
        }

        if (session.State != OlcState.MpCode
            || context.World.GetAreaForVnum(session.TargetVnum) is not Area area)
        {
            return false;
        }

        int vnum = session.TargetVnum;

        MobProgData? program = null;

        foreach (MobProgData candidate in area.MobProgs)
        {
            if (candidate.Vnum == vnum)
            {
                program = candidate;
                break;
            }
        }

        if (program is null)
        {
            return false;
        }

        StringEditorCommands.Append(
            session,
            context,
            program.Source,
            text => Store(area, vnum, text));

        return false;
    }

    /// <summary>Prints the program's vnum and source, the <c>mpedit_show</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">Unused.</param>
    /// <returns>Always false: showing changes nothing.</returns>
    public static bool Show(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        _ = argument;

        if (MobStatements.FindProgram(context.World, session.TargetVnum) is not MobProgData program)
        {
            return false;
        }

        SendToCharacter.WriteLine(context, $"Vnum:       [{program.Vnum}]");
        SendToCharacter.WriteLine(context, "Code:");
        SendToCharacter.Write(context, program.Source);

        if (!program.Source.EndsWith('\n'))
        {
            SendToCharacter.WriteLine(context, "");
        }

        return false;
    }

    /// <summary>Replaces one program's source in its area, which the capture calls on each edit.</summary>
    private static void Store(Area area, int vnum, string text)
    {
        for (int index = 0; index < area.MobProgs.Count; index++)
        {
            if (area.MobProgs[index].Vnum == vnum)
            {
                area.MobProgs[index] = area.MobProgs[index] with { Source = text };
                area.Changed = true;
                return;
            }
        }
    }
}
