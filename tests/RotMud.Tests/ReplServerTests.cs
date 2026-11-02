using System.Net;
using System.Net.Sockets;
using Microsoft.Extensions.Logging.Abstractions;
using RotMud.Scripting.Repl;
using RotMud.Server.Repl;

namespace RotMud.Tests;

/// <summary>
/// Behavioral tests for the loopback C# session: the login gate, the line protocol, the state chain
/// across connections, the continuation prompt, the session commands, and the shutdown path.
/// </summary>
/// <remarks>
/// Each case runs a pulse of its own, because a session queues its submissions on the world's action
/// queue rather than compiling them on the socket's thread.
/// </remarks>
public class ReplServerTests
{
    [Fact]
    public async Task TheBannerWaitsForTheLogin()
    {
        await using Harness session = await Harness.ConnectAsync();

        Assert.Equal(ReplLogin.NamePrompt, await session.ReadPromptAsync(ReplLogin.NamePrompt.Length));
    }

    [Fact]
    public async Task TheSessionIsTheCharacterThatSignedIn()
    {
        await using Harness session = await Harness.OpenAsync();

        await session.SendAsync("Self!.Name");

        Assert.Equal($"\"{session.Fixture.Immortal.Name}\"", await session.ReadLineAsync());
        Assert.Equal(ReplServer.Prompt, await session.ReadLineAsync());
    }

    [Fact]
    public async Task ThreeFailuresCloseTheConnection()
    {
        await using Harness session = await Harness.ConnectAsync();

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
        await using Harness session = await Harness.OpenAsync();

        session.Fixture.Room.RemoveCharacter(session.Fixture.Immortal);

        await session.SendAsync("1 + 1");

        Assert.Equal(ReplServer.OperatorLeft, await session.ReadLineAsync());
        Assert.Null(await session.ReadLineAsync());
    }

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

    /// <summary>One listener, one client, and the pulse that runs their submissions.</summary>
    private sealed class Harness : IAsyncDisposable
    {
        private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);

        private readonly CancellationTokenSource _pulseStopping = new();
        private readonly Task _pulse;

        private Harness(
            ReplFixtures fixture,
            ReplServer server,
            TcpClient client,
            StreamReader reader,
            StreamWriter writer)
        {
            Fixture = fixture;
            Server = server;
            Client = client;
            Reader = reader;
            Writer = writer;
            _pulse = Task.Run(PumpAsync);
        }

        public ReplFixtures Fixture { get; }

        public ReplServer Server { get; }

        public TcpClient Client { get; }

        public StreamReader Reader { get; }

        public StreamWriter Writer { get; }

        /// <summary>The banner the server wrote before the first prompt.</summary>
        public string Banner { get; private set; } = "";

        /// <summary>The prompt that followed the banner, which every signed-in test starts past.</summary>
        public string FirstPrompt { get; private set; } = "";

        /// <summary>Connects without signing in, for the cases that watch the gate itself.</summary>
        public static async Task<Harness> ConnectAsync()
        {
            ReplFixtures fixture = new();
            ReplServer server = new(
                operatorCharacter => ScriptSessions.Create(fixture.World, new RecordingSink(), operatorCharacter),
                fixture.CreateLogin(),
                new ReplOptions { Port = 0, MaxSessions = 4 },
                NullLogger<ReplServer>.Instance);

            server.Start();

            TcpClient client = new();
            await client.ConnectAsync(IPAddress.Loopback, server.Port);

            NetworkStream stream = client.GetStream();

            return new Harness(
                fixture,
                server,
                client,
                new StreamReader(stream),
                new StreamWriter(stream) { AutoFlush = true, NewLine = "\n" });
        }

        /// <summary>Connects and signs in with the fixture's immortal.</summary>
        public static async Task<Harness> OpenAsync()
        {
            Harness harness = await ConnectAsync();

            await harness.SignInAsync();

            return harness;
        }

        /// <summary>
        /// Sends the fixture's credentials and reads past the banner. The prompts carry no line
        /// terminator, so they can only be read back as part of the first line that ends.
        /// </summary>
        public async Task SignInAsync()
        {
            await SendAsync(ReplFixtures.AccountName);
            await SendAsync(ReplFixtures.Password);

            Banner = await ReadLineAsync() ?? "";
            FirstPrompt = await ReadLineAsync() ?? "";
        }

        public async Task SendAsync(string line)
        {
            await Writer.WriteLineAsync(line);
            await Writer.FlushAsync();
        }

        public Task<string?> ReadLineAsync() => Read(Reader);

        /// <summary>Reads a prompt, which is written without a line terminator.</summary>
        public async Task<string> ReadPromptAsync(int length)
        {
            char[] buffer = new char[length];
            int total = 0;

            while (total < length)
            {
                int read = await Reader
                    .ReadAsync(buffer.AsMemory(total, length - total))
                    .AsTask()
                    .WaitAsync(Timeout);

                if (read == 0)
                {
                    break;
                }

                total += read;
            }

            return new string(buffer, 0, total);
        }

        public async ValueTask DisposeAsync()
        {
            Writer.Dispose();
            Reader.Dispose();
            Client.Dispose();

            await Server.DisposeAsync();
            await _pulseStopping.CancelAsync();

            try
            {
                await _pulse;
            }
            catch (OperationCanceledException)
            {
                // The pulse was asked to stop, which is what disposing means.
            }

            _pulseStopping.Dispose();
        }

        private async Task PumpAsync()
        {
            try
            {
                while (!_pulseStopping.IsCancellationRequested)
                {
                    if (Fixture.World.DrainActions() == 0)
                    {
                        await Task.Delay(2, _pulseStopping.Token);
                    }
                }
            }
            catch (OperationCanceledException)
            {
                // Disposal, as above.
            }
        }

        private static async Task<string?> Read(StreamReader reader)
        {
            string? line = await reader.ReadLineAsync().WaitAsync(Timeout);

            return line;
        }
    }
}
