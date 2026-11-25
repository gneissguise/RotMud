using System.Net;
using System.Net.Sockets;
using Microsoft.Extensions.Logging.Abstractions;
using RotMud.Scripting.Repl;
using RotMud.Server.Repl;

namespace RotMud.Tests.E2E;

/// <summary>
/// Behavioral tests for the loopback C# session: the login gate, the line protocol, the state chain
/// across connections, the continuation prompt, the session commands, and the shutdown path.
/// </summary>
/// <remarks>
/// Each case runs a pulse of its own, because a session queues its submissions on the world's action
/// queue rather than compiling them on the socket's thread.
/// </remarks>
[Collection("ReplPort")]
[Trait("Suite", "E2E")]
[Trait("Speed", "Slow")]
public class ReplServerTests
{
    [Fact]
    public async Task TheBannerWaitsForTheLogin()
    {
        await using ReplSessionHarness session = await ReplSessionHarness.ConnectAsync();

        Assert.Equal(ReplLogin.NamePrompt, await session.ReadPromptAsync(ReplLogin.NamePrompt.Length));
    }

    [Fact]
    public async Task TheSessionIsTheCharacterThatSignedIn()
    {
        await using ReplSessionHarness session = await ReplSessionHarness.OpenAsync();

        await session.SendAsync("Self!.Name");

        Assert.Equal($"\"{session.Fixture.Immortal.Name}\"", await session.ReadLineAsync());
        Assert.Equal(ReplServer.Prompt, await session.ReadLineAsync());
    }

    [Fact]
    public async Task ThreeFailuresCloseTheConnection()
    {
        await using ReplSessionHarness session = await ReplSessionHarness.ConnectAsync();

        for (int attempt = 0; attempt < 3; attempt++)
        {
            await session.SendAsync(ReplFixtures.AccountName);
            await session.SendAsync("wrong");
        }

        string last = "";
        string? line;

        while ((line = await session.ReadLineAsync()) is not null)
        {
            last = line;
        }

        Assert.Contains(ReplLogin.TooManyAttempts, last, StringComparison.Ordinal);
    }

    [Fact]
    public async Task LeavingTheWorldEndsTheSession()
    {
        await using ReplSessionHarness session = await ReplSessionHarness.OpenAsync();

        session.Fixture.Room.RemoveCharacter(session.Fixture.Immortal);

        await session.SendAsync("1 + 1");

        Assert.Equal(ReplServer.OperatorLeft, await session.ReadLineAsync());
        Assert.Null(await session.ReadLineAsync());
    }

    [Fact]
    public async Task AnExpressionIsEvaluated()
    {
        await using ReplSessionHarness session = await ReplSessionHarness.OpenAsync();

        await session.SendAsync("1 + 1");

        Assert.Equal("2", await session.ReadLineAsync());
        Assert.Equal(ReplServer.Prompt, await session.ReadLineAsync());
    }

    [Fact]
    public async Task TheBannerGreetsTheOperator()
    {
        await using ReplSessionHarness session = await ReplSessionHarness.OpenAsync();

        Assert.Contains(":help", session.Banner, StringComparison.Ordinal);
        Assert.Equal(ReplServer.Prompt, session.FirstPrompt);
    }

    [Fact]
    public async Task StateCarriesAcrossLinesInOneConnection()
    {
        await using ReplSessionHarness session = await ReplSessionHarness.OpenAsync();

        await session.SendAsync("var x = 5;");
        Assert.Equal(ReplServer.Prompt, await session.ReadLineAsync());

        await session.SendAsync("x * 2");

        Assert.Equal("10", await session.ReadLineAsync());
    }

    [Fact]
    public async Task TwoConnectionsKeepSeparateState()
    {
        await using ReplSessionHarness first = await ReplSessionHarness.OpenAsync();
        await using ReplSessionHarness second = await ReplSessionHarness.OpenAsync();

        await first.SendAsync("var hidden = 7;");
        Assert.Equal(ReplServer.Prompt, await first.ReadLineAsync());

        await second.SendAsync("hidden");

        Assert.Contains("CS0103", await second.ReadLineAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnUnfinishedBlockAsksForMore()
    {
        await using ReplSessionHarness session = await ReplSessionHarness.OpenAsync();

        await session.SendAsync("if (true) {");
        Assert.Equal(ReplServer.Continuation, await session.ReadLineAsync());

        await session.SendAsync("Dump(1);");
        Assert.Equal(ReplServer.Continuation, await session.ReadLineAsync());

        await session.SendAsync("}");

        Assert.Equal("1", await session.ReadLineAsync());
        Assert.Equal(ReplServer.Prompt, await session.ReadLineAsync());
    }

    [Fact]
    public async Task ACompileErrorIsReportedAndTheSessionSurvives()
    {
        await using ReplSessionHarness session = await ReplSessionHarness.OpenAsync();

        await session.SendAsync("nope()");
        Assert.Contains("CS0103", await session.ReadLineAsync(), StringComparison.Ordinal);
        Assert.Equal(ReplServer.Prompt, await session.ReadLineAsync());

        await session.SendAsync("2 + 2");

        Assert.Equal("4", await session.ReadLineAsync());
    }

    [Fact]
    public async Task ASessionCommandIsAnswered()
    {
        await using ReplSessionHarness session = await ReplSessionHarness.OpenAsync();

        await session.SendAsync(":help");

        Assert.Contains("Session commands:", await session.ReadLineAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheQuitCommandClosesTheConnection()
    {
        await using ReplSessionHarness session = await ReplSessionHarness.OpenAsync();

        await session.SendAsync(":quit");

        Assert.Equal(ReplServer.Farewell, await session.ReadLineAsync());
        Assert.Null(await session.ReadLineAsync());
    }

    [Fact]
    public async Task StoppingTheServerClosesAnOpenSession()
    {
        await using ReplSessionHarness session = await ReplSessionHarness.OpenAsync();

        await session.Server.StopAsync();

        Assert.Null(await session.ReadLineAsync());
        Assert.False(session.Server.IsListening);
    }

    [Fact]
    public async Task TheServerReportsThePortItBound()
    {
        await using ReplSessionHarness session = await ReplSessionHarness.OpenAsync();

        Assert.True(session.Server.IsListening);
        Assert.InRange(session.Server.Port, 1, 65535);
        Assert.Equal(1, session.Server.SessionCount);
    }
}
