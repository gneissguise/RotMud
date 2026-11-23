namespace RotMud.Tests.Integration;

/// <summary>The collections that own a resource shared by more than one class.</summary>
public static class TestCollections
{
    /// <summary>SQLite files, the provider connection pool, and temporary directories.</summary>
    public const string Sqlite = "Sqlite";

    /// <summary>The licence-bearing corpus, the help manual, and the generated documentation.</summary>
    public const string LicenceScan = "LicenceScan";
}

/// <summary>
/// Serializes the tests that open a SQLite file, a temporary directory, or a probe host.
/// </summary>
/// <remarks>
/// <para>
/// Each case keeps its database in a file of its own, so the rows cannot collide. The provider's
/// connection pool is process-wide, though, and <c>SqliteConnection.ClearAllPools</c> is called on
/// every disposal, so a case that clears the pool while another case holds a pooled connection
/// turns a pass into an intermittent failure.
/// </para>
/// <para>
/// The host-building cases join the same collection because a host writes the same kind of file
/// and because the environment they configure is process-wide.
/// </para>
/// </remarks>
[CollectionDefinition(TestCollections.Sqlite, DisableParallelization = true)]
public sealed class SqliteCollection
{
}

/// <summary>Serializes the scans that read the licence-bearing corpus and the manual.</summary>
[CollectionDefinition(TestCollections.LicenceScan, DisableParallelization = true)]
public sealed class LicenceScanCollection
{
}
