namespace RotMud.Tests.Security;

/// <summary>The collections that own a resource shared by more than one class.</summary>
public static class TestCollections
{
    /// <summary>SQLite files, the provider connection pool, and temporary directories.</summary>
    public const string Sqlite = "Sqlite";
}

/// <summary>
/// Serializes the authentication cases that seed a password in a SQLite file.
/// </summary>
/// <remarks>
/// The provider's connection pool is process-wide and <c>ClearAllPools</c> is called when a
/// temporary database is disposed, so a case that seeds a login must not run beside a case that
/// holds a pooled connection. The hashing cases that need no file stay outside the collection.
/// </remarks>
[CollectionDefinition(TestCollections.Sqlite, DisableParallelization = true)]
public sealed class SqliteCollection
{
}
