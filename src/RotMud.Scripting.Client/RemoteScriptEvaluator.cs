using RotMud.Commands.Interp;
using RotMud.Core.Domain;

namespace RotMud.Scripting.Client;

/// <summary>
/// Forwards <c>eval</c> submissions to the JIT sidecar without blocking the pulse loop.
/// </summary>
/// <remarks>
/// The sidecar owns a world of its own. It is deliberately not a proxy for the AOT server's live
/// objects: sending a live graph over a local socket would need an RPC surface for every field a
/// script can read or write. What this class preserves is the ability to compile and run C# in a
/// JIT process; a submission sees the sidecar's world, not the server's.
/// </remarks>
public sealed class RemoteScriptEvaluator : IScriptEvaluator, IAsyncDisposable
{
    private readonly MudWorld _world;
    private readonly ScriptingSidecarClient _client;

    /// <summary>Creates the evaluator.</summary>
    /// <param name="world">World used only to queue the reply onto the pulse thread.</param>
    /// <param name="options">Sidecar address, token, and timeout.</param>
    /// <exception cref="ArgumentNullException">A required argument is null.</exception>
    public RemoteScriptEvaluator(MudWorld world, ScriptingSidecarOptions options)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(options);

        _world = world;
        _client = new ScriptingSidecarClient(options);
    }

    /// <inheritdoc/>
    public bool IsComplete(string code) => ScriptSource.IsComplete(code);

    /// <inheritdoc/>
    public void Submit(Character self, string code, Action<IReadOnlyList<string>> reply)
    {
        ArgumentNullException.ThrowIfNull(self);
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(reply);

        _ = EvaluateAsync(self.Name, code, reply);
    }

    /// <summary>Checks the sidecar connection, for a health probe.</summary>
    /// <param name="cancellationToken">Abandons the check.</param>
    public ValueTask<bool> PingAsync(CancellationToken cancellationToken = default) =>
        _client.PingAsync(cancellationToken);

    /// <inheritdoc/>
    public ValueTask DisposeAsync() => _client.DisposeAsync();

    private async Task EvaluateAsync(string characterName, string code, Action<IReadOnlyList<string>> reply)
    {
        IReadOnlyList<string> lines;

        try
        {
            lines = await _client.EvaluateAsync(code, characterName).ConfigureAwait(false);
        }
        catch (Exception failure)
        {
            lines = [$"The scripting sidecar is unavailable: {failure.Message}"];
        }

        try
        {
            _world.EnqueueAction(() => reply(lines));
        }
        catch (Exception)
        {
            // The world is shutting down, so the character who asked has already gone.
        }
    }
}
