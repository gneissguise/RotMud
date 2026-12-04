using RotMud.Commands.Interp;
using RotMud.Core.Domain;

namespace RotMud.Scripting.Client;

/// <summary>Answers <c>eval</c> when no scripting host is configured.</summary>
public sealed class DisabledScriptEvaluator(MudWorld world) : IScriptEvaluator
{
    /// <summary>The line every submission receives.</summary>
    public const string Message = "Scripting is disabled in this build.";

    private readonly MudWorld _world = world ?? throw new ArgumentNullException(nameof(world));

    /// <inheritdoc/>
    public bool IsComplete(string code) => ScriptSource.IsComplete(code);

    /// <inheritdoc/>
    public void Submit(Character self, string code, Action<IReadOnlyList<string>> reply)
    {
        ArgumentNullException.ThrowIfNull(reply);

        try
        {
            _world.EnqueueAction(() => reply([Message]));
        }
        catch (Exception)
        {
            // The world is shutting down; there is nobody left to answer.
        }
    }
}
