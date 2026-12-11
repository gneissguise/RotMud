using System.Text.RegularExpressions;
using Microsoft.Playwright;
using RotMud.Tests.E2E.Browser;

namespace RotMud.Tests.E2E.Journeys;

/// <summary>
/// The browser as a player: load the shell, log in, read the terminal, page through help, resize,
/// reconnect, and do the same on a phone-sized viewport.
/// </summary>
/// <remarks>
/// <para>
/// These are the only probes that execute <c>content/wwwroot/terminal.js</c>. Every other end-to-end case
/// speaks the protocol directly, so the line editor, the masking, the prompt repaint, and the
/// frame fit had no automated check until here.
/// </para>
/// <para>
/// The assertions read xterm's own buffer rather than a screenshot: a cell's colour, the cursor
/// row, and the text of every line are the same facts a player sees, and they produce a message a
/// failure can be read from.
/// </para>
/// </remarks>
[Collection(TestCollections.Browser)]
[Trait("Suite", "E2E")]
[Trait("Speed", "Slow")]
public class TerminalJourneyTests : IClassFixture<BrowserFixture>
{
    private static readonly Regex PromptAtCursor = new(@"^<\d+hp \d+m \d+mv> ?$");

    private readonly BrowserFixture _fixture;
    private readonly ITestOutputHelper _output;

    public TerminalJourneyTests(BrowserFixture fixture, ITestOutputHelper output)
    {
        _fixture = fixture;
        _output = output;
    }

    [BrowserFact]
    public async Task ShellLoadsConnectsAndShowsTheBanner()
    {
        await using BrowserJourney journey = await BrowserJourney.OpenAsync(_fixture.Server.BaseAddress, _fixture.NewContextAsync());

        Assert.Equal("online", await journey.StateAsync());

        // "online" means the socket opened, which happens before the server's first line is drawn,
        // so the buffer is waited for rather than sampled: a one-shot read here failed about one run
        // in five on a machine whose first frame landed after the state changed.
        await BrowserJourney.Terminal.WaitForTextAsync(journey.Page, "Welcome to RotMud");
        await BrowserJourney.Terminal.WaitForTextAsync(journey.Page, "What name do you wish to use?");

        // The login prompt is the last thing the server sends, so the cursor has to be on it rather
        // than on a fresh line below it.
        string cursor = await BrowserJourney.Terminal.CursorTextAsync(journey.Page);

        Assert.EndsWith("What name do you wish to use?", cursor.TrimEnd(), StringComparison.Ordinal);

        journey.AssertNoLoadFailures();
    }

    [BrowserFact]
    public async Task PasswordIsMaskedAndThePromptEndsTheActiveLine()
    {
        await using BrowserJourney journey = await BrowserJourney.OpenAsync(_fixture.Server.BaseAddress, _fixture.NewContextAsync());
        const string password = "zebra-hunter-2-sword";

        await journey.CreateCharacterAsync("maskling", password);

        Assert.False(
            await BrowserJourney.Terminal.ContainsAsync(journey.Page, password),
            "the password reached the terminal buffer");

        string row = await BrowserJourney.Terminal.CursorTextAsync(journey.Page);
        int column = await BrowserJourney.Terminal.CursorColumnAsync(journey.Page);

        _output.WriteLine($"cursor row: '{row}' at column {column}");

        Assert.Matches(PromptAtCursor, row);
        // The cursor sits one cell past the prompt's last character, which is a space.
        Assert.Equal(row.TrimEnd().Length + 1, column);
    }

    [BrowserFact]
    public async Task AnsiColourReachesTheScreen()
    {
        await using BrowserJourney journey = await BrowserJourney.OpenAsync(_fixture.Server.BaseAddress, _fixture.NewContextAsync());

        await journey.CreateCharacterAsync("tinter", "zebra-hunter-2-sword");
        await journey.SubmitAsync("look");
        await BrowserJourney.Terminal.WaitForPromptAsync(journey.Page);

        int colours = await BrowserJourney.Terminal.DistinctColoursAsync(journey.Page);

        _output.WriteLine($"distinct foreground colours: {colours}");

        // The room title, the exits, and the mobile description arrive in different colours, and
        // a client that dropped the SGR sequences would leave every cell on the default.
        Assert.True(colours >= 3, $"only {colours} foreground colours reached the terminal");
    }

    [BrowserFact]
    public async Task PagerAdvancesOnABlankLineAndQuitsOnAWord()
    {
        await using BrowserJourney journey = await BrowserJourney.OpenAsync(_fixture.Server.BaseAddress, _fixture.NewContextAsync());

        await journey.CreateCharacterAsync("pagerling", "zebra-hunter-2-sword");
        await journey.SubmitAsync("help");
        await BrowserJourney.Terminal.WaitForPromptAsync(journey.Page);

        long first = await BrowserJourney.Terminal.CharacterCountAsync(journey.Page);

        // A blank line is the pager's "next page", which only works if the client sends it.
        await journey.Page.Keyboard.PressAsync("Enter");
        await BrowserJourney.Terminal.WaitForCharacterCountAboveAsync(journey.Page, first);
        await BrowserJourney.Terminal.WaitForPromptAsync(journey.Page);

        long second = await BrowserJourney.Terminal.CharacterCountAsync(journey.Page);

        _output.WriteLine($"first page {first} characters, second page {second}");

        Assert.True(second > first, "the blank line did not advance the page");

        // A word cancels the rest, and the line that cancelled it is consumed, so the next command
        // is the first thing the interpreter sees again.
        await journey.SubmitAsync("q");
        await BrowserJourney.Terminal.WaitForPromptAsync(journey.Page);
        await journey.SubmitAsync("score");
        await BrowserJourney.Terminal.WaitForTextAsync(journey.Page, "Level");

        journey.AssertNoLoadFailures();
    }

    [BrowserFact]
    public async Task ResizeRefitsTheTerminal()
    {
        await using BrowserJourney journey = await BrowserJourney.OpenAsync(_fixture.Server.BaseAddress, _fixture.NewContextAsync(1280, 800));

        await journey.CreateCharacterAsync("resizler", "zebra-hunter-2-sword");
        int[] wide = await BrowserJourney.Terminal.DimensionsAsync(journey.Page);

        await journey.Page.SetViewportSizeAsync(600, 400);
        await journey.Page.WaitForFunctionAsync(
            "columns => window.rotmud.terminal.cols < columns",
            wide[0],
            new PageWaitForFunctionOptions { Timeout = BrowserJourney.Timeout });

        int[] narrow = await BrowserJourney.Terminal.DimensionsAsync(journey.Page);

        _output.WriteLine($"{wide[0]}x{wide[1]} became {narrow[0]}x{narrow[1]}");

        Assert.True(narrow[0] < wide[0], "the terminal did not narrow");
        Assert.True(narrow[1] < wide[1], "the terminal did not shorten");
        Assert.True(
            await journey.Page.EvaluateAsync<bool>(
                "() => document.getElementById('terminal').getBoundingClientRect().right <= window.innerWidth + 1"),
            "the terminal hangs past the viewport");

        journey.AssertNoLoadFailures();
    }

    [BrowserFact]
    public async Task ReconnectRestoresTheLoginPrompt()
    {
        await using BrowserJourney journey = await BrowserJourney.OpenAsync(_fixture.Server.BaseAddress, _fixture.NewContextAsync());

        await journey.CreateCharacterAsync("rejoiner", "zebra-hunter-2-sword");

        await journey.Page.Locator("#disconnect").ClickAsync();
        await BrowserJourney.WaitForStateAsync(journey.Page, "offline");
        Assert.Equal("disconnected", await journey.Page.Locator("#connection").TextContentAsync());

        await journey.Page.Locator("#reconnect").ClickAsync();
        await BrowserJourney.WaitForStateAsync(journey.Page, "online");

        // The prompt is at the end of the buffer, so a match here is the new session's name prompt
        // rather than the first login's copy in the scrollback.
        await journey.Page.WaitForFunctionAsync(
            """
            () => {
                const buffer = window.rotmud.terminal.buffer.active;
                const line = buffer.getLine(buffer.baseY + buffer.cursorY);

                return line !== null
                    && line.translateToString(true).trimEnd().endsWith("What name do you wish to use?");
            }
            """,
            null,
            new PageWaitForFunctionOptions { Timeout = BrowserJourney.Timeout });

        journey.AssertNoLoadFailures();
    }

    [BrowserFact]
    public async Task MobileViewportKeepsTheTerminalUsable()
    {
        await using BrowserJourney journey = await BrowserJourney.OpenAsync(_fixture.Server.BaseAddress, _fixture.NewContextAsync(390, 844, mobile: true));

        Assert.True(
            await journey.Page.EvaluateAsync<bool>(
                "() => document.documentElement.scrollWidth <= window.innerWidth + 1"),
            "the page scrolls sideways on a phone viewport");

        int[] grid = await BrowserJourney.Terminal.DimensionsAsync(journey.Page);

        _output.WriteLine($"mobile grid {grid[0]}x{grid[1]}");

        Assert.True(grid[0] >= 20, $"only {grid[0]} columns on a phone viewport");
        Assert.True(grid[1] >= 10, $"only {grid[1]} rows on a phone viewport");

        await journey.CreateCharacterAsync("phoneling", "zebra-hunter-2-sword");

        Assert.True(await BrowserJourney.Terminal.CursorHasPromptAsync(journey.Page));
        journey.AssertNoLoadFailures();
    }
}
