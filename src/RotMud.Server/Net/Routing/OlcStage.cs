using RotMud.Commands.Interp;
using RotMud.Commands.Olc;

namespace RotMud.Server.Net.Routing;

/// <summary>
/// Consumes a line while an OLC string capture or editor is open.
/// </summary>
/// <remarks>
/// A line an editor does not recognise goes to the interpreter without alias substitution,
/// because the source only calls <c>substitute_alias</c> on a line no editor saw.
/// </remarks>
public sealed class OlcStage : ICommandRouterStage
{
    private readonly ICommandExecutor _executor;

    /// <summary>Creates the stage.</summary>
    /// <param name="executor">Executor for the literal fallback.</param>
    /// <exception cref="ArgumentNullException"><paramref name="executor"/> is null.</exception>
    public OlcStage(ICommandExecutor executor)
    {
        ArgumentNullException.ThrowIfNull(executor);

        _executor = executor;
    }

    /// <inheritdoc/>
    public RouterStep Step(in CommandRoute route)
    {
        if (!route.IsPlayingWithCharacter)
        {
            return RouterStep.Continue;
        }

        OlcSession editor = route.Session.Olc;

        if (editor.IsEditingText)
        {
            StringEditorCommands.Add(editor, route.Context, route.Line);
            route.Session.PromptPending = true;
            return RouterStep.Consumed;
        }

        if (!editor.IsEditing)
        {
            return RouterStep.Continue;
        }

        route.Session.PromptPending = true;

        if (ModalInterpreters.Run(editor, route.Context, route.Line) == OlcOutcome.Consumed)
        {
            return RouterStep.Consumed;
        }

        _executor.ExecuteLiteral(route.Session, route.Line);
        return RouterStep.Consumed;
    }
}
