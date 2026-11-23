namespace RotMud.Tests.E2E;

/// <summary>The collections that own a resource shared by more than one class.</summary>
public static class TestCollections
{
    /// <summary>The in-memory Kestrel host and the pipeline it serves.</summary>
    public const string Kestrel = "Kestrel";

    /// <summary>The loopback REPL listener and its port.</summary>
    public const string ReplPort = "ReplPort";

    /// <summary>A real browser driving the served client on a real loopback socket.</summary>
    public const string Browser = "Browser";
}

/// <summary>
/// Serializes the probes that start a Kestrel host through <c>WebApplicationFactory</c>.
/// </summary>
/// <remarks>
/// The host is in memory, but the factory writes a database file, sets the environment, and
/// registers the same configuration sources. Running two host journeys at once makes a failure
/// point at whichever case happened to start second, which is not a property of the code.
/// </remarks>
[CollectionDefinition(TestCollections.Kestrel, DisableParallelization = true)]
public sealed class KestrelCollection
{
}

/// <summary>
/// Serializes the REPL listener, which binds a real loopback socket.
/// </summary>
/// <remarks>
/// A case that binds a port and a case that connects to one must not overlap. The listener is
/// given an ephemeral port where it can be, and the collection is the guarantee for the cases
/// that cannot be.
/// </remarks>
[CollectionDefinition(TestCollections.ReplPort, DisableParallelization = true)]
public sealed class ReplPortCollection
{
}

/// <summary>
/// Serializes the browser journeys, which share one Chromium and one listening host.
/// </summary>
/// <remarks>
/// A headless browser and a Kestrel socket in the same process compete for the same cores, so two
/// journeys at once would make a latency-shaped failure point at whichever case drew the short
/// straw. The class fixture also owns the only browser instance, and a serialized collection is
/// what keeps its lifetime bounded to one class at a time.
/// </remarks>
[CollectionDefinition(TestCollections.Browser, DisableParallelization = true)]
public sealed class BrowserCollection
{
}
