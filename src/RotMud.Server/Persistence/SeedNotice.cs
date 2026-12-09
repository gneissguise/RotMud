using Microsoft.Data.Sqlite;
using RotMud.Core.Domain;
using RotMud.Server.Persistence.Migrations;

namespace RotMud.Server.Persistence;

/// <summary>
/// Finds the seeded staff accounts nobody has touched since their snapshot ran.
/// </summary>
/// <remarks>
/// <para>
/// A snapshot of content ships in the migration set, and the character snapshot is part of it, which
/// means a fresh deployment starts with three named rows, one of them an implementor at level 110.
/// Those rows carry an empty password hash and cannot authenticate, so there is nothing to warn
/// about. The warning is for a database seeded by an earlier file, whose staff row still carries a
/// hash and therefore still accepts the password that file published. It needs no plaintext and no
/// extra state, only two facts the database already keeps.
/// </para>
/// <para>
/// The first is the ledger. A version whose name begins with <c>seed_</c> is a content snapshot, and
/// its <c>applied_at</c> is when those rows landed. The second is each row's own
/// <c>updated_at</c>, which the export preserves, so a seeded row is older than the snapshot that
/// wrote it and any row newer than that has been saved or created since. A staff row that is not
/// newer has never been touched, which means it still carries the hash the snapshot wrote and still
/// accepts its password.
/// </para>
/// <para>
/// The comparison is deliberately inclusive of equal stamps. A save inside the same second the
/// ledger recorded cannot be told from no save at all, and of the two mistakes, one extra warning
/// about a row somebody has just changed costs a line, while staying quiet about a row nobody has
/// changed is the failure this exists to prevent.
/// </para>
/// </remarks>
public static class SeedNotice
{
    /// <summary>Prefix that marks a version as a content snapshot rather than a schema change.</summary>
    public const string SeededNamePrefix = "seed_";

    /// <summary>Names the staff accounts a snapshot seeded that have not been saved since.</summary>
    /// <param name="database">Database to read.</param>
    /// <returns>Matching names, in name order, or empty when there is nothing to say.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="database"/> is null.</exception>
    public static IReadOnlyList<string> UntouchedStaff(IDatabase database)
    {
        ArgumentNullException.ThrowIfNull(database);

        using SqliteConnection connection = database.Open();

        if (!MigrationLedger.Exists(connection))
        {
            return [];
        }

        string? seededAt = NewestSnapshotStamp(connection);

        if (seededAt is null)
        {
            return [];
        }

        using SqliteCommand command = connection.CreateCommand();

        // An empty hash is not a credential: the hasher refuses one, so a row carrying it cannot be
        // logged into and does not deserve a warning that says to rotate it.
        command.CommandText =
            """
            SELECT name_normalized
            FROM characters
            WHERE level >= @immortal
              AND password_hash <> ''
              AND updated_at <= @seeded
            ORDER BY name_normalized;
            """;

        command.Parameters.AddWithValue("@immortal", Levels.Immortal);
        command.Parameters.AddWithValue("@seeded", seededAt);

        List<string> names = [];

        using SqliteDataReader reader = command.ExecuteReader();

        while (reader.Read())
        {
            names.Add(reader.GetString(0));
        }

        return names;
    }

    /// <summary>Reads when the newest content snapshot ran.</summary>
    /// <param name="connection">Open connection with a ledger.</param>
    /// <returns>An ISO 8601 stamp, or null when no snapshot has run.</returns>
    private static string? NewestSnapshotStamp(SqliteConnection connection)
    {
        // The underscore in the prefix is escaped, its own included: LIKE reads it as a
        // single-character wildcard, so "seed_%" would match "seed" followed by any character.
        string pattern = SeededNamePrefix.Replace("_", "\\_", StringComparison.Ordinal) + "%";

        using SqliteCommand command = connection.CreateCommand();
        command.CommandText =
            """
            SELECT MAX(applied_at)
            FROM schema_migrations
            WHERE name LIKE @prefix ESCAPE '\';
            """;

        command.Parameters.AddWithValue("@prefix", pattern);

        return command.ExecuteScalar() as string;
    }
}
