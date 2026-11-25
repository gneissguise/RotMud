using Microsoft.Extensions.DependencyInjection;
using RotMud.Core.Serialization;
using RotMud.Server.Persistence;
using RotMud.Server.Security;
using RotMud.Tests.E2E.Browser;
using Xunit.Abstractions;

namespace RotMud.Tests.E2E.Journeys;

/// <summary>
/// A session that plays and then saves: what a player changes in a browser is what the store holds
/// and what the next login reads back.
/// </summary>
/// <remarks>
/// <para>
/// The host keeps the stored authenticator, so a save writes a row rather than clearing a transient
/// character. The character is seeded rather than created here, because the creation states have
/// their own journey and this one is about the round trip through the database.
/// </para>
/// <para>
/// <c>title</c> is the subject rather than level or currency: it is the one field a player sets
/// themselves in a single command, so the case can prove the write without a developer tool.
/// </para>
/// </remarks>
[Collection(TestCollections.Browser)]
[Trait("Suite", "E2E")]
[Trait("Speed", "Slow")]
public class PlayAndSaveTests : IClassFixture<StoredLoginBrowserFixture>
{
    private const string Password = "zebra-hunter-2-sword";

    private readonly StoredLoginBrowserFixture _fixture;
    private readonly ITestOutputHelper _output;

    public PlayAndSaveTests(StoredLoginBrowserFixture fixture, ITestOutputHelper output)
    {
        _fixture = fixture;
        _output = output;
    }

    [BrowserFact]
    public async Task APlayedChangeIsSavedAndReadBackByTheNextLogin()
    {
        const string Name = "Saverling";
        const string Title = "the persistent";

        await SeedAsync(Name);

        await using BrowserJourney journey = await BrowserJourney.OpenAsync(
            _fixture.Server.BaseAddress,
            _fixture.NewContextAsync());

        await journey.LoginAsync(Name, Password);

        // Play a little first, so the save carries a session rather than an untouched character.
        await journey.SubmitAsync("look");
        await BrowserJourney.Terminal.WaitForPromptAsync(journey.Page);

        await journey.SubmitAsync("title " + Title);
        await BrowserJourney.Terminal.WaitForPromptAsync(journey.Page);

        await journey.SubmitAsync("save");
        await BrowserJourney.Terminal.WaitForPromptAsync(journey.Page);

        Assert.True(
            await BrowserJourney.Terminal.ContainsAsync(journey.Page, Title),
            "the title the player set is not in the terminal");

        await journey.SubmitAsync("quit");
        await journey.WaitForSessionEndAsync("Reality is attacking you!");

        await using BrowserJourney relog = await BrowserJourney.OpenAsync(
            _fixture.Server.BaseAddress,
            _fixture.NewContextAsync());

        await relog.LoginAsync(Name, Password);
        await relog.SubmitAsync("score");
        await BrowserJourney.Terminal.WaitForTextAsync(relog.Page, "You have scored");

        _output.WriteLine($"{Name} came back with the title it saved");

        Assert.True(
            await BrowserJourney.Terminal.ContainsAsync(relog.Page, Title),
            "the saved title did not survive the relog");
        relog.AssertNoLoadFailures();
    }

    [BrowserFact]
    public async Task ACommandTheGameRefusesLeavesTheSessionPlaying()
    {
        const string Name = "Stubborn";

        await SeedAsync(Name);

        await using BrowserJourney journey = await BrowserJourney.OpenAsync(
            _fixture.Server.BaseAddress,
            _fixture.NewContextAsync());

        await journey.LoginAsync(Name, Password);

        await journey.SubmitAsync("womble");
        await BrowserJourney.Terminal.WaitForTextAsync(journey.Page, "Huh?");

        // A refusal is a line, not an ending: the prompt comes back and the next command works.
        await BrowserJourney.Terminal.WaitForPromptAsync(journey.Page);
        await journey.SubmitAsync("score");
        await BrowserJourney.Terminal.WaitForTextAsync(journey.Page, "You have scored");

        journey.AssertNoLoadFailures();
    }

    /// <summary>Seeds a stored character the browser can log in as.</summary>
    /// <param name="name">Character name.</param>
    /// <returns>A task that completes once the row exists.</returns>
    private async Task SeedAsync(string name)
    {
        CharacterRepository repository = _fixture.Server.Services.GetRequiredService<CharacterRepository>();
        IPasswordHasher hasher = _fixture.Server.Services.GetRequiredService<IPasswordHasher>();

        // Two defaults a real character never keeps: a prompt is a preference rather than a given,
        // so a session without the flag plays but never draws the line the journey waits on, and a
        // fresh Character sits at POS_DEAD, so a document taken from one logs in dead and cannot
        // quit.
        CharacterSaveData save = CharacterSaveData.FromCharacter(
            new Core.Domain.Character(0, name)
            {
                Level = 1,
                Position = Core.Domain.Positions.Standing,
                DefaultPosition = Core.Domain.Positions.Standing,
                Comm = Core.Flags.CommFlags.Prompt | Core.Flags.CommFlags.Compact,
            },
            DateTimeOffset.UtcNow);

        Assert.True(await repository.CreateAsync(save, hasher.Hash(Password)), $"could not seed {name}");
    }
}
