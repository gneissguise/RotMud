using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using RotMud.Server.Configuration;

namespace RotMud.Tests.Unit.Tooling;

/// <summary>
/// The load-test stack is configuration rather than code, which is exactly why it needs cases: a
/// published port, a datasource uid, or a unit is a line nobody compiles.
/// </summary>
/// <remarks>
/// <para>
/// Each case stands for a fault that was found by hand while the stack was being built. The first
/// version of <c>compose.yaml</c> published both ports as <c>"9090:9090"</c>, which binds every
/// interface and puts a remote-write receiver and a dashboard on the network; the first version of
/// the dashboard labelled millisecond ceilings with the <c>ms</c> unit, and since k6's Prometheus
/// output converts durations to seconds, the panel read <c>0.267 ms</c> for a 267 ms round trip.
/// Both were configuration inside a file no suite reads, and both are cheap to refuse here.
/// </para>
/// <para>
/// The last case covers a shell wrapper rather than a file: <c>tools/k6.sh</c> read the world gate
/// once, so a server that had opened its port and not yet run its first pulse was reported as an
/// empty world.
/// </para>
/// </remarks>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class K6StackTests
{
    private static readonly string Root = ContentPaths.LocateRepositoryRoot(AppContext.BaseDirectory);

    private static readonly string Compose = Path.Combine(Root, "tools", "k6-stack", "compose.yaml");

    private static readonly string Datasource = Path.Combine(
        Root, "tools", "k6-stack", "grafana", "provisioning", "datasources", "prometheus.yaml");

    private static readonly string Dashboard = Path.Combine(
        Root, "tools", "k6-stack", "grafana", "provisioning", "dashboards", "k6.json");

    /// <summary>
    /// Every published port names its host address, and that address is loopback.
    /// </summary>
    /// <remarks>
    /// A compose port entry of <c>"9090:9090"</c> omits the address and binds <c>0.0.0.0</c>. The
    /// stack is a load-test tool on a developer's machine and its receiver accepts writes from
    /// anything that can reach it, so the address is not optional here.
    /// </remarks>
    [Fact]
    public void EveryPublishedPortIsBoundToLoopback()
    {
        string[] published = PublishedPorts().ToArray();

        // Two services, one published port each. Written out so a third service or a second port is
        // a deliberate edit here rather than something no case would notice.
        Assert.Equal(2, published.Length);

        foreach (string port in published)
        {
            Assert.StartsWith("127.0.0.1:", port, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// The dashboard asks the datasource the provisioning file declares.
    /// </summary>
    /// <remarks>
    /// The two files are provisioned independently, so a uid typo leaves a dashboard that loads and
    /// draws nothing, which looks like an empty Prometheus rather than a broken reference.
    /// </remarks>
    [Fact]
    public void EveryPanelReadsTheProvisionedDatasource()
    {
        Match uid = Regex.Match(File.ReadAllText(Datasource), @"^\s+uid:\s+(?<uid>\S+)$", RegexOptions.Multiline);
        Assert.True(uid.Success, "The datasource provisioning file declares no uid.");

        string expected = uid.Groups["uid"].Value;
        string[] referenced = Panels()
            .SelectMany(PanelDatasources)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        Assert.Equal([expected], referenced);
    }

    /// <summary>
    /// A duration panel uses the unit the receiver stores.
    /// </summary>
    /// <remarks>
    /// k6 writes a millisecond trend to Prometheus as seconds, so <c>267</c> arrives as
    /// <c>0.267</c> and a panel labelled <c>ms</c> reports <c>0.267 ms</c> for a quarter-second
    /// round trip. The seconds unit scales the axis itself, so the panel reads <c>267 ms</c>.
    /// </remarks>
    [Fact]
    public void EveryDurationPanelUsesTheUnitTheReceiverStores()
    {
        string[] durationMetrics =
        [
            "command_roundtrip",
            "login_duration",
            "iteration_duration",
            "ws_connecting",
            "ws_session_duration",
        ];

        int panels = 0;

        foreach (JsonElement panel in Panels())
        {
            bool duration = Targets(panel).Any(target => durationMetrics.Any(metric =>
                target.GetProperty("expr").GetString()!.Contains("k6_" + metric, StringComparison.Ordinal)));

            if (!duration)
            {
                continue;
            }

            panels++;

            string unit = panel.GetProperty("fieldConfig").GetProperty("defaults").GetProperty("unit").GetString()!;

            Assert.Equal("s", unit);
        }

        Assert.NotEqual(0, panels);
    }

    /// <summary>
    /// Every panel has its own id, which is what Grafana keys a panel by.
    /// </summary>
    /// <remarks>
    /// Two panels sharing an id is accepted by the provisioning loader and then draws one of them,
    /// so a copied panel silently disappears from the page.
    /// </remarks>
    [Fact]
    public void EveryPanelHasItsOwnId()
    {
        int[] ids = Panels().Select(panel => panel.GetProperty("id").GetInt32()).ToArray();

        Assert.NotEmpty(ids);
        Assert.Equal(ids.Length, ids.Distinct().Count());
    }

    /// <summary>
    /// The wrapper asks the world gate more than once, and stops asking.
    /// </summary>
    /// <remarks>
    /// The health payload describes a booted world with no bodies in it until the first pulse
    /// instances the mobiles, so a single read turned that moment into a failed smoke run. The
    /// bounded retry is what makes the report a statement about the server rather than about
    /// timing, and the bound is what keeps an unplayable world a failure instead of a hang.
    /// </remarks>
    [Fact]
    public void TheWorldGateIsPolledRatherThanReadOnce()
    {
        string script = File.ReadAllText(Path.Combine(Root, "tools", "k6.sh"));

        int gate = script.IndexOf("k6_gates.py\" world", StringComparison.Ordinal);
        Assert.True(gate > 0, "tools/k6.sh no longer asks the world gate.");

        int poll = script.LastIndexOf("for _ in $(seq 1 ", gate, StringComparison.Ordinal);
        Assert.True(poll > 0, "The world gate is asked once rather than polled.");

        Assert.Contains("sleep", script[poll..gate], StringComparison.Ordinal);
        Assert.Contains("break", script[gate..(gate + 400)], StringComparison.Ordinal);

        Match bound = Regex.Match(script[poll..gate], @"seq 1 (?<count>\d+)");
        Assert.True(int.Parse(bound.Groups["count"].Value, CultureInfo.InvariantCulture) >= 2, "The poll would give up on the first answer.");
    }

    private static List<JsonElement> Panels() =>
        JsonElement.Parse(File.ReadAllText(Dashboard)).GetProperty("panels")
            .EnumerateArray()
            .Where(panel => panel.GetProperty("type").GetString() != "row")
            .ToList();

    /// <summary>The published port mappings under every <c>ports:</c> key in the compose file.</summary>
    /// <remarks>
    /// The values are interpolated, so an entry reads <c>"127.0.0.1:${PORT:-9090}:9090"</c> rather
    /// than a bare pair of numbers. What this reads is the leading address and nothing else, which
    /// is the only part of the line the case is about.
    /// </remarks>
    private static IEnumerable<string> PublishedPorts()
    {
        bool inPorts = false;

        foreach (string line in File.ReadLines(Compose))
        {
            string trimmed = line.Trim();

            if (trimmed == "ports:")
            {
                inPorts = true;
                continue;
            }

            if (!inPorts)
            {
                continue;
            }

            if (trimmed.StartsWith('#'))
            {
                continue;
            }

            if (!trimmed.StartsWith('-'))
            {
                inPorts = false;
                continue;
            }

            yield return trimmed[1..].Trim().Trim('"');
        }
    }

    /// <summary>The panel's own datasource and every target's, since Grafana reads both.</summary>
    private static IEnumerable<string> PanelDatasources(JsonElement panel)
    {
        if (panel.TryGetProperty("datasource", out JsonElement own))
        {
            yield return own.GetProperty("uid").GetString() ?? string.Empty;
        }

        foreach (JsonElement target in Targets(panel))
        {
            yield return target.GetProperty("datasource").GetProperty("uid").GetString() ?? string.Empty;
        }
    }

    private static List<JsonElement> Targets(JsonElement panel) =>
        [.. panel.GetProperty("targets").EnumerateArray()];
}
