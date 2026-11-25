using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Xunit.Abstractions;

namespace RotMud.Tests.E2E.Browser;

/// <summary>
/// The browser as a player: load the shell, log in, read the terminal, page through help, resize,
/// reconnect, and do the same on a phone-sized viewport.
/// </summary>
/// <remarks>
/// <para>
/// These are the only probes that execute <c>wwwroot/terminal.js</c>. Every other end-to-end case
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
    private const int Timeout = 20_000;

    private static readonly Regex PromptAtCursor = new(@"^<\d+hp \d+m \d+mv> ?$");

    private const string FindInBuffer = """
        needle => {
            const terminal = window.rotmud && window.rotmud.terminal;
            if (!terminal) {
                return false;
            }

            const buffer = terminal.buffer.active;

            for (let index = 0; index < buffer.length; index++) {
                const line = buffer.getLine(index);

                if (line && line.translateToString(true).includes(needle)) {
                    return true;
                }
            }

            return false;
        }
        """;

    private const string CursorText = """
        () => {
            const buffer = window.rotmud.terminal.buffer.active;
            const line = buffer.getLine(buffer.baseY + buffer.cursorY);

            return line ? line.translateToString(true) : "";
        }
        """;

    private const string CursorColumn = """
        () => window.rotmud.terminal.buffer.active.cursorX
        """;

    private const string Dimensions = """
        () => [window.rotmud.terminal.cols, window.rotmud.terminal.rows]
        """;

    private const string PromptAtCursorCheck = """
        () => {
            const terminal = window.rotmud && window.rotmud.terminal;
            if (!terminal) {
                return false;
            }

            const buffer = terminal.buffer.active;
            const line = buffer.getLine(buffer.baseY + buffer.cursorY);
            const text = line ? line.translateToString(true) : "";

            return /^<\d+hp \d+m \d+mv> ?$/.test(text);
        }
        """;

    private const string CharacterCount = """
        () => {
            const terminal = window.rotmud.terminal;
            const buffer = terminal.buffer.active;
            let total = 0;

            for (let index = 0; index < buffer.length; index++) {
                const line = buffer.getLine(index);

                if (line) {
                    total += line.translateToString(true).length;
                }
            }

            return total;
        }
        """;

    private const string DistinctColours = """
        () => {
            const terminal = window.rotmud.terminal;
            const buffer = terminal.buffer.active;
            const colours = new Set();

            for (let y = 0; y < buffer.length; y++) {
                const line = buffer.getLine(y);

                if (!line) {
                    continue;
                }

                for (let x = 0; x < line.length; x++) {
                    const cell = line.getCell(x);

                    if (cell && !cell.isFgDefault()) {
                        colours.add(`${cell.getFgColorMode()}:${cell.getFgColor()}`);
                    }
                }
            }

            return colours.size;
        }
        """;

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
        await using Journey journey = await OpenAsync(_fixture.NewContextAsync());

        Assert.Equal("online", await StateAsync(journey.Page));

        // "online" means the socket opened, which happens before the server's first line is drawn,
        // so the buffer is waited for rather than sampled: a one-shot read here failed about one run
        // in five on a machine whose first frame landed after the state changed.
        await Terminal.WaitForTextAsync(journey.Page, "Welcome to RotMud");
        await Terminal.WaitForTextAsync(journey.Page, "By what name do you wish to be known?");

        // The login prompt is the last thing the server sends, so the cursor has to be on it rather
        // than on a fresh line below it.
        string cursor = await Terminal.CursorTextAsync(journey.Page);

        Assert.EndsWith("By what name do you wish to be known?", cursor.TrimEnd(), StringComparison.Ordinal);

        journey.AssertNoLoadFailures();
    }

    [BrowserFact]
    public async Task PasswordIsMaskedAndThePromptEndsTheActiveLine()
    {
        await using Journey journey = await OpenAsync(_fixture.NewContextAsync());
        const string password = "zebra-hunter-2-sword";

        await LoginAsync(journey.Page, "maskling", password);

        Assert.False(
            await Terminal.ContainsAsync(journey.Page, password),
            "the password reached the terminal buffer");

        string row = await Terminal.CursorTextAsync(journey.Page);
        int column = await Terminal.CursorColumnAsync(journey.Page);

        _output.WriteLine($"cursor row: '{row}' at column {column}");

        Assert.Matches(PromptAtCursor, row);
        // The cursor sits one cell past the prompt's last character, which is a space.
        Assert.Equal(row.TrimEnd().Length + 1, column);
    }

    [BrowserFact]
    public async Task AnsiColourReachesTheScreen()
    {
        await using Journey journey = await OpenAsync(_fixture.NewContextAsync());

        await LoginAsync(journey.Page, "tinter", "zebra-hunter-2-sword");
        await SubmitAsync(journey.Page, "look");
        await Terminal.WaitForPromptAsync(journey.Page);

        int colours = await Terminal.DistinctColoursAsync(journey.Page);

        _output.WriteLine($"distinct foreground colours: {colours}");

        // The room title, the exits, and the mobile description arrive in different colours, and
        // a client that dropped the SGR sequences would leave every cell on the default.
        Assert.True(colours >= 3, $"only {colours} foreground colours reached the terminal");
    }

    [BrowserFact]
    public async Task PagerAdvancesOnABlankLineAndQuitsOnAWord()
    {
        await using Journey journey = await OpenAsync(_fixture.NewContextAsync());

        await LoginAsync(journey.Page, "pagerling", "zebra-hunter-2-sword");
        await SubmitAsync(journey.Page, "help");
        await Terminal.WaitForPromptAsync(journey.Page);

        long first = await Terminal.CharacterCountAsync(journey.Page);

        // A blank line is the pager's "next page", which only works if the client sends it.
        await journey.Page.Keyboard.PressAsync("Enter");
        await Terminal.WaitForCharacterCountAboveAsync(journey.Page, first);
        await Terminal.WaitForPromptAsync(journey.Page);

        long second = await Terminal.CharacterCountAsync(journey.Page);

        _output.WriteLine($"first page {first} characters, second page {second}");

        Assert.True(second > first, "the blank line did not advance the page");

        // A word cancels the rest, and the line that cancelled it is consumed, so the next command
        // is the first thing the interpreter sees again.
        await SubmitAsync(journey.Page, "q");
        await Terminal.WaitForPromptAsync(journey.Page);
        await SubmitAsync(journey.Page, "score");
        await Terminal.WaitForTextAsync(journey.Page, "Level");

        journey.AssertNoLoadFailures();
    }

    [BrowserFact]
    public async Task ResizeRefitsTheTerminal()
    {
        await using Journey journey = await OpenAsync(_fixture.NewContextAsync(1280, 800));

        await LoginAsync(journey.Page, "resizler", "zebra-hunter-2-sword");
        int[] wide = await Terminal.DimensionsAsync(journey.Page);

        await journey.Page.SetViewportSizeAsync(600, 400);
        await journey.Page.WaitForFunctionAsync(
            "columns => window.rotmud.terminal.cols < columns",
            wide[0],
            new PageWaitForFunctionOptions { Timeout = Timeout });

        int[] narrow = await Terminal.DimensionsAsync(journey.Page);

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
        await using Journey journey = await OpenAsync(_fixture.NewContextAsync());

        await LoginAsync(journey.Page, "rejoiner", "zebra-hunter-2-sword");

        await journey.Page.Locator("#disconnect").ClickAsync();
        await WaitForStateAsync(journey.Page, "offline");
        Assert.Equal("disconnected", await journey.Page.Locator("#connection").TextContentAsync());

        await journey.Page.Locator("#reconnect").ClickAsync();
        await WaitForStateAsync(journey.Page, "online");

        // The prompt is at the end of the buffer, so a match here is the new session's name prompt
        // rather than the first login's copy in the scrollback.
        await journey.Page.WaitForFunctionAsync(
            """
            () => {
                const buffer = window.rotmud.terminal.buffer.active;
                const line = buffer.getLine(buffer.baseY + buffer.cursorY);

                return line !== null
                    && line.translateToString(true).trimEnd().endsWith("By what name do you wish to be known?");
            }
            """,
            null,
            new PageWaitForFunctionOptions { Timeout = Timeout });

        journey.AssertNoLoadFailures();
    }

    [BrowserFact]
    public async Task MobileViewportKeepsTheTerminalUsable()
    {
        await using Journey journey = await OpenAsync(_fixture.NewContextAsync(390, 844, mobile: true));

        Assert.True(
            await journey.Page.EvaluateAsync<bool>(
                "() => document.documentElement.scrollWidth <= window.innerWidth + 1"),
            "the page scrolls sideways on a phone viewport");

        int[] grid = await Terminal.DimensionsAsync(journey.Page);

        _output.WriteLine($"mobile grid {grid[0]}x{grid[1]}");

        Assert.True(grid[0] >= 20, $"only {grid[0]} columns on a phone viewport");
        Assert.True(grid[1] >= 10, $"only {grid[1]} rows on a phone viewport");

        await LoginAsync(journey.Page, "phoneling", "zebra-hunter-2-sword");

        Assert.True(await Terminal.CursorHasPromptAsync(journey.Page));
        journey.AssertNoLoadFailures();
    }

    private async Task<Journey> OpenAsync(Task<IBrowserContext> pending)
    {
        IBrowserContext context = await pending;
        IPage page = await context.NewPageAsync();
        Journey journey = new(context, page);

        page.PageError += (_, error) => journey.PageErrors.Add(error);
        page.Console += (_, message) =>
        {
            if (string.Equals(message.Type, "error", StringComparison.Ordinal))
            {
                journey.ConsoleErrors.Add(message.Text);
            }
        };
        page.Response += (_, response) =>
        {
            if (response.Status >= 400 && !response.Url.EndsWith("favicon.ico", StringComparison.Ordinal))
            {
                journey.FailedRequests.Add($"{response.Status} {response.Url}");
            }
        };

        await page.GotoAsync(_fixture.Server.BaseAddress, new PageGotoOptions { WaitUntil = WaitUntilState.Load });
        await page.WaitForFunctionAsync(
            "() => Boolean(window.rotmud && window.rotmud.terminal)",
            null,
            new PageWaitForFunctionOptions { Timeout = Timeout });
        await WaitForStateAsync(page, "online");

        return journey;
    }

    private static Task<string> StateAsync(IPage page) =>
        page.EvaluateAsync<string>("() => document.getElementById('connection').dataset.state");

    private static Task WaitForStateAsync(IPage page, string state) =>
        page.WaitForFunctionAsync(
            """
            wanted => {
                const element = document.getElementById("connection");

                return element !== null && element.dataset.state === wanted;
            }
            """,
            state,
            new PageWaitForFunctionOptions { Timeout = Timeout });

    private static async Task LoginAsync(IPage page, string name, string password)
    {
        await Terminal.WaitForTextAsync(page, "By what name do you wish to be known?");
        await SubmitAsync(page, name);
        await Terminal.WaitForTextAsync(page, "Password:");
        await SubmitAsync(page, password);
        await Terminal.WaitForTextAsync(page, "Welcome, ");
    }

    private static async Task SubmitAsync(IPage page, string line)
    {
        await page.EvaluateAsync("() => window.rotmud.terminal.focus()");
        await page.Keyboard.TypeAsync(line);
        await page.Keyboard.PressAsync("Enter");
    }

    private static class Terminal
    {
        public static Task WaitForTextAsync(IPage page, string needle) =>
            page.WaitForFunctionAsync(
                FindInBuffer,
                needle,
                new PageWaitForFunctionOptions { Timeout = Timeout });

        public static Task WaitForPromptAsync(IPage page) =>
            page.WaitForFunctionAsync(
                PromptAtCursorCheck,
                null,
                new PageWaitForFunctionOptions { Timeout = Timeout });

        public static async Task<bool> ContainsAsync(IPage page, string needle) =>
            await page.EvaluateAsync<bool>(FindInBuffer, needle);

        public static async Task<bool> CursorHasPromptAsync(IPage page) =>
            await page.EvaluateAsync<bool>(PromptAtCursorCheck);

        public static Task<string> CursorTextAsync(IPage page) =>
            page.EvaluateAsync<string>(CursorText);

        public static Task<int> CursorColumnAsync(IPage page) =>
            page.EvaluateAsync<int>(CursorColumn);

        public static Task<int[]> DimensionsAsync(IPage page) =>
            page.EvaluateAsync<int[]>(Dimensions);

        public static Task<long> CharacterCountAsync(IPage page) =>
            page.EvaluateAsync<long>(CharacterCount);

        public static Task WaitForCharacterCountAboveAsync(IPage page, long count) =>
            page.WaitForFunctionAsync(
                """
                threshold => {
                    const terminal = window.rotmud.terminal;
                    const buffer = terminal.buffer.active;
                    let total = 0;

                    for (let index = 0; index < buffer.length; index++) {
                        const line = buffer.getLine(index);

                        if (line) {
                            total += line.translateToString(true).length;
                        }
                    }

                    return total > threshold;
                }
                """,
                count,
                new PageWaitForFunctionOptions { Timeout = Timeout });

        public static Task<int> DistinctColoursAsync(IPage page) =>
            page.EvaluateAsync<int>(DistinctColours);
    }

    private sealed class Journey : IAsyncDisposable
    {
        private readonly IBrowserContext _context;

        public Journey(IBrowserContext context, IPage page)
        {
            _context = context;
            Page = page;
        }

        public IPage Page { get; }

        public List<string> PageErrors { get; } = [];

        public List<string> ConsoleErrors { get; } = [];

        public List<string> FailedRequests { get; } = [];

        public void AssertNoLoadFailures()
        {
            Assert.Empty(PageErrors);
            Assert.Empty(ConsoleErrors);
            Assert.Empty(FailedRequests);
        }

        public ValueTask DisposeAsync() => _context.DisposeAsync();
    }
}
