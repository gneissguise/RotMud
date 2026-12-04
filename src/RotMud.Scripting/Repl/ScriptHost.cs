using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Scripting;
using Microsoft.CodeAnalysis.Scripting;
using RotMud.Core.Domain;
using RotMud.IO.Lexing;
using RotMud.Scripting.Client;

namespace RotMud.Scripting.Repl;

/// <summary>
/// One live C# session over the running world: the state machine behind both the loopback listener
/// (7.2) and the immortal <c>eval</c> command (7.3).
/// </summary>
/// <remarks>
/// <para>
/// ROT 1.4 has no equivalent: <c>rot14-src/</c> contains no evaluator, so this file ports nothing.
/// The design contract is <c>docs/scripting/repl-guide.md</c>.
/// </para>
/// <para>
/// A session is a Roslyn <see cref="ScriptState{T}"/> plus the globals it binds. Every submission is
/// chained onto the state the previous one left behind, so a definition made on one line is still
/// there on the next; <see cref="Reset"/> throws the chain away. A submission that fails to compile
/// leaves the state untouched, so a typo cannot cost an operator the session; a submission that
/// compiles and then throws keeps the variables it defined before the fault, which is what an
/// interactive prompt does.
/// </para>
/// <para>
/// Compilation and execution cannot be separated. Roslyn's public scripting API carries state
/// forward only through <see cref="ScriptState{T}.ContinueWithAsync"/>, which compiles and runs in
/// one step, and running a <see cref="Script{T}"/> built with <c>ContinueWith</c> re-executes every
/// earlier submission in its chain. The caller therefore chooses the thread: <see cref="Submit"/>
/// runs inline, which is what a caller inside the pulse step wants, and
/// <see cref="SubmitOnPulseAsync"/> queues the whole submission on the world's action queue, which
/// is what the loopback session wants because a submission can name a live character.
/// </para>
/// <para>
/// One submission runs at a time per session. A second caller that arrives while one is running is
/// refused rather than queued, because two lines sharing one <see cref="ScriptState{T}"/> would
/// interleave their variables.
/// </para>
/// </remarks>
public sealed class ScriptHost
{
    /// <summary>How many compiler diagnostics one refusal reports before it summarizes.</summary>
    public const int MaxReportedDiagnostics = 8;

    /// <summary>
    /// How many submissions one session may run before it refuses more.
    /// </summary>
    /// <remarks>
    /// Each accepted submission compiles into the default, non-collectible load context and cannot
    /// be reclaimed, so a long-lived session leaks one assembly per line. The cap bounds that
    /// growth per session; it is deliberately not cleared by <see cref="Reset"/>, which discards
    /// the script state but not the assemblies already emitted.
    /// </remarks>
    public const int MaximumSubmissions = 512;

    private static readonly Lazy<ScriptOptions> SharedOptions = new(CreateOptions);

    private readonly object _gate = new();
    private readonly List<string> _pending = [];
    private readonly ScriptGlobals _globals;
    private readonly int _maximumSubmissions;
    private ScriptState<object>? _state;
    private int _submissions;
    private int _running;

    /// <summary>Creates a session over a world.</summary>
    /// <param name="world">The world every submission sees as <c>World</c>.</param>
    /// <param name="self">The operator's character, when the session has one.</param>
    /// <param name="maximumSubmissions">
    /// How many submissions this session may run, defaulting to <see cref="MaximumSubmissions"/>.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="world"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="maximumSubmissions"/> is not positive.
    /// </exception>
    public ScriptHost(MudWorld world, Character? self = null, int maximumSubmissions = MaximumSubmissions)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumSubmissions);

        World = world;
        Self = self;
        _maximumSubmissions = maximumSubmissions;
        _globals = new ScriptGlobals(this);
    }

    /// <summary>The world every submission sees.</summary>
    public MudWorld World { get; }

    /// <summary>The operator's character, or null. A live reference, not a copy.</summary>
    public Character? Self { get; set; }

    /// <summary>
    /// Where <c>Announce</c> delivers. Left null, an announcement joins the session's own output
    /// instead of being dropped.
    /// </summary>
    public Action<string>? Announce { get; set; }

    /// <summary>True once any submission has been accepted and run.</summary>
    public bool HasState
    {
        get
        {
            lock (_gate)
            {
                return _state is not null;
            }
        }
    }

    /// <summary>How many submissions this session has accepted.</summary>
    public int Submissions
    {
        get
        {
            lock (_gate)
            {
                return _submissions;
            }
        }
    }

    /// <summary>The ambient names every submission can read.</summary>
    public static IReadOnlyList<string> Globals => ScriptGlobals.Names;

    /// <summary>
    /// True when a buffered line is finished, false when it is still waiting for the rest of a
    /// block, a verbatim string, or a comment.
    /// </summary>
    /// <param name="code">The buffered submission.</param>
    public static bool IsComplete(string code) => ScriptSource.IsComplete(code);

    /// <summary>Runs one line on the calling thread.</summary>
    /// <param name="code">A submission, or a session command beginning with <c>:</c>.</param>
    public ScriptResult Submit(string code)
    {
        ArgumentNullException.ThrowIfNull(code);

        if (Interlocked.Exchange(ref _running, 1) != 0)
        {
            return new ScriptResult
            {
                Diagnostics = ["A submission is already running in this session."],
            };
        }

        try
        {
            string trimmed = code.Trim();

            if (trimmed.Length == 0)
            {
                return new ScriptResult { Success = true };
            }

            if (trimmed[0] == ':')
            {
                return RunDirective(trimmed);
            }

            if (!ScriptSource.IsComplete(trimmed))
            {
                return new ScriptResult { Incomplete = true };
            }

            return RunScript(trimmed);
        }
        finally
        {
            Interlocked.Exchange(ref _running, 0);
            ClearOutput();
        }
    }

    /// <summary>
    /// Queues one line on the world's pulse loop and answers with the result it produced there.
    /// </summary>
    /// <param name="code">A submission, or a session command beginning with <c>:</c>.</param>
    /// <param name="cancellationToken">Abandons the wait, and the queued submission with it.</param>
    /// <remarks>
    /// A submission can read and write the character it was given, and every character belongs to
    /// the pulse loop, so this is the only safe way for a socket thread to reach one. Queuing in
    /// the chunk that already carries commands also means the session's output is ordered with
    /// everyone else's.
    /// </remarks>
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
            // A caller that gave up before the pulse reached the line must not run it afterwards.
            if (!completion.Task.IsCompleted)
            {
                completion.TrySetResult(Submit(code));
            }
        });

        return await completion.Task.ConfigureAwait(false);
    }

    /// <summary>Discards the session's variables, so the next submission starts a fresh state.</summary>
    public void Reset()
    {
        lock (_gate)
        {
            _state = null;
        }
    }

    /// <summary>Appends one line of <c>Dump</c> output to the running submission.</summary>
    internal void WriteDump(object? value)
    {
        IReadOnlyList<string> lines = ScriptDumper.Render(value);

        lock (_gate)
        {
            _pending.AddRange(lines);
        }
    }

    /// <summary>Delivers one <c>Announce</c> line to the sink, or to the session's output.</summary>
    internal void WriteAnnouncement(string message)
    {
        ArgumentNullException.ThrowIfNull(message);

        if (Announce is { } sink)
        {
            sink(message);
            return;
        }

        lock (_gate)
        {
            _pending.Add(message);
        }
    }

    private static IReadOnlyList<string> Format(ImmutableArray<Diagnostic> diagnostics)
    {
        List<string> lines = [];
        int extra = 0;

        foreach (Diagnostic diagnostic in diagnostics)
        {
            if (diagnostic.Severity != DiagnosticSeverity.Error)
            {
                continue;
            }

            if (lines.Count == MaxReportedDiagnostics)
            {
                extra++;
                continue;
            }

            lines.Add(diagnostic.ToString());
        }

        if (extra > 0)
        {
            lines.Add(extra.ToString(System.Globalization.CultureInfo.InvariantCulture) + " further error(s) not shown.");
        }

        if (lines.Count == 0)
        {
            lines.Add("The submission was refused without a message.");
        }

        return lines;
    }

    private ScriptResult RunScript(string code)
    {
        ScriptState<object>? previous;

        lock (_gate)
        {
            if (_submissions >= _maximumSubmissions)
            {
                return new ScriptResult
                {
                    Diagnostics =
                    [
                        $"This session has run {_maximumSubmissions} submissions, which is the limit. "
                        + "Open a new session to keep going; the compiled assemblies cannot be reclaimed.",
                    ],
                };
            }

            previous = _state;
            _pending.Clear();
        }

        ScriptState<object> state;

        try
        {
            state = previous is null
                ? CSharpScript
                    .Create<object>(code, SharedOptions.Value, typeof(ScriptGlobals))
                    .RunAsync(_globals, static _ => true)
                    .GetAwaiter()
                    .GetResult()
                : previous
                    .ContinueWithAsync(code, SharedOptions.Value, static _ => true)
                    .GetAwaiter()
                    .GetResult();
        }
        catch (CompilationErrorException failure)
        {
            return new ScriptResult { Diagnostics = Format(failure.Diagnostics) };
        }
        catch (Exception failure)
        {
            return new ScriptResult { Diagnostics = [ScriptGlobals.Describe(failure)] };
        }

        lock (_gate)
        {
            _state = state;
            _submissions++;
        }

        return new ScriptResult
        {
            Success = state.Exception is null,
            Value = state.ReturnValue is { } value ? ScriptGlobals.Render(value) : null,
            Output = TakeOutput(),
            Diagnostics = state.Exception is { } fault ? [ScriptGlobals.Describe(fault)] : [],
        };
    }

    private ScriptResult RunDirective(string line)
    {
        ReadOnlySpan<char> word = line;

        if (word.Equals(":help", StringComparison.OrdinalIgnoreCase))
        {
            return new ScriptResult { Success = true, Output = HelpLines };
        }

        if (word.Equals(":globals", StringComparison.OrdinalIgnoreCase))
        {
            return new ScriptResult { Success = true, Output = ScriptGlobals.Describe() };
        }

        if (word.Equals(":reset", StringComparison.OrdinalIgnoreCase))
        {
            Reset();
            return new ScriptResult { Success = true, Output = ["The session's variables are gone."] };
        }

        if (word.Equals(":quit", StringComparison.OrdinalIgnoreCase))
        {
            return new ScriptResult { Success = true, Exits = true };
        }

        return new ScriptResult
        {
            Diagnostics = ["Unknown session command '" + line + "'. Try :help."],
        };
    }

    private IReadOnlyList<string> TakeOutput()
    {
        lock (_gate)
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

    private void ClearOutput()
    {
        lock (_gate)
        {
            _pending.Clear();
        }
    }

    private static IReadOnlyList<string> HelpLines { get; } =
    [
        "Session commands:",
        "  :help     this list",
        "  :reset    discard the session's variables and start again",
        "  :globals  the ambient names every submission can read",
        "  :quit     close the session",
        "Anything else is C#, and it runs against the live world.",
    ];

    /// <summary>
    /// Builds the reference set and the default imports once.
    /// </summary>
    /// <remarks>
    /// The allow-list is the security measure: only <c>RotMud.Core</c>, <c>RotMud.IO</c>, this
    /// assembly, the core library, and <c>System.Linq</c> are referenced, so <c>System.IO</c> and
    /// the process types cannot be named. It is not airtight and the guide says so: the core
    /// library defines <see cref="Environment"/>, so no reference set can take
    /// <c>Environment.Exit</c> away, which is why the gate is the loopback bind and the immortal
    /// level rather than the compiler.
    /// </remarks>
    private static ScriptOptions CreateOptions()
    {
        List<MetadataReference> references =
        [
            MetadataReference.CreateFromFile(typeof(object).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(Enumerable).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(MudWorld).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(AreaSpanLexer).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(ScriptGlobals).Assembly.Location),
        ];

        string framework = Path.GetDirectoryName(typeof(object).Assembly.Location)!;
        string facade = Path.Combine(framework, "System.Runtime.dll");

        if (File.Exists(facade))
        {
            references.Add(MetadataReference.CreateFromFile(facade));
        }

        return ScriptOptions.Default
            .WithReferences(references)
            .WithImports(
                "System",
                "System.Collections.Generic",
                "System.Linq",
                "RotMud.Core.Affects",
                "RotMud.Core.Combat",
                "RotMud.Core.Dice",
                "RotMud.Core.Domain",
                "RotMud.Core.Flags",
                "RotMud.Core.Money",
                "RotMud.Core.Progression",
                "RotMud.Core.Serialization",
                "RotMud.Scripting.Repl");
    }
}
