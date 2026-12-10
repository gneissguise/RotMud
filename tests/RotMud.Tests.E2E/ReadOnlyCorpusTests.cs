using System.Globalization;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using RotMud.Core.Domain;
using RotMud.Core.Domain.Notes;
using RotMud.Core.Flags;
using RotMud.Core.Serialization;
using RotMud.Server.Persistence;
using RotMud.Server.Persistence.Migrations;
using RotMud.Server.Security;
using RotMud.TestKit.Infrastructure;

namespace RotMud.Tests.E2E;

/// <summary>
/// The read-only corpus probe: a whole session's worth of writes against a world the process
/// cannot write to.
/// </summary>
/// <remarks>
/// <para>
/// Every path that used to leave a file behind is exercised here against a copy of the corpus with
/// its write permission removed: <c>asave world</c> as a builder, a posted note, a <c>bug</c>, and
/// <c>wizlist add</c>. The changes have to be readable from the database afterwards, and every
/// corpus file has to hash the same as it did before the boot. A future store that writes a file
/// fails here rather than on a builder's disk, which is the regression test for 6.13 to 6.16.
/// </para>
/// <para>
/// The permissions are the point. A store that still opened a file for writing would throw
/// <see cref="UnauthorizedAccessException"/> inside the pulse or the save worker, which shows up
/// as a failed save rather than a silently rewritten corpus; the hash comparison then proves the
/// read paths did not rewrite anything either.
/// </para>
/// <para>
/// The database lives outside the hardened tree, because it is the one path the process is allowed
/// to write. Its rows are read back after the host has stopped, which is also how the clean
/// shutdown is checked: a queue that did not drain leaves the note or the roster missing.
/// </para>
/// </remarks>
[Collection("Kestrel")]
[Trait("Suite", "E2E")]
[Trait("Speed", "Slow")]
public class ReadOnlyCorpusTests
{
    private const string Builder = "Prober";
    private const string Password = "hunter2";
    private const string RosterEntry = "ProbeScribe";

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(120);

    private readonly record struct Frame(WebSocketMessageType Type, string Payload);

    [Fact]
    public async Task ASessionWritesOnlyTheDatabaseWhenTheCorpusCannotBeWritten()
    {
        using TempDirectory root = new();
        using TempDatabase database = new();

        SeedCorpus(root.Path);
        await SeedBuilderAsync(database);

        IReadOnlyList<string> before = HashTree(root.Path);
        Harden(root.Path);

        try
        {
            await RunSessionAsync(root.Path, database.Path);

            // Two boots' worth of reads and one session's worth of writes, and the tree is
            // byte for byte what it was.
            Assert.Equal(before, HashTree(root.Path));
        }
        finally
        {
            Thaw(root.Path);
        }

        SqliteDatabase stored = new(database.Path);
        AreaStore areas = new(stored);

        Assert.NotEmpty(areas.LoadAreas());
        Assert.Contains(areas.LoadAreas(), area => area.FileName == "limbo.are");
        Assert.NotNull(areas.LoadList());

        NoteBook book = new();
        Assert.Equal(1, NoteRepository.Load(book, stored));
        Assert.Equal("Disk", book.Board(NoteKind.Note).Notes[0].Subject);

        Assert.Equal(1, CountReports(stored, "bugs"));

        WizList roster = new();
        WizListRepository.Load(roster, stored);
        Assert.Contains(roster.Entries, entry => entry.Name == RosterEntry);
        Assert.Contains(roster.Entries, entry => entry.Name == "ProbeAdmin");

        // The character row is the one store outside the two boot phases, and it survived too.
        CharacterSaveData? saved = await new CharacterRepository(stored).LoadAsync(
            CharacterSaveData.NormalizeName(Builder), TestContext.Current.CancellationToken);

        Assert.NotNull(saved);
        Assert.Equal(Levels.MaxLevel, saved.Level);
    }

    [Fact]
    public async Task ASecondBootReadsTheDatabaseAndImportsNothing()
    {
        using TempDirectory root = new();
        using TempDatabase database = new();

        SeedCorpus(root.Path);

        IReadOnlyList<string> before = HashTree(root.Path);
        Harden(root.Path);

        try
        {
            Boot(root.Path, database.Path);
            int first = WizListRepository.Count(new SqliteDatabase(database.Path));

            Boot(root.Path, database.Path);
            int second = WizListRepository.Count(new SqliteDatabase(database.Path));

            // The legacy roster file is read once, when its table is still empty. A second boot
            // that reread it would double the count, and a boot that rewrote it would break the
            // hash below.
            Assert.Equal(1, first);
            Assert.Equal(first, second);
            Assert.Equal(before, HashTree(root.Path));
        }
        finally
        {
            Thaw(root.Path);
        }
    }

    [Fact]
    public void AFreshFileMigratesFromAScriptsTreeItCannotWrite()
    {
        using TempDirectory corpus = new();
        using TempDirectory data = new();

        SeedCorpus(corpus.Path);

        string databasePath = Path.Combine(data.Path, "rotmud.db");
        IReadOnlyList<string> before = HashTree(corpus.Path);
        Harden(corpus.Path);

        try
        {
            // An empty file, and the only scripts in configuration live in a tree with no write
            // permission. This is the container: the image ships the versions, the volume holds
            // the one file the process may write.
            Boot(corpus.Path, databasePath);

            Assert.Equal(before, HashTree(corpus.Path));
        }
        finally
        {
            Thaw(corpus.Path);
        }

        SqliteDatabase migrated = new(databasePath);

        Assert.Equal((long)MigrationCatalog.Shipped.NewestVersion, Count(migrated, "PRAGMA user_version;"));
        Assert.Equal(
            (long)MigrationCatalog.Shipped.NewestVersion,
            Count(migrated, "SELECT COUNT(*) FROM schema_migrations;"));

        // The content snapshot came from the read-only tree as well, so this boot is a full
        // install rather than only a schema.
        Assert.Equal(2L, Count(migrated, "SELECT COUNT(*) FROM characters;"));
    }

    /// <summary>Starts a host, boots the world, and stops it again.</summary>
    /// <param name="corpusRoot">Read-only tree the world is read from.</param>
    /// <param name="databasePath">Database the host writes to.</param>
    private static void Boot(string corpusRoot, string databasePath)
    {
        using ReadOnlyCorpusServerFactory factory = new(corpusRoot, databasePath);

        // Resolving the world forces both boot phases to run.
        Assert.NotEmpty(factory.Services.GetRequiredService<MudWorld>().Areas);
    }

    /// <summary>Logs in as the seeded immortal, writes to every store, and quits.</summary>
    /// <param name="corpusRoot">Read-only tree the world is read from.</param>
    /// <param name="databasePath">Database the host writes to.</param>
    private static async Task RunSessionAsync(string corpusRoot, string databasePath)
    {
        using CancellationTokenSource cts = new(Timeout);
        using ReadOnlyCorpusServerFactory factory = new(corpusRoot, databasePath);

        Assert.NotEmpty(factory.Services.GetRequiredService<MudWorld>().Areas);

        using WebSocket socket = await LoginAsync(factory, cts.Token);

        await CommandAsync(socket, "asave world\n", "You saved the world.", cts.Token);

        await CommandAsync(socket, "note + the corpus was not written\n", "Ok.", cts.Token);
        await CommandAsync(socket, "note to all\n", "Ok.", cts.Token);
        await CommandAsync(socket, "note subject Disk\n", "Ok.", cts.Token);

        // post answers nothing, so the list behind it is what confirms the write.
        await SendTextAsync(socket, "note post\n", cts.Token);
        await CommandAsync(socket, "note list\n", "Disk", cts.Token);

        await CommandAsync(socket, "bug the room stayed on disk\n", "Bug logged.", cts.Token);
        await SendTextAsync(socket, "wizlist add " + Levels.MaxLevel.ToString(CultureInfo.InvariantCulture)
            + " ProbeAdmin\n", cts.Token);
        await CommandAsync(socket, "wizlist\n", "ProbeAdmin", cts.Token);

        // quit detaches the character, which queues the save this test reads back.
        await SendTextAsync(socket, "quit\n", cts.Token);
        await ReadUntilAsync(socket, frame => frame.Type == WebSocketMessageType.Close, cts.Token);

        // Disposing the host is the clean shutdown: every save queue drains here.
    }

    private static async Task<WebSocket> LoginAsync(ReadOnlyCorpusServerFactory factory, CancellationToken cancellationToken)
    {
        WebSocketClient client = factory.Server.CreateWebSocketClient();
        WebSocket socket = await client.ConnectAsync(new Uri(factory.Server.BaseAddress, "ws"), cancellationToken);

        await ReadUntilAsync(socket, frame => Text(frame, "wish to use"), cancellationToken);
        await SendTextAsync(socket, Builder + "\n", cancellationToken);

        await ReadUntilAsync(socket, frame => Text(frame, "Password: "), cancellationToken);
        await SendTextAsync(socket, Password + "\n", cancellationToken);

        await AcknowledgeMotdAsync(socket, cancellationToken);
        await ReadUntilAsync(socket, frame => Text(frame, LoginHandshake.WelcomeLine), cancellationToken);

        return socket;
    }

    private static async Task CommandAsync(
        WebSocket socket,
        string command,
        string expected,
        CancellationToken cancellationToken)
    {
        await SendTextAsync(socket, command, cancellationToken);
        await ReadUntilAsync(socket, frame => Text(frame, expected), cancellationToken);
    }

    /// <summary>Stores an immortal, because <c>asave</c> and <c>wizlist add</c> are staff verbs.</summary>
    /// <param name="database">Database to seed.</param>
    private static async Task SeedBuilderAsync(TempDatabase database)
    {
        Character template = new(0, Builder)
        {
            Level = Levels.MaxLevel,
            Security = 9,
            Position = Positions.Standing,
            DefaultPosition = Positions.Standing,
            Comm = CommFlags.Compact | CommFlags.Prompt,
            Act = (ActFlags)(ulong)PlayerFlags.Colour,
            ArmorClass = [100, 100, 100, 100],
        };

        CharacterSaveData save = CharacterSaveData.FromCharacter(template, TimeProvider.System.GetUtcNow());

        Assert.True(await database.CreateRepository().CreateAsync(
            save,
            new Argon2idPasswordHasher(Argon2Options.CheapForTests).Hash(Password)));
    }

    private static int CountReports(SqliteDatabase database, string channel)
    {
        using SqliteConnection connection = database.Open();
        using SqliteCommand command = connection.CreateCommand();

        command.CommandText = "SELECT COUNT(*) FROM reports WHERE channel = @channel;";
        command.Parameters.AddWithValue("@channel", channel);

        return Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture);
    }

    private static long Count(SqliteDatabase database, string sql)
    {
        using SqliteConnection connection = database.Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = sql;

        return Convert.ToInt64(command.ExecuteScalar(), CultureInfo.InvariantCulture);
    }

    /// <summary>Copies the corpus, both help files, the scripts, and a legacy roster into one root.</summary>
    /// <param name="root">Root to fill.</param>
    private static void SeedCorpus(string root)
    {
        // The runtime state under content/data is deliberately not copied: the probe's database
        // lives outside the hardened tree, and a developer's own database must never leak in.
        string content = Path.Combine(RepositoryRoot(), "content");
        string target = Path.Combine(root, "content");

        Directory.CreateDirectory(Path.Combine(target, "area"));
        CopyTree(Path.Combine(content, "area"), Path.Combine(target, "area"));

        File.Copy(Path.Combine(content, "licensing.are"), Path.Combine(target, "licensing.are"));
        File.Copy(Path.Combine(content, "game-help.are"), Path.Combine(target, "game-help.are"));
        CopyTree(Path.Combine(content, "migrations"), Path.Combine(target, "migrations"));

        string boards = Path.Combine(root, "boards");
        Directory.CreateDirectory(boards);
        File.WriteAllText(Path.Combine(boards, WizListRepository.FileName), RosterEntry + " " + Levels.MaxLevel + "\n");
    }

    private static void CopyTree(string source, string target)
    {
        Directory.CreateDirectory(target);

        foreach (string file in Directory.GetFiles(source))
        {
            File.Copy(file, Path.Combine(target, Path.GetFileName(file)));
        }

        foreach (string directory in Directory.GetDirectories(source))
        {
            CopyTree(directory, Path.Combine(target, Path.GetFileName(directory)));
        }
    }

    /// <summary>Hashes every file under a root, so one stray byte is visible.</summary>
    /// <param name="root">Root to walk.</param>
    /// <returns>One <c>relative-path hash</c> line per file, in ordinal path order.</returns>
    private static IReadOnlyList<string> HashTree(string root) =>
        [
            .. Directory.GetFiles(root, "*", SearchOption.AllDirectories)
                .Select(path => Path.GetRelativePath(root, path).Replace('\\', '/') + " "
                    + Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))))
                .Order(StringComparer.Ordinal),
        ];

    /// <summary>Removes write permission from every file and directory under a root.</summary>
    /// <param name="root">Root to harden.</param>
    /// <remarks>
    /// The test suite runs on Linux, which is the deployment target for the container image. On
    /// Windows the ACLs do not express this cheaply, so the probe loses only the write refusal and
    /// keeps the hash comparison.
    /// </remarks>
    private static void Harden(string root)
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        foreach (string file in Directory.GetFiles(root, "*", SearchOption.AllDirectories))
        {
            File.SetUnixFileMode(file, UnixFileMode.UserRead);
        }

        foreach (string directory in Directory.GetDirectories(root, "*", SearchOption.AllDirectories)
            .OrderByDescending(path => path.Length))
        {
            File.SetUnixFileMode(directory, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        }

        File.SetUnixFileMode(root, UnixFileMode.UserRead | UnixFileMode.UserExecute);
    }

    /// <summary>Puts the write permission back so the temporary tree can be deleted.</summary>
    /// <param name="root">Root to thaw.</param>
    private static void Thaw(string root)
    {
        if (OperatingSystem.IsWindows() || !Directory.Exists(root))
        {
            return;
        }

        File.SetUnixFileMode(root, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);

        foreach (string directory in Directory.GetDirectories(root, "*", SearchOption.AllDirectories))
        {
            File.SetUnixFileMode(directory, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        foreach (string file in Directory.GetFiles(root, "*", SearchOption.AllDirectories))
        {
            File.SetUnixFileMode(file, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        }
    }

    private static string RepositoryRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);

        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "RotMud.slnx")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Could not find RotMud.slnx above the test binaries.");
    }

    private static bool Text(in Frame frame, string contains) =>
        frame.Type == WebSocketMessageType.Text && frame.Payload.Contains(contains, StringComparison.Ordinal);

    private static async Task<Frame> ReadUntilAsync(
        WebSocket socket,
        Func<Frame, bool> predicate,
        CancellationToken cancellationToken)
    {
        // Large enough for the whole welcome frame, which carries the arrival look and the prompt.
        byte[] buffer = new byte[64 * 1024];

        while (true)
        {
            WebSocketReceiveResult result = await socket.ReceiveAsync(buffer, cancellationToken);

            Frame frame = new(result.MessageType, Encoding.UTF8.GetString(buffer, 0, result.Count));

            if (predicate(frame))
            {
                return frame;
            }

            if (result.MessageType == WebSocketMessageType.Close)
            {
                Assert.Fail("The connection closed before the expected frame arrived.");
            }
        }
    }

    /// <summary>Acknowledges the message of the day every login prints.</summary>
    /// <param name="socket">Connection that just authenticated.</param>
    /// <param name="cancellationToken">Stops the wait.</param>
    /// <returns>A task that completes once the session is in the world.</returns>
    private static Task AcknowledgeMotdAsync(WebSocket socket, CancellationToken cancellationToken) =>
        LoginHandshake.AcknowledgeMotdAsync(
            (text, token) => SendTextAsync(socket, text, token),
            async token =>
            {
                byte[] buffer = new byte[64 * 1024];
                WebSocketReceiveResult result = await socket.ReceiveAsync(buffer, token);

                return (result.MessageType == WebSocketMessageType.Binary, Encoding.UTF8.GetString(buffer, 0, result.Count));
            },
            cancellationToken);

    private static async Task SendTextAsync(WebSocket socket, string text, CancellationToken cancellationToken) =>
        await socket.SendAsync(
            Encoding.UTF8.GetBytes(text),
            WebSocketMessageType.Text,
            endOfMessage: true,
            cancellationToken);
}
