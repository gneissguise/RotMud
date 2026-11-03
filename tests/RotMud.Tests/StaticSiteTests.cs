using System.Net;

namespace RotMud.Tests;

/// <summary>
/// The static shell: what the browser asks for before any client code exists.
/// </summary>
/// <remarks>
/// The host here holds no areas, so these probes are about file serving and nothing else. They
/// run against <c>wwwroot</c> through the real pipeline rather than reading the files from disk,
/// because the question is whether <c>UseDefaultFiles</c> and <c>UseStaticFiles</c> answer a
/// browser, not whether the markup exists in the repository.
/// </remarks>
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

        using HttpResponseMessage response = await client.GetAsync("/");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);

        string html = await response.Content.ReadAsStringAsync();

        Assert.Contains("<title>RotMud</title>", html, StringComparison.Ordinal);
        // The stylesheet is linked by absolute path so the shell renders under any base path.
        Assert.Contains("href=\"/style.css\"", html, StringComparison.Ordinal);
        // The client mounts into this element, so it has to be in the served document, not built
        // later by script that a pre-client milestone does not ship.
        Assert.Contains("id=\"terminal\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task IndexIsReachableByItsOwnName()
    {
        using HttpClient client = _factory.CreateClient();

        using HttpResponseMessage response = await client.GetAsync("/index.html");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task StylesheetIsServed()
    {
        using HttpClient client = _factory.CreateClient();

        using HttpResponseMessage response = await client.GetAsync("/style.css");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/css", response.Content.Headers.ContentType?.MediaType);

        string css = await response.Content.ReadAsStringAsync();

        Assert.Contains("--font:", css, StringComparison.Ordinal);
        Assert.Contains(".terminal", css, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnUnknownPathIsNotServed()
    {
        using HttpClient client = _factory.CreateClient();

        using HttpResponseMessage response = await client.GetAsync("/no-such-page.html");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
