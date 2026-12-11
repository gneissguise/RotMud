using Microsoft.Playwright;
using RotMud.TestKit.Infrastructure;

namespace RotMud.Tests.E2E.Journeys;

/// <summary>
/// One browser context driving the served client, plus the helpers every journey needs: open the
/// shell, wait for a state or a line of text, log in, and read xterm's own buffer.
/// </summary>
/// <remarks>
/// <para>
/// The assertions read the terminal's buffer rather than a screenshot. A cell's colour, the cursor
/// row, and the text of every line are the same facts a player sees, and a failure names the fact
/// rather than pointing at an image.
/// </para>
/// <para>
/// This is a fixture over Playwright rather than a test class, which is why it lives beside the
/// journeys instead of in <c>RotMud.TestKit</c>: the kit is referenced by four projects that have no
/// browser and no reason to carry the driver.
/// </para>
/// </remarks>
public sealed class BrowserJourney : IAsyncDisposable
{
    /// <summary>How long any single wait is given.</summary>
    public const int Timeout = 20_000;

    /// <summary>Pause between a blank line and the check that reads the buffer back.</summary>
    private static readonly TimeSpan MotdPollDelay = TimeSpan.FromMilliseconds(150);

    public BrowserJourney(IBrowserContext context, IPage page)
    {
        Context = context;
        Page = page;
    }

    public IBrowserContext Context { get; }

    public IPage Page { get; }

    public List<string> PageErrors { get; } = [];

    public List<string> ConsoleErrors { get; } = [];

    public List<string> FailedRequests { get; } = [];

    /// <summary>Opens the shell on a fresh context and waits for the socket to come up.</summary>
    /// <param name="baseAddress">Server address, as <c>BrowserServer.BaseAddress</c> gives it.</param>
    /// <param name="pending">A context from the fixture, awaited here.</param>
    /// <returns>The journey, disposed with the context.</returns>
    public static async Task<BrowserJourney> OpenAsync(string baseAddress, Task<IBrowserContext> pending)
    {
        IBrowserContext context = await pending;
        IPage page = await context.NewPageAsync();
        BrowserJourney journey = new(context, page);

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

        await page.GotoAsync(baseAddress, new PageGotoOptions { WaitUntil = WaitUntilState.Load });
        await page.WaitForFunctionAsync(
            "() => Boolean(window.rotmud && window.rotmud.terminal)",
            null,
            new PageWaitForFunctionOptions { Timeout = Timeout });
        try
        {
            await WaitForStateAsync(page, "online");
        }
        catch (TimeoutException)
        {
            // A socket that never opens leaves nothing to assert on, so the state the client did
            // reach and what the page reported are the whole diagnosis.
            string state = await page.EvaluateAsync<string>(
                "() => { const element = document.getElementById('connection'); return element ? element.dataset.state : 'no-element'; }");

            string[] lines = (await Terminal.TextAsync(page))
                .Split('\n')
                .Where(line => line.Trim().Length > 0)
                .TakeLast(6)
                .ToArray();

            Assert.Fail(
                $"the client never reached online; it stayed '{state}'. Buffer tail:\n{string.Join('\n', lines)}\n"
                + $"page errors: [{string.Join(" | ", journey.PageErrors)}] "
                + $"console errors: [{string.Join(" | ", journey.ConsoleErrors)}] "
                + $"failed requests: [{string.Join(" | ", journey.FailedRequests)}]");
        }

        return journey;
    }

    /// <summary>Sends one line to the game, as a player typing it would.</summary>
    /// <param name="line">Line to send.</param>
    /// <returns>A task that completes when Enter has been pressed.</returns>
    public async Task SubmitAsync(string line)
    {
        await Page.EvaluateAsync("() => window.rotmud.terminal.focus()");
        await Page.Keyboard.TypeAsync(line);
        await Page.Keyboard.PressAsync("Enter");
    }

    /// <summary>Signs in with an existing account and waits for the game prompt.</summary>
    /// <param name="name">Account name.</param>
    /// <param name="password">Account password.</param>
    /// <returns>A task that completes once the game prompt is drawn.</returns>
    public async Task LoginAsync(string name, string password)
    {
        await Terminal.WaitForTextAsync(Page, "What name do you wish to use?");
        await SubmitAsync(name);
        await Terminal.WaitForTextAsync(Page, "Password:");
        await SubmitAsync(password);
        await FinishLoginAsync();
    }

    /// <summary>Creates a character through the real creation states and waits for the prompt.</summary>
    /// <param name="name">Name nobody has taken on this host.</param>
    /// <param name="password">Password to set.</param>
    /// <returns>A task that completes once the game prompt is drawn.</returns>
    /// <remarks>
    /// A name the store has never seen is confirmed and then walked through the password, race, sex,
    /// class, alignment, and weapon prompts, so a journey that wants a fresh character answers all
    /// of them. The prompts come from <see cref="LoginHandshake.DirectCreation"/> so the browser and
    /// the socket tests agree on the order.
    /// </remarks>
    public async Task CreateCharacterAsync(string name, string password)
    {
        await Terminal.WaitForTextAsync(Page, "What name do you wish to use?");
        await SubmitAsync(name);

        foreach (LoginHandshake.Step step in LoginHandshake.DirectCreation(password))
        {
            try
            {
                await Terminal.WaitForTextAsync(Page, step.Prompt);
            }
            catch (TimeoutException)
            {
                // A bare timeout says only that a wait expired; the prompt names the state that
                // never arrived.
                await AssertShowsAsync(
                    step.Prompt,
                    $"the creation walk reached no prompt for '{step.Prompt}'");
                throw;
            }

            await SubmitAsync(step.Answer);
        }

        await FinishLoginAsync();
    }

    /// <summary>
    /// Acknowledges the message of the day and waits for the game prompt, which is the state the
    /// server reaches once the acknowledgement is received.
    /// </summary>
    /// <returns>A task that completes once the prompt is drawn.</returns>
    /// <remarks>
    /// Every login prints the message of the day before the greeting (<c>comm.c:2566-2588</c>), and
    /// the pager takes a line per screen. A blank line is what both the pager and the
    /// acknowledgement consume, and a blank line in play is ignored, so pressing Enter until the
    /// greeting is in the buffer converges whichever of the two is waiting.
    /// </remarks>
    public async Task FinishLoginAsync()
    {
        // Wait for the message of the day before typing: the credential check is Argon2id and
        // completes off the pulse loop, and a blank line that arrives while it runs is read as
        // another password attempt. The rejection posted after the success would send the session
        // back to the name prompt.
        try
        {
            await Terminal.WaitForAnyAsync(
                Page,
                LoginHandshake.MotdPagerPrompt,
                LoginHandshake.WelcomeLine);
        }
        catch (TimeoutException)
        {
            await AssertShowsAsync(
                LoginHandshake.MotdPagerPrompt,
                "the password was accepted and the message of the day was drawn");
            throw;
        }

        for (int attempt = 0; attempt < LoginHandshake.MaxMotdPages; attempt++)
        {
            // The world is in when the prompt is under the cursor. The greeting is not the signal:
            // a narrow viewport wraps it, so its text is not one line to wait for.
            if (await Terminal.CursorHasPromptAsync(Page))
            {
                return;
            }

            await SubmitAsync("");
            await Task.Delay(MotdPollDelay);
        }

        await AssertShowsAsync(
            LoginHandshake.WelcomeLine,
            "a login always reaches the prompt once the message of the day is acknowledged");
    }

    /// <summary>Waits for a line, and fails with the buffer tail when it never arrives.</summary>
    /// <param name="needle">Text to wait for.</param>
    /// <param name="because">What the text proves, used as the failure message.</param>
    /// <returns>A task that completes once the text is in the buffer.</returns>
    /// <remarks>
    /// A bare timeout says only that a wait expired. The buffer is the interesting part: it shows
    /// what the server sent instead, which is usually enough to name the state the session was in.
    /// </remarks>
    public async Task AssertShowsAsync(string needle, string because)
    {
        try
        {
            await Terminal.WaitForTextAsync(Page, needle);
        }
        catch (TimeoutException)
        {
            // Blank rows trail the cursor, so only the lines that hold something are worth
            // printing.
            string[] lines = (await Terminal.TextAsync(Page))
                .Split('\n')
                .Where(line => line.Trim().Length > 0)
                .TakeLast(12)
                .ToArray();

            Assert.Fail(
                $"{because}: the buffer never contained \"{needle}\". Last lines:\n"
                + string.Join('\n', lines));
        }
    }

    /// <summary>Waits for the session to end, however the client reports it.</summary>
    /// <param name="farewell">Line the server sends when it closes politely.</param>
    /// <returns>A task that completes once the socket is gone or the farewell is drawn.</returns>
    /// <remarks>
    /// A quit is supposed to arrive as the farewell and then a normal close, and under a loaded
    /// machine the client can instead observe the socket going away without one and start its
    /// reconnect. Both are the session ending, which is what a journey that relogs needs to know,
    /// so this waits for either rather than pinning the polite path.
    /// </remarks>
    public Task WaitForSessionEndAsync(string farewell) =>
        Page.WaitForFunctionAsync(
            """
            say => {
                const element = document.getElementById("connection");

                if (!element || element.dataset.state !== "online") {
                    return true;
                }

                const terminal = window.rotmud && window.rotmud.terminal;

                if (!terminal) {
                    return false;
                }

                const buffer = terminal.buffer.active;

                for (let index = 0; index < buffer.length; index++) {
                    const line = buffer.getLine(index);

                    if (line && line.translateToString(true).includes(say)) {
                        return true;
                    }
                }

                return false;
            }
            """,
            farewell,
            new PageWaitForFunctionOptions { Timeout = Timeout });

    /// <summary>The connection state the status bar is showing.</summary>
    /// <returns>One of <c>idle</c>, <c>connecting</c>, <c>online</c>, or <c>offline</c>.</returns>
    public Task<string> StateAsync() =>
        Page.EvaluateAsync<string>("() => document.getElementById('connection').dataset.state");

    /// <summary>Waits for the status bar to reach a state.</summary>
    /// <param name="page">Page to read.</param>
    /// <param name="state">State to wait for.</param>
    /// <returns>A task that completes when the state is shown.</returns>
    public static Task WaitForStateAsync(IPage page, string state) =>
        page.WaitForFunctionAsync(
            """
            wanted => {
                const element = document.getElementById("connection");

                return element !== null && element.dataset.state === wanted;
            }
            """,
            state,
            new PageWaitForFunctionOptions { Timeout = Timeout });

    /// <summary>Asserts the page produced no error, console error, or failed request.</summary>
    public void AssertNoLoadFailures()
    {
        Assert.Empty(PageErrors);
        Assert.Empty(ConsoleErrors);
        Assert.Empty(FailedRequests);
    }

    public ValueTask DisposeAsync() => Context.DisposeAsync();

    /// <summary>Reads and waits on xterm's buffer, which is where a player's text lands.</summary>
    public static class Terminal
    {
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

        private const string FindAnyInBuffer = """
            needles => {
                const terminal = window.rotmud && window.rotmud.terminal;
                if (!terminal) {
                    return false;
                }

                const buffer = terminal.buffer.active;

                for (let index = 0; index < buffer.length; index++) {
                    const line = buffer.getLine(index);

                    if (!line) {
                        continue;
                    }

                    const text = line.translateToString(true);

                    if (needles.some(needle => text.includes(needle))) {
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

        /// <summary>Waits for a line containing the text.</summary>
        /// <param name="page">Page to read.</param>
        /// <param name="needle">Text to wait for.</param>
        /// <returns>A task that completes once the text is in the buffer.</returns>
        public static Task WaitForTextAsync(IPage page, string needle) =>
            page.WaitForFunctionAsync(
                FindInBuffer,
                needle,
                new PageWaitForFunctionOptions { Timeout = Timeout });

        /// <summary>Waits for any one of several lines to reach the buffer.</summary>
        /// <param name="page">Page to read.</param>
        /// <param name="needles">Lines to look for; the first to appear ends the wait.</param>
        /// <returns>A task that completes once one of the lines is drawn.</returns>
        /// <exception cref="TimeoutException">None of the lines arrived in time.</exception>
        public static Task WaitForAnyAsync(IPage page, params string[] needles) =>
            page.WaitForFunctionAsync(
                FindAnyInBuffer,
                needles,
                new PageWaitForFunctionOptions { Timeout = Timeout });

        /// <summary>Waits for the game prompt to be the line the cursor is on.</summary>
        /// <param name="page">Page to read.</param>
        /// <returns>A task that completes once the prompt is drawn.</returns>
        public static Task WaitForPromptAsync(IPage page) =>
            page.WaitForFunctionAsync(
                PromptAtCursorCheck,
                null,
                new PageWaitForFunctionOptions { Timeout = Timeout });

        /// <summary>Whether the buffer holds the text right now, without waiting.</summary>
        /// <param name="page">Page to read.</param>
        /// <param name="needle">Text to look for.</param>
        /// <returns>True when a line contains it.</returns>
        public static async Task<bool> ContainsAsync(IPage page, string needle) =>
            await page.EvaluateAsync<bool>(FindInBuffer, needle);

        /// <summary>Whether the cursor is on the game prompt.</summary>
        /// <param name="page">Page to read.</param>
        /// <returns>True when the prompt is under the cursor.</returns>
        public static async Task<bool> CursorHasPromptAsync(IPage page) =>
            await page.EvaluateAsync<bool>(PromptAtCursorCheck);

        /// <summary>The text of the line the cursor is on.</summary>
        /// <param name="page">Page to read.</param>
        /// <returns>The line, without trailing blanks.</returns>
        public static Task<string> CursorTextAsync(IPage page) =>
            page.EvaluateAsync<string>(CursorText);

        /// <summary>The cursor's column.</summary>
        /// <param name="page">Page to read.</param>
        /// <returns>Zero-based column.</returns>
        public static Task<int> CursorColumnAsync(IPage page) =>
            page.EvaluateAsync<int>(CursorColumn);

        /// <summary>The grid size in cells.</summary>
        /// <param name="page">Page to read.</param>
        /// <returns>Columns and rows.</returns>
        public static Task<int[]> DimensionsAsync(IPage page) =>
            page.EvaluateAsync<int[]>(Dimensions);

        /// <summary>How many characters the buffer holds.</summary>
        /// <param name="page">Page to read.</param>
        /// <returns>The total across every line.</returns>
        public static Task<long> CharacterCountAsync(IPage page) =>
            page.EvaluateAsync<long>(CharacterCount);

        /// <summary>Waits for the buffer to hold more characters than a count.</summary>
        /// <param name="page">Page to read.</param>
        /// <param name="count">Threshold to pass.</param>
        /// <returns>A task that completes when the buffer grew.</returns>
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

        /// <summary>Every line of the buffer, oldest first, for a case that has to read a menu.</summary>
        /// <param name="page">Page to read.</param>
        /// <returns>The buffer as text, one line per row.</returns>
        public static Task<string> TextAsync(IPage page) =>
            page.EvaluateAsync<string>(
                """
                () => {
                    const buffer = window.rotmud.terminal.buffer.active;
                    const lines = [];

                    for (let index = 0; index < buffer.length; index++) {
                        const line = buffer.getLine(index);

                        if (line) {
                            lines.push(line.translateToString(true));
                        }
                    }

                    return lines.join("\n");
                }
                """);

        /// <summary>How many distinct foreground colours reached the screen.</summary>
        /// <param name="page">Page to read.</param>
        /// <returns>The count of non-default foreground colours.</returns>
        public static Task<int> DistinctColoursAsync(IPage page) =>
            page.EvaluateAsync<int>(DistinctColours);
    }
}
