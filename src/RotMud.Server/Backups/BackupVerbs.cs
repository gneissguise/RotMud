using System.Globalization;
using RotMud.Server.Persistence.Migrations;

namespace RotMud.Server.Backups;

/// <summary>Which backup command the command line asked for.</summary>
public enum BackupVerb
{
    /// <summary>Write a backup now, then prune.</summary>
    Backup,

    /// <summary>Replace the live database with a backup.</summary>
    Restore,

    /// <summary>Print the backups that exist and what a prune would keep.</summary>
    List,

    /// <summary>Delete the backups the retention rule does not keep.</summary>
    Prune,
}

/// <summary>One parsed backup invocation.</summary>
/// <param name="Verb">Which command to run.</param>
/// <param name="Destination">File to write, for <see cref="BackupVerb.Backup"/>; null picks the default name.</param>
/// <param name="Source">Backup to read, for <see cref="BackupVerb.Restore"/>.</param>
/// <param name="Keep">How many files to keep, overriding the configured retention count.</param>
/// <param name="Days">How many days to keep, overriding the configured retention age.</param>
/// <param name="Retention">Retention rule to apply, overriding the configured one.</param>
/// <param name="Force">Whether to restore even though the WAL files say a process has the database open.</param>
public sealed record BackupCommand(
    BackupVerb Verb,
    string? Destination,
    string? Source,
    int? Keep,
    int? Days,
    BackupRetention? Retention,
    bool Force = false);

/// <summary>What the command line asked for: a verb, a usage error, or neither.</summary>
/// <param name="Command">Parsed verb, or null when the command line is not a backup run.</param>
/// <param name="Error">What is wrong with the command line, or null.</param>
public sealed record BackupRequest(BackupCommand? Command, string? Error)
{
    /// <summary>The command line asked for nothing backup-shaped.</summary>
    public static BackupRequest None { get; } = new(null, null);

    /// <summary>Whether the host should run a verb instead of starting.</summary>
    public bool Handled => Command is not null || Error is not null;
}

/// <summary>
/// The backup verbs: <c>--backup</c>, <c>--restore</c>, <c>--backups</c>, and <c>--prune-backups</c>.
/// </summary>
/// <remarks>
/// <para>
/// These run before the host is built and never start Kestrel or the pulse loop, so a backup or a
/// restore is one command away on a server where the unit is stopped. The scheduled worker uses the
/// same <see cref="SqliteBackup"/> code, which is why a backup written by the timer and a backup typed
/// by hand are the same file in the same place.
/// </para>
/// <para>
/// <c>--restore</c> takes its path as a required value: there is no default to fall back on, because
/// restoring the wrong file is the one mistake this verb cannot undo.
/// </para>
/// </remarks>
public static class BackupVerbs
{
    /// <summary>The four switches, in the order the usage text lists them.</summary>
    private static readonly string[] Switches = ["--backup", "--restore", "--backups", "--prune-backups"];

    /// <summary>Usage, printed when a verb is missing or unknown.</summary>
    public const string Usage =
        "Usage:\n"
        + "  --backup [--out FILE] [--keep N | --days N | --retain count|age|both]\n"
        + "  --restore FILE [--force]\n"
        + "  --backups\n"
        + "  --prune-backups [--keep N | --days N | --retain count|age|both]\n"
        + "Host arguments go before the switch. --restore needs the backup it should read.\n";

    /// <summary>Splits the command line into a verb and the arguments the host should see.</summary>
    /// <param name="args">Process arguments.</param>
    /// <param name="hostArguments">Arguments left for the host, which is everything before the switch.</param>
    /// <returns>The request, or <see cref="BackupRequest.None"/> when there is no switch.</returns>
    public static BackupRequest Parse(string[] args, out string[] hostArguments)
    {
        ArgumentNullException.ThrowIfNull(args);

        int split = Array.FindIndex(args, argument => Switches.Contains(argument, StringComparer.Ordinal));

        if (split < 0)
        {
            hostArguments = args;
            return BackupRequest.None;
        }

        hostArguments = [.. args[..split]];
        string[] tokens = [.. args[split..]];

        BackupVerb? verb = tokens[0] switch
        {
            "--backup" => BackupVerb.Backup,
            "--restore" => BackupVerb.Restore,
            "--backups" => BackupVerb.List,
            "--prune-backups" => BackupVerb.Prune,
            _ => null,
        };

        if (verb is not { } parsed)
        {
            return new BackupRequest(null, $"Unknown backup switch '{tokens[0]}'.\n" + Usage);
        }

        string? destination = null;
        string? source = null;
        int? keep = null;
        int? days = null;
        BackupRetention? retention = null;
        bool force = false;
        List<string> positional = [];

        for (int index = 1; index < tokens.Length; index++)
        {
            switch (tokens[index])
            {
                case "--out":
                    if (index + 1 >= tokens.Length)
                    {
                        return Failure("--out needs a file path.");
                    }

                    destination = tokens[++index];
                    break;
                case "--keep":
                    if (index + 1 >= tokens.Length || !int.TryParse(tokens[++index], out int count) || count < 1)
                    {
                        return Failure("--keep needs a number of files.");
                    }

                    keep = count;
                    break;
                case "--days":
                    if (index + 1 >= tokens.Length || !int.TryParse(tokens[++index], out int age) || age < 1)
                    {
                        return Failure("--days needs a number of days.");
                    }

                    days = age;
                    break;
                case "--force":
                    force = true;
                    break;
                case "--retain":
                    if (index + 1 >= tokens.Length)
                    {
                        return Failure("--retain needs count, age, or both.");
                    }

                    string mode = tokens[++index];

                    if (!Enum.TryParse(mode, ignoreCase: true, out BackupRetention rule))
                    {
                        return Failure($"Unknown retention '{mode}'. Use count, age, or both.");
                    }

                    retention = rule;
                    break;
                default:
                    if (tokens[index].StartsWith("--", StringComparison.Ordinal))
                    {
                        return Failure($"Unknown option '{tokens[index]}'.\n" + Usage);
                    }

                    positional.Add(tokens[index]);
                    break;
            }
        }

        if (parsed == BackupVerb.Restore)
        {
            if (positional.Count != 1)
            {
                return Failure("--restore needs exactly one backup path.\n" + Usage);
            }

            source = positional[0];
        }
        else if (positional.Count > 0)
        {
            return Failure($"'{parsed}' takes no file argument; use --out for a backup destination.\n" + Usage);
        }

        if (parsed != BackupVerb.Backup && destination is not null)
        {
            return Failure("--out belongs to --backup.");
        }

        if (parsed != BackupVerb.Restore && force)
        {
            return Failure("--force belongs to --restore.");
        }

        return new BackupRequest(
            new BackupCommand(parsed, destination, source, keep, days, retention, force),
            null);

        static BackupRequest Failure(string message) => new(null, message);
    }

    /// <summary>Runs a parsed verb.</summary>
    /// <param name="request">Parsed request.</param>
    /// <param name="databasePath">Absolute path of the database.</param>
    /// <param name="options">Bound backup options, used for the directory and retention defaults.</param>
    /// <param name="root">Repository root, for a relative backup directory.</param>
    /// <param name="output">Writer for the report.</param>
    /// <param name="error">Writer for a refusal.</param>
    /// <param name="now">Current UTC time; null reads the clock.</param>
    /// <returns>Zero on success, one when the verb refused.</returns>
    public static int Run(
        BackupRequest request,
        string databasePath,
        BackupOptions options,
        string root,
        TextWriter output,
        TextWriter error,
        DateTimeOffset? now = null)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(options);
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

        DateTimeOffset at = (now ?? DateTimeOffset.UtcNow).ToUniversalTime();
        string directory = options.ResolveDirectory(databasePath, root);

        try
        {
            return command.Verb switch
            {
                BackupVerb.Backup => Write(command, databasePath, options, directory, output, at),
                BackupVerb.Restore => Restore(command, databasePath, output, at),
                BackupVerb.List => Show(directory, output),
                BackupVerb.Prune => Prune(command, options, directory, output, at),
                _ => 1,
            };
        }
        catch (BackupException exception)
        {
            error.WriteLine(exception.Message);
            return 1;
        }
    }

    /// <summary>Writes one backup and prunes afterwards.</summary>
    private static int Write(
        BackupCommand command,
        string databasePath,
        BackupOptions options,
        string directory,
        TextWriter output,
        DateTimeOffset now)
    {
        string destination = command.Destination is { } chosen
            ? Path.GetFullPath(chosen)
            : BackupSchedule.NextDestination(directory, now);

        BackupFile written = SqliteBackup.Create(databasePath, destination);

        output.WriteLine($"Wrote {written.Path} ({Bytes(written.Bytes)}).");

        IReadOnlyList<BackupFile> removed = SqliteBackup.Prune(
            directory,
            command.Retention ?? options.ClampedRetention(),
            command.Keep ?? options.RetentionCount,
            command.Days ?? options.RetentionDays,
            now);

        foreach (BackupFile file in removed)
        {
            output.WriteLine($"Pruned {file.Path}.");
        }

        return 0;
    }

    /// <summary>Replaces the database with a backup.</summary>
    private static int Restore(BackupCommand command, string databasePath, TextWriter output, DateTimeOffset now)
    {
        string? safety = SqliteBackup.Restore(
            databasePath,
            command.Source!,
            MigrationCatalog.Shipped.NewestVersion,
            now,
            command.Force);

        if (safety is not null)
        {
            output.WriteLine($"Kept the previous database as {safety}.");
        }

        output.WriteLine($"Restored {databasePath} from {Path.GetFullPath(command.Source!)}.");
        return 0;
    }

    /// <summary>Prints the backups that exist.</summary>
    private static int Show(string directory, TextWriter output)
    {
        IReadOnlyList<BackupFile> files = SqliteBackup.List(directory);

        if (files.Count == 0)
        {
            output.WriteLine($"No backups in {directory}.");
            return 0;
        }

        output.WriteLine($"{"written_utc",-20}  {"bytes",10}  file");

        foreach (BackupFile file in files)
        {
            output.WriteLine(
                $"{file.WrittenUtc.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),-20}  "
                + $"{file.Bytes,10}  {file.FileName}");
        }

        return 0;
    }

    /// <summary>Deletes the backups the retention rule does not keep.</summary>
    private static int Prune(
        BackupCommand command,
        BackupOptions options,
        string directory,
        TextWriter output,
        DateTimeOffset now)
    {
        IReadOnlyList<BackupFile> removed = SqliteBackup.Prune(
            directory,
            command.Retention ?? options.ClampedRetention(),
            command.Keep ?? options.RetentionCount,
            command.Days ?? options.RetentionDays,
            now);

        if (removed.Count == 0)
        {
            output.WriteLine($"Nothing to prune in {directory}.");
            return 0;
        }

        foreach (BackupFile file in removed)
        {
            output.WriteLine($"Pruned {file.Path}.");
        }

        return 0;
    }

    /// <summary>Formats a size the way an operator reads it.</summary>
    private static string Bytes(long bytes) => bytes < 1024
        ? $"{bytes} B"
        : bytes < 1024 * 1024
            ? $"{bytes / 1024.0:0.0} KB"
            : $"{bytes / (1024.0 * 1024.0):0.0} MB";
}
