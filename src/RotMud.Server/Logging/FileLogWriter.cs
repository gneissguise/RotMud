using System.Globalization;
using System.Text;
using System.Threading.Channels;

namespace RotMud.Server.Logging;

/// <summary>
/// One line of the file log, captured on the thread that logged it.
/// </summary>
/// <param name="Timestamp">UTC time the entry was logged.</param>
/// <param name="Level">Severity.</param>
/// <param name="Category">Logger category, which is the source file's type name.</param>
/// <param name="Message">Formatted message.</param>
/// <param name="Exception">Exception attached to the entry, or null.</param>
internal readonly record struct FileLogEntry(
    DateTimeOffset Timestamp,
    LogLevel Level,
    string Category,
    string Message,
    Exception? Exception);

/// <summary>
/// Appends entries to the log file on one background thread.
/// </summary>
/// <remarks>
/// <para>
/// The queue is bounded and drops the oldest entry when it is full, the shape every other writer
/// in this server uses: a full disk or a paused reader must never stall the pulse loop or the
/// transport. Losing an old log line is the cheapest failure a logging path has.
/// </para>
/// <para>
/// The file is opened lazily, on the writer thread, and every line is flushed as it is written.
/// That keeps the sink out of the caller's way and means a crash still leaves the last line on
/// disk. Rotation is the operator's job (logrotate or equivalent); the sink never renames a file
/// out from under an open handle.
/// </para>
/// </remarks>
internal sealed class FileLogWriter : IDisposable
{
    private static readonly TimeSpan DrainTimeout = TimeSpan.FromSeconds(5);

    private readonly Channel<FileLogEntry> _queue;
    private readonly string _path;
    private readonly Task _loop;
    private int _disposed;

    /// <summary>Creates the writer and starts its loop.</summary>
    /// <param name="path">Absolute path of the log file.</param>
    /// <param name="queueCapacity">Entries that may wait before the oldest is dropped.</param>
    public FileLogWriter(string path, int queueCapacity)
    {
        _path = path;
        _queue = Channel.CreateBounded<FileLogEntry>(new BoundedChannelOptions(Math.Max(1, queueCapacity))
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true,
            SingleWriter = false,
        });

        _loop = Task.Run(RunAsync);
    }

    /// <summary>Queues one entry. Safe from any thread, and never blocks.</summary>
    /// <param name="entry">Entry to write.</param>
    public void Enqueue(FileLogEntry entry) => _queue.Writer.TryWrite(entry);

    /// <inheritdoc/>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        // Closing the queue is what ends the loop, after it has written what shutdown logged.
        _queue.Writer.TryComplete();

        try
        {
            _loop.Wait(DrainTimeout);
        }
        catch (AggregateException)
        {
            // RunAsync reports its own failure; a broken sink must not fail the shutdown.
        }
    }

    private async Task RunAsync()
    {
        try
        {
            string? directory = Path.GetDirectoryName(_path);

            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            await using FileStream stream = OpenLogFile(_path);

            await using StreamWriter writer = new(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false))
            {
                AutoFlush = true,
            };

            while (await _queue.Reader.WaitToReadAsync().ConfigureAwait(false))
            {
                while (_queue.Reader.TryRead(out FileLogEntry entry))
                {
                    Write(writer, entry);
                }
            }
        }
        catch (Exception exception)
        {
            ReportUnavailable(exception);
        }
    }

    private static void Write(StreamWriter writer, FileLogEntry entry)
    {
        try
        {
            ResetIfTruncated(writer.BaseStream);

            writer.Write(entry.Timestamp.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture));
            writer.Write(" [");
            writer.Write(entry.Level);
            writer.Write("] ");
            writer.Write(entry.Category);
            writer.Write(": ");
            writer.Write(entry.Message);

            if (entry.Exception is Exception exception)
            {
                writer.WriteLine();
                writer.Write(exception.ToString());
            }

            writer.WriteLine();

            // AutoFlush moves the text into the stream buffer; this pushes it out, so the length
            // the next entry checks against is the file's real size.
            writer.BaseStream.Flush();
        }
        catch (IOException exception)
        {
            // A full disk is an operator problem, not a reason to stop the game.
            ReportUnavailable(exception);
        }
    }

    /// <summary>Opens the log file for appending at its current end.</summary>
    /// <param name="path">Absolute path of the log file.</param>
    /// <returns>A seekable write stream positioned at the end.</returns>
    /// <remarks>
    /// <see cref="FileMode.OpenOrCreate"/> with an explicit seek to the end rather than
    /// <see cref="FileMode.Append"/>, because an append stream refuses to seek back before the
    /// offset the file had when it was opened, which is exactly what the truncation reset must do.
    /// </remarks>
    internal static FileStream OpenLogFile(string path)
    {
        FileStream stream = new(
            path,
            FileMode.OpenOrCreate,
            FileAccess.Write,
            FileShare.ReadWrite,
            bufferSize: 4096,
            FileOptions.SequentialScan);

        stream.Seek(0, SeekOrigin.End);
        return stream;
    }

    /// <summary>
    /// Resets a writer whose file was truncated underneath it, as logrotate's <c>copytruncate</c>
    /// does. The handle keeps its old offset, so without this the next line lands past the new end
    /// and leaves a NUL hole.
    /// </summary>
    /// <param name="stream">Open log stream.</param>
    internal static void ResetIfTruncated(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);

        if (stream.CanSeek && stream.Position > stream.Length)
        {
            stream.Position = 0;
        }
    }

    private static void ReportUnavailable(Exception exception)
    {
        try
        {
            Console.Error.WriteLine($"RotMud: the file log is unavailable: {exception.Message}");
        }
        catch (IOException)
        {
            // There is nowhere left to report to.
        }
    }
}
