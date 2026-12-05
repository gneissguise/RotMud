using RotMud.Server.Net;

namespace RotMud.Tests.Unit;

/// <summary>
/// The development authenticator's two login flows: a fresh character or an existing one.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class DevelopmentAuthenticatorTests
{
    [Fact]
    public async Task ANewNameTakesTheCreationFlowByDefault()
    {
        DevelopmentAuthenticator authenticator = new(TimeProvider.System);

        Assert.False(await authenticator.CharacterExistsAsync("Tester", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ReuseReportsEveryNameAsExisting()
    {
        DevelopmentAuthenticator authenticator = new(TimeProvider.System, reuseCharacters: true);

        Assert.True(await authenticator.CharacterExistsAsync("Tester", TestContext.Current.CancellationToken));
        Assert.Equal(
            LoginOutcome.Success,
            (await authenticator.AuthenticateAsync(
                new LoginRequest("Tester", "any-password".ToCharArray()),
                TestContext.Current.CancellationToken)).Outcome);
    }
}
