namespace RotMud.Tests.Integration;

/// <summary>
/// The DDL that used to live in <c>SqliteDatabase.SchemaScript</c>, kept verbatim so adoption and the
/// baseline can be checked against the thing they replaced.
/// </summary>
/// <remarks>
/// The indentation is part of the fixture rather than an accident of formatting. A raw string
/// literal gave every statement eight leading spaces, and SQLite stores statement text exactly as
/// it was written, so a file built by the retired constant has a <c>sqlite_master</c> that differs
/// from the script's byte for byte even though the shapes are identical. That is precisely why
/// adoption compares structure, and this reproduces the quirk instead of hiding it.
/// </remarks>
internal static class RetiredSchemaScript
{
    /// <summary>The batch <c>Initialize</c> ran, including the version 4 stamp.</summary>
    public const string Sql =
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

                PRAGMA user_version = 4;
        """;
}
