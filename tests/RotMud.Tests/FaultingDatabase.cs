using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;
using RotMud.Server.Persistence;
using RotMud.Server.Persistence.Migrations;

namespace RotMud.Tests;

/// <summary>
/// An <see cref="IDatabase"/> that delegates to a real handle and can fail one call on demand.
/// </summary>
/// <remarks>
/// The point is to reach the store failure paths without damaging a real file: a busy open, a
/// database that cannot be opened, or a migration that refuses to run. A corrupt row is seeded
/// through the real handle instead, because that is a data fault rather than a handle fault.
/// </remarks>
internal sealed class FaultingDatabase : IDatabase
{
    private readonly IDatabase _inner;

    public FaultingDatabase(IDatabase inner)
    {
        ArgumentNullException.ThrowIfNull(inner);

        _inner = inner;
    }

    /// <summary>Exception thrown by <see cref="Open"/>, or null to delegate.</summary>
    public Exception? OpenFault { get; set; }

    /// <summary>Exception thrown by either <see cref="Initialize(ILogger?)"/> overload.</summary>
    public Exception? InitializeFault { get; set; }

    /// <inheritdoc/>
    public string DatabasePath => _inner.DatabasePath;

    /// <inheritdoc/>
    public SqliteConnection Open() => OpenFault is null ? _inner.Open() : throw OpenFault;

    /// <inheritdoc/>
    public MigrationReport Initialize(ILogger? logger = null) =>
        InitializeFault is null ? _inner.Initialize(logger) : throw InitializeFault;

    /// <inheritdoc/>
    public MigrationReport Initialize(MigrationCatalog migrations, ILogger? logger = null) =>
        InitializeFault is null ? _inner.Initialize(migrations, logger) : throw InitializeFault;
}
