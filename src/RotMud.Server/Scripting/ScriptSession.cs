using RotMud.Core.Domain;

namespace RotMud.Server.Scripting;

/// <summary>One live scripting session over a world.</summary>
/// <remarks>
/// A session keeps its variables between submissions. A parse fault leaves the variables alone,
/// because nothing ran; a runtime fault keeps the assignments made before it, which is what an
/// interactive prompt does. There is no compile step and no assembly to leak, so the old
/// submission cap is gone; a per-submission step budget bounds runaway loops instead.
/// </remarks>
public sealed class ScriptSession
{
    private readonly Dictionary<string, ScriptValue> _variables = new(StringComparer.Ordinal);
    private readonly List<string> _pending = [];
    private int _submissions;

    /// <summary>Creates a session.</summary>
    /// <param name="world">World every submission sees as <c>World</c>.</param>
    /// <param name="self">The operator's character, when the session has one.</param>
    public ScriptSession(MudWorld world, Character? self = null)
    {
        ArgumentNullException.ThrowIfNull(world);

        World = world;
        Self = self;
    }

    /// <summary>The world every submission sees.</summary>
    public MudWorld World { get; }

    /// <summary>The operator's character, or null. A live reference, not a copy.</summary>
    public Character? Self { get; set; }

    /// <summary>
    /// Where <c>Announce</c> delivers. Left null, an announcement joins the session's own output.
    /// </summary>
    public Action<string>? Announce { get; set; }

    /// <summary>True once any variable has been defined.</summary>
    public bool HasState => _variables.Count > 0;

    /// <summary>How many submissions the session has accepted.</summary>
    public int Submissions => _submissions;

    /// <summary>The ambient names every submission can read.</summary>
    public static IReadOnlyList<string> Globals { get; } = ["World", "Self", "Announce"];

    /// <summary>Whether a buffered line is finished.</summary>
    /// <param name="code">Buffered submission.</param>
    public static bool IsComplete(string code) => ScriptSource.IsComplete(code);

    /// <summary>Runs one submission on the calling thread.</summary>
    /// <param name="code">A submission, or a session command beginning with <c>:</c>.</param>
    public ScriptResult Submit(string code)
    {
        ArgumentNullException.ThrowIfNull(code);

        string trimmed = code.Trim();

        if (trimmed.Length == 0)
        {
            return new ScriptResult { Success = true };
        }

        if (trimmed[0] == ':')
        {
            return RunDirective(trimmed);
        }

        if (!IsComplete(trimmed))
        {
            return new ScriptResult { Incomplete = true };
        }

        try
        {
            ScriptProgram program = ScriptParser.Parse(trimmed, MemberRegistry.Default);
            ScriptGlobals globals = new(World, Self, WriteAnnouncement);
            ScriptEvaluator evaluator = new(MemberRegistry.Default, globals, _variables);
            ScriptExecutionResult result = evaluator.Execute(program);
            _submissions++;

            return new ScriptResult
            {
                Success = true,
                Value = result.HasValue ? ScriptRenderer.RenderValue(result.Value) : null,
                Output = TakeOutput(),
            };
        }
        catch (ScriptParseException failure)
        {
            return new ScriptResult { Diagnostics = [failure.Message], Output = TakeOutput() };
        }
        catch (ScriptRuntimeException failure)
        {
            return new ScriptResult { Diagnostics = [failure.Message], Output = TakeOutput() };
        }
        catch (Exception failure)
        {
            return new ScriptResult
            {
                Diagnostics = [failure.GetType().Name + ": " + failure.Message],
                Output = TakeOutput(),
            };
        }
    }

    /// <summary>Queues one submission on the pulse loop and answers with its result.</summary>
    /// <param name="code">A submission, or a session command beginning with <c>:</c>.</param>
    /// <param name="cancellationToken">Abandons the wait, and the queued submission with it.</param>
    public async ValueTask<ScriptResult> SubmitOnPulseAsync(
        string code,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(code);

        TaskCompletionSource<ScriptResult> completion = new(TaskCreationOptions.RunContinuationsAsynchronously);

        using CancellationTokenRegistration registration = cancellationToken.Register(
            static state => ((TaskCompletionSource<ScriptResult>)state!).TrySetCanceled(),
            completion);

        World.EnqueueAction(() =>
        {
            if (!completion.Task.IsCompleted)
            {
                completion.TrySetResult(Submit(code));
            }
        });

        return await completion.Task.ConfigureAwait(false);
    }

    /// <summary>Discards the session's variables.</summary>
    public void Reset() => _variables.Clear();

    private ScriptResult RunDirective(string line)
    {
        if (string.Equals(line, ":help", StringComparison.OrdinalIgnoreCase))
        {
            return new ScriptResult { Success = true, Output = HelpLines };
        }

        if (string.Equals(line, ":globals", StringComparison.OrdinalIgnoreCase))
        {
            return new ScriptResult { Success = true, Output = GlobalsLines };
        }

        if (string.Equals(line, ":reset", StringComparison.OrdinalIgnoreCase))
        {
            Reset();
            return new ScriptResult { Success = true, Output = ["The session's variables are gone."] };
        }

        if (string.Equals(line, ":quit", StringComparison.OrdinalIgnoreCase))
        {
            return new ScriptResult { Success = true, Exits = true };
        }

        return new ScriptResult
        {
            Diagnostics = ["Unknown session command '" + line + "'. Try :help."],
        };
    }

    private void WriteAnnouncement(string message)
    {
        ArgumentNullException.ThrowIfNull(message);

        if (Announce is { } sink)
        {
            sink(message);
            return;
        }

        lock (_pending)
        {
            _pending.Add(message);
        }
    }

    private IReadOnlyList<string> TakeOutput()
    {
        lock (_pending)
        {
            if (_pending.Count == 0)
            {
                return [];
            }

            string[] lines = [.. _pending];
            _pending.Clear();
            return lines;
        }
    }

    private static IReadOnlyList<string> HelpLines { get; } =
    [
        "Session commands:",
        "  :help     this list",
        "  :reset    discard the session's variables and start again",
        "  :globals  the ambient names every submission can read",
        "  :quit     close the session",
        "Anything else is a statement or expression in the admin language.",
    ];

    private static IReadOnlyList<string> GlobalsLines { get; } =
    [
        "World     MudWorld                   the live world: areas, rooms, characters, objects",
        "Self      Character?                 the operator's character, when the session has one",
        "Announce  void Announce(string)      sends a line to the staff channel or this session",
    ];
}
