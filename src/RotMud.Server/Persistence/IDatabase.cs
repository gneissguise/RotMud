using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;
using RotMud.Server.Persistence.Migrations;

namespace RotMud.Server.Persistence;

/// <summary>
/// The database handle the stores depend on.
/// </summary>
/// <remarks>
/// Production has one implementation, <see cref="SqliteDatabase"/>, which owns the file and the
/// pragmas. The seam exists so an integration test can wrap the real file and fault one call, or
/// substitute an in-memory handle, without any store knowing which it received.
/// </remarks>
public interface IDatabase
{
    /// <summary>Absolute path of the database file.</summary>
    string DatabasePath { get; }

    /// <summary>Opens one configured connection.</summary>
    /// <returns>An open connection. The caller owns it.</returns>
    SqliteConnection Open();

    /// <summary>Brings the database up to the migrations that ship with this build.</summary>
    /// <param name="logger">Receives a line per applied version. Optional.</param>
    /// <returns>What the ledger did.</returns>
    MigrationReport Initialize(ILogger? logger = null);

    /// <summary>Brings the database up to one set of migrations.</summary>
    /// <param name="migrations">Versions to bring the file up to.</param>
    /// <param name="logger">Receives a line per applied version. Optional.</param>
    /// <returns>What the ledger did.</returns>
    MigrationReport Initialize(MigrationCatalog migrations, ILogger? logger = null);
}
