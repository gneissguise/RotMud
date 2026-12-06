using System.Runtime.CompilerServices;
using RotMud.Commands.Comm;
using RotMud.Commands.Interp;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Server.Scripting;

/// <summary>Serves <c>eval</c> against the live world with the scripting interpreter.</summary>
/// <remarks>
/// The session belongs to the character, so a definition made by one <c>eval</c> survives the next
/// and dies with the character. Every submission is queued on the pulse loop because it can move,
/// mutate, or create anything the game loop owns.
/// </remarks>
public sealed class InProcessScriptEvaluator : IScriptEvaluator
{
    private readonly MudWorld _world;
    private readonly ICommandSink _sink;
    private readonly ConditionalWeakTable<Character, ScriptSession> _sessions = new();

    /// <summary>Creates the evaluator.</summary>
    /// <param name="world">Live world every session is created over.</param>
    /// <param name="sink">Text sink the staff channel is written through.</param>
    public InProcessScriptEvaluator(MudWorld world, ICommandSink sink)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(sink);

        _world = world;
        _sink = sink;
    }

    /// <inheritdoc/>
    public bool IsComplete(string code) => ScriptSession.IsComplete(code);

    /// <inheritdoc/>
    public void Submit(Character self, string code, Action<IReadOnlyList<string>> reply)
    {
        ArgumentNullException.ThrowIfNull(self);
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(reply);

        ScriptSession session = _sessions.GetValue(self, Create);
        _world.EnqueueAction(() => reply(session.Submit(code).Lines()));
    }

    private ScriptSession Create(Character character) => new(_world, character)
    {
        Announce = line => _world.EnqueueAction(() => WiznetBroadcast.Send(
            _world,
            _sink,
            line,
            source: null,
            WiznetFlags.None,
            WiznetFlags.None,
            Levels.Immortal)),
    };
}
