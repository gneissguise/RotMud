using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using RotMud.Commands.Interp;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Server.Persistence;

namespace RotMud.Tests.Security;

/// <summary>
/// The ban list, the file it lives in, and the four access verbs.
/// </summary>
[Collection("Sqlite")]
[Trait("Suite", "Security")]
[Trait("Speed", "Fast")]
public class BanTests
{
    private static (MudWorld World, Room Room) OneRoom()
    {
        MudWorld world = CommandFixtures.CreateWorld(new RoomData
        {
            Vnum = 3001,
            Name = "A room",
            Description = "It is plain.",
        });

        return (world, world.Rooms[0]);
    }

    private static string TempPath() =>
        Path.Combine(Path.GetTempPath(), $"rotmud-bans-{Guid.NewGuid():N}.db");

    private static RecordingSink Run(MudWorld world, Character ch, BanStore store, string line)
    {
        RecordingSink sink = new();
        new Interpreter().Execute(new CommandContext(ch, world, sink, bans: store), line);
        return sink;
    }

    [Fact]
    public void MatchesIgnoresTheCaseOfTheHost()
    {
        BanList list = BanList.Empty.With(new BanEntry("evil.net", 102, BanFlags.All));

        Assert.True(list.Matches("HOST.EVIL.NET", BanFlags.All));
        Assert.True(list.Matches("Evil.Net", BanFlags.All));
    }

    [Fact]
    public void ConcurrentAddsPublishEveryRecord()
    {
        using TempDatabase database = new();
        BanStore store = new(database.Database);

        // The snapshot swap is a compare-exchange loop, so a caller off the pulse thread cannot
        // drop another caller's record the way a plain read-modify-write would.
        Parallel.For(0, 8, worker =>
        {
            for (int index = 0; index < 25; index++)
            {
                store.Add(new BanEntry(
                    $"host{worker}-{index}.example",
                    102,
                    BanFlags.All | BanFlags.Permanent));
            }
        });

        Assert.Equal(200, store.Current.Entries.Count);
    }

    [Fact]
    public void APrefixRecordMatchesTheEndOfAHost()
    {
        BanList list = BanList.Empty.With(new BanEntry("example.com", 102, BanFlags.All | BanFlags.Prefix));

        Assert.True(list.Matches("host.example.com", BanFlags.All));
        Assert.False(list.Matches("evil.net", BanFlags.All));
    }

    [Fact]
    public void ASuffixRecordMatchesTheStartOfAHost()
    {
        BanList list = BanList.Empty.With(new BanEntry("192.168.", 102, BanFlags.All | BanFlags.Suffix));

        Assert.True(list.Matches("192.168.1.7", BanFlags.All));
        Assert.False(list.Matches("10.0.1.7", BanFlags.All));
    }

    [Fact]
    public void ARecordWithNeitherWildcardMatchesAnywhereInTheHost()
    {
        BanList list = BanList.Empty.With(new BanEntry("evil", 102, BanFlags.All));

        Assert.True(list.Matches("host.evil", BanFlags.All));
        Assert.True(list.Matches("evil", BanFlags.All));
        Assert.False(list.Matches("good.host", BanFlags.All));
    }

    [Fact]
    public void TheWildcardsDoNotNarrowTheMatchBecauseTheSourceTestsEveryRecordAnyway()
    {
        // The source's fourth comparison carries no wildcard condition, so `*aol*` matches
        // any host that contains, starts with, or ends with `aol`, exactly like a bare `aol`.
        BanList list = BanList.Empty.With(
            new BanEntry("aol", 102, BanFlags.Prefix | BanFlags.Suffix | BanFlags.All));

        Assert.True(list.Matches("aol.com", BanFlags.All));
        Assert.True(list.Matches("host.aol", BanFlags.All));
        Assert.False(list.Matches("xyz", BanFlags.All));
    }

    [Fact]
    public void TheKindSelectsWhichRecordsAreConsidered()
    {
        BanList list = BanList.Empty.With(new BanEntry("guests", 102, BanFlags.Newbies));

        Assert.True(list.Matches("guests.example", BanFlags.Newbies));
        Assert.False(list.Matches("guests.example", BanFlags.All));
        Assert.False(list.Matches("guests.example", BanFlags.Permit));
    }

    [Fact]
    public void AddingReplacesARecordWithTheSameNameAndPutsItFirst()
    {
        BanList list = BanList.Empty
            .With(new BanEntry("first", 102, BanFlags.All))
            .With(new BanEntry("first", 110, BanFlags.Permit));

        Assert.Single(list.Entries);
        Assert.Equal(110, list.Entries[0].Level);
        Assert.Equal(BanFlags.Permit, list.Entries[0].Flags);
    }

    [Fact]
    public void TheTableKeepsOnlyPermanentRecords()
    {
        string path = TempPath();

        try
        {
            SqliteDatabase first = new(path);
            first.Initialize();

            BanStore store = new(first);
            store.Add(new BanEntry("perm.example", 102, BanFlags.All | BanFlags.Permanent));
            store.Add(new BanEntry("temp.example", 102, BanFlags.All));
            store.Save(store.Current);

            BanStore reloaded = new(new SqliteDatabase(path));

            Assert.Equal(1, reloaded.Load());
            Assert.Equal("perm.example", Assert.Single(reloaded.Current.Entries).Name);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            File.Delete(path);
        }
    }

    [Fact]
    public void SavingAnEmptyListClearsTheTable()
    {
        string path = TempPath();

        try
        {
            SqliteDatabase first = new(path);
            first.Initialize();

            BanStore store = new(first);
            store.Save(BanList.Empty.With(new BanEntry("x", 1, BanFlags.All | BanFlags.Permanent)));
            store.Save(BanList.Empty);

            Assert.Equal(0, new BanStore(new SqliteDatabase(path)).Load());
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            File.Delete(path);
        }
    }

    [Fact]
    public async Task StoppingTheWorkerWritesTheBanQueuedJustBeforeTheHalt()
    {
        using TempDatabase database = new();
        BanStore store = new(database.Database);

        // Queued with no worker running, which is the state a halt leaves the queue in.
        store.Save(BanList.Empty.With(new BanEntry("example.net", 102, BanFlags.All | BanFlags.Permanent)));

        BanSaveWorker worker = new(store, NullLogger<BanSaveWorker>.Instance);

        await worker.StartAsync(CancellationToken.None);
        await worker.StopAsync(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(15), TestContext.Current.CancellationToken);

        BanStore reloaded = new(database.Database);
        Assert.Equal(1, reloaded.Load());
    }

    [Fact]
    public void BanRecordsTheSiteWithTheSpeakersTrust()
    {
        (MudWorld world, Room room) = OneRoom();
        Character staff = CommandFixtures.CreatePlayer(world, "Builder", room, level: 110);
        using TempDatabase database = new();
        BanStore store = new(database.Database);

        string text = Run(world, staff, store, "ban *example.net all").Text;

        Assert.Contains("example.net has been banned.", text, StringComparison.Ordinal);

        BanEntry entry = Assert.Single(store.Entries);
        Assert.Equal("example.net", entry.Name);
        Assert.Equal(BanFlags.All | BanFlags.Prefix, entry.Flags);
        Assert.Equal(TrustResolver.Resolve(staff), entry.Level);
        Assert.Equal("*example.net", entry.Pattern);
    }

    [Fact]
    public void PermBanAddsThePermanentBit()
    {
        (MudWorld world, Room room) = OneRoom();
        Character staff = CommandFixtures.CreatePlayer(world, "Builder", room, level: 110);
        using TempDatabase database = new();
        BanStore store = new(database.Database);

        _ = Run(world, staff, store, "permban guests newbies");

        BanEntry entry = Assert.Single(store.Entries);
        Assert.Equal(BanFlags.Newbies | BanFlags.Permanent, entry.Flags);
        Assert.True(entry.IsPermanent);
    }

    [Fact]
    public void AnUnacceptableBanTypeIsRefused()
    {
        (MudWorld world, Room room) = OneRoom();
        Character staff = CommandFixtures.CreatePlayer(world, "Builder", room, level: 110);
        using TempDatabase database = new();
        BanStore store = new(database.Database);

        string text = Run(world, staff, store, "ban somewhere wombat").Text;

        Assert.Contains("Acceptable ban types are all, newbies, and permit.", text, StringComparison.Ordinal);
        Assert.Empty(store.Entries);
    }

    [Fact]
    public void ABanSetByAHigherPowerCannotBeOverwritten()
    {
        (MudWorld world, Room room) = OneRoom();
        Character staff = CommandFixtures.CreatePlayer(world, "Builder", room, level: 110);
        using TempDatabase database = new();
        BanStore store = new(database.Database);

        store.Add(new BanEntry("example.net", 111, BanFlags.All));

        string text = Run(world, staff, store, "ban example.net all").Text;

        Assert.Contains("That ban was set by a higher power.", text, StringComparison.Ordinal);
        Assert.Equal(111, Assert.Single(store.Entries).Level);
    }

    [Fact]
    public void AllowLiftsABanAndReportsAnUnknownSite()
    {
        (MudWorld world, Room room) = OneRoom();
        Character staff = CommandFixtures.CreatePlayer(world, "Builder", room, level: 110);
        using TempDatabase database = new();
        BanStore store = new(database.Database);

        store.Add(new BanEntry("example.net", 102, BanFlags.All));

        Assert.Contains(
            "Ban on example.net lifted.",
            Run(world, staff, store, "allow example.net").Text,
            StringComparison.Ordinal);
        Assert.Empty(store.Entries);

        Assert.Contains(
            "Site is not banned.",
            Run(world, staff, store, "allow example.net").Text,
            StringComparison.Ordinal);
    }

    [Fact]
    public void AllowRefusesABanSetAboveTheSpeakersTrust()
    {
        (MudWorld world, Room room) = OneRoom();
        Character staff = CommandFixtures.CreatePlayer(world, "Builder", room, level: 110);
        using TempDatabase database = new();
        BanStore store = new(database.Database);

        store.Add(new BanEntry("example.net", 111, BanFlags.All));

        Assert.Contains(
            "You are not powerful enough to lift that ban.",
            Run(world, staff, store, "allow example.net").Text,
            StringComparison.Ordinal);
        Assert.Single(store.Entries);
    }

    [Fact]
    public void BanWithNoArgumentListsTheRecords()
    {
        (MudWorld world, Room room) = OneRoom();
        Character staff = CommandFixtures.CreatePlayer(world, "Builder", room, level: 110);
        using TempDatabase database = new();
        BanStore store = new(database.Database);

        Assert.Contains(
            "No sites banned at this time.",
            Run(world, staff, store, "ban").Text,
            StringComparison.Ordinal);

        store.Add(new BanEntry("example.net", 102, BanFlags.All | BanFlags.Permanent));

        string text = Run(world, staff, store, "ban").Text;

        Assert.Contains("Banned sites", text, StringComparison.Ordinal);
        Assert.Contains("example.net", text, StringComparison.Ordinal);
        Assert.Contains("perm", text, StringComparison.Ordinal);
    }

    [Fact]
    public void DenyFlagsTheVictimAndEndsTheirSession()
    {
        (MudWorld world, Room room) = OneRoom();
        Character staff = CommandFixtures.CreatePlayer(world, "Builder", room, level: 110);
        Character victim = CommandFixtures.CreatePlayer(world, "Cheater", room, level: 5);
        using TempDatabase database = new();
        BanStore store = new(database.Database);

        RecordingSink sink = Run(world, staff, store, "deny Cheater");

        Assert.NotEqual(0UL, (ulong)victim.Act & (ulong)PlayerFlags.Deny);
        Assert.Contains(victim, sink.ClosedSessions);
        Assert.Contains("You are denied access!", sink.TextFor(victim), StringComparison.Ordinal);
        Assert.Contains("OK.", sink.TextFor(staff), StringComparison.Ordinal);
    }

    [Fact]
    public void DenyRefusesAnEqualOrHigherTrustVictim()
    {
        (MudWorld world, Room room) = OneRoom();
        Character staff = CommandFixtures.CreatePlayer(world, "Builder", room, level: 110);
        Character peer = CommandFixtures.CreatePlayer(world, "Peer", room, level: 110);
        using TempDatabase database = new();
        BanStore store = new(database.Database);

        string text = Run(world, staff, store, "deny Peer").Text;

        Assert.Contains("You failed.", text, StringComparison.Ordinal);
        Assert.Equal(0UL, (ulong)peer.Act & (ulong)PlayerFlags.Deny);
    }
}
