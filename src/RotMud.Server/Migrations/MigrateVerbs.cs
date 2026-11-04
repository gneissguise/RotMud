using System.Globalization;
using System.Text;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using RotMud.Server.Persistence;
using RotMud.Server.Persistence.Migrations;

namespace RotMud.Server.Migrations;

/// <summary>The operator commands the migration ledger answers to.</summary>
public enum MigrateVerb
{
    /// <summary>Print what is applied and what is pending.</summary>
    Status,

    /// <summary>Apply every pending version.</summary>
    Up,

    /// <summary>Revert down to a target version.</summary>
    Down,

    /// <summary>Print one table as <c>INSERT</c> statements.</summary>
    Dump,

    /// <summary>Write one table's rows as a version, with a guarded up script and a matching down.</summary>
    Snapshot,

    /// <summary>Prove the newest versions apply and revert on a throwaway replay of the history.</summary>
    Verify,
}

/// <summary>One parsed <c>--migrate</c> invocation.</summary>
/// <param name="Verb">Which command to run.</param>
/// <param name="To">Target version, for <see cref="MigrateVerb.Up"/> and <see cref="MigrateVerb.Down"/>.</param>
/// <param name="Force">Whether a target below the oldest version was explicitly allowed.</param>
/// <param name="DryRun">Whether to print the plan instead of running it.</param>
/// <param name="Table">Table to dump, for <see cref="MigrateVerb.Dump"/>.</param>
public sealed record MigrateCommand(MigrateVerb Verb, int? To, bool Force, bool DryRun, string? Table);

/// <summary>What the command line asked for: a verb, a usage error, or neither.</summary>
/// <param name="Command">Parsed verb, or null when the command line is not a migration run.</param>
/// <param name="Error">What is wrong with the command line, or null.</param>
public sealed record MigrationRequest(MigrateCommand? Command, string? Error)
{
    /// <summary>The command line asked for nothing migration-shaped.</summary>
    public static MigrationRequest None { get; } = new(null, null);

    /// <summary>Whether the host should run a verb instead of starting.</summary>
    public bool Handled => Command is not null || Error is not null;
}

/// <summary>
/// The <c>--migrate</c> verbs: <c>status</c>, <c>up</c>, <c>down</c>, and <c>dump</c>.
/// </summary>
/// <remarks>
/// <para>
/// These run before the host is built and never start Kestrel or the pulse loop. Boot only rolls
/// forward; everything that can delete a row is here, behind an explicit verb and, for the step
/// that would empty the file, behind <c>--force</c>.
/// </para>
/// <para>
/// Nothing writes a file. <c>dump</c> prints to standard output and the operator redirects it into
/// a migration directory, which is what keeps the one-writable-path rule from 6.18 intact: the
/// server process still writes only its database.
/// </para>
/// </remarks>
public static class MigrateVerbs
{
    /// <summary>The switch that makes the command line a migration run.</summary>
    public const string Switch = "--migrate";

    /// <summary>Usage, printed when the verb is missing or unknown.</summary>
    public const string Usage =
        "Usage:\n"
        + "  --migrate status\n"
        + "  --migrate up [--to N] [--dry-run]\n"
        + "  --migrate down [--to N] [--dry-run] [--force]\n"
        + "  --migrate dump --table T\n"
        + "  --migrate snapshot --table T\n"
        + "  --migrate verify [--dry-run]\n"
        + "Without --to, down reverts the newest applied version only.\n"
        + "Host arguments go before --migrate.";

    /// <summary>Splits the command line into a verb and the arguments the host should see.</summary>
    /// <param name="args">Process arguments.</param>
    /// <param name="hostArguments">Arguments left for the host, which is everything before the switch.</param>
    /// <returns>The request, which is <see cref="MigrationRequest.None"/> when there is no switch.</returns>
    /// <remarks>
    /// The switch and everything after it are removed from the host's arguments, so
    /// <c>WebApplication.CreateBuilder</c> never sees a token it would try to read as configuration.
    /// </remarks>
    public static MigrationRequest Parse(string[] args, out string[] hostArguments)
    {
        ArgumentNullException.ThrowIfNull(args);

        int split = Array.IndexOf(args, Switch);

        if (split < 0)
        {
            hostArguments = args;
            return MigrationRequest.None;
        }

        hostArguments = [.. args[..split]];

        string[] tokens = [.. args[(split + 1)..]];

        if (tokens.Length == 0)
        {
            return new MigrationRequest(null, "The --migrate switch needs a verb.\n" + Usage);
        }

        if (tokens[0] switch
            {
                "status" => (MigrateVerb?)MigrateVerb.Status,
                "up" => MigrateVerb.Up,
                "down" => MigrateVerb.Down,
                "dump" => MigrateVerb.Dump,
                "snapshot" => MigrateVerb.Snapshot,
                "verify" => MigrateVerb.Verify,
                _ => null,
            } is not MigrateVerb verb)
        {
            return new MigrationRequest(null, $"Unknown migration verb '{tokens[0]}'.\n" + Usage);
        }

        int? to = null;
        string? table = null;
        bool force = false;
        bool dryRun = false;

        for (int index = 1; index < tokens.Length; index++)
        {
            switch (tokens[index])
            {
                case "--to":
                    if (index + 1 >= tokens.Length
                        || !int.TryParse(
                            tokens[++index],
                            NumberStyles.None,
                            CultureInfo.InvariantCulture,
                            out int target))
                    {
                        return new MigrationRequest(null, "--to needs a version number.");
                    }

                    to = target;
                    break;

                case "--table":
                    if (index + 1 >= tokens.Length)
                    {
                        return new MigrationRequest(null, "--table needs a table name.");
                    }

                    table = tokens[++index];
                    break;

                case "--force":
                    force = true;
                    break;

                case "--dry-run":
                    dryRun = true;
                    break;

                default:
                    return new MigrationRequest(null, $"Unknown migration option '{tokens[index]}'.\n" + Usage);
            }
        }

        if (verb is MigrateVerb.Dump or MigrateVerb.Snapshot && string.IsNullOrEmpty(table))
        {
            return new MigrationRequest(
                null,
                $"--migrate {(verb == MigrateVerb.Dump ? "dump" : "snapshot")} needs --table <name>.");
        }

        return new MigrationRequest(new MigrateCommand(verb, to, force, dryRun, table), null);
    }

    /// <summary>Runs a parsed request.</summary>
    /// <param name="request">What the command line asked for.</param>
    /// <param name="databasePath">Absolute path of the database file.</param>
    /// <param name="migrationsDirectory">Absolute path of the script directory.</param>
    /// <param name="output">Standard output, which carries the report and any snapshot.</param>
    /// <param name="error">Standard error, which carries a refusal.</param>
    /// <returns>Zero on success, one when the request was refused.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public static int Run(
        MigrationRequest request,
        string databasePath,
        string migrationsDirectory,
        TextWriter output,
        TextWriter error)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(migrationsDirectory);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);

        if (request.Error is { } usage)
        {
            error.WriteLine(usage);
            return 1;
        }

        if (request.Command is not { } command)
        {
            return 0;
        }

        try
        {
            // dump and snapshot read rows rather than versions, so they must work in the middle of
            // writing one, when the directory they are pointed at is not a valid version yet.
            if (command.Verb == MigrateVerb.Dump)
            {
                return Dump(command, databasePath, output);
            }

            if (command.Verb == MigrateVerb.Snapshot)
            {
                return Snapshot(command, databasePath, migrationsDirectory, output);
            }

            MigrationCatalog catalog = MigrationCatalog.Load(migrationsDirectory);
            SqliteDatabase database = new(databasePath);

            return command.Verb switch
            {
                MigrateVerb.Status => Status(databasePath, catalog, output),
                MigrateVerb.Up => Up(command, database, catalog, output),
                MigrateVerb.Down => Down(command, database, catalog, output),
                MigrateVerb.Verify => Verify(command, databasePath, catalog, output),
                _ => 1,
            };
        }
        catch (MigrationException exception)
        {
            error.WriteLine(exception.Message);
            return 1;
        }
    }

    /// <summary>Prints the ledger and what the scripts would add to it.</summary>
    /// <param name="databasePath">Database to read.</param>
    /// <param name="catalog">Scripts this build ships.</param>
    /// <param name="output">Writer for the report.</param>
    /// <returns>Zero.</returns>
    private static int Status(string databasePath, MigrationCatalog catalog, TextWriter output)
    {
        IReadOnlyList<AppliedMigration> applied = ReadApplied(databasePath, out bool unmanaged);

        // The same two questions the boot asks, asked before a line is printed: a status that
        // reported "applied" for a file the next start would refuse is a health check that lies.
        if (!unmanaged && applied.Count > 0)
        {
            MigrationRunner.CheckLedgerMatchesScripts(applied, catalog);

            using SqliteConnection connection = new SqliteDatabase(databasePath).Open();
            MigrationRunner.CheckStamp(connection, applied);
        }

        Dictionary<int, AppliedMigration> byVersion = applied.ToDictionary(row => row.Version);

        output.WriteLine($"{"version",7}  {"name",-28}  {"applied_at",-20}  state");

        foreach (MigrationScript script in catalog.Scripts)
        {
            if (byVersion.TryGetValue(script.Version, out AppliedMigration? row))
            {
                output.WriteLine($"{script.Version,7}  {script.Name,-28}  {row.AppliedAt,-20}  applied");
            }
            else
            {
                output.WriteLine($"{script.Version,7}  {script.Name,-28}  {"",-20}  pending");
            }
        }

        int current = applied.Count == 0 ? 0 : applied[^1].Version;
        int pending = catalog.Scripts.Count - applied.Count;

        output.WriteLine();

        output.WriteLine(unmanaged
            ? $"This file has no ledger, so it predates the runner. Version {Describe(current)} of "
              + $"{Describe(catalog.NewestVersion)}, {Describe(pending)} pending; the next boot adopts it, which "
              + $"requires its shape to be what {catalog.Scripts[0].Label} creates."
            : $"Version {Describe(current)} of {Describe(catalog.NewestVersion)}, {Describe(pending)} pending.");

        return 0;
    }

    /// <summary>Applies the pending versions, or prints what would be applied.</summary>
    /// <param name="command">Parsed verb.</param>
    /// <param name="database">Database to migrate.</param>
    /// <param name="catalog">Scripts this build ships.</param>
    /// <param name="output">Writer for the report.</param>
    /// <returns>Zero.</returns>
    private static int Up(MigrateCommand command, SqliteDatabase database, MigrationCatalog catalog, TextWriter output)
    {
        IReadOnlyList<AppliedMigration> applied = ReadApplied(database.DatabasePath, out _);
        HashSet<int> appliedVersions = [.. applied.Select(row => row.Version)];

        List<MigrationScript> pending =
        [
            .. catalog.Scripts
                .Where(script => !appliedVersions.Contains(script.Version))
                .Where(script => command.To is not { } target || script.Version <= target),
        ];

        if (command.DryRun)
        {
            foreach (MigrationScript script in pending)
            {
                output.WriteLine($"would apply  {script.Label}");
            }

            output.WriteLine(pending.Count == 0
                ? $"Nothing to apply; the database is at version {Describe(applied.Count == 0 ? 0 : applied[^1].Version)}."
                : $"Would apply {Describe(pending.Count)} version(s).");
            return 0;
        }

        MigrationReport report = MigrationRunner.Apply(
            database,
            catalog,
            logger: null,
            clock: null,
            toVersion: command.To);

        output.WriteLine(report.Applied == 0
            ? $"Nothing to apply; the database is at version {Describe(report.Version)}."
            : $"Applied {Describe(report.Applied)} version(s); the database is at version {Describe(report.Version)}.");

        return 0;
    }

    /// <summary>Reverts one version, or everything above a target, and prints what it would revert.</summary>
    /// <param name="command">Parsed verb.</param>
    /// <param name="database">Database to roll back.</param>
    /// <param name="catalog">Scripts this build ships.</param>
    /// <param name="output">Writer for the report.</param>
    /// <returns>Zero.</returns>
    private static int Down(MigrateCommand command, SqliteDatabase database, MigrationCatalog catalog, TextWriter output)
    {
        IReadOnlyList<AppliedMigration> applied = ReadApplied(database.DatabasePath, out _);

        // No target means one step back: the version below the newest applied one, whatever number
        // that is. Counting from the ledger rather than subtracting one keeps a gap harmless.
        int target = command.To ?? (applied.Count > 1 ? applied[^2].Version : 0);

        List<AppliedMigration> reverting = [.. applied.Where(row => row.Version > target).Reverse()];

        if (command.DryRun)
        {
            foreach (AppliedMigration row in reverting)
            {
                output.WriteLine($"would revert {row.Version.ToString("D4", CultureInfo.InvariantCulture)}_{row.Name}");
            }

            if (reverting.Count > 0 && catalog.Scripts.Count > 0 && target < catalog.Scripts[0].Version)
            {
                output.WriteLine(
                    $"Reverting to version {Describe(target)} drops every table. The real run needs --force.");
            }

            output.WriteLine(reverting.Count == 0
                ? $"Nothing to revert; the database is at version {Describe(applied.Count == 0 ? 0 : applied[^1].Version)}."
                : $"Would revert {Describe(reverting.Count)} version(s).");
            return 0;
        }

        RollbackReport report = MigrationRunner.Downgrade(
            database,
            catalog,
            target,
            command.Force,
            NullLogger.Instance);

        output.WriteLine(report.Reverted == 0
            ? $"Nothing to revert; the database is at version {Describe(report.Version)}."
            : $"Reverted {Describe(report.Reverted)} version(s); the database is at version {Describe(report.Version)}.");

        return 0;
    }

    /// <summary>Prints one table as <c>INSERT</c> statements.</summary>
    /// <param name="command">Parsed verb, whose table is required.</param>
    /// <param name="databasePath">Database to read.</param>
    /// <param name="output">Writer for the statements.</param>
    /// <returns>Zero.</returns>
    /// <exception cref="MigrationException">The file or the table is not there.</exception>
    private static int Dump(MigrateCommand command, string databasePath, TextWriter output)
    {
        string table = command.Table ?? throw new MigrationException("--migrate dump needs --table <name>.");

        if (!File.Exists(databasePath))
        {
            throw new MigrationException($"There is no database at '{databasePath}' to dump.");
        }

        SqliteDatabase database = new(databasePath);

        using SqliteConnection connection = database.Open();

        if (!TableExists(connection, table))
        {
            throw new MigrationException($"There is no table named '{table}' in '{databasePath}'.");
        }

        IReadOnlyList<string> columns = Columns(connection, table);
        string quotedTable = SqlText.Quote(table);
        string columnList = string.Join(", ", columns.Select(SqlText.Quote));

        using SqliteCommand select = connection.CreateCommand();
        select.CommandText = $"SELECT {columnList} FROM {quotedTable} ORDER BY {OrderBy(connection, table)};";

        StringBuilder statement = new();

        using SqliteDataReader reader = select.ExecuteReader();

        while (reader.Read())
        {
            statement.Clear()
                .Append("INSERT INTO ").Append(quotedTable)
                .Append(" (").Append(columnList).Append(") VALUES (");

            for (int index = 0; index < columns.Count; index++)
            {
                if (index > 0)
                {
                    statement.Append(", ");
                }

                statement.Append(SqlText.Literal(reader.GetValue(index)));
            }

            statement.Append(");");

            output.WriteLine(statement.ToString());
        }

        return 0;
    }

    /// <summary>Writes a table's rows as a version, or says why it cannot.</summary>
    /// <param name="command">Parsed verb, whose table is required.</param>
    /// <param name="databasePath">Database to read the rows from.</param>
    /// <param name="migrationsDirectory">Script directory the new version belongs to.</param>
    /// <param name="output">Writer for the report.</param>
    /// <returns>Zero.</returns>
    /// <exception cref="MigrationException">The table, the rows, or the directory says no.</exception>
    private static int Snapshot(
        MigrateCommand command,
        string databasePath,
        string migrationsDirectory,
        TextWriter output)
    {
        string table = command.Table ?? throw new MigrationException("--migrate snapshot needs --table <name>.");

        SnapshotResult snapshot = SnapshotWriter.Write(databasePath, migrationsDirectory, table);

        output.WriteLine($"Created {snapshot.Label} with {Describe(snapshot.Rows)} row(s) in {snapshot.Directory}.");
        output.WriteLine($"Proved on a copy: {snapshot.Proof}.");
        output.WriteLine("Review both files, then commit them; the next boot applies the version.");

        return 0;
    }

    /// <summary>Proves the newest versions on a throwaway replay, or prints what it would prove.</summary>
    /// <param name="command">Parsed verb.</param>
    /// <param name="databasePath">Live database, read only for its ledger.</param>
    /// <param name="catalog">Scripts this build ships.</param>
    /// <param name="output">Writer for the report.</param>
    /// <returns>Zero.</returns>
    private static int Verify(
        MigrateCommand command,
        string databasePath,
        MigrationCatalog catalog,
        TextWriter output)
    {
        if (command.DryRun)
        {
            output.WriteLine(
                $"Would replay the shipped history into a throwaway file, apply every version above version "
                + $"{Describe(InstalledVersion(databasePath))}, revert to it, and apply again.");
            return 0;
        }

        VerifyResult result = MigrationVerifier.Verify(databasePath, catalog);

        foreach (string label in result.Verified)
        {
            output.WriteLine($"verified  {label}");
        }

        output.WriteLine($"Verified from version {Describe(result.From)} to {Describe(result.To)}: {result.Proof}.");

        return 0;
    }

    /// <summary>Reads what a file has installed, for the plan a dry run prints.</summary>
    /// <param name="databasePath">Database to read.</param>
    /// <returns>Newest applied version, or zero.</returns>
    private static int InstalledVersion(string databasePath)
    {
        IReadOnlyList<AppliedMigration> applied = ReadApplied(databasePath, out _);

        return applied.Count == 0 ? 0 : applied[^1].Version;
    }

    /// <summary>Reads the ledger, or says the file has none.</summary>
    /// <param name="databasePath">Database to read.</param>
    /// <param name="unmanaged">Whether the file exists without a ledger.</param>
    /// <returns>Applied rows, ascending, or empty.</returns>
    private static IReadOnlyList<AppliedMigration> ReadApplied(string databasePath, out bool unmanaged)
    {
        unmanaged = false;

        if (!File.Exists(databasePath))
        {
            return [];
        }

        using SqliteConnection connection = new SqliteDatabase(databasePath).Open();

        if (!MigrationLedger.Exists(connection))
        {
            unmanaged = true;
            return [];
        }

        return MigrationLedger.Read(connection);
    }

    private static bool TableExists(SqliteConnection connection, string table)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT 1 FROM sqlite_master WHERE type = 'table' AND name = @name;";
        command.Parameters.AddWithValue("@name", table);

        return command.ExecuteScalar() is not null;
    }

    /// <summary>Column names in declaration order, from <c>PRAGMA table_info</c>.</summary>
    /// <param name="connection">Open connection.</param>
    /// <param name="table">Table to read.</param>
    /// <returns>Column names.</returns>
    private static IReadOnlyList<string> Columns(SqliteConnection connection, string table)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = $"PRAGMA table_info({SqlText.Quote(table)});";

        List<string> columns = [];

        using SqliteDataReader reader = command.ExecuteReader();

        while (reader.Read())
        {
            columns.Add(reader.GetString(1));
        }

        return columns;
    }

    /// <summary>Orders a dump by the primary key, so a snapshot reads like a table.</summary>
    /// <param name="connection">Open connection.</param>
    /// <param name="table">Table being dumped.</param>
    /// <returns>An <c>ORDER BY</c> list.</returns>
    private static string OrderBy(SqliteConnection connection, string table) => SqlText.OrderBy(connection, table);

    private static string Describe(int value) => value.ToString(CultureInfo.InvariantCulture);
}
