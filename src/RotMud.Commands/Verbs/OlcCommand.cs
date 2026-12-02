// Ported from RoT 1.4 (rot14-src/src/olc.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Commands.Olc;
using RotMud.Commands.Verbs;

namespace RotMud.Commands.Verbs;

/// <summary>
/// The OLC rows of <c>cmd_table</c>: the <c>do_olc</c> port and the four direct editor
/// aliases that land on the same entry points.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// <c>edit &lt;word&gt;</c> is one row that dispatches over five entry points, and
/// <c>aedit</c>, <c>redit</c>, <c>oedit</c>, and <c>medit</c> are separate rows bound to the
/// same four, which is the duplication the C table carries. Each entry point resolves the
/// connection's editor slot itself, so both paths share one implementation.
/// </para>
/// </remarks>
public static class OlcCommand
{
    /// <summary>Runs <c>edit</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Editor word and its argument.</param>
    /// <remarks>
    /// The <c>olc</c> help entry answers both an empty argument and a word no editor claims,
    /// which is what <c>do_olc</c> does.
    /// </remarks>
    public static void Edit(in CommandContext context, ReadOnlySpan<char> argument)
    {
        ReadOnlySpan<char> word = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);

        if (!word.IsEmpty && OlcEditors.TryDispatch(context, word, rest))
        {
            return;
        }

        HelpCommand.Execute(context, "olc");
    }

    /// <summary>Runs the <c>aedit</c> row.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Text after the row name.</param>
    public static void Area(in CommandContext context, ReadOnlySpan<char> argument) =>
        OlcEditors.Area(context, argument);

    /// <summary>Runs the <c>redit</c> row.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Text after the row name.</param>
    public static void Room(in CommandContext context, ReadOnlySpan<char> argument) =>
        OlcEditors.Room(context, argument);

    /// <summary>Runs the <c>oedit</c> row.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Text after the row name.</param>
    public static void Object(in CommandContext context, ReadOnlySpan<char> argument) =>
        OlcEditors.Object(context, argument);

    /// <summary>Runs the <c>medit</c> row.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Text after the row name.</param>
    public static void Mobile(in CommandContext context, ReadOnlySpan<char> argument) =>
        OlcEditors.Mobile(context, argument);
}
