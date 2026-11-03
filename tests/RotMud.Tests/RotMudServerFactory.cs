using System.Net.WebSockets;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace RotMud.Tests;

/// <summary>
/// The in-memory probe host: one throwaway database per factory, the Development
/// environment, and nothing else decided.
/// </summary>
/// <remarks>
/// Each subclass only chooses what the world and the login flow should be, which is the one
/// thing the transport probes disagree about. Everything else, including the database file that
/// must never land in the repository, is shared.
/// </remarks>
public abstract class ProbeServerFactory : WebApplicationFactory<Program>
{
    private readonly string _databasePath = Path.Combine(Path.GetTempPath(), $"rotmud-probe-{Guid.NewGuid():N}.db");

    /// <summary>Writes the settings this host runs with.</summary>
    /// <param name="settings">Collector for the configuration overrides.</param>
    protected abstract void ConfigureSettings(Dictionary<string, string?> settings);

    /// <inheritdoc/>
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(Environments.Development);
        builder.ConfigureAppConfiguration((_, configuration) =>
        {
            Dictionary<string, string?> settings = new()
            {
                // A probe must never write a database into the repository.
                ["RotMud:DatabasePath"] = _databasePath,

                // Nor a log file, which would otherwise land beside the server project.
                ["Logging:File:Enabled"] = "false",
            };

            ConfigureSettings(settings);
            configuration.AddInMemoryCollection(settings);
        });
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        if (!disposing)
        {
            return;
        }

        foreach (string path in new[] { _databasePath, _databasePath + "-wal", _databasePath + "-shm" })
        {
            try
            {
                File.Delete(path);
            }
            catch (IOException)
            {
                // A leftover probe file is harmless.
            }
        }
    }
}

/// <summary>
/// Hosts the real server pipeline in memory: the transport, pulse loop, login flow, and the
/// shipped area corpus.
/// </summary>
/// <remarks>
/// The corpus is loaded rather than skipped because the probes read real content: a social name
/// comes from <c>#SOCIALS</c>, and a login needs a room to stand in.
/// </remarks>
public sealed class RotMudServerFactory : ProbeServerFactory
{
    /// <inheritdoc/>
    protected override void ConfigureSettings(Dictionary<string, string?> settings)
    {
        settings["RotMud:AreasEnabled"] = "true";

        // Every login is accepted as a transient character, so these probes never
        // touch the store.
        settings["RotMud:AllowAnyLogin"] = "true";
    }
}

/// <summary>
/// The twin that keeps the real authenticator, so a session actually owns a stored row.
/// </summary>
/// <remarks>
/// For the probes that have to read back what a session wrote. A development character is
/// transient and updates no row, so a save cannot be observed there at all.
/// </remarks>
public sealed class PersistentLoginServerFactory : ProbeServerFactory
{
    /// <inheritdoc/>
    protected override void ConfigureSettings(Dictionary<string, string?> settings)
    {
        settings["RotMud:AreasEnabled"] = "true";
        settings["RotMud:AllowAnyLogin"] = "false";
    }
}

/// <summary>
/// The lightest host: no areas and no credential store, because a static page reads neither.
/// </summary>
/// <remarks>
/// Boot stays instant this way, which is what makes a serving probe worth running per page
/// rather than once for the whole suite.
/// </remarks>
public sealed class StaticSiteServerFactory : ProbeServerFactory
{
    /// <inheritdoc/>
    protected override void ConfigureSettings(Dictionary<string, string?> settings)
    {
        settings["RotMud:AreasEnabled"] = "false";
        settings["RotMud:AllowAnyLogin"] = "true";
    }
}
