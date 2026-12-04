using System.Diagnostics;
using System.Diagnostics.Metrics;
using RotMud.Server.Loop;

namespace RotMud.Server.Diagnostics;

/// <summary>
/// The one meter and activity source the server publishes, and the guarded start and record helpers
/// the pulse loop uses.
/// </summary>
/// <remarks>
/// <para>
/// The instruments are created once with the server. A recording checks <see cref="Instrument.Enabled"/>
/// first, and an activity source is only asked for a span when it has a listener, so the steady path
/// costs a branch and no allocation when observability is off. Tags are a small fixed vocabulary of
/// outcome and transport words; a character name or command line is never a tag.
/// </para>
/// <para>
/// The observable gauges read <see cref="ServerMetrics"/> and <see cref="GC"/> only. They never walk
/// a live world collection, because a scrape runs on a request thread while the pulse thread owns
/// those collections.
/// </para>
/// </remarks>
public sealed class RotMudTelemetry : IDisposable
{
    /// <summary>Meter name the Prometheus exporter registers.</summary>
    public const string MeterName = "RotMud";

    /// <summary>Activity source name the OpenTelemetry tracing pipeline registers.</summary>
    public const string ActivitySourceName = "RotMud.Server";

    /// <summary>Pulse duration histogram, in seconds.</summary>
    public const string PulseDurationName = "rotmud.pulse.duration";

    /// <summary>Pulse counter.</summary>
    public const string PulseCountName = "rotmud.pulse.count";

    /// <summary>Command duration histogram, in seconds.</summary>
    public const string CommandDurationName = "rotmud.commands.duration";

    /// <summary>Command counter.</summary>
    public const string CommandCountName = "rotmud.commands";

    /// <summary>Command failure counter.</summary>
    public const string CommandFailureCountName = "rotmud.commands.failures";

    /// <summary>Active session gauge.</summary>
    public const string ActiveSessionsName = "rotmud.sessions.active";

    /// <summary>Characters in play gauge.</summary>
    public const string WorldCharactersName = "rotmud.world.characters";

    /// <summary>Managed heap size gauge.</summary>
    public const string HeapBytesName = "rotmud.runtime.heap_bytes";

    /// <summary>Cumulative managed allocation gauge.</summary>
    public const string AllocatedBytesName = "rotmud.runtime.allocated_bytes";

    private const string PulseSpan = "pulse";
    private const string CommandSpan = "command";
    private const string SessionSpan = "session";
    private const string SaveSpan = "save";

    private readonly Meter _meter;
    private readonly ActivitySource _source;
    private readonly Histogram<double> _pulseDuration;
    private readonly Counter<long> _pulseCount;
    private readonly Histogram<double> _commandDuration;
    private readonly Counter<long> _commandCount;
    private readonly Counter<long> _commandFailures;
    private bool _disposed;

    /// <summary>Creates the meter, activity source, and gauges.</summary>
    /// <param name="metrics">Published server counts the session and character gauges read.</param>
    /// <exception cref="ArgumentNullException"><paramref name="metrics"/> is null.</exception>
    public RotMudTelemetry(ServerMetrics metrics)
    {
        ArgumentNullException.ThrowIfNull(metrics);

        _meter = new Meter(MeterName);
        _source = new ActivitySource(ActivitySourceName);
        _pulseDuration = _meter.CreateHistogram<double>(
            PulseDurationName,
            unit: "s",
            description: "Wall-clock time one pulse took.");
        _pulseCount = _meter.CreateCounter<long>(
            PulseCountName,
            unit: "{pulse}",
            description: "Pulses run by the deterministic loop.");
        _commandDuration = _meter.CreateHistogram<double>(
            CommandDurationName,
            unit: "s",
            description: "Wall-clock time one dispatched command took.");
        _commandCount = _meter.CreateCounter<long>(
            CommandCountName,
            unit: "{command}",
            description: "Commands dispatched by the router.");
        _commandFailures = _meter.CreateCounter<long>(
            CommandFailureCountName,
            unit: "{command}",
            description: "Commands whose dispatch threw.");
        _meter.CreateObservableGauge(
            ActiveSessionsName,
            () => (long)metrics.Connections,
            unit: "{session}",
            description: "Sessions registered with the pulse loop.");
        _meter.CreateObservableGauge(
            WorldCharactersName,
            () => (long)metrics.Characters,
            unit: "{character}",
            description: "Characters in the world, players and mobiles together.");
        _meter.CreateObservableGauge(
            HeapBytesName,
            () => GC.GetTotalMemory(forceFullCollection: false),
            unit: "By",
            description: "Managed heap bytes currently reachable.");
        _meter.CreateObservableGauge(
            AllocatedBytesName,
            () => GC.GetTotalAllocatedBytes(precise: false),
            unit: "By",
            description: "Managed bytes allocated by the process so far.");
    }

    /// <summary>Starts the <c>pulse</c> span, or null when nothing is listening.</summary>
    public Activity? StartPulse() =>
        _source.HasListeners() ? _source.StartActivity(PulseSpan, ActivityKind.Internal) : null;

    /// <summary>Records one pulse and closes its span.</summary>
    /// <param name="started">Timestamp from <see cref="Stopwatch.GetTimestamp"/>.</param>
    /// <param name="activity">Span returned by <see cref="StartPulse"/>, or null.</param>
    public void RecordPulse(long started, Activity? activity)
    {
        if (_pulseCount.Enabled)
        {
            _pulseCount.Add(1);
        }

        if (_pulseDuration.Enabled)
        {
            _pulseDuration.Record(Stopwatch.GetElapsedTime(started).TotalSeconds);
        }

        activity?.Dispose();
    }

    /// <summary>Starts the <c>command</c> span, or null when nothing is listening.</summary>
    public Activity? StartCommand()
    {
        if (!_source.HasListeners())
        {
            return null;
        }

        TagList tags = default;
        tags.Add("command.transport", "websocket");

        return _source.StartActivity(CommandSpan, ActivityKind.Internal, default(ActivityContext), tags);
    }

    /// <summary>Records one command and closes its span.</summary>
    /// <param name="started">Timestamp from <see cref="Stopwatch.GetTimestamp"/>.</param>
    /// <param name="failed">Whether dispatch threw.</param>
    /// <param name="activity">Span returned by <see cref="StartCommand"/>, or null.</param>
    public void RecordCommand(long started, bool failed, Activity? activity)
    {
        TagList tags = default;
        tags.Add("outcome", failed ? "failed" : "ok");

        if (_commandCount.Enabled)
        {
            _commandCount.Add(1, tags);
        }

        if (_commandDuration.Enabled)
        {
            _commandDuration.Record(Stopwatch.GetElapsedTime(started).TotalSeconds, tags);
        }

        if (failed && _commandFailures.Enabled)
        {
            _commandFailures.Add(1);
        }

        activity?.SetTag("command.outcome", failed ? "failed" : "ok");
        activity?.Dispose();
    }

    /// <summary>Starts the <c>session</c> span, or null when nothing is listening.</summary>
    public Activity? StartSession()
    {
        if (!_source.HasListeners())
        {
            return null;
        }

        TagList tags = default;
        tags.Add("session.transport", "websocket");

        return _source.StartActivity(SessionSpan, ActivityKind.Server, default(ActivityContext), tags);
    }

    /// <summary>Records the final close code and closes the session span.</summary>
    /// <param name="activity">Span returned by <see cref="StartSession"/>, or null.</param>
    /// <param name="closeCode">Close code the connection used.</param>
    public void RecordSession(Activity? activity, int closeCode)
    {
        activity?.SetTag("session.close_code", closeCode);
        activity?.Dispose();
    }

    /// <summary>Starts the <c>save</c> span, or null when nothing is listening.</summary>
    public Activity? StartSave()
    {
        if (!_source.HasListeners())
        {
            return null;
        }

        TagList tags = default;
        tags.Add("save.kind", "character");

        return _source.StartActivity(SaveSpan, ActivityKind.Internal, default(ActivityContext), tags);
    }

    /// <summary>Records the save outcome and closes its span.</summary>
    /// <param name="activity">Span returned by <see cref="StartSave"/>, or null.</param>
    /// <param name="failed">Whether the snapshot threw.</param>
    public void RecordSave(Activity? activity, bool failed)
    {
        activity?.SetTag("save.outcome", failed ? "failed" : "ok");
        activity?.Dispose();
    }

    /// <summary>Disposes the meter and activity source.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _source.Dispose();
        _meter.Dispose();
    }
}
