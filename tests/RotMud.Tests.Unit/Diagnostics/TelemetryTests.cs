using System.Diagnostics;
using System.Diagnostics.Metrics;
using RotMud.Core.Domain;
using RotMud.Server.Diagnostics;
using RotMud.Server.Loop;
using RotMud.Server.Net;
using RotMud.Server.Net.Routing;
using RotMud.Server.Persistence;

namespace RotMud.Tests.Unit.Diagnostics;

/// <summary>
/// The additive observability layer: the instruments, the four spans, and the refusal to put a
/// character name on a tag.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class TelemetryTests
{
    [Fact]
    public void MeterPublishesEveryInstrumentAndRecordsOnePulseAndCommand()
    {
        Dictionary<string, double> measurements = new(StringComparer.Ordinal);
        List<string> published = [];

        using MeterListener listener = new();
        listener.InstrumentPublished = (instrument, meterListener) =>
        {
            if (instrument.Meter.Name != RotMudTelemetry.MeterName)
            {
                return;
            }

            published.Add(instrument.Name);
            meterListener.EnableMeasurementEvents(instrument);
        };
        listener.SetMeasurementEventCallback<long>((instrument, measurement, _, _) =>
            measurements[instrument.Name] = measurement);
        listener.SetMeasurementEventCallback<double>((instrument, measurement, _, _) =>
            measurements[instrument.Name] = measurement);
        listener.Start();

        MudWorld world = new();
        ServerMetrics metrics = new();
        using RotMudTelemetry telemetry = new(metrics);

        SessionRegistry sessions = new();
        ConnectionChannel channel = new();
        using DescriptorData session = new(1, channel, new OutboundBuffer(), "test");
        sessions.Add(session);
        metrics.Publish(world, sessions);

        GameLoop loop = new(world, telemetry: telemetry);
        loop.Step();

        DescriptorRouter router = DescriptorRouter.ForStages(
            sessions,
            world,
            new NullSink(),
            areas: null,
            stages: [new ThrowingStage()],
            telemetry: telemetry);
        Assert.Throws<InvalidOperationException>(() => router.Dispatch(channel, "look"));

        listener.RecordObservableInstruments();

        string[] expected =
        [
            RotMudTelemetry.PulseDurationName,
            RotMudTelemetry.PulseCountName,
            RotMudTelemetry.CommandDurationName,
            RotMudTelemetry.CommandCountName,
            RotMudTelemetry.CommandFailureCountName,
            RotMudTelemetry.ActiveSessionsName,
            RotMudTelemetry.WorldCharactersName,
            RotMudTelemetry.HeapBytesName,
            RotMudTelemetry.AllocatedBytesName,
        ];

        Assert.All(expected, name => Assert.Contains(name, published, StringComparer.Ordinal));
        Assert.All(expected, name => Assert.True(measurements.ContainsKey(name), $"no measurement for {name}."));

        Assert.Equal(1, measurements[RotMudTelemetry.PulseCountName]);
        Assert.Equal(1, measurements[RotMudTelemetry.CommandCountName]);
        Assert.Equal(1, measurements[RotMudTelemetry.CommandFailureCountName]);
        Assert.True(measurements[RotMudTelemetry.PulseDurationName] >= 0);
        Assert.True(measurements[RotMudTelemetry.CommandDurationName] >= 0);
    }

    private sealed class ThrowingStage : ICommandRouterStage
    {
        public RouterStep Step(in CommandRoute route) =>
            throw new InvalidOperationException("the telemetry probe fails on purpose");
    }

    [Fact]
    public async Task ActivitySourcePublishesTheFourSpansWithoutACharacterName()
    {
        List<string> spans = [];
        List<string> tags = [];
        using ActivityListener listener = new()
        {
            ShouldListenTo = source => source.Name == RotMudTelemetry.ActivitySourceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = activity =>
            {
                spans.Add(activity.OperationName);
                tags.AddRange(activity.TagObjects
                    .Select(tag => tag.Key + "=" + tag.Value));
            },
        };
        ActivitySource.AddActivityListener(listener);

        MudWorld world = new();
        ServerMetrics metrics = new();
        using RotMudTelemetry telemetry = new(metrics);

        GameLoop loop = new(world, telemetry: telemetry);
        loop.Step();

        SessionRegistry sessions = new();
        ConnectionChannel channel = new();
        using DescriptorData session = new(1, channel, new OutboundBuffer(), "test");
        sessions.Add(session);
        DescriptorRouter router = DescriptorRouter.ForStages(
            sessions,
            world,
            new NullSink(),
            areas: null,
            stages: [],
            telemetry: telemetry);
        router.Dispatch(channel, "look");

        Character player = new(1, "Tester") { Level = 10 };
        CharacterSaver saver = new(TimeProvider.System, telemetry);
        saver.Save(player);

        using SessionLoopHarness harness = new(telemetry: telemetry);
        harness.Socket.ReceiveClose();
        await harness.RunAsync();

        Assert.Contains("pulse", spans);
        Assert.Contains("command", spans);
        Assert.Contains("save", spans);
        Assert.Contains("session", spans);
        Assert.DoesNotContain(tags, tag => tag.Contains("Tester", StringComparison.Ordinal));
        Assert.Contains(tags, tag => tag == "save.kind=character");
        Assert.Contains(tags, tag => tag == "command.outcome=ok");
        Assert.Contains(tags, tag => tag == "session.transport=websocket");
        Assert.Contains(tags, tag => tag.StartsWith("session.close_code=", StringComparison.Ordinal));
    }
}
