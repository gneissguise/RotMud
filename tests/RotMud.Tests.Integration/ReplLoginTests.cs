using RotMud.Core.Domain;
using RotMud.Server.Repl;

namespace RotMud.Tests.Integration;

/// <summary>
/// The name and password gate in front of a loopback C# session: what it asks, what it refuses,
/// and what it hands the listener.
/// </summary>
/// <remarks>
/// These cases run the gate over text streams rather than sockets, because the questions the gate
/// answers are about prompts and outcomes. <c>ReplServerTests</c> covers the same gate arriving over
/// the wire.
/// </remarks>
[Trait("Suite", "Integration")]
[Trait("Speed", "Fast")]
public class ReplLoginTests
{
    [Fact]
    public async Task ACorrectPasswordAndAnImmortalNameOpensTheSession()
    {
        using ReplFixtures fixture = new();

        (ReplOperator? signedIn, string output) = await SignInAsync(
            fixture,
            $"{ReplFixtures.AccountName}\n{ReplFixtures.Password}\n");

        Assert.Same(fixture.Immortal, signedIn?.Character);
        Assert.False(signedIn?.Transient);
        Assert.Equal($"{ReplLogin.NamePrompt}{ReplLogin.PasswordPrompt}", output);
    }

    [Fact]
    public async Task NothingIsWrittenButThePromptsBeforeACredentialIsAccepted()
    {
        using ReplFixtures fixture = new();

        (ReplOperator? signedIn, string output) = await SignInAsync(
            fixture,
            "nobody\nwrong password\n");

        Assert.Null(signedIn);
        Assert.StartsWith(
            $"{ReplLogin.NamePrompt}{ReplLogin.PasswordPrompt}{ReplLogin.Refusal}{Environment.NewLine}",
            output,
            StringComparison.Ordinal);
        Assert.DoesNotContain(ReplServer.Banner, output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnUnusedNameAndAWrongPasswordAreIndistinguishable()
    {
        using ReplFixtures unusedName = new();
        using ReplFixtures wrongPassword = new();

        (_, string unknown) = await SignInAsync(unusedName, $"nobody\n{ReplFixtures.Password}\n");
        (_, string wrong) = await SignInAsync(wrongPassword, $"{ReplFixtures.AccountName}\nnot it\n");

        Assert.Equal(unknown, wrong);
    }

    [Fact]
    public async Task AMortalWithTheRightPasswordIsRefused()
    {
        using ReplFixtures fixture = new();

        (ReplOperator? signedIn, string output) = await SignInAsync(fixture, $"mortal\n{ReplFixtures.Password}\n");

        Assert.Null(signedIn);
        Assert.Contains(ReplLogin.Refusal, output, StringComparison.Ordinal);
        Assert.Equal(1, fixture.Authenticator.Attempts);
    }

    [Fact]
    public async Task ACredentialThatVerifiesButIsNotInPlayIsRefused()
    {
        using ReplFixtures fixture = new();

        (ReplOperator? signedIn, string output) = await SignInAsync(fixture, $"offline\n{ReplFixtures.Password}\n");

        Assert.Null(signedIn);
        Assert.Contains(ReplLogin.Refusal, output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheThirdFailureClosesTheConnection()
    {
        using ReplFixtures fixture = new();

        (ReplOperator? signedIn, string output) = await SignInAsync(
            fixture,
            $"{ReplFixtures.AccountName}\nwrong\n{ReplFixtures.AccountName}\nwrong\n{ReplFixtures.AccountName}\nwrong\n");

        Assert.Null(signedIn);
        Assert.Equal(3, fixture.Authenticator.Attempts);
        Assert.Equal(3, CountOccurrences(output, ReplLogin.Refusal));
        Assert.EndsWith($"{ReplLogin.TooManyAttempts}{Environment.NewLine}", output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ABlankNameIsAnAttemptAndNeverReachesTheAuthenticator()
    {
        using ReplFixtures fixture = new();

        (ReplOperator? signedIn, string output) = await SignInAsync(fixture, "\n\n\n\n\n\n");

        Assert.Null(signedIn);
        Assert.Equal(0, fixture.Authenticator.Attempts);
        Assert.Equal(3, CountOccurrences(output, ReplLogin.Refusal));
        Assert.EndsWith($"{ReplLogin.TooManyAttempts}{Environment.NewLine}", output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ThePasswordIsNeverWrittenBack()
    {
        using ReplFixtures fixture = new();

        (_, string output) = await SignInAsync(fixture, $"{ReplFixtures.AccountName}\nwrong\n");

        Assert.DoesNotContain("wrong", output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AFailureCanBeFollowedByASuccess()
    {
        using ReplFixtures fixture = new();

        (ReplOperator? signedIn, string output) = await SignInAsync(
            fixture,
            $"{ReplFixtures.AccountName}\nwrong\n{ReplFixtures.AccountName}\n{ReplFixtures.Password}\n");

        Assert.Same(fixture.Immortal, signedIn?.Character);
        Assert.Equal(2, fixture.Authenticator.Attempts);
        Assert.Equal(1, CountOccurrences(output, ReplLogin.Refusal));
        Assert.DoesNotContain(ReplLogin.TooManyAttempts, output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ALoginThatSitsAtThePromptIsClosed()
    {
        using ReplFixtures fixture = new();
        using SilentReader reader = new();
        using StringWriter output = new();

        ReplOperator? signedIn = await fixture
            .CreateLogin(TimeSpan.FromMilliseconds(50))
            .RunAsync(reader, output, "127.0.0.1:1", CancellationToken.None);

        Assert.Null(signedIn);
        Assert.Equal(
            $"{ReplLogin.NamePrompt}{ReplLogin.TimeoutLine}{Environment.NewLine}",
            output.ToString());
    }

    [Fact]
    public async Task AShutdownDuringTheLoginClosesWithoutBlamingTheClock()
    {
        using ReplFixtures fixture = new();
        using SilentReader reader = new();
        using StringWriter output = new();
        using CancellationTokenSource stopping = new();

        ValueTask<ReplOperator?> pending = fixture
            .CreateLogin()
            .RunAsync(reader, output, "127.0.0.1:1", stopping.Token);

        await stopping.CancelAsync();

        Assert.Null(await pending);
        Assert.DoesNotContain(ReplLogin.TimeoutLine, output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheDevelopmentAccountOpensATransientImplementorInDevelopment()
    {
        using ReplFixtures fixture = new();

        (ReplOperator? signedIn, string output) = await SignInAsync(
            fixture,
            $"{DevelopmentAdmin.Name}\nletmein\n",
            fixture.CreateLogin(fixture.DevelopmentAccount("letmein")));

        Assert.NotNull(signedIn);
        Assert.True(signedIn.Value.Transient);

        Character character = signedIn.Value.Character;

        Assert.Equal(DevelopmentAdmin.Name, character.Name, ignoreCase: true);
        Assert.Equal(DevelopmentAdmin.Level, character.Level);
        Assert.False(character.IsNpc);
        Assert.Same(fixture.Room, character.InRoom);
        Assert.Contains(character, fixture.World.Characters);
        Assert.DoesNotContain(ReplLogin.Refusal, output, StringComparison.Ordinal);

        // The account is not a row, so the shared authenticator is never asked about it.
        Assert.Equal(0, fixture.Authenticator.Attempts);
    }

    [Fact]
    public async Task AnUnsetOrEmptyDevelopmentPasswordEnablesNothing()
    {
        using ReplFixtures unset = new();
        using ReplFixtures empty = new();

        (ReplOperator? first, string firstOutput) = await SignInAsync(
            unset,
            $"{DevelopmentAdmin.Name}\nletmein\n",
            unset.CreateLogin(unset.DevelopmentAccount(password: null)));

        (ReplOperator? second, string secondOutput) = await SignInAsync(
            empty,
            $"{DevelopmentAdmin.Name}\nletmein\n",
            empty.CreateLogin(empty.DevelopmentAccount(password: "")));

        Assert.Null(first);
        Assert.Null(second);
        Assert.Equal(firstOutput, secondOutput);

        // Both fall through to the ordinary path, which finds no account of that name.
        Assert.Equal(1, unset.Authenticator.Attempts);
        Assert.Equal(1, empty.Authenticator.Attempts);
    }

    [Theory]
    [InlineData("Development", true)]
    [InlineData("Staging", false)]
    [InlineData("Production", false)]
    public async Task OnlyTheDevelopmentEnvironmentMayOpenTheAdminAccount(string environment, bool isDevelopment)
    {
        // Staging counts as deployed, which is the point: one environment name and no other.
        using ReplFixtures fixture = new();

        (ReplOperator? signedIn, string output) = await SignInAsync(
            fixture,
            $"{DevelopmentAdmin.Name}\nletmein\n",
            fixture.CreateLogin(fixture.DevelopmentAccount("letmein", isDevelopment)));

        Assert.True(
            signedIn is not null == isDevelopment,
            $"{environment} must {(isDevelopment ? "open" : "refuse")} the development account.");

        if (isDevelopment)
        {
            Assert.Single(AdminCharacters(fixture));
        }
        else
        {
            Assert.Contains(ReplLogin.Refusal, output, StringComparison.Ordinal);
            Assert.Empty(AdminCharacters(fixture));
        }
    }

    [Fact]
    public async Task TheDevelopmentPasswordRefusesANearMiss()
    {
        // The comparison is TokenComparer.Equals, so a guess that differs in one character costs the
        // same as one that differs everywhere. What this case can observe is the outcome: only the
        // exact value opens the account.
        using ReplFixtures fixture = new();
        ReplLogin login = fixture.CreateLogin(fixture.DevelopmentAccount("letmein"));

        string[] guesses = ["letmei", "letmeinn", "Letmein", "", "letmei n"];

        foreach (string guess in guesses)
        {
            (ReplOperator? signedIn, string output) = await SignInAsync(
                fixture,
                $"{DevelopmentAdmin.Name}\n{guess}\n",
                login);

            Assert.Null(signedIn);
            Assert.Contains(ReplLogin.Refusal, output, StringComparison.Ordinal);
        }

        Assert.Empty(AdminCharacters(fixture));
    }

    [Fact]
    public async Task TheDevelopmentCharacterLeavesTheWorldWhenTheSessionEnds()
    {
        using ReplFixtures fixture = new();
        ReplLogin login = fixture.CreateLogin(fixture.DevelopmentAccount("letmein"));

        (ReplOperator? first, _) = await SignInAsync(fixture, $"{DevelopmentAdmin.Name}\nletmein\n", login);

        Assert.NotNull(first);

        login.Release(first.Value);

        // The release is queued on the pulse, so the world catches up a beat later.
        Assert.True(await SettleAsync(() => !fixture.World.Characters.Contains(first.Value.Character)));
        Assert.Null(first.Value.Character.InRoom);

        // The slot is free again, which is the other half of a release: a developer can log in twice
        // in a row without restarting the server.
        (ReplOperator? second, _) = await SignInAsync(fixture, $"{DevelopmentAdmin.Name}\nletmein\n", login);

        Assert.NotNull(second);
        Assert.NotSame(first.Value.Character, second.Value.Character);
    }

    [Fact]
    public async Task ASecondDevelopmentSessionIsRefusedWhileOneIsOpen()
    {
        using ReplFixtures fixture = new();
        ReplLogin login = fixture.CreateLogin(fixture.DevelopmentAccount("letmein"));

        (ReplOperator? first, _) = await SignInAsync(fixture, $"{DevelopmentAdmin.Name}\nletmein\n", login);
        (ReplOperator? second, string output) = await SignInAsync(fixture, $"{DevelopmentAdmin.Name}\nletmein\n", login);

        Assert.NotNull(first);
        Assert.Null(second);
        Assert.Contains(ReplLogin.Refusal, output, StringComparison.Ordinal);

        login.Release(first!.Value);
        fixture.Drain();
    }

    [Fact]
    public async Task AStaffCharacterNamedAdminIsNotShadowed()
    {
        using ReplFixtures fixture = new();
        fixture.PlayAdmin();

        (ReplOperator? signedIn, string output) = await SignInAsync(
            fixture,
            $"{DevelopmentAdmin.Name}\nletmein\n",
            fixture.CreateLogin(fixture.DevelopmentAccount("letmein")));

        Assert.Null(signedIn);
        Assert.Contains(ReplLogin.Refusal, output, StringComparison.Ordinal);

        // Nothing was built for the session, so the player keeps the name to themselves.
        Assert.Single(AdminCharacters(fixture));
    }

    private static IEnumerable<Character> AdminCharacters(ReplFixtures fixture) =>
        fixture.World.Characters.Where(character =>
            character.Name.Equals(DevelopmentAdmin.Name, StringComparison.OrdinalIgnoreCase));

    /// <summary>Waits for a condition the pulse loop satisfies, so no case sleeps blindly.</summary>
    private static async Task<bool> SettleAsync(Func<bool> condition)
    {
        DateTime deadline = DateTime.UtcNow.AddSeconds(5);

        while (DateTime.UtcNow < deadline)
        {
            if (condition())
            {
                return true;
            }

            await Task.Delay(10);
        }

        return condition();
    }

    private static async Task<(ReplOperator? Operator, string Output)> SignInAsync(
        ReplFixtures fixture,
        string input,
        ReplLogin? login = null)
    {
        using StringReader reader = new(input);
        using StringWriter output = new();

        ReplOperator? signedIn = await (login ?? fixture.CreateLogin())
            .RunAsync(reader, output, "127.0.0.1:1", CancellationToken.None);

        return (signedIn, output.ToString());
    }

    private static int CountOccurrences(string text, string value)
    {
        int count = 0;
        int index = text.IndexOf(value, StringComparison.Ordinal);

        while (index >= 0)
        {
            count++;
            index = text.IndexOf(value, index + value.Length, StringComparison.Ordinal);
        }

        return count;
    }

    /// <summary>A reader that never delivers a line, so the gate can be watched waiting.</summary>
    private sealed class SilentReader : TextReader
    {
        public override async ValueTask<string?> ReadLineAsync(CancellationToken cancellationToken)
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);

            return null;
        }
    }
}
