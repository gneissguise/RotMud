using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RotMud.Server.Logging;

namespace RotMud.Tests.Integration;

/// <summary>
/// The file half of the logging pipeline: the level floor, directory creation, and the flush
/// that leaves the file readable after the sink is disposed.
/// </summary>
[Collection("Sqlite")]
[Trait("Suite", "Integration")]
[Trait("Speed", "Fast")]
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
            FileLogOptions options = new() { Enabled = true, Level = LogLevel.Information };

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

    [Fact]
    public void TheSinkIsOffByDefaultSoTheContentRootStaysUnchanged()
    {
        using LogProbe probe = new(enabled: null);

        FileLogOptions options = probe.Server.Services.GetRequiredService<IOptions<FileLogOptions>>().Value;

        Assert.False(options.Enabled);

        probe.Server.Services.GetRequiredService<ILoggerFactory>()
            .CreateLogger("RotMud.Tests.Sample")
            .LogInformation("Nothing should keep this line.");

        // Neither the file nor the directory it would live in exists, because a host with no
        // override registers no file provider at all.
        Assert.False(File.Exists(probe.LogPath));
        Assert.False(Directory.Exists(Path.GetDirectoryName(probe.LogPath)!));
    }

    [Fact]
    public void AnOperatorWhoAsksForTheFileGetsIt()
    {
        using LogProbe probe = new(enabled: true);

        FileLogOptions options = probe.Server.Services.GetRequiredService<IOptions<FileLogOptions>>().Value;

        Assert.True(options.Enabled);

        probe.Server.Services.GetRequiredService<ILoggerFactory>()
            .CreateLogger("RotMud.Tests.Sample")
            .LogInformation("This line belongs in the file.");

        probe.Server.Dispose();

        Assert.Contains("This line belongs in the file.", File.ReadAllText(probe.LogPath), StringComparison.Ordinal);
    }

    /// <summary>A host with the shipped log settings and a log path nobody else writes.</summary>
    private sealed class LogProbe : IDisposable
    {
        private readonly string _root;

        /// <summary>Creates the host.</summary>
        /// <param name="enabled">
        /// Whether to override <c>Logging:File:Enabled</c>, or null to leave the shipped default.
        /// </param>
        public LogProbe(bool? enabled)
        {
            _root = Path.Combine(Path.GetTempPath(), $"rotmud-logprobe-{Guid.NewGuid():N}");
            Directory.CreateDirectory(_root);

            LogPath = Path.Combine(_root, "logs", "rotmud.log");

            Server = new LogProbeServer(
                Path.Combine(_root, "rotmud.db"),
                LogPath,
                enabled);
        }

        public string LogPath { get; }

        public LogProbeServer Server { get; }

        public void Dispose()
        {
            Server.Dispose();
            Delete(_root);
        }
    }

    /// <summary>The real pipeline with no areas, so a boot costs nothing.</summary>
    private sealed class LogProbeServer : WebApplicationFactory<Program>
    {
        private readonly string _databasePath;
        private readonly string _logPath;
        private readonly bool? _enabled;

        public LogProbeServer(string databasePath, string logPath, bool? enabled)
        {
            _databasePath = databasePath;
            _logPath = logPath;
            _enabled = enabled;
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment(Environments.Development);
            builder.ConfigureAppConfiguration((_, configuration) =>
            {
                Dictionary<string, string?> settings = new()
                {
                    ["RotMud:AreasEnabled"] = "false",
                    ["RotMud:AllowAnyLogin"] = "true",
                    ["RotMud:DatabasePath"] = _databasePath,

                    // The path is set either way, so the only thing deciding whether anything is
                    // written is the Enabled key, which the probe leaves absent in its default case.
                    ["Logging:File:Path"] = _logPath,
                };

                if (_enabled is bool enabled)
                {
                    settings["Logging:File:Enabled"] = enabled ? "true" : "false";
                }

                configuration.AddInMemoryCollection(settings);
            });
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

            FileLogOptions options = new() { Enabled = true, Level = level };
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
