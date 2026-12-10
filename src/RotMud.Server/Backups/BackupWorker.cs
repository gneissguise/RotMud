using System.Globalization;
using RotMud.Server.Persistence;

namespace RotMud.Server.Backups;

/// <summary>
/// Writes a backup on the configured schedule and prunes old ones afterwards.
/// </summary>
/// <remarks>
/// <para>
/// The worker waits for the next occurrence before it does anything, so restarting a server does not
/// produce a burst of backups, and the first backup of the day is the one the schedule names. A
/// failure is logged and the loop continues: a full disk should not end the schedule for the rest of
/// the process's life, and the next run tries again.
/// </para>
/// <para>
/// The backup itself uses <see cref="SqliteBackup"/>, the same code the <c>--backup</c> verb uses, so
/// a scheduled file and a hand-written one are identical. Nothing here touches the pulse loop or the
/// world; the online backup API takes its own read lock.
/// </para>
/// </remarks>
public sealed class BackupWorker : BackgroundService
{
    private readonly SqliteDatabase _database;
    private readonly BackupOptions _options;
    private readonly string _root;
    private readonly TimeProvider _time;
    private readonly ILogger<BackupWorker> _logger;

    /// <summary>Creates the worker.</summary>
    /// <param name="database">Database whose file is copied.</param>
    /// <param name="options">Bound backup options.</param>
    /// <param name="root">Repository root, for a relative backup directory.</param>
    /// <param name="time">Clock, so a test can drive the schedule.</param>
    /// <param name="logger">Receives one line per run and per failure.</param>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    public BackupWorker(
        SqliteDatabase database,
        BackupOptions options,
        string root,
        TimeProvider time,
        ILogger<BackupWorker> logger)
    {
        ArgumentNullException.ThrowIfNull(database);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(time);
        ArgumentNullException.ThrowIfNull(logger);

        _database = database;
        _options = options;
        _root = root;
        _time = time;
        _logger = logger;
    }

    /// <inheritdoc/>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.Enabled)
        {
            _logger.LogInformation("Scheduled backups are disabled.");
            return;
        }

        if (!TimeOnly.TryParseExact(_options.TimeOfDayUtc, "HH:mm", out _) &&
            _options.Frequency == BackupFrequency.Daily)
        {
            _logger.LogWarning(
                "RotMud:Backup:TimeOfDayUtc is '{Value}', which is not HH:mm; using {Fallback} UTC.",
                _options.TimeOfDayUtc,
                BackupOptions.DefaultTimeOfDay.ToString("HH:mm", CultureInfo.InvariantCulture));
        }

        string directory = _options.ResolveDirectory(_database.DatabasePath, _root);

        if (_options.Frequency == BackupFrequency.Daily)
        {
            _logger.LogInformation(
                "Backups are on: daily at {Time} UTC into {Directory}, keeping {Retention}.",
                _options.ResolveTimeOfDay().ToString("HH:mm", CultureInfo.InvariantCulture),
                directory,
                _options.Retention);
        }
        else
        {
            _logger.LogInformation(
                "Backups are on: every {Minutes} minutes into {Directory}, keeping {Retention}.",
                _options.IntervalMinutes,
                directory,
                _options.Retention);
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            TimeSpan delay = SqliteBackup.DelayUntilNext(_options, _time.GetUtcNow());

            try
            {
                await Task.Delay(delay, _time, stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            try
            {
                RunOnce(_time.GetUtcNow());
            }
            catch (Exception exception)
            {
                // One failed night is not a reason to stop trying, and the process keeps serving.
                _logger.LogError(exception, "The scheduled backup failed; the next run will try again.");
            }
        }
    }

    /// <summary>Writes one backup and prunes, which is what a single scheduled run does.</summary>
    /// <param name="now">Current UTC time.</param>
    internal void RunOnce(DateTimeOffset now)
    {
        string directory = _options.ResolveDirectory(_database.DatabasePath, _root);
        string destination = BackupSchedule.NextDestination(directory, now);
        BackupFile written = SqliteBackup.Create(_database.DatabasePath, destination);

        _logger.LogInformation("Backup written to {Path} ({Bytes} bytes).", written.Path, written.Bytes);

        IReadOnlyList<BackupFile> removed = SqliteBackup.Prune(
            directory,
            _options.ClampedRetention(),
            _options.RetentionCount,
            _options.RetentionDays,
            now);

        if (removed.Count > 0)
        {
            _logger.LogInformation("Pruned {Count} old backup(s): {Files}.", removed.Count, string.Join(", ", removed.Select(file => file.FileName)));
        }
    }
}
