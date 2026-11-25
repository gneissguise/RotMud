using System.Net;
using System.Net.Sockets;
using Microsoft.Extensions.Logging.Abstractions;
using RotMud.Scripting.Repl;
using RotMud.Server.Repl;

namespace RotMud.TestKit;

/// <summary>
/// One loopback REPL listener on an ephemeral port and one client connected to it, over a fixture
/// that drains the world's action queue.
/// </summary>
/// <remarks>
/// The listener is given port zero, so nothing in the suite depends on a fixed number and two runs
/// cannot collide. Its fixture owns the pulse that runs a session's submissions, which is why the
/// fixture outlives the server here: a session queues its work rather than compiling it on the
/// socket's thread.
/// </remarks>
public sealed class ReplSessionHarness : IAsyncDisposable
{
    /// <summary>How long a read waits before it fails the case.</summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);

    private ReplSessionHarness(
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
    }

    public ReplFixtures Fixture { get; }

    public ReplServer Server { get; }

    public TcpClient Client { get; }

    public StreamReader Reader { get; }

    public StreamWriter Writer { get; }

    /// <summary>The banner the server wrote before the first prompt.</summary>
    public string Banner { get; private set; } = "";

    /// <summary>The prompt that followed the banner, which a signed-in case starts past.</summary>
    public string FirstPrompt { get; private set; } = "";

    /// <summary>Connects without signing in, for the cases that watch the gate itself.</summary>
    /// <returns>The connected harness.</returns>
    public static async Task<ReplSessionHarness> ConnectAsync()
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

        return new ReplSessionHarness(
            fixture,
            server,
            client,
            new StreamReader(stream),
            new StreamWriter(stream) { AutoFlush = true, NewLine = "\n" });
    }

    /// <summary>Connects and signs in with the fixture's immortal.</summary>
    /// <returns>The signed-in harness.</returns>
    public static async Task<ReplSessionHarness> OpenAsync()
    {
        ReplSessionHarness harness = await ConnectAsync();

        await harness.SignInAsync();

        return harness;
    }

    /// <summary>
    /// Sends the fixture's credentials and reads past the banner. The prompts carry no line
    /// terminator, so they can only be read back as part of the first line that ends.
    /// </summary>
    /// <returns>A task that completes after the banner line and the first prompt.</returns>
    public async Task SignInAsync()
    {
        await SendAsync(ReplFixtures.AccountName);
        await SendAsync(ReplFixtures.Password);

        Banner = await ReadLineAsync() ?? "";
        FirstPrompt = await ReadLineAsync() ?? "";
    }

    /// <summary>Sends one line.</summary>
    /// <param name="line">Line to send.</param>
    /// <returns>A task that completes when the line is flushed.</returns>
    public async Task SendAsync(string line)
    {
        await Writer.WriteLineAsync(line);
        await Writer.FlushAsync();
    }

    /// <summary>Reads one line, or null at end of stream.</summary>
    /// <returns>The line, or null when the peer closed.</returns>
    public Task<string?> ReadLineAsync() => Read(Reader);

    /// <summary>Reads a prompt, which is written without a line terminator.</summary>
    /// <param name="length">How many characters the prompt carries.</param>
    /// <returns>The prompt text.</returns>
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

        Fixture.Dispose();
    }

    private static async Task<string?> Read(StreamReader reader) =>
        await reader.ReadLineAsync().WaitAsync(Timeout);
}
