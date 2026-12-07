using System.Net.WebSockets;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using RotMud.Server.Security;

namespace RotMud.TestKit;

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
    private readonly string _databasePath;
    private readonly bool _ownsDatabase;

    /// <summary>Creates a host with a database of its own, deleted when the host is disposed.</summary>
    protected ProbeServerFactory()
        : this(Path.Combine(Path.GetTempPath(), $"rotmud-probe-{Guid.NewGuid():N}.db"), ownsDatabase: true)
    {
    }

    /// <summary>Creates a host over a database the caller owns and keeps.</summary>
    /// <param name="databasePath">Absolute path of the database file.</param>
    /// <remarks>
    /// A probe that has to read the rows back after the host stops uses this form: a database the
    /// factory deletes on the way out cannot be inspected, and it cannot be seeded before the
    /// first login either.
    /// </remarks>
    protected ProbeServerFactory(string databasePath)
        : this(databasePath, ownsDatabase: false)
    {
    }

    private ProbeServerFactory(string databasePath, bool ownsDatabase)
    {
        _databasePath = databasePath;
        _ownsDatabase = ownsDatabase;
    }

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

                // The sink is off by default since 6.18; this keeps a probe that flips it on in one
                // place from leaking a log file beside the server project.
                ["Logging:File:Enabled"] = "false",
            };

            ConfigureSettings(settings);
            configuration.AddInMemoryCollection(settings);
        });

        // A probe that seeds a password only needs the round trip, not the 64 MiB production
        // profile. The floor itself is asserted by Argon2OptionsTests and PasswordHasherTests.
        builder.ConfigureTestServices(services =>
            services.AddSingleton<IPasswordHasher>(new Argon2idPasswordHasher(Argon2Options.CheapForTests)));
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        if (!disposing || !_ownsDatabase)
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

/// <summary>
/// The read-only corpus host: every phase-one input comes from a tree the caller has made
/// unwritable, and the database lives somewhere else entirely.
/// </summary>
/// <remarks>
/// The paths are absolute so nothing falls back to the repository's own corpus: a probe that
/// read the real <c>content</c> tree would prove nothing about the copy it hardened. The scripts
/// directory is included for the same reason, since the migration pass is the other reader of
/// immutable inputs.
/// </remarks>
public sealed class ReadOnlyCorpusServerFactory : ProbeServerFactory
{
    private readonly string _corpusRoot;

    /// <summary>Creates the host.</summary>
    /// <param name="corpusRoot">
    /// Root holding <c>content/</c> (with <c>area/</c>, <c>migrations/</c>, and the help files)
    /// and <c>boards/</c>.
    /// </param>
    /// <param name="databasePath">Absolute path of the writable database file.</param>
    public ReadOnlyCorpusServerFactory(string corpusRoot, string databasePath)
        : base(databasePath)
    {
        _corpusRoot = corpusRoot;
    }

    /// <inheritdoc/>
    protected override void ConfigureSettings(Dictionary<string, string?> settings)
    {
        settings["RotMud:AreasEnabled"] = "true";

        // The stored authenticator, so the session owns a row and an immortal can be seeded.
        settings["RotMud:AllowAnyLogin"] = "false";

        settings["RotMud:AreasDirectory"] = Path.Combine(_corpusRoot, "content", "area");
        settings["RotMud:AreasListPath"] = Path.Combine(_corpusRoot, "content", "area", "area.lst");
        settings["RotMud:LicensingHelpPath"] = Path.Combine(_corpusRoot, "content", "licensing.are");
        settings["RotMud:BoardsDirectory"] = Path.Combine(_corpusRoot, "boards");
        settings["RotMud:MigrationsDirectory"] = Path.Combine(_corpusRoot, "content", "migrations");
    }
}
