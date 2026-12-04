using RotMud.Core.Domain;

namespace RotMud.Tests.Unit;

/// <summary>
/// A runtime a compiled program can be run against: it records every check it was asked and every
/// line it was told to run, and answers the checks from a predicate so a test can steer a branch.
/// </summary>
internal sealed class MobProgRuntimeRecorder(Func<int, bool>? answer = null) : IProgRuntime
{
    /// <summary>The game commands the program ran, in order.</summary>
    public List<string> Commands { get; } = [];

    /// <summary>The mob-only commands the program ran, in order.</summary>
    public List<string> MobCommands { get; } = [];

    /// <summary>The check values the program asked about, in order.</summary>
    public List<int> Checks { get; } = [];

    public bool Test(
        in ProgContext context,
        int check,
        int actor,
        string operand,
        int comparison,
        int value)
    {
        Checks.Add(check);

        return answer is null || answer(check);
    }

    public void Command(in ProgContext context, string line) => Commands.Add(line);

    public void MobCommand(in ProgContext context, string line) => MobCommands.Add(line);
}
