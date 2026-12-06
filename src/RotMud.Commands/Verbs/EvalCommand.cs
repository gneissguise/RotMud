using RotMud.Commands.Interp;
using RotMud.Core.Domain;

namespace RotMud.Commands.Verbs;

/// <summary>Runs <c>eval</c>: one line of the AOT admin language against the live world.</summary>
/// <remarks>
/// <para>
/// ROT 1.4 has no evaluator, so this row is a port addition and the C gives it no words to
/// repeat. The gate is <see cref="Levels.HighImmortal"/> (105) rather than
/// <see cref="Levels.Immortal"/> (102), which is a deliberate port choice rather than a reading
/// of the source: a submission runs the AOT admin language on the pulse loop, so the rank
/// that reaches it is the source's own <c>IMMORTAL</c> macro rather than the first immortal
/// level.
/// </para>
/// <para>
/// The submission runs on a later pulse, because the session queues it, and a definition made
/// here survives into the next <c>eval</c> until the character quits. A line that is still
/// waiting for the rest of a block is refused rather than buffered: one line in, one answer out
/// is what an operator typing into the game can keep track of, and the loopback REPL takes one
/// framed submission at a time rather than buffering a block across frames.
/// </para>
/// </remarks>
public static class EvalCommand
{
    /// <summary>What a bare <c>eval</c> prints instead of evaluating nothing.</summary>
    public const string Usage = "Syntax: eval <expression>";

    /// <summary>What a bare <c>eval</c> prints under the syntax line.</summary>
    public const string Hint =
        "Self, World, and Announce are in scope; a definition survives into the next eval.";

    /// <summary>Refusal for a context with no session behind it.</summary>
    public const string NoSessionLine = "There is no scripting session behind this command.";

    /// <summary>Refusal for a line that is still waiting for the rest of a block.</summary>
    public const string UnfinishedLine =
        "That line is not finished. eval takes one line, and the loopback REPL takes one framed submission at a time.";

    /// <summary>Evaluates one line of the admin language as the acting character.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">The code to run, or empty for the syntax reminder.</param>
    public static void Eval(in CommandContext context, ReadOnlySpan<char> argument)
    {
        if (context.Scripts is not { } scripts)
        {
            SendToCharacter.WriteLine(context, NoSessionLine);
            return;
        }

        ReadOnlySpan<char> code = argument.Trim();

        if (code.Length == 0)
        {
            SendToCharacter.WriteLine(context, Usage);
            SendToCharacter.WriteLine(context, Hint);
            return;
        }

        // The session keeps the line after the handler returns, so the copy is not optional:
        // the argument is a slice of the dispatch buffer.
        string line = code.ToString();

        if (!scripts.IsComplete(line))
        {
            SendToCharacter.WriteLine(context, UnfinishedLine);
            return;
        }

        CommandContext deferred = context;

        scripts.Submit(context.Character, line, lines => Write(deferred, lines));
    }

    private static void Write(in CommandContext context, IReadOnlyList<string> lines)
    {
        for (int index = 0; index < lines.Count; index++)
        {
            SendToCharacter.WriteLine(context, lines[index]);
        }
    }
}
