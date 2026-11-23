namespace RotMud.Tests.E2E;

/// <summary>The collections that own a resource shared by more than one class.</summary>
public static class TestCollections
{
    /// <summary>The in-memory Kestrel host and the pipeline it serves.</summary>
    public const string Kestrel = "Kestrel";

    /// <summary>The loopback REPL listener and its port.</summary>
    public const string ReplPort = "ReplPort";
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
