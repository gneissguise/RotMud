using RotMud.Core.Domain;
using RotMud.Server.Repl;

namespace RotMud.Tests;

/// <summary>
/// The name and password gate in front of a loopback C# session: what it asks, what it refuses,
/// and what it hands the listener.
/// </summary>
/// <remarks>
/// These cases run the gate over text streams rather than sockets, because the questions the gate
/// answers are about prompts and outcomes. <c>ReplServerTests</c> covers the same gate arriving over
/// the wire.
/// </remarks>
public class ReplLoginTests
{
    [Fact]
    public async Task ACorrectPasswordAndAnImmortalNameOpensTheSession()
    {
        ReplFixtures fixture = new();

        (Character? operatorCharacter, string output) = await SignInAsync(
            fixture,
            $"{ReplFixtures.AccountName}\n{ReplFixtures.Password}\n");

        Assert.Same(fixture.Immortal, operatorCharacter);
        Assert.Equal($"{ReplLogin.NamePrompt}{ReplLogin.PasswordPrompt}", output);
    }

    [Fact]
    public async Task NothingIsWrittenButThePromptsBeforeACredentialIsAccepted()
    {
        ReplFixtures fixture = new();

        (Character? operatorCharacter, string output) = await SignInAsync(
            fixture,
            "nobody\nwrong password\n");

        Assert.Null(operatorCharacter);
        Assert.StartsWith(
            $"{ReplLogin.NamePrompt}{ReplLogin.PasswordPrompt}{ReplLogin.Refusal}{Environment.NewLine}",
            output,
            StringComparison.Ordinal);
        Assert.DoesNotContain(ReplServer.Banner, output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnUnusedNameAndAWrongPasswordAreIndistinguishable()
    {
        ReplFixtures unusedName = new();
        ReplFixtures wrongPassword = new();

        (_, string unknown) = await SignInAsync(unusedName, $"nobody\n{ReplFixtures.Password}\n");
        (_, string wrong) = await SignInAsync(wrongPassword, $"{ReplFixtures.AccountName}\nnot it\n");

        Assert.Equal(unknown, wrong);
    }

    [Fact]
    public async Task AMortalWithTheRightPasswordIsRefused()
    {
        ReplFixtures fixture = new();

        (Character? operatorCharacter, string output) = await SignInAsync(fixture, $"mortal\n{ReplFixtures.Password}\n");

        Assert.Null(operatorCharacter);
        Assert.Contains(ReplLogin.Refusal, output, StringComparison.Ordinal);
        Assert.Equal(1, fixture.Authenticator.Attempts);
    }

    [Fact]
    public async Task ACredentialThatVerifiesButIsNotInPlayIsRefused()
    {
        ReplFixtures fixture = new();

        (Character? operatorCharacter, string output) = await SignInAsync(fixture, $"offline\n{ReplFixtures.Password}\n");

        Assert.Null(operatorCharacter);
        Assert.Contains(ReplLogin.Refusal, output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheThirdFailureClosesTheConnection()
    {
        ReplFixtures fixture = new();

        (Character? operatorCharacter, string output) = await SignInAsync(
            fixture,
            $"{ReplFixtures.AccountName}\nwrong\n{ReplFixtures.AccountName}\nwrong\n{ReplFixtures.AccountName}\nwrong\n");

        Assert.Null(operatorCharacter);
        Assert.Equal(3, fixture.Authenticator.Attempts);
        Assert.Equal(3, CountOccurrences(output, ReplLogin.Refusal));
        Assert.EndsWith($"{ReplLogin.TooManyAttempts}{Environment.NewLine}", output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ABlankNameIsAnAttemptAndNeverReachesTheAuthenticator()
    {
        ReplFixtures fixture = new();

        (Character? operatorCharacter, string output) = await SignInAsync(fixture, "\n\n\n\n\n\n");

        Assert.Null(operatorCharacter);
        Assert.Equal(0, fixture.Authenticator.Attempts);
        Assert.Equal(3, CountOccurrences(output, ReplLogin.Refusal));
        Assert.EndsWith($"{ReplLogin.TooManyAttempts}{Environment.NewLine}", output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ThePasswordIsNeverWrittenBack()
    {
        ReplFixtures fixture = new();

        (_, string output) = await SignInAsync(fixture, $"{ReplFixtures.AccountName}\nwrong\n");

        Assert.DoesNotContain("wrong", output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AFailureCanBeFollowedByASuccess()
    {
        ReplFixtures fixture = new();

        (Character? operatorCharacter, string output) = await SignInAsync(
            fixture,
            $"{ReplFixtures.AccountName}\nwrong\n{ReplFixtures.AccountName}\n{ReplFixtures.Password}\n");

        Assert.Same(fixture.Immortal, operatorCharacter);
        Assert.Equal(2, fixture.Authenticator.Attempts);
        Assert.Equal(1, CountOccurrences(output, ReplLogin.Refusal));
        Assert.DoesNotContain(ReplLogin.TooManyAttempts, output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ALoginThatSitsAtThePromptIsClosed()
    {
        ReplFixtures fixture = new();
        using SilentReader reader = new();
        using StringWriter output = new();

        Character? operatorCharacter = await fixture
            .CreateLogin(TimeSpan.FromMilliseconds(50))
            .RunAsync(reader, output, "127.0.0.1:1", CancellationToken.None);

        Assert.Null(operatorCharacter);
        Assert.Equal(
            $"{ReplLogin.NamePrompt}{ReplLogin.TimeoutLine}{Environment.NewLine}",
            output.ToString());
    }

    [Fact]
    public async Task AShutdownDuringTheLoginClosesWithoutBlamingTheClock()
    {
        ReplFixtures fixture = new();
        using SilentReader reader = new();
        using StringWriter output = new();
        using CancellationTokenSource stopping = new();

        ValueTask<Character?> pending = fixture
            .CreateLogin()
            .RunAsync(reader, output, "127.0.0.1:1", stopping.Token);

        await stopping.CancelAsync();

        Assert.Null(await pending);
        Assert.DoesNotContain(ReplLogin.TimeoutLine, output.ToString(), StringComparison.Ordinal);
    }

    private static async Task<(Character? Operator, string Output)> SignInAsync(
        ReplFixtures fixture,
        string input)
    {
        using StringReader reader = new(input);
        using StringWriter output = new();

        Character? operatorCharacter = await fixture
            .CreateLogin()
            .RunAsync(reader, output, "127.0.0.1:1", CancellationToken.None);

        return (operatorCharacter, output.ToString());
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
