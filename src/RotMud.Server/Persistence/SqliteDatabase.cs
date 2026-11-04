using Microsoft.Data.Sqlite;

namespace RotMud.Server.Persistence;

/// <summary>
/// Owns the SQLite file: the connection string, the per-connection pragmas, and
/// the schema.
/// </summary>
/// <remarks>
/// <para>
/// The layout follows <c>docs/persistence/schema.md</c>: a small relational shell
/// for identity and cross-player queries, plus one JSON document per character.
/// The pragmas are the WAL set from that document, applied on every open so a
/// connection can never inherit a different durability posture.
/// </para>
/// <para>
/// Nothing here is called from the pulse thread. <see cref="Initialize"/> runs
/// once during boot, and every query is issued from a background task by
/// <see cref="CharacterRepository"/>.
/// </para>
/// </remarks>
public sealed class SqliteDatabase
{
    /// <summary>Schema version recorded in <c>PRAGMA user_version</c>.</summary>
    public const int SchemaVersion = 4;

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
    /// Creates the directory, switches the file to WAL, and creates the schema.
    /// Runs once at boot, before the pulse loop starts.
    /// </summary>
    public void Initialize()
    {
        string? directory = Path.GetDirectoryName(DatabasePath);

        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        using SqliteConnection connection = Open();

        using (SqliteCommand journal = connection.CreateCommand())
        {
            // journal_mode is a property of the file, not the connection, so it is
            // set once here rather than on every open.
            journal.CommandText = "PRAGMA journal_mode = WAL;";
            journal.ExecuteScalar();
        }

        using SqliteCommand schema = connection.CreateCommand();
        schema.CommandText = SchemaScript.Replace("{{version}}", SchemaVersion.ToString(), StringComparison.Ordinal);
        schema.ExecuteNonQuery();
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

    private const string SchemaScript =
        """
        CREATE TABLE IF NOT EXISTS characters (
            id              INTEGER PRIMARY KEY,
            name_normalized TEXT    NOT NULL,
            account_id      INTEGER,
            level           INTEGER NOT NULL DEFAULT 0,
            clan_id         INTEGER,
            password_hash   TEXT    NOT NULL,
            updated_at      TEXT    NOT NULL,
            data            TEXT    NOT NULL,
            CHECK (length(name_normalized) BETWEEN 1 AND 32),
            CHECK (level BETWEEN 0 AND 110)
        );

        CREATE UNIQUE INDEX IF NOT EXISTS ux_characters_name   ON characters (name_normalized);
        CREATE INDEX        IF NOT EXISTS ix_characters_level  ON characters (level);
        CREATE INDEX        IF NOT EXISTS ix_characters_clan   ON characters (clan_id);

        CREATE TABLE IF NOT EXISTS bans (
            id     INTEGER PRIMARY KEY,
            name   TEXT    NOT NULL,
            level  INTEGER NOT NULL DEFAULT 0,
            flags  INTEGER NOT NULL DEFAULT 0,
            CHECK (length(name) BETWEEN 1 AND 64)
        );

        CREATE UNIQUE INDEX IF NOT EXISTS ux_bans_name ON bans (name COLLATE NOCASE);

        -- One row per area a builder saved, holding the text AreaWriter produced. The corpus is
        -- read-only, so an edited area lives here and is laid over the loaded copy at boot. The
        -- key is the file name, which is the corpus identity of an area; the OLC number is
        -- derived from load order and is kept for the builder's benefit only.
        CREATE TABLE IF NOT EXISTS area_documents (
            file_name  TEXT    PRIMARY KEY,
            area_vnum  INTEGER NOT NULL,
            text       TEXT    NOT NULL,
            updated_at TEXT    NOT NULL,
            CHECK (length(file_name) BETWEEN 1 AND 128)
        );

        -- Small named texts that are neither an area nor a character, such as the area.lst
        -- ordering a builder saved with asave list.
        CREATE TABLE IF NOT EXISTS world_documents (
            name       TEXT PRIMARY KEY,
            text       TEXT NOT NULL,
            updated_at TEXT NOT NULL
        );

        -- One row per posted note, in board order. The boards used to be a file each; the text
        -- is the same record save_notes wrote, so a legacy file imports unchanged.
        CREATE TABLE IF NOT EXISTS notes (
            kind      INTEGER NOT NULL,
            seq       INTEGER NOT NULL,
            sender    TEXT    NOT NULL,
            date      TEXT    NOT NULL,
            stamp     INTEGER NOT NULL,
            recipient TEXT    NOT NULL,
            subject   TEXT    NOT NULL,
            body      TEXT    NOT NULL,
            PRIMARY KEY (kind, seq),
            CHECK (kind BETWEEN 0 AND 5),
            CHECK (seq >= 0)
        );

        -- The bug, typo, dump, and shutdown lines, one row each.
        CREATE TABLE IF NOT EXISTS reports (
            id      INTEGER PRIMARY KEY AUTOINCREMENT,
            channel TEXT    NOT NULL,
            stamp   TEXT    NOT NULL,
            author  TEXT    NOT NULL,
            text    TEXT    NOT NULL
        );

        CREATE INDEX IF NOT EXISTS ix_reports_channel ON reports (channel, id);

        -- The immortal roster, newest first, exactly the order wizlist prints.
        CREATE TABLE IF NOT EXISTS wizlist (
            ordinal INTEGER PRIMARY KEY,
            name    TEXT    NOT NULL COLLATE NOCASE,
            level   INTEGER NOT NULL,
            CHECK (level BETWEEN 0 AND 110)
        );

        CREATE UNIQUE INDEX IF NOT EXISTS ux_wizlist_name ON wizlist (name);

        PRAGMA user_version = {{version}};
        """;
}
