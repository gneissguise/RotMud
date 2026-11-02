using RotMud.Commands.Comm;
using RotMud.Commands.Interp;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Scripting.Repl;

namespace RotMud.Server.Repl;

/// <summary>Builds the C# sessions both entry points hand out.</summary>
/// <remarks>
/// <para>
/// The loopback listener and <c>eval</c> differ in who owns the session and which thread runs a
/// submission, and in nothing else. Both need the same ambient surface, and both need
/// <c>Announce</c> to reach the staff channel, which only this layer can wire: the broadcaster
/// lives in <c>RotMud.Commands</c> and the script host in <c>RotMud.Scripting</c>, so the
/// assembly that sees both is the one that wires them.
/// </para>
/// <para>
/// <c>Announce</c> is the one global that reaches the pulse-owned world, and it is queued rather
/// than performed where the submission runs. A socket submission compiles on the thread pool, so
/// a broadcast invoked there would walk the character list and stage text into other players'
/// outbound buffers while the pulse loop is doing the same, which is the one thing the single
/// threaded world does not tolerate. Queueing it puts the broadcast on the loop, one pulse later,
/// and makes the global safe from either entry point without a second rule.
/// </para>
/// </remarks>
public static class ScriptSessions
{
    /// <summary>Creates one session over a world.</summary>
    /// <param name="world">The world every submission sees as <c>World</c>.</param>
    /// <param name="sink">Text sink the staff channel is written through.</param>
    /// <param name="self">The operator's character, when the session has one.</param>
    /// <returns>A host whose <c>Announce</c> reaches the immortals through the pulse.</returns>
    /// <exception cref="ArgumentNullException">The world or sink is null.</exception>
    public static ScriptHost Create(MudWorld world, ICommandSink sink, Character? self = null)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(sink);

        return new ScriptHost(world, self)
        {
            Announce = line => world.EnqueueAction(() => WiznetBroadcast.Send(
                world,
                sink,
                line,
                source: null,
                WiznetFlags.None,
                WiznetFlags.None,
                Levels.Immortal)),
        };
    }
}
