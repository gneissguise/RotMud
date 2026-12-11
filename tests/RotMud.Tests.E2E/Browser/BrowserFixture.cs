using System.Runtime.CompilerServices;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Configuration.EnvironmentVariables;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Playwright;
using RotMud.Server.Hosting;

namespace RotMud.Tests.E2E.Browser;

/// <summary>
/// Where Playwright keeps the Chromium build the browser journeys drive.
/// </summary>
/// <remarks>
/// The NuGet package ships the driver only, so a fresh checkout has the tests and no browser.
/// <see cref="BrowserFactAttribute"/> reads this at discovery and skips the journeys until
/// <c>tools/playwright-install.sh</c> has run, which is why the check looks at the cache rather
/// than at a live process: skipping is decided before any fixture exists.
/// </remarks>
public static class BrowserCache
{
    /// <summary>Whether a Chromium build is installed for Playwright to launch.</summary>
    public static bool HasBrowser => FindExecutable() is not null;

    /// <summary>
    /// An explicit Chromium path from <c>PLAYWRIGHT_CHROMIUM_PATH</c>, or null to let Playwright
    /// resolve its own build.
    /// </summary>
    public static string? ConfiguredExecutable
    {
        get
        {
            string? configured = Environment.GetEnvironmentVariable("PLAYWRIGHT_CHROMIUM_PATH");

            return configured is { Length: > 0 } && File.Exists(configured) ? configured : null;
        }
    }

    private static string? FindExecutable()
    {
        string? configured = Environment.GetEnvironmentVariable("PLAYWRIGHT_CHROMIUM_PATH");

        if (configured is { Length: > 0 } && File.Exists(configured))
        {
            return configured;
        }

        string cache = Environment.GetEnvironmentVariable("PLAYWRIGHT_BROWSERS_PATH") is { Length: > 0 } browsers
            ? browsers
            : DefaultCache();

        if (!Directory.Exists(cache))
        {
            return null;
        }

        foreach (string directory in Directory.EnumerateDirectories(cache, "chromium*").Order(StringComparer.Ordinal))
        {
            foreach (string relative in ExecutableNames())
            {
                string path = Path.Combine(directory, relative);

                if (File.Exists(path))
                {
                    return path;
                }
            }
        }

        return null;
    }

    private static string DefaultCache()
    {
        if (OperatingSystem.IsWindows())
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "ms-playwright");
        }

        if (OperatingSystem.IsMacOS())
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                "Library",
                "Caches",
                "ms-playwright");
        }

        return Path.Combine(
            Environment.GetEnvironmentVariable("XDG_CACHE_HOME") is { Length: > 0 } xdg
                ? xdg
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".cache"),
            "ms-playwright");
    }

    private static string[] ExecutableNames() =>
    [
        "chrome-linux/chrome",
        "chrome-linux64/chrome",
        "chrome-headless-shell-linux64/chrome-headless-shell",
        "chrome-mac/Chromium.app/Contents/MacOS/Chromium",
        "chrome-mac-arm64/Chromium.app/Contents/MacOS/Chromium",
        "chrome-win/chrome.exe",
        "chrome-win64/chrome.exe",
    ];
}

/// <summary>A <see cref="FactAttribute"/> that skips when no browser is installed.</summary>
/// <remarks>
/// The skip is set in the constructor, which xUnit evaluates while it discovers the case, so a
/// checkout without a browser reports these journeys as skipped with the reason rather than as
/// failures. Install with <c>tools/playwright-install.sh</c>.
/// </remarks>
[AttributeUsage(AttributeTargets.Method)]
public sealed class BrowserFactAttribute : FactAttribute
{
    /// <summary>Names the browser and the command that installs it when it is missing.</summary>
    public BrowserFactAttribute(
        [CallerFilePath] string? sourceFilePath = null,
        [CallerLineNumber] int sourceLineNumber = -1)
        : base(sourceFilePath, sourceLineNumber)
    {
        if (!BrowserCache.HasBrowser)
        {
            Skip = "Playwright's Chromium is not installed; run tools/playwright-install.sh.";
        }
    }
}

/// <summary>
/// The real host the browser talks to: Kestrel on an ephemeral loopback port, serving
/// <c>content/wwwroot</c>, the <c>/ws</c> endpoint, and the game loop.
/// </summary>
/// <remarks>
/// The other end-to-end probes run over <c>TestServer</c>, which has no address a browser can
/// dial, so this boots the application through the same composition the executable uses and
/// sets only what the probe hosts also choose: Development, the transient login, no area skipped,
/// and a database outside the repository.
/// </remarks>
public sealed class BrowserServer : IAsyncDisposable
{
    private readonly WebApplication _app;
    private readonly string _databasePath;

    private BrowserServer(WebApplication app, string databasePath, string baseAddress)
    {
        _app = app;
        _databasePath = databasePath;
        BaseAddress = baseAddress;
    }

    /// <summary>Address the server listens on, with a trailing slash.</summary>
    public string BaseAddress { get; }

    /// <summary>The running host's services, for a journey that has to seed a row.</summary>
    public IServiceProvider Services => _app.Services;

    /// <summary>Boots the server and waits until Kestrel has bound a port.</summary>
    /// <param name="allowAnyLogin">
    /// Whether a name nobody has taken is accepted as a transient character. A journey that has to
    /// watch the creation states, or read a row back after a relog, passes false and gets the stored
    /// authenticator instead.
    /// </param>
    /// <returns>The running server.</returns>
    public static async Task<BrowserServer> StartAsync(bool allowAnyLogin = true)
    {
        string databasePath = Path.Combine(Path.GetTempPath(), $"rotmud-browser-{Guid.NewGuid():N}.db");
        string contentRoot = Path.Combine(RepositoryRoot(), "src", "RotMud.Server");

        WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = Environments.Development,
            ContentRootPath = contentRoot,
        });

        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["RotMud:AreasEnabled"] = "true",
            ["RotMud:AllowAnyLogin"] = allowAnyLogin ? "true" : "false",
            ["RotMud:DatabasePath"] = databasePath,
            ["Logging:File:Enabled"] = "false",
            ["Logging:LogLevel:Default"] = "Warning",
        });

        // The first host that boots the real Program in this process loads the server project's
        // .env into the process environment, and this host would inherit it: a developer's public
        // origin allowlist would then reject the loopback origin the browser dials. The host under
        // test reads only what this fixture writes.
        foreach (IConfigurationSource source in builder.Configuration.Sources.ToArray())
        {
            if (source is EnvironmentVariablesConfigurationSource)
            {
                builder.Configuration.Sources.Remove(source);
            }
        }

        builder.Logging.SetMinimumLevel(LogLevel.Warning);
        builder.WebHost.UseUrls("http://127.0.0.1:0");

        ServerComposition.AddRotMudServer(builder.Services, builder.Configuration, builder.Environment);

        WebApplication app = builder.Build();
        app.MapRotMud();
        await app.StartAsync().ConfigureAwait(false);

        IServer server = app.Services.GetRequiredService<IServer>();
        string address = server.Features.Get<IServerAddressesFeature>()!.Addresses.First();

        return new BrowserServer(app, databasePath, address.TrimEnd('/') + "/");
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        await _app.StopAsync().ConfigureAwait(false);
        await _app.DisposeAsync().ConfigureAwait(false);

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
        GC.SuppressFinalize(this);
    }

    private static string RepositoryRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);

        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "RotMud.slnx")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("The repository root is not above the test output folder.");
    }
}

/// <summary>One browser and one server for every journey in the class.</summary>
/// <remarks>
/// The host accepts any login, so a journey names a character and plays without touching the store.
/// A journey that needs a stored row uses <see cref="StoredLoginBrowserFixture"/> instead.
/// </remarks>
public sealed class BrowserFixture : BrowserFixtureBase
{
}

/// <summary>The same browser over a host with the stored authenticator, so creation and relog work.</summary>
public sealed class StoredLoginBrowserFixture : BrowserFixtureBase
{
    /// <inheritdoc/>
    protected override bool AllowAnyLogin => false;
}

/// <summary>One browser and one host, over an ephemeral loopback port.</summary>
public abstract class BrowserFixtureBase : IAsyncLifetime
{
    /// <summary>Whether a name nobody has taken is accepted without the creation states.</summary>
    protected virtual bool AllowAnyLogin => true;

    /// <summary>The host the browser dials.</summary>
    public BrowserServer Server { get; private set; } = null!;

    /// <summary>The Playwright driver.</summary>
    public IPlaywright Playwright { get; private set; } = null!;

    /// <summary>The Chromium instance the contexts come from.</summary>
    public IBrowser Browser { get; private set; } = null!;

    /// <inheritdoc/>
    public async ValueTask InitializeAsync()
    {
        Server = await BrowserServer.StartAsync(AllowAnyLogin).ConfigureAwait(false);
        Playwright = await Microsoft.Playwright.Playwright.CreateAsync().ConfigureAwait(false);

        Browser = await Playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions
        {
            Headless = true,
            ExecutablePath = BrowserCache.ConfiguredExecutable,
        }).ConfigureAwait(false);
    }

    /// <summary>Creates a context with a viewport of its own.</summary>
    /// <param name="width">Viewport width in CSS pixels.</param>
    /// <param name="height">Viewport height in CSS pixels.</param>
    /// <param name="mobile">Whether to emulate a touch device with a device scale factor.</param>
    /// <returns>The context, which the caller disposes.</returns>
    public Task<IBrowserContext> NewContextAsync(int width = 1280, int height = 800, bool mobile = false) =>
        Browser.NewContextAsync(new BrowserNewContextOptions
        {
            ViewportSize = new ViewportSize { Width = width, Height = height },
            DeviceScaleFactor = mobile ? 2 : 1,
            IsMobile = mobile,
            HasTouch = mobile,
        });

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        if (Browser is not null)
        {
            await Browser.DisposeAsync().ConfigureAwait(false);
        }

        Playwright?.Dispose();

        if (Server is not null)
        {
            await Server.DisposeAsync().ConfigureAwait(false);
        }

        GC.SuppressFinalize(this);
    }
}
