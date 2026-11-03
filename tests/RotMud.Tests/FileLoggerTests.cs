using Microsoft.Extensions.Logging;
using RotMud.Server.Logging;

namespace RotMud.Tests;

/// <summary>
/// The file half of the logging pipeline: the level floor, directory creation, and the flush
/// that leaves the file readable after the sink is disposed.
/// </summary>
public class FileLoggerTests
{
    [Fact]
    public void WritesEntriesAtOrAboveTheLevel()
    {
        using TempLog log = new(LogLevel.Information);
        ILogger logger = log.Provider.CreateLogger("RotMud.Tests.Sample");

        logger.LogInformation("A line worth keeping.");
        logger.LogDebug("A line below the floor.");

        log.Close();

        string text = log.Read();
        Assert.Contains("A line worth keeping.", text);
        Assert.DoesNotContain("below the floor", text);
        Assert.Contains("[Information] RotMud.Tests.Sample: ", text);
    }

    [Fact]
    public void ALevelOfWarningKeepsInformationOut()
    {
        using TempLog log = new(LogLevel.Warning);
        ILogger logger = log.Provider.CreateLogger("RotMud.Tests.Sample");

        logger.LogInformation("Quiet line.");
        logger.LogWarning("Loud line.");

        log.Close();

        string text = log.Read();
        Assert.DoesNotContain("Quiet line.", text);
        Assert.Contains("Loud line.", text);
    }

    [Fact]
    public void AnExceptionIsWrittenAfterItsMessage()
    {
        using TempLog log = new(LogLevel.Information);
        ILogger logger = log.Provider.CreateLogger("RotMud.Tests.Sample");

        logger.LogError(new InvalidOperationException("boom"), "Failed.");

        log.Close();

        string text = log.Read();
        Assert.Contains("Failed.", text);
        Assert.Contains("InvalidOperationException", text);
        Assert.Contains("boom", text);
    }

    [Fact]
    public void TheDirectoryIsCreatedForTheLogFile()
    {
        string root = Path.Combine(Path.GetTempPath(), $"rotmud-logs-{Guid.NewGuid():N}");
        string path = Path.Combine(root, "nested", "rotmud.log");

        try
        {
            FileLogOptions options = new() { Level = LogLevel.Information };

            using (FileLoggerProvider provider = new(options, path))
            {
                provider.CreateLogger("RotMud.Tests.Sample").LogInformation("Hello.");
            }

            Assert.True(File.Exists(path));
        }
        finally
        {
            Delete(root);
        }
    }

    private static void Delete(string directory)
    {
        try
        {
            Directory.Delete(directory, recursive: true);
        }
        catch (IOException)
        {
            // DirectoryNotFoundException is an IOException, and a leftover temp directory is
            // harmless either way.
        }
    }

    private sealed class TempLog : IDisposable
    {
        private readonly string _root;
        private readonly string _path;

        public TempLog(LogLevel level)
        {
            _root = Path.Combine(Path.GetTempPath(), $"rotmud-logtest-{Guid.NewGuid():N}");
            _path = Path.Combine(_root, "rotmud.log");

            FileLogOptions options = new() { Level = level };
            Provider = new FileLoggerProvider(options, _path);
        }

        public FileLoggerProvider Provider { get; }

        public void Close() => Provider.Dispose();

        public string Read() => File.ReadAllText(_path);

        public void Dispose()
        {
            Provider.Dispose();
            Delete(_root);
        }
    }
}
