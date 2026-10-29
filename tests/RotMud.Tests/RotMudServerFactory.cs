using System.Net.WebSockets;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace RotMud.Tests;

/// <summary>
/// Hosts the real server pipeline in memory. Area loading is off so the fixture
/// starts instantly and does not depend on the corpus; the transport, pulse
/// loop, and login flow are the production ones.
/// </summary>
public sealed class RotMudServerFactory : WebApplicationFactory<Program>
{
    private readonly string _databasePath = Path.Combine(Path.GetTempPath(), $"rotmud-probe-{Guid.NewGuid():N}.db");

    /// <inheritdoc/>
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(Environments.Development);
        builder.ConfigureAppConfiguration((_, configuration) =>
        {
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["RotMud:AreasEnabled"] = "false",
                ["RotMud:AllowAnyLogin"] = "true",
                // A probe must never write a database into the repository.
                ["RotMud:DatabasePath"] = _databasePath,
            });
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
