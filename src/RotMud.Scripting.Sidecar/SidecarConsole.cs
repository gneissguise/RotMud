using System.Text;
using RotMud.Scripting.Repl;

namespace RotMud.Scripting.Sidecar;

/// <summary>
/// The optional interactive REPL: a local console over the sidecar's own world.
/// </summary>
/// <remarks>
/// This is the JIT half of the old loopback session without the login gate and without a second
/// process boundary. It reads a submission, keeps buffering until the lexical scanner says the
/// block is complete, runs it through the real <see cref="ScriptHost"/>, and prints the result.
/// The sidecar's world is separate from the AOT server's world, which is the documented limit.
/// </remarks>
public static class SidecarConsole
{
    /// <summary>First line written before the first prompt.</summary>
    public const string Banner = "RotMud scripting sidecar REPL over its own world. :quit closes it.";

    /// <summary>Primary prompt.</summary>
    public const string Prompt = "> ";

    /// <summary>Continuation prompt for an unfinished block.</summary>
    public const string Continuation = "... ";

    /// <summary>Largest buffered submission.</summary>
    public const int MaxSubmissionChars = 8192;

    /// <summary>Runs the console until end of input or <c>:quit</c>.</summary>
    /// <param name="world">World every submission scripts against.</param>
    /// <returns>The process exit code.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="world"/> is null.</exception>
    public static int Run(SidecarWorld world)
    {
        ArgumentNullException.ThrowIfNull(world);

        ScriptHost host = new(world.World, world.DefaultCharacter);
        StringBuilder pending = new();

        Console.WriteLine(Banner);

        while (true)
        {
            Console.Write(pending.Length == 0 ? Prompt : Continuation);

            string? line = Console.ReadLine();
            if (line is null)
            {
                return 0;
            }

            string trimmed = line.Trim();
            if (pending.Length == 0 && (trimmed is ":quit" or ":q"))
            {
                return 0;
            }

            if (pending.Length > 0)
            {
                pending.Append('\n');
            }

            pending.Append(line);

            if (pending.Length > MaxSubmissionChars)
            {
                pending.Clear();
                Console.WriteLine("That submission is too long; it has been discarded.");
                continue;
            }

            if (!ScriptHost.IsComplete(pending.ToString()))
            {
                continue;
            }

            ScriptResult result;

            try
            {
                result = host.Submit(pending.ToString());
            }
            catch (Exception failure)
            {
                pending.Clear();
                Console.WriteLine(failure.Message);
                continue;
            }

            pending.Clear();

            foreach (string output in result.Lines())
            {
                Console.WriteLine(output);
            }

            if (result.Exits)
            {
                return 0;
            }
        }
    }
}
