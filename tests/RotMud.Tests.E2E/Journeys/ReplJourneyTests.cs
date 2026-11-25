using RotMud.Server.Repl;

namespace RotMud.Tests.E2E.Journeys;

/// <summary>
/// The loopback session as an operator works it: one connection that signs in, evaluates, carries
/// state, reads the world, and leaves, over a listener on an ephemeral port.
/// </summary>
/// <remarks>
/// <para>
/// `ReplServerTests` covers one behaviour per case, each on a connection of its own, because that is
/// what a behavioural test should do. This class runs the arc instead: a single session that does
/// everything an operator does in one sitting, because the thing most likely to break in a session
/// is the state carried between two submissions rather than any one of them.
/// </para>
/// <para>
/// The listener binds port zero. Nothing in the suite depends on a fixed number, and a second run
/// cannot collide with the first.
/// </para>
/// </remarks>
[Trait("Suite", "E2E")]
[Trait("Speed", "Slow")]
public class ReplJourneyTests
{
    [Fact]
    public async Task AnOperatorSessionSignsInEvaluatesReadsTheWorldAndLeaves()
    {
        await using ReplSessionHarness session = await ReplSessionHarness.ConnectAsync();

        // The listener is on an ephemeral port, which is the only way two runs cannot collide.
        Assert.InRange(session.Server.Port, 1, 65535);
        Assert.Contains(ReplFixtures.AccountName, session.Fixture.Immortal.Name, StringComparison.OrdinalIgnoreCase);

        await session.SignInAsync();

        Assert.Contains(ReplServer.Banner.Trim(), session.Banner, StringComparison.Ordinal);
        Assert.Equal(ReplServer.Prompt, session.FirstPrompt);

        // The session is the character that signed in, and the state it keeps is a session variable.
        await session.SendAsync("Self!.Name");
        Assert.Equal($"\"{session.Fixture.Immortal.Name}\"", await session.ReadLineAsync());
        Assert.Equal(ReplServer.Prompt, await session.ReadLineAsync());

        await session.SendAsync("var rooms = World.Rooms.Count;");
        Assert.Equal(ReplServer.Prompt, await session.ReadLineAsync());

        await session.SendAsync("rooms");
        Assert.Equal(session.Fixture.World.Rooms.Count.ToString(System.Globalization.CultureInfo.InvariantCulture), await session.ReadLineAsync());
        Assert.Equal(ReplServer.Prompt, await session.ReadLineAsync());

        // A read of the world is available to the session without a shutdown or a second login.
        await session.SendAsync("World.GetRoom(3001)!.Name");
        Assert.Contains("\"", await session.ReadLineAsync(), StringComparison.Ordinal);
        Assert.Equal(ReplServer.Prompt, await session.ReadLineAsync());

        // A fault is reported rather than fatal: the session keeps its state and stays usable.
        await session.SendAsync("throw new System.InvalidOperationException(\"probe\");");
        string failure = await session.ReadLineAsync() ?? "";

        Assert.Contains("probe", failure, StringComparison.Ordinal);
        Assert.Equal(ReplServer.Prompt, await session.ReadLineAsync());

        await session.SendAsync("rooms");
        Assert.Equal(session.Fixture.World.Rooms.Count.ToString(System.Globalization.CultureInfo.InvariantCulture), await session.ReadLineAsync());
        Assert.Equal(ReplServer.Prompt, await session.ReadLineAsync());

        // Leaving is the session command, and it ends the connection rather than the listener.
        await session.SendAsync(":quit");

        Assert.Equal(ReplServer.Farewell, await session.ReadLineAsync());

        string? afterClose = await session.ReadLineAsync();

        Assert.Null(afterClose);
    }

    [Fact]
    public async Task AWrongPasswordIsRefusedAndTheListenerStaysUp()
    {
        await using ReplSessionHarness session = await ReplSessionHarness.ConnectAsync();

        await session.SendAsync(ReplFixtures.AccountName);
        await session.SendAsync("not the password");

        string refusal = await session.ReadLineAsync() ?? "";

        Assert.Contains(ReplLogin.Refusal, refusal, StringComparison.Ordinal);

        // One refusal costs the attempt, not the listener: another operator can still connect.
        Assert.True(session.Server.IsListening, "one refusal closed the listener");

        await using ReplSessionHarness second = await ReplSessionHarness.ConnectAsync();

        Assert.NotEqual(session.Server.Port, second.Server.Port);
    }
}
