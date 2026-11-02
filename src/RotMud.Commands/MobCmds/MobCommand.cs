// Ported from RoT 1.4 (ROT1_4Src/src/mob_cmds.c, do_mob, mob_interpret, and mob_cmd_table).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Core.Domain;

namespace RotMud.Commands.MobCmds;

/// <summary>One row of <c>mob_cmd_table</c>: a word and the statement behind it.</summary>
/// <param name="Name">Word after <c>mob</c>, matched by first character then prefix.</param>
/// <param name="Handler">Statement that runs.</param>
internal readonly record struct MobCommandRow(string Name, MobStatementHandler Handler);

/// <summary>One mob statement's body, the <c>do_mp*</c> functions of <c>mob_cmds.c</c>.</summary>
/// <param name="context">Command context, addressed at the mobile.</param>
/// <param name="argument">Text after the statement word.</param>
/// <param name="runtime">
/// The runtime running the program that issued the statement, or null when a staff member typed
/// the line themselves. Only <c>mob call</c> reads it, because only it re-enters the engine.
/// </param>
internal delegate void MobStatementHandler(
    in CommandContext context,
    ReadOnlySpan<char> argument,
    MobProgRuntime? runtime);

/// <summary>
/// The mob-only command interpreter: <c>do_mob</c>, <c>mob_interpret</c>, and the
/// <c>mob_cmd_table</c> of <c>mob_cmds.c</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// The table is separate from <c>cmd_table</c> on purpose, and the source says why: a
/// MobProg needs to load a mobile or purge a room, no player may ever type those, and the
/// matching is a first-character test plus a prefix so <c>mob ec</c> reaches <c>echo</c>.
/// Nothing here is reachable from a descriptor except through <c>mob</c>, which needs
/// <c>MAX_LEVEL</c> trust.
/// </para>
/// <para>
/// A statement word that matches nothing answers the source's own behaviour: it writes a bug
/// line and does nothing. The port has no bug log on the pulse thread, so it stays silent, and
/// a builder sees the same nothing they would see in the C.
/// </para>
/// </remarks>
public static class MobInterpreter
{
    /// <summary>The source's <c>mob_cmd_table</c>, in its order.</summary>
    private static readonly MobCommandRow[] Rows =
    [
        new("asound", MobStatements.Asound),
        new("gecho", MobStatements.GlobalEcho),
        new("zecho", MobStatements.AreaEcho),
        new("kill", MobStatements.Kill),
        new("assist", MobStatements.Assist),
        new("junk", MobStatements.Junk),
        new("echo", MobStatements.Echo),
        new("echoaround", MobStatements.EchoAround),
        new("echoat", MobStatements.EchoAt),
        new("mload", MobStatements.LoadMobile),
        new("oload", MobStatements.LoadObject),
        new("purge", MobStatements.Purge),
        new("goto", MobStatements.Goto),
        new("at", MobStatements.At),
        new("transfer", MobStatements.Transfer),
        new("gtransfer", MobStatements.GroupTransfer),
        new("otransfer", MobStatements.ObjectTransfer),
        new("force", MobStatements.Force),
        new("gforce", MobStatements.GroupForce),
        new("vforce", MobStatements.VnumForce),
        new("cast", MobStatements.Cast),
        new("damage", MobStatements.Damage),
        new("remember", MobStatements.Remember),
        new("forget", MobStatements.Forget),
        new("delay", MobStatements.Delay),
        new("cancel", MobStatements.Cancel),
        new("call", MobStatements.Call),
        new("flee", MobStatements.Flee),
        new("remove", MobStatements.Remove),
    ];

    /// <summary>The words the interpreter answers, in table order, for a listing or a test.</summary>
    public static ReadOnlySpan<string> Names => NameList;

    private static readonly string[] NameList = BuildNameList();

    private static string[] BuildNameList()
    {
        string[] names = new string[Rows.Length];

        for (int index = 0; index < Rows.Length; index++)
        {
            names[index] = Rows[index].Name;
        }

        return names;
    }

    /// <summary>Runs <c>do_mob</c>: a builder names a mobile's command from their own line.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Text after <c>mob</c>.</param>
    /// <remarks>
    /// The source's guard is <c>ch-&gt;desc != NULL &amp;&amp; get_trust(ch) &lt; MAX_LEVEL</c>, so
    /// a mobile running the row is never refused and a player needs the top of the ladder. The
    /// command table's own tier column is what stops a hero reaching the word at all.
    /// </remarks>
    public static void Execute(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character character = context.Character;

        if (!character.IsNpc && TrustResolver.Resolve(character) < Levels.MaxLevel)
        {
            return;
        }

        Interpret(context, argument);
    }

    /// <summary>Runs <c>mob_interpret</c>: one mob statement as the mobile.</summary>
    /// <param name="context">Command context, addressed at the mobile.</param>
    /// <param name="argument">Statement word and its argument.</param>
    /// <param name="runtime">The runtime running the program, or null for a staff line.</param>
    public static void Interpret(
        in CommandContext context,
        ReadOnlySpan<char> argument,
        MobProgRuntime? runtime = null)
    {
        ReadOnlySpan<char> word = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);

        if (word.IsEmpty)
        {
            return;
        }

        foreach (MobCommandRow row in Rows)
        {
            if (char.ToLowerInvariant(row.Name[0]) != char.ToLowerInvariant(word[0]))
            {
                continue;
            }

            if (row.Name.AsSpan().StartsWith(word, StringComparison.OrdinalIgnoreCase))
            {
                row.Handler(context, rest, runtime);
                return;
            }
        }
    }
}
