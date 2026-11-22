namespace RotMud.Core.Domain;

// Tolerated load problems and the host's runtime fault sink.
public sealed partial class MudWorld
{
    private readonly List<string> _diagnostics = [];

    /// <summary>Load problems that were tolerated, one line each.</summary>
    public IReadOnlyList<string> Diagnostics => _diagnostics;

    /// <summary>Records a tolerated load problem.</summary>
    /// <param name="message">One-line description.</param>
    /// <exception cref="ArgumentNullException"><paramref name="message"/> is null.</exception>
    public void AddDiagnostic(string message)
    {
        ArgumentNullException.ThrowIfNull(message);

        _diagnostics.Add(message);
    }

    /// <summary>
    /// Host sink for a tolerated runtime fault, wired to the server log by the host.
    /// </summary>
    /// <remarks>
    /// A queued action, a pulse handler, or a compiled MobProg runs code that a player or a
    /// builder can influence. The C source would take the process down with it; the port keeps
    /// the world running and reports instead, which needs somewhere to report to. The property is
    /// null in a unit test, where the outcome is asserted directly.
    /// </remarks>
    public Action<string, Exception?>? ErrorReporter { get; set; }

    /// <summary>Reports a fault that was contained rather than thrown.</summary>
    /// <param name="message">What failed.</param>
    /// <param name="error">The exception, or null when there is none.</param>
    /// <remarks>
    /// Silently swallowed when no host wired <see cref="ErrorReporter"/>, which keeps a test
    /// world free of an unbounded diagnostic list.
    /// </remarks>
    public void ReportError(string message, Exception? error = null) => ErrorReporter?.Invoke(message, error);
}
