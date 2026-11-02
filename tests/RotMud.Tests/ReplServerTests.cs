using System.Net;
using System.Net.Sockets;
using Microsoft.Extensions.Logging.Abstractions;
using RotMud.Core.Domain;
using RotMud.Scripting.Repl;
using RotMud.Server.Repl;

namespace RotMud.Tests;

/// <summary>
/// Behavioral tests for the loopback C# session: the line protocol, the state chain across
/// connections, the continuation prompt, the session commands, and the shutdown path.
/// </summary>
public class ReplServerTests
{
    [Fact]
    public async Task AnExpressionIsEvaluated()
    {
        await using Harness session = await Harness.OpenAsync();

        await session.SendAsync("1 + 1");

        Assert.Equal("2", await session.ReadLineAsync());
        Assert.Equal(ReplServer.Prompt, await session.ReadLineAsync());
    }

    [Fact]
    public async Task TheBannerGreetsTheOperator()
    {
        await using Harness session = await Harness.OpenAsync();

        Assert.Contains(":help", session.Banner, StringComparison.Ordinal);
        Assert.Equal(ReplServer.Prompt, session.FirstPrompt);
    }

    [Fact]
    public async Task StateCarriesAcrossLinesInOneConnection()
    {
        await using Harness session = await Harness.OpenAsync();

        await session.SendAsync("var x = 5;");
        Assert.Equal(ReplServer.Prompt, await session.ReadLineAsync());

        await session.SendAsync("x * 2");

        Assert.Equal("10", await session.ReadLineAsync());
    }

    [Fact]
    public async Task TwoConnectionsKeepSeparateState()
    {
        await using Harness first = await Harness.OpenAsync();
        await using Harness second = await Harness.OpenAsync();

        await first.SendAsync("var hidden = 7;");
        Assert.Equal(ReplServer.Prompt, await first.ReadLineAsync());

        await second.SendAsync("hidden");

        Assert.Contains("CS0103", await second.ReadLineAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnUnfinishedBlockAsksForMore()
    {
        await using Harness session = await Harness.OpenAsync();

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
        await using Harness session = await Harness.OpenAsync();

        await session.SendAsync("nope()");
        Assert.Contains("CS0103", await session.ReadLineAsync(), StringComparison.Ordinal);
        Assert.Equal(ReplServer.Prompt, await session.ReadLineAsync());

        await session.SendAsync("2 + 2");

        Assert.Equal("4", await session.ReadLineAsync());
    }

    [Fact]
    public async Task ASessionCommandIsAnswered()
    {
        await using Harness session = await Harness.OpenAsync();

        await session.SendAsync(":help");

        Assert.Contains("Session commands:", await session.ReadLineAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheQuitCommandClosesTheConnection()
    {
        await using Harness session = await Harness.OpenAsync();

        await session.SendAsync(":quit");

        Assert.Equal(ReplServer.Farewell, await session.ReadLineAsync());
        Assert.Null(await session.ReadLineAsync());
    }

    [Fact]
    public async Task StoppingTheServerClosesAnOpenSession()
    {
        await using Harness session = await Harness.OpenAsync();

        await session.Server.StopAsync();

        Assert.Null(await session.ReadLineAsync());
        Assert.False(session.Server.IsListening);
    }

    [Fact]
    public async Task TheServerReportsThePortItBound()
    {
        await using Harness session = await Harness.OpenAsync();

        Assert.True(session.Server.IsListening);
        Assert.InRange(session.Server.Port, 1, 65535);
        Assert.Equal(1, session.Server.SessionCount);
    }

    /// <summary>One listener and one connected client, torn down together.</summary>
    private sealed class Harness : IAsyncDisposable
    {
        private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);

        private Harness(
            ReplServer server,
            TcpClient client,
            StreamReader reader,
            StreamWriter writer,
            string banner,
            string firstPrompt)
        {
            Server = server;
            Client = client;
            Reader = reader;
            Writer = writer;
            Banner = banner;
            FirstPrompt = firstPrompt;
        }

        public ReplServer Server { get; }

        public TcpClient Client { get; }

        public StreamReader Reader { get; }

        public StreamWriter Writer { get; }

        /// <summary>The banner the server wrote before the first prompt.</summary>
        public string Banner { get; }

        /// <summary>The prompt that followed the banner, which every test starts past.</summary>
        public string FirstPrompt { get; }

        public static async Task<Harness> OpenAsync()
        {
            MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
            ReplServer server = new(
                () => new ScriptHost(world),
                new ReplOptions { Port = 0, MaxSessions = 4 },
                NullLogger<ReplServer>.Instance);

            server.Start();

            TcpClient client = new();
            await client.ConnectAsync(IPAddress.Loopback, server.Port);

            NetworkStream stream = client.GetStream();
            StreamReader reader = new(stream);
            StreamWriter writer = new(stream) { AutoFlush = true, NewLine = "\n" };

            string banner = await Read(reader) ?? string.Empty;
            string firstPrompt = await Read(reader) ?? string.Empty;

            return new Harness(server, client, reader, writer, banner, firstPrompt);
        }

        public async Task SendAsync(string line)
        {
            await Writer.WriteLineAsync(line);
            await Writer.FlushAsync();
        }

        public Task<string?> ReadLineAsync() => Read(Reader);

        public async ValueTask DisposeAsync()
        {
            Writer.Dispose();
            Reader.Dispose();
            Client.Dispose();

            await Server.DisposeAsync();
        }

        private static async Task<string?> Read(StreamReader reader)
        {
            string? line = await reader.ReadLineAsync().WaitAsync(Timeout);

            return line;
        }
    }
}
