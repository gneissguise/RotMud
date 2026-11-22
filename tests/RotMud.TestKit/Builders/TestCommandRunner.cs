using RotMud.Commands.Interp;
using RotMud.Core.Domain;

namespace RotMud.TestKit;

/// <summary>Runs one command line and returns what the character was sent.</summary>
public static class TestCommandRunner
{
    /// <summary>Runs a line through a fresh interpreter and returns the recorded output.</summary>
    /// <param name="world">World to run in.</param>
    /// <param name="character">Acting character.</param>
    /// <param name="line">Command line.</param>
    /// <param name="generator">Gameplay generator, or null for the shared one.</param>
    /// <returns>Recorded output text.</returns>
    public static string Run(MudWorld world, Character character, string line, Random? generator = null)
    {
        RecordingSink sink = new();
        CommandContext context = new(character, world, sink, generator);
        new Interpreter().Execute(context, line);
        return sink.Text;
    }
}
