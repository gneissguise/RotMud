using System.Net;
using System.Net.Sockets;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using RotMud.Core.Domain;
using RotMud.Server.Configuration;
using RotMud.Server.Scripting;

namespace RotMud.Tests.Integration;

/// <summary>
/// The loopback admin REPL: token-gated, immortal-gated, and evaluated against the live world on
/// the pulse loop.
/// </summary>
[Trait("Suite", "Integration")]
[Trait("Speed", "Slow")]
public sealed class ReplListenerTests
{
    [Fact]
    public async Task TheReplEvaluatesAgainstTheLiveWorld()
    {
        MudWorld world = CreateWorld(out Character immortal);
        RecordingSink sink = new();

        await using RunningRepl repl = Start(world, sink, "test-token");
        using TcpClient client = await ConnectAsync(repl.Port);
        await using NetworkStream stream = client.GetStream();
        using StreamReader reader = new(stream, Encoding.UTF8);
        await using StreamWriter writer = new(stream, new UTF8Encoding(false)) { AutoFlush = true, NewLine = "\n" };

        await writer.WriteLineAsync("HELLO test-token");
        Assert.Equal("OK", await reader.ReadLineAsync(TestContext.Current.CancellationToken));

        await writer.WriteLineAsync("PING");
        Assert.Equal("PONG", await reader.ReadLineAsync(TestContext.Current.CancellationToken));

        Assert.Equal(
            ["BEGIN", "42", "END"],
            await EvaluateAsync(writer, reader, immortal.Name, "Self!.Vitals.Hit = 42; Self!.Vitals.Hit"));
        Assert.Equal(42, immortal.Vitals.Hit);

        Assert.Equal(
            ["BEGIN", "5", "END"],
            await EvaluateAsync(writer, reader, immortal.Name, "2 + 3"));
    }

    [Fact]
    public async Task TheReplRefusesTheWrongTokenWithoutEchoingIt()
    {
        MudWorld world = CreateWorld(out _);
        RecordingSink sink = new();

        await using RunningRepl repl = Start(world, sink, "correct-token");
        using TcpClient client = await ConnectAsync(repl.Port);
        await using NetworkStream stream = client.GetStream();
        using StreamReader reader = new(stream, Encoding.UTF8);
        await using StreamWriter writer = new(stream, new UTF8Encoding(false)) { AutoFlush = true, NewLine = "\n" };

        await writer.WriteLineAsync("HELLO wrong-token");

        string? reply = await reader.ReadLineAsync(TestContext.Current.CancellationToken);

        Assert.Equal("DENY", reply);
        Assert.DoesNotContain("wrong-token", reply, StringComparison.Ordinal);
        Assert.DoesNotContain("correct-token", reply, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheReplRefusesAMortalOperator()
    {
        MudWorld world = CreateWorld(out _);
        Room room = world.GetRoom(3001)!;
        Character mortal = TestCharacterBuilder.CreatePlayer(world, "Mortal", room, level: 1);
        mortal.Vitals.Hit = 12;
        RecordingSink sink = new();

        await using RunningRepl repl = Start(world, sink, "test-token");
        using TcpClient client = await ConnectAsync(repl.Port);
        await using NetworkStream stream = client.GetStream();
        using StreamReader reader = new(stream, Encoding.UTF8);
        await using StreamWriter writer = new(stream, new UTF8Encoding(false)) { AutoFlush = true, NewLine = "\n" };

        await writer.WriteLineAsync("HELLO test-token");
        Assert.Equal("OK", await reader.ReadLineAsync(TestContext.Current.CancellationToken));

        string[] reply = await EvaluateAsync(writer, reader, mortal.Name, "Self!.Vitals.Hit = 3");

        Assert.Equal(["ERROR", $"No immortal character named '{mortal.Name}' is in play."], reply);
        Assert.Equal(12, mortal.Vitals.Hit);
    }

    [Fact]
    public async Task TheReplRefusesAMobileOperator()
    {
        MudWorld world = CreateWorld(out _);
        Room room = world.GetRoom(3001)!;
        Character mobile = TestCharacterBuilder.CreateMobile(world, "Guard", "the guard", room);
        mobile.Level = Levels.HighImmortal;
        mobile.Vitals.Hit = 12;
        RecordingSink sink = new();

        await using RunningRepl repl = Start(world, sink, "test-token");
        using TcpClient client = await ConnectAsync(repl.Port);
        await using NetworkStream stream = client.GetStream();
        using StreamReader reader = new(stream, Encoding.UTF8);
        await using StreamWriter writer = new(stream, new UTF8Encoding(false)) { AutoFlush = true, NewLine = "\n" };

        await writer.WriteLineAsync("HELLO test-token");
        Assert.Equal("OK", await reader.ReadLineAsync(TestContext.Current.CancellationToken));

        string[] reply = await EvaluateAsync(writer, reader, mobile.Name, "Self!.Vitals.Hit = 3");

        Assert.Equal(["ERROR", $"No immortal character named '{mobile.Name}' is in play."], reply);
        Assert.Equal(12, mobile.Vitals.Hit);
    }

    [Fact]
    public async Task TheReplRefusesAnOversizedRequest()
    {
        MudWorld world = CreateWorld(out _);
        RecordingSink sink = new();

        await using RunningRepl repl = Start(world, sink, "test-token", maxRequestChars: 16);
        using TcpClient client = await ConnectAsync(repl.Port);
        await using NetworkStream stream = client.GetStream();
        using StreamReader reader = new(stream, Encoding.UTF8);
        await using StreamWriter writer = new(stream, new UTF8Encoding(false)) { AutoFlush = true, NewLine = "\n" };

        await writer.WriteLineAsync("HELLO test-token");
        Assert.Equal("OK", await reader.ReadLineAsync(TestContext.Current.CancellationToken));

        string frame = $"EVAL {Encode("Admin")} {Encode("1 + 1")}";
        Assert.True(frame.Length > 16);

        await writer.WriteLineAsync(frame);

        Assert.Equal("ERROR", await reader.ReadLineAsync(TestContext.Current.CancellationToken));
        Assert.Equal(
            "The submission is too large for the REPL.",
            Decode((await reader.ReadLineAsync(TestContext.Current.CancellationToken))!));
    }

    [Fact]
    public async Task TheReplDoesNotStartWithoutAToken()
    {
        MudWorld world = CreateWorld(out _);
        ServerReplOptions options = new() { Enabled = true, Port = 0, Token = "" };
        await using ReplListener listener = new(world, new RecordingSink(), options);
        ReplHostedService service = new(
            listener,
            new ServerOptions { Repl = options },
            NullLogger<ReplHostedService>.Instance);

        await service.StartAsync(TestContext.Current.CancellationToken);

        Assert.Equal(0, listener.Port);

        await service.StopAsync(TestContext.Current.CancellationToken);
    }

    private static MudWorld CreateWorld(out Character immortal)
    {
        MudWorld world = TestWorldBuilder.CreateWorld(TestAreaBuilder.CreateRoomData(3001));
        immortal = TestCharacterBuilder.CreatePlayer(
            world,
            "Admin",
            world.GetRoom(3001)!,
            Levels.HighImmortal);
        return world;
    }

    private static RunningRepl Start(
        MudWorld world,
        RecordingSink sink,
        string token,
        int maxRequestChars = 64 * 1024)
    {
        RunningRepl repl = new(world, sink, new ServerReplOptions
        {
            Port = 0,
            Token = token,
            Timeout = TimeSpan.FromSeconds(10),
            MaxRequestChars = maxRequestChars,
        });

        repl.Listener.Start();
        return repl;
    }

    private static async Task<TcpClient> ConnectAsync(int port)
    {
        TcpClient client = new();
        await client.ConnectAsync(IPAddress.Loopback, port, TestContext.Current.CancellationToken);
        return client;
    }

    private static async Task<string[]> EvaluateAsync(
        StreamWriter writer,
        StreamReader reader,
        string name,
        string code)
    {
        List<string> lines = [];

        await writer.WriteLineAsync($"EVAL {Encode(name)} {Encode(code)}");

        while (true)
        {
            string line = (await reader.ReadLineAsync(TestContext.Current.CancellationToken))!;

            if (line == "END")
            {
                lines.Add(line);
                return [.. lines];
            }

            if (line == "ERROR")
            {
                lines.Add(line);
                lines.Add(Decode((await reader.ReadLineAsync(TestContext.Current.CancellationToken))!));
                return [.. lines];
            }

            lines.Add(line == "BEGIN" ? line : Decode(line));
        }
    }

    private sealed class RunningRepl : IAsyncDisposable
    {
        private readonly CancellationTokenSource _pumpStop = new();
        private readonly Task _pump;

        public RunningRepl(MudWorld world, RecordingSink sink, ServerReplOptions options)
        {
            Listener = new ReplListener(world, sink, options);
            _pump = Task.Run(
                async () =>
                {
                    try
                    {
                        while (!_pumpStop.IsCancellationRequested)
                        {
                            world.DrainActions();
                            await Task.Delay(2, _pumpStop.Token);
                        }
                    }
                    catch (OperationCanceledException)
                    {
                        // The test finished.
                    }
                },
                CancellationToken.None);
        }

        public ReplListener Listener { get; }

        public int Port => Listener.Port;

        public async ValueTask DisposeAsync()
        {
            await _pumpStop.CancelAsync();
            await _pump;
            _pumpStop.Dispose();
            await Listener.DisposeAsync();
        }
    }

    private static string Encode(string text) =>
        Convert.ToBase64String(Encoding.UTF8.GetBytes(text));

    private static string Decode(string text) =>
        Encoding.UTF8.GetString(Convert.FromBase64String(text));
}
