using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;
using RotMud.Server.Persistence.Migrations;

namespace RotMud.Server.Persistence;

/// <summary>
/// Owns the SQLite file: the connection string, the per-connection pragmas, and the shape.
/// </summary>
/// <remarks>
/// <para>
/// The layout follows <c>docs/persistence/schema.md</c>: a small relational shell for identity and
/// cross-player queries, plus one JSON document per character. The pragmas are the WAL set from
/// that document, applied on every open so a connection can never inherit a different durability
/// posture.
/// </para>
/// <para>
/// The shape is not created here. A brand new database is an empty file, and
/// <see cref="Initialize(MigrationCatalog, ILogger?)"/> replays the ordered scripts under
/// <c>migrations/</c> to bring it to the current version, recording each one in the ledger. That
/// makes the schema a versioned artifact rather than a string constant, and it means this type
/// holds no DDL at all.
/// </para>
/// <para>
/// Nothing here is called from the pulse thread. <see cref="Initialize(MigrationCatalog, ILogger?)"/>
/// runs once during boot, and every query is issued from a background task by
/// <see cref="CharacterRepository"/>.
/// </para>
/// </remarks>
public sealed class SqliteDatabase : IDatabase
{
    private readonly string _connectionString;

    /// <summary>Creates the database handle for one file.</summary>
    /// <param name="databasePath">Path to the SQLite file. Its directory is created when missing.</param>
    /// <exception cref="ArgumentException"><paramref name="databasePath"/> is blank.</exception>
    public SqliteDatabase(string databasePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);

        DatabasePath = Path.GetFullPath(databasePath);

        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = DatabasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Shared,
            Pooling = true,
        }.ToString();
    }

    /// <summary>Absolute path of the database file.</summary>
    public string DatabasePath { get; }

    /// <summary>Opens one configured connection.</summary>
    /// <returns>An open connection. The caller owns it.</returns>
    public SqliteConnection Open()
    {
        SqliteConnection connection = new(_connectionString);
        connection.Open();
        ApplyConnectionPragmas(connection);
        return connection;
    }

    /// <summary>
    /// Creates the directory, switches the file to WAL, and applies the migrations that ship with
    /// this build.
    /// </summary>
    /// <param name="logger">Receives a line per applied version. Optional.</param>
    /// <returns>What the ledger did.</returns>
    /// <exception cref="MigrationException">The ledger and the scripts cannot agree.</exception>
    /// <remarks>
    /// This is the convenience path for a host that has nothing to configure, which is every test
    /// fixture. A host that resolves its own paths calls the overload instead.
    /// </remarks>
    public MigrationReport Initialize(ILogger? logger = null) =>
        Initialize(MigrationCatalog.Shipped, logger);

    /// <summary>
    /// Creates the directory, switches the file to WAL, and applies one set of migrations.
    /// </summary>
    /// <param name="migrations">Versions to bring the file up to.</param>
    /// <param name="logger">Receives a line per applied version. Optional.</param>
    /// <returns>What the ledger did.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="migrations"/> is null.</exception>
    /// <exception cref="MigrationException">The ledger and the scripts cannot agree.</exception>
    public MigrationReport Initialize(MigrationCatalog migrations, ILogger? logger = null)
    {
        ArgumentNullException.ThrowIfNull(migrations);

        string? directory = Path.GetDirectoryName(DatabasePath);

        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        using (SqliteConnection connection = Open())
        {
            // journal_mode is a property of the file, not the connection, so it is
            // set once here rather than on every open.
            using SqliteCommand journal = connection.CreateCommand();
            journal.CommandText = "PRAGMA journal_mode = WAL;";
            journal.ExecuteScalar();
        }

        return MigrationRunner.Apply(this, migrations, logger);
    }

    private static void ApplyConnectionPragmas(SqliteConnection connection)
    {
        using SqliteCommand pragmas = connection.CreateCommand();

        pragmas.CommandText =
            "PRAGMA synchronous = NORMAL;"
            + "PRAGMA foreign_keys = ON;"
            + "PRAGMA busy_timeout = 5000;"
            + "PRAGMA temp_store = MEMORY;";

        pragmas.ExecuteNonQuery();
    }
}
