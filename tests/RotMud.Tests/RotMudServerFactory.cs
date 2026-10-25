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
            });
        });
    }
}
