using System.Runtime.CompilerServices;
using RotMud.Commands.Interp;
using RotMud.Core.Domain;
using RotMud.Scripting.Repl;

namespace RotMud.Server.Repl;

/// <summary>Serves <c>eval</c>: one session per character, run on the pulse loop.</summary>
/// <remarks>
/// <para>
/// The session belongs to the character rather than to the command, so a definition made by one
/// <c>eval</c> is still there in the next, and it dies with the character: the table is keyed on
/// the character weakly, so a quit that drops the last reference to one also drops its session
/// and every variable the operator left in it.
/// </para>
/// <para>
/// Every submission is queued through <see cref="MudWorld.EnqueueAction"/> rather than run where
/// the command found it. The command itself already runs inside a pulse, so the difference is
/// not threading: it is that a script is unbounded work the interpreter did not schedule, and
/// queueing it puts it at the top of the next drain with the world settled and no dispatch frame
/// underneath it. The reply therefore arrives one pulse later, through
/// <see cref="ICommandSink"/>, and a character who has left by then simply gets nothing.
/// </para>
/// </remarks>
public sealed class EvalConsole : IScriptEvaluator
{
    private readonly MudWorld _world;
    private readonly ICommandSink _sink;
    private readonly ConditionalWeakTable<Character, ScriptHost> _sessions = new();

    /// <summary>Creates the console.</summary>
    /// <param name="world">Live world every session is created over.</param>
    /// <param name="sink">Text sink the staff channel is written through.</param>
    /// <exception cref="ArgumentNullException">The world or sink is null.</exception>
    public EvalConsole(MudWorld world, ICommandSink sink)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(sink);

        _world = world;
        _sink = sink;
    }

    /// <inheritdoc />
    public bool IsComplete(string code) => ScriptHost.IsComplete(code);

    /// <inheritdoc />
    public void Submit(Character self, string code, Action<IReadOnlyList<string>> reply)
    {
        ArgumentNullException.ThrowIfNull(self);
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(reply);

        ScriptHost session = _sessions.GetValue(
            self,
            character => ScriptSessions.Create(_world, _sink, character));

        _world.EnqueueAction(() => reply(session.Submit(code).Lines()));
    }
}
