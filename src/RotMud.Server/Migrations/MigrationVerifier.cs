using System.Globalization;
using Microsoft.Data.Sqlite;
using RotMud.Server.Persistence;
using RotMud.Server.Persistence.Migrations;

namespace RotMud.Server.Migrations;

/// <summary>What one <c>--migrate verify</c> run proved.</summary>
/// <param name="From">Version the throwaway file was reverted to.</param>
/// <param name="To">Newest version it was taken to.</param>
/// <param name="Verified">Labels of the versions exercised, in order.</param>
/// <param name="Proof">One sentence saying what came back.</param>
public sealed record VerifyResult(int From, int To, IReadOnlyList<string> Verified, string Proof);

/// <summary>
/// Replays the shipped history into a throwaway file, then proves the newest versions can be left.
/// </summary>
/// <remarks>
/// <para>
/// A <c>down.sql</c> that has never run is a claim, not a fact. The snapshot verb proves its own
/// pair, but a hand-written schema version only meets its down script the day somebody needs the way
/// back, which is the worst moment to find out it does not work. This runs the cycle first, on a
/// file nobody cares about: replay up to a floor, capture, apply the versions above it, capture,
/// revert to the floor, and compare. Shape and row counts both have to come back exactly.
/// </para>
/// <para>
/// The floor is whatever the live database has installed, so the versions it proves are the ones a
/// release is about to add. When nothing is pending, it takes the floor one version lower and
/// exercises the newest version's round trip instead, which is what an operator wants to know
/// before a downgrade.
/// </para>
/// <para>
/// It never touches the live file: the replay starts from an empty database and only reads the live
/// one to learn what is already installed. That is what makes it safe to run against production.
/// </para>
/// </remarks>
public static class MigrationVerifier
{
    /// <summary>Verifies the newest versions against a throwaway replay of the history.</summary>
    /// <param name="databasePath">Live database, read only for its ledger.</param>
    /// <param name="catalog">Scripts this build ships.</param>
    /// <returns>Versions exercised and what the round trip showed.</returns>
    /// <exception cref="MigrationException">The live ledger is inconsistent, or a version fails.</exception>
    public static VerifyResult Verify(string databasePath, MigrationCatalog catalog)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        ArgumentNullException.ThrowIfNull(catalog);

        if (catalog.Scripts.Count == 0)
        {
            throw new MigrationException("This build ships no migration scripts, so there is nothing to verify.");
        }

        int installed = Installed(databasePath, catalog);
        int newest = catalog.NewestVersion;
        int floor = installed < newest ? installed : Math.Max(0, newest - 1);

        string path = Path.Combine(
            Path.GetTempPath(),
            "rotmud-verify-" + Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture) + ".db");

        try
        {
            SqliteDatabase scratch = new(path);

            // The floor is the state a release starts from, so it has to exist before the versions
            // above it are exercised.
            MigrationRunner.Apply(scratch, catalog, toVersion: floor);
            State before = Capture(scratch);

            MigrationRunner.Apply(scratch, catalog, toVersion: newest);
            State atTop = Capture(scratch);

            MigrationRunner.Downgrade(scratch, catalog, floor, force: true);
            Compare("Reverting to version " + Describe(floor), before, Capture(scratch));

            MigrationRunner.Apply(scratch, catalog, toVersion: newest);
            Compare("Applying again above version " + Describe(floor), atTop, Capture(scratch));

            List<string> verified =
            [
                .. catalog.Scripts
                    .Where(script => script.Version > floor)
                    .Select(script => script.Label),
            ];

            return new VerifyResult(
                floor,
                newest,
                verified,
                $"{Describe(verified.Count)} version(s) applied, reverted, and applied again with the shape and "
                + "every row count unchanged");
        }
        finally
        {
            // The provider pools connections, so the file stays open until the pool is cleared.
            SqliteConnection.ClearAllPools();

            foreach (string candidate in new[] { path, path + "-wal", path + "-shm" })
            {
                try
                {
                    File.Delete(candidate);
                }
                catch (IOException)
                {
                    // A leftover temporary file is harmless.
                }
            }
        }
    }

    /// <summary>Reads what the live database has installed, refusing a ledger it cannot trust.</summary>
    /// <param name="databasePath">Live database.</param>
    /// <param name="catalog">Scripts this build ships.</param>
    /// <returns>Newest applied version, or zero for a file that does not exist yet.</returns>
    private static int Installed(string databasePath, MigrationCatalog catalog)
    {
        if (!File.Exists(databasePath))
        {
            return 0;
        }

        using SqliteConnection connection = new SqliteDatabase(databasePath).Open();

        if (!MigrationLedger.Exists(connection))
        {
            return 0;
        }

        IReadOnlyList<AppliedMigration> applied = MigrationLedger.Read(connection);

        MigrationRunner.CheckLedgerMatchesScripts(applied, catalog);
        MigrationRunner.CheckStamp(connection, applied);

        return applied.Count == 0 ? 0 : applied[^1].Version;
    }

    /// <summary>The two facts a round trip has to give back: the shape and how many rows each table holds.</summary>
    /// <param name="Shape">Every table, index, and column.</param>
    /// <param name="Rows">Row count per table, in name order.</param>
    private sealed record State(SchemaShape Shape, IReadOnlyList<(string Table, long Rows)> Rows);

    private static State Capture(SqliteDatabase database)
    {
        using SqliteConnection connection = database.Open();

        List<string> tables = [];

        using (SqliteCommand command = connection.CreateCommand())
        {
            command.CommandText =
                """
                SELECT name FROM sqlite_master
                WHERE type = 'table'
                  AND name NOT LIKE 'sqlite\_%' ESCAPE '\'
                  AND name <> 'schema_migrations'
                ORDER BY name;
                """;

            using SqliteDataReader reader = command.ExecuteReader();

            while (reader.Read())
            {
                tables.Add(reader.GetString(0));
            }
        }

        List<(string Table, long Rows)> counts = [];

        foreach (string table in tables)
        {
            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = "SELECT COUNT(*) FROM " + SqlText.Quote(table) + ";";
            counts.Add((table, Convert.ToInt64(command.ExecuteScalar(), CultureInfo.InvariantCulture)));
        }

        return new State(SchemaShape.Capture(connection), counts);
    }

    /// <summary>Fails with what differed.</summary>
    /// <param name="step">Which half of the cycle this is.</param>
    /// <param name="expected">State the cycle started from.</param>
    /// <param name="actual">State it came back to.</param>
    /// <exception cref="MigrationException">A shape or a row count differs.</exception>
    private static void Compare(string step, State expected, State actual)
    {
        IReadOnlyList<string> differences = expected.Shape.CompareTo(actual.Shape);

        if (differences.Count > 0)
        {
            const int shown = 6;

            throw new MigrationException(
                $"{step} did not restore the shape a fresh install had: "
                + string.Join("; ", differences.Take(shown))
                + (differences.Count > shown
                    ? $"; and {Describe(differences.Count - shown)} more"
                    : "")
                + ".");
        }

        Dictionary<string, long> before = expected.Rows.ToDictionary(row => row.Table, row => row.Rows);
        Dictionary<string, long> after = actual.Rows.ToDictionary(row => row.Table, row => row.Rows);

        foreach (KeyValuePair<string, long> row in before)
        {
            if (!after.TryGetValue(row.Key, out long count))
            {
                throw new MigrationException($"{step} lost the table '{row.Key}'.");
            }

            if (count != row.Value)
            {
                throw new MigrationException(
                    $"{step} left '{row.Key}' holding {Describe((int)count)} row(s) instead of "
                    + $"{Describe((int)row.Value)}: a down script has to remove what its up script inserted.");
            }
        }

        foreach (string table in after.Keys)
        {
            if (!before.ContainsKey(table))
            {
                throw new MigrationException($"{step} left the table '{table}' behind.");
            }
        }
    }

    private static string Describe(int value) => value.ToString(CultureInfo.InvariantCulture);
}
