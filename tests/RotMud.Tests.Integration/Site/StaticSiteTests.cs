using System.Net;

namespace RotMud.Tests.Integration;

/// <summary>
/// The static shell: what the browser asks for before any client code exists.
/// </summary>
/// <remarks>
/// <para>
/// The host here holds no areas, so these probes are about file serving and nothing else. They
/// run against <c>content/wwwroot</c> through the real pipeline rather than reading the files from disk,
/// because the question is whether <c>UseDefaultFiles</c> and <c>UseStaticFiles</c> answer a
/// browser, not whether the markup exists in the repository. The pipeline is in memory, which is
/// an integration seam rather than an end-to-end one, so this class sits with the other probe
/// hosts.
/// </para>
/// <para>
/// What a browser proves is in <c>TerminalJourneyTests</c>: the shell loads, connects, and shows
/// the banner. What is left here is what a browser cannot tell the suite: the document order of
/// the vendored scripts, the media type of each asset, the control message names the client
/// matches on, and the 404 for a path that is not there. The stylesheet's own rules are not
/// asserted, because a journey that refits the terminal fails without them.
/// </para>
/// </remarks>
[Collection(TestCollections.Sqlite)]
[Trait("Suite", "Integration")]
[Trait("Speed", "Fast")]
public class StaticSiteTests : IClassFixture<StaticSiteServerFactory>
{
    private readonly StaticSiteServerFactory _factory;

    public StaticSiteTests(StaticSiteServerFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task RootServesTheShell()
    {
        using HttpClient client = _factory.CreateClient();

        using HttpResponseMessage response = await client.GetAsync("/", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);

        string html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        Assert.Contains("<title>RotMud</title>", html, StringComparison.Ordinal);
        // The stylesheet is linked by absolute path so the shell renders under any base path.
        Assert.Contains("href=\"/style.css\"", html, StringComparison.Ordinal);
        // The client mounts into this element, so it has to be in the served document, not built
        // later by script that a pre-client milestone does not ship.
        Assert.Contains("id=\"terminal\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RootLoadsTheVendoredTerminalInOrder()
    {
        using HttpClient client = _factory.CreateClient();

        string html = await client.GetStringAsync("/", TestContext.Current.CancellationToken);

        // Order matters: the deferred scripts run in document order, so xterm has to be defined
        // before the addons load and both before the client that constructs them.
        int emulator = html.IndexOf("/vendor/xterm/xterm.js", StringComparison.Ordinal);
        int fit = html.IndexOf("/vendor/xterm/addon-fit.js", StringComparison.Ordinal);
        int webgl = html.IndexOf("/vendor/xterm/addon-webgl.js", StringComparison.Ordinal);
        int clientScript = html.IndexOf("/terminal.js", StringComparison.Ordinal);

        Assert.True(emulator >= 0, "the shell does not load xterm");
        Assert.True(emulator < fit && fit < webgl && webgl < clientScript, "the scripts are out of order");
        Assert.Contains("href=\"/vendor/xterm/xterm.css\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheClientScriptIsServed()
    {
        using HttpClient client = _factory.CreateClient();

        using HttpResponseMessage response = await client.GetAsync("/terminal.js", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/javascript", response.Content.Headers.ContentType?.MediaType);

        string script = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        Assert.Contains("window.rotmud", script, StringComparison.Ordinal);
        // The WebGL renderer is optional, so the client has to survive its absence.
        Assert.Contains("WebglAddon", script, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/vendor/xterm/xterm.js", "text/javascript")]
    [InlineData("/vendor/xterm/addon-fit.js", "text/javascript")]
    [InlineData("/vendor/xterm/addon-webgl.js", "text/javascript")]
    [InlineData("/vendor/xterm/xterm.css", "text/css")]
    [InlineData("/style.css", "text/css")]
    public async Task TheServedAssetsCarryTheRightMediaType(string path, string mediaType)
    {
        using HttpClient client = _factory.CreateClient();

        using HttpResponseMessage response = await client.GetAsync(path, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(mediaType, response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task TheClientSpeaksTheDocumentedMessageNames()
    {
        using HttpClient client = _factory.CreateClient();

        string script = await client.GetStringAsync("/terminal.js", TestContext.Current.CancellationToken);

        // Every control message in docs/protocol/websocket.md has a name the other side matches on,
        // so a rename on one side and not the other is silent until a browser is opened.
        Assert.Contains("\"client.hello\"", script, StringComparison.Ordinal);
        Assert.Contains("\"client.resize\"", script, StringComparison.Ordinal);
        Assert.Contains("\"client.pong\"", script, StringComparison.Ordinal);
        Assert.Contains("case \"server.hello\"", script, StringComparison.Ordinal);
        Assert.Contains("case \"server.echo\"", script, StringComparison.Ordinal);
        Assert.Contains("case \"server.ping\"", script, StringComparison.Ordinal);
        Assert.Contains("case \"server.error\"", script, StringComparison.Ordinal);

        // A browser sends a string as a text frame and the server reads text as player input, so
        // control JSON has to be encoded to bytes to stay a binary frame.
        Assert.Contains("new TextEncoder().encode(JSON.stringify(message))", script, StringComparison.Ordinal);
        Assert.Contains("/ws", script, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheClientHidesTypedInputWhileTheServerSaysTo()
    {
        using HttpClient client = _factory.CreateClient();

        string script = await client.GetStringAsync("/terminal.js", TestContext.Current.CancellationToken);

        // The server never echoes, so masking is the client's whole job: the flag comes from
        // server.echo, and every path that would draw or replay the line consults it.
        Assert.Contains("session.masked = message.mask === true", script, StringComparison.Ordinal);
        Assert.Contains("if (session.masked) {", script, StringComparison.Ordinal);
        // A secret must not be replayed from history on the next command line.
        Assert.Contains("text.length > 0 && !session.masked", script, StringComparison.Ordinal);
    }

    [Fact]
    public async Task IndexIsReachableByItsOwnName()
    {
        using HttpClient client = _factory.CreateClient();

        using HttpResponseMessage response = await client.GetAsync("/index.html", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task AnUnknownPathIsNotServed()
    {
        using HttpClient client = _factory.CreateClient();

        using HttpResponseMessage response = await client.GetAsync("/no-such-page.html", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
