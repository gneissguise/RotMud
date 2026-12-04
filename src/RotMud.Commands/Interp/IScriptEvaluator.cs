using RotMud.Core.Domain;

namespace RotMud.Commands.Interp;

/// <summary>
/// The C# session behind <c>eval</c>, which the command layer cannot reach for itself.
/// </summary>
/// <remarks>
/// <para>
/// A full session is a Roslyn script host, and Roslyn lives in <c>RotMud.Scripting</c>, which
/// this assembly may not reference: the scripting layer generates calls into this one, so the
/// dependency may only run the other way. The interface lives here; the implementations live in
/// <c>RotMud.Scripting.Client</c> for the sidecar and disabled modes and in
/// <c>RotMud.Server.Repl</c> for the in-process JIT mode. An AOT server can therefore answer
/// <c>eval</c> without ever loading Roslyn.
/// </para>
/// <para>
/// A submission is not run where it is handed over. <c>eval</c> runs inside a command dispatch,
/// and a script is unbounded work that may move, kill, or create anything, so the session queues
/// the whole submission on the pulse loop and reports its lines from there:
/// <paramref name="reply"/> is invoked on the pulse thread, one pulse or more after the call
/// returns. A character who has left by then simply receives nothing, because the sink drops
/// text for a session that is gone.
/// </para>
/// <para>
/// One session belongs to one character and outlives one command, so a definition made by one
/// <c>eval</c> is still there in the next. That is the whole reason the loopback listener and
/// this command share a session type rather than each keeping a scratch state.
/// </para>
/// </remarks>
public interface IScriptEvaluator
{
    /// <summary>
    /// True when <paramref name="code"/> is a finished submission rather than the start of a
    /// multi-line block.
    /// </summary>
    /// <param name="code">One line of code, trimmed.</param>
    /// <remarks>
    /// The lexical scan lives in the scripting assembly, so a command that wants to refuse an
    /// unfinished line has to ask through this seam rather than carry a second copy of the rules
    /// and drift from it.
    /// </remarks>
    bool IsComplete(string code);

    /// <summary>Queues one submission and reports what it printed.</summary>
    /// <param name="self">
    /// Character the session answers for, which every submission sees as <c>Self</c>.
    /// </param>
    /// <param name="code">One finished line of code.</param>
    /// <param name="reply">Receives the lines to print, in order. May be empty.</param>
    void Submit(Character self, string code, Action<IReadOnlyList<string>> reply);
}
