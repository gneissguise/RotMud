using Microsoft.Playwright;
using RotMud.Tests.E2E.Browser;
using Xunit.Abstractions;

namespace RotMud.Tests.E2E.Journeys;

/// <summary>
/// A new player, in a browser, from the first prompt to a character who exists: every creation state
/// is answered by typing into the terminal, and the character is still there on the second login.
/// </summary>
/// <remarks>
/// <para>
/// `LoginPersistenceTests` walks the same states over a descriptor, so what this class adds is the
/// client: the masked password the browser draws itself, the race, sex, class, and alignment prompts
/// a person answers by typing, and the creation menus, which are the only place a player chooses
/// from a list. The host keeps the stored authenticator, because a transient character would make
/// the relog meaningless.
/// </para>
/// <para>
/// The password is a phrase rather than a word so the masking check means something: if any path
/// echoes it, the whole phrase appears in the buffer. The first password the client asks for is the
/// credential check; an unused name passes it whatever is typed, and the creation states begin after
/// it with the password the character will keep.
/// </para>
/// </remarks>
[Collection(TestCollections.Browser)]
[Trait("Suite", "E2E")]
[Trait("Speed", "Slow")]
public class CharacterCreationTests : IClassFixture<StoredLoginBrowserFixture>
{
    private const string Password = "zebra-hunter-2-sword";

    private readonly StoredLoginBrowserFixture _fixture;
    private readonly ITestOutputHelper _output;

    public CharacterCreationTests(StoredLoginBrowserFixture fixture, ITestOutputHelper output)
    {
        _fixture = fixture;
        _output = output;
    }

    [BrowserFact]
    public async Task EveryCreationStateIsAnsweredAndTheCharacterSurvivesARelog()
    {
        // nanny upper-cases the first letter before it validates, so the prompts name the
        // capitalised form and the sheet carries it.
        const string Name = "Craftling";

        await using BrowserJourney journey = await BrowserJourney.OpenAsync(
            _fixture.Server.BaseAddress,
            _fixture.NewContextAsync());

        await BrowserJourney.Terminal.WaitForTextAsync(journey.Page, "By what name do you wish to be known?");
        await journey.SubmitAsync(Name);

        // The first password is the credential check, and an unused name passes it whatever is
        // typed: the authenticator answers NewCharacter and the creation states begin from there.
        await BrowserJourney.Terminal.WaitForTextAsync(journey.Page, "Password:");
        await journey.SubmitAsync(Password);

        await BrowserJourney.Terminal.WaitForTextAsync(journey.Page, $"Give me a password for {Name}:");
        await journey.SubmitAsync(Password);

        await BrowserJourney.Terminal.WaitForTextAsync(journey.Page, "Please retype password:");
        await journey.SubmitAsync(Password);

        // The password is masked, so it never reaches the buffer, whatever the flow did with it.
        Assert.False(
            await BrowserJourney.Terminal.ContainsAsync(journey.Page, Password),
            "the password reached the terminal buffer during creation");

        await BrowserJourney.Terminal.WaitForTextAsync(journey.Page, "The following races are available:");
        await journey.SubmitAsync("human");

        await BrowserJourney.Terminal.WaitForTextAsync(journey.Page, "What is your sex (M/F/N)?");
        await journey.SubmitAsync("f");

        await BrowserJourney.Terminal.WaitForTextAsync(journey.Page, "The following classes are available:");
        await journey.SubmitAsync("mage");

        await BrowserJourney.Terminal.WaitForTextAsync(journey.Page, "Which alignment (G/N/E)?");
        await journey.SubmitAsync("g");

        await BrowserJourney.Terminal.WaitForTextAsync(journey.Page, "Customize (Y/N)?");
        await journey.SubmitAsync("n");

        await BrowserJourney.Terminal.WaitForTextAsync(journey.Page, "Please pick a weapon from the following choices:");

        // The menu is filtered by the class's skills, so the case reads what was offered rather than
        // naming a weapon a mage may not be given.
        await journey.SubmitAsync(await FirstChoiceAsync(journey));

        await BrowserJourney.Terminal.WaitForTextAsync(journey.Page, $"Welcome, {Name}.");
        await BrowserJourney.Terminal.WaitForPromptAsync(journey.Page);

        // The sheet is the proof that the answers were taken rather than accepted and dropped: the
        // race, class, and sex the player chose are read back out of the character.
        await journey.SubmitAsync("score");
        await BrowserJourney.Terminal.WaitForTextAsync(journey.Page, "You have scored");
        await BrowserJourney.Terminal.WaitForPromptAsync(journey.Page);

        Assert.True(
            await BrowserJourney.Terminal.ContainsAsync(journey.Page, "Class:  mage"),
            "the class chosen during creation is not on the sheet");
        Assert.True(
            await BrowserJourney.Terminal.ContainsAsync(journey.Page, "Sex: female"),
            "the sex chosen during creation is not on the sheet");

        // Quitting ends the session, which is what writes the row the second login reads.
        await journey.SubmitAsync("quit");
        await journey.WaitForSessionEndAsync("Reality is attacking you!");

        await using BrowserJourney relog = await BrowserJourney.OpenAsync(
            _fixture.Server.BaseAddress,
            _fixture.NewContextAsync());

        await relog.LoginAsync(Name, Password);
        await relog.SubmitAsync("score");
        await BrowserJourney.Terminal.WaitForTextAsync(relog.Page, "You have scored");

        _output.WriteLine($"{Name} logged back in");

        Assert.True(
            await BrowserJourney.Terminal.ContainsAsync(relog.Page, "Class:  mage"),
            "the class did not survive the relog");
        relog.AssertNoLoadFailures();
    }

    /// <summary>Reads the first word the weapon menu offered below its header.</summary>
    /// <param name="journey">Journey to read.</param>
    /// <returns>The first offered name.</returns>
    private static async Task<string> FirstChoiceAsync(BrowserJourney journey)
    {
        const string Header = "choices:";

        string text = await BrowserJourney.Terminal.TextAsync(journey.Page);
        int header = text.LastIndexOf(Header, StringComparison.Ordinal);
        Assert.True(header >= 0, "the weapon menu has no header in the buffer");

        string[] offered =
        [
            .. text[(header + Header.Length)..]
                .Split(['\n'], StringSplitOptions.RemoveEmptyEntries)
                .Select(line => line.Trim())
                .Where(line => line.Length > 0 && !line.EndsWith('?')),
        ];

        Assert.NotEmpty(offered);

        return offered[0].Split(' ')[0];
    }

    [BrowserFact]
    public async Task ARefusedPasswordIsAskedForAgainWithoutLeavingThePrompt()
    {
        await using BrowserJourney journey = await BrowserJourney.OpenAsync(
            _fixture.Server.BaseAddress,
            _fixture.NewContextAsync());

        await BrowserJourney.Terminal.WaitForTextAsync(journey.Page, "By what name do you wish to be known?");
        await journey.SubmitAsync("refusee");

        await BrowserJourney.Terminal.WaitForTextAsync(journey.Page, "Password:");
        await journey.SubmitAsync(Password);

        await BrowserJourney.Terminal.WaitForTextAsync(journey.Page, "Give me a password for");
        await journey.SubmitAsync("abc");

        await BrowserJourney.Terminal.WaitForTextAsync(
            journey.Page,
            "Password must be at least five characters long.");

        // The retype prompt is never reached: the same question is asked again, and the client's
        // masked line editor is what a player would be looking at.
        await journey.SubmitAsync(Password);
        await BrowserJourney.Terminal.WaitForTextAsync(journey.Page, "Please retype password:");

        Assert.False(
            await BrowserJourney.Terminal.ContainsAsync(journey.Page, Password),
            "the password reached the terminal buffer");
        journey.AssertNoLoadFailures();
    }
}
