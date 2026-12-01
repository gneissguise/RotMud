using System.Diagnostics;
using RotMud.Commands.Interp;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Tests.Unit.Staff;

/// <summary>
/// The immortal tools at the size a live world reaches: a thousand objects, two hundred mobiles,
/// five hundred rooms, a hundred players, a hundred bans, and two hundred sockets.
/// </summary>
/// <remarks>
/// <para>
/// Every staff verb is covered by its own cases, all of them in a world holding three rooms and two
/// characters. That shape proves the refusals and the text and says nothing about the walks: a
/// <c>where</c> that stops at the first match, a <c>force all</c> whose audience filter is inverted,
/// or a <c>stat</c> that answers the wrong record all behave exactly like a working one in a world
/// that fits on a line.
/// </para>
/// <para>
/// Each case therefore builds the population its verb walks, measures the walk against a wall-clock
/// ceiling, and asserts on a count or an identity rather than on wording. The counts are what make a
/// case about the walk: a listing that stops early is a number, not a timeout.
/// </para>
/// </remarks>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class StaffScaleTests
{
    private static readonly TimeSpan Ceiling = TimeSpan.FromSeconds(5);

    /// <summary>How many objects the world holds, which is a large area's catalogue.</summary>
    private const int CatalogObjects = 1_000;

    /// <summary>How many mobiles the world holds.</summary>
    private const int CatalogMobiles = 200;

    /// <summary>How many rooms the players are spread across.</summary>
    private const int Rooms = 500;

    /// <summary>How many players a crowd case walks.</summary>
    private const int Players = 100;

    /// <summary>
    /// <c>where</c> names every player in the area across five hundred rooms, and the lines are
    /// counted rather than the header trusted.
    /// </summary>
    /// <remarks>
    /// The source's no-argument branch walks the descriptor list and prints a line per
    /// <c>CON_PLAYING</c> session. A scan that broke out of its loop on the first match would print
    /// one line and fail with a number here.
    /// </remarks>
    [Fact]
    public void WhereListsEveryPlayerAcrossFiveHundredRooms()
    {
        Stage stage = new(rooms: Rooms);

        for (int index = 0; index < Players; index++)
        {
            stage.Player(Name(index), stage.RoomAt(index % Rooms));
        }

        Stopwatch elapsed = Stopwatch.StartNew();
        string text = stage.Run(stage.Watcher, "where");
        elapsed.Stop();

        // One header, then a line for every player including the watcher, and nothing else.
        Assert.Equal(Players + 2, text.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length);
        Assert.True(elapsed.Elapsed < Ceiling, $"where over {Players} players took {elapsed.Elapsed}.");
    }

    /// <summary>
    /// <c>where &lt;name&gt;</c> stops at the first match, which is the source's own <c>break</c>, so
    /// the other half of the walk is pinned: one name answers one line.
    /// </summary>
    [Fact]
    public void WhereByNameAnswersOneLine()
    {
        Stage stage = new(rooms: Rooms);

        for (int index = 0; index < Players; index++)
        {
            stage.Player(Name(index), stage.RoomAt(index % Rooms));
        }

        string text = stage.Run(stage.Watcher, "where " + Name(42));

        Assert.Contains(Name(42), text, StringComparison.Ordinal);
        Assert.Single(text.Split('\n', StringSplitOptions.RemoveEmptyEntries));
    }

    /// <summary>
    /// <c>force all</c> reaches every player below the speaker and nobody at or above them.
    /// </summary>
    /// <remarks>
    /// The crowd is half mortals and half heroes, so an inverted filter reaches the wrong half and a
    /// missing one reaches all of them. The forced line is <c>worth</c>, which every audience can run
    /// and which answers text, so the count is of the victims who answered.
    /// </remarks>
    [Fact]
    public void ForceAllReachesEveryPlayerBelowTheSpeaker()
    {
        Stage stage = new(rooms: Rooms);
        List<Character> crowd = [];

        for (int index = 0; index < Players; index++)
        {
            crowd.Add(stage.Player("Mortal" + index, stage.RoomAt(index % Rooms), level: 10));
            crowd.Add(stage.Player("Hero" + index, stage.RoomAt(index % Rooms), level: Levels.Hero));
        }

        string text = stage.Run(stage.Watcher, "force all worth");

        Assert.Equal("Ok.", text.Trim());
        Assert.Equal(2 * Players, crowd.Count(character => stage.Spoke(character)));
    }

    /// <summary>
    /// <c>force players</c> reaches the mortals and skips the heroes, so the two audience words are
    /// not the same word twice.
    /// </summary>
    [Fact]
    public void ForcePlayersSkipsTheHeroes()
    {
        Stage stage = new(rooms: Rooms);
        List<Character> mortals = [];
        List<Character> heroes = [];

        for (int index = 0; index < Players; index++)
        {
            mortals.Add(stage.Player("Mortal" + index, stage.RoomAt(index % Rooms), level: 10));
            heroes.Add(stage.Player("Hero" + index, stage.RoomAt(index % Rooms), level: Levels.Hero));
        }

        stage.Run(stage.Watcher, "force players worth");

        Assert.Equal(Players, mortals.Count(character => stage.Spoke(character)));
        Assert.Equal(0, heroes.Count(character => stage.Spoke(character)));
    }

    /// <summary>
    /// <c>transfer all</c> walks the whole crowd into one room without skipping anybody, which is the
    /// case a walk that mutated the collection it was reading would fail.
    /// </summary>
    [Fact]
    public void TransferAllMovesTheWholeCrowd()
    {
        Stage stage = new(rooms: Rooms);
        Room destination = stage.RoomAt(Rooms - 1);

        for (int index = 0; index < Players; index++)
        {
            stage.Player(Name(index), stage.RoomAt(index % (Rooms - 1)));
        }

        Stopwatch elapsed = Stopwatch.StartNew();
        stage.Run(stage.Watcher, "transfer all " + destination.Vnum);
        elapsed.Stop();

        Assert.Equal(Players, Roommates(destination));
        Assert.True(elapsed.Elapsed < Ceiling, $"transfer all over {Players} players took {elapsed.Elapsed}.");
    }

    /// <summary>
    /// <c>restore all</c> fills every player in the world, and a crowd of a hundred costs no more
    /// than the walk.
    /// </summary>
    [Fact]
    public void RestoreAllFillsEveryPlayer()
    {
        Stage stage = new(rooms: Rooms);
        List<Character> crowd = [];

        for (int index = 0; index < Players; index++)
        {
            Character player = stage.Player(Name(index), stage.RoomAt(index % Rooms));

            player.Vitals.Hit = 1;
            player.Vitals.Mana = 1;
            player.Vitals.Move = 1;
            crowd.Add(player);
        }

        Stopwatch elapsed = Stopwatch.StartNew();
        string text = stage.Run(stage.Watcher, "restore all");
        elapsed.Stop();

        Assert.False(string.IsNullOrWhiteSpace(text));
        Assert.All(crowd, player => Assert.Equal(player.Vitals.MaxHit, player.Vitals.Hit));
        Assert.All(crowd, player => Assert.Equal(player.Vitals.MaxMana, player.Vitals.Mana));
        Assert.True(elapsed.Elapsed < Ceiling, $"restore all took {elapsed.Elapsed}.");
    }

    /// <summary>
    /// <c>advance</c> raises a hundred players one at a time, and each ends at the level it was told.
    /// </summary>
    /// <remarks>
    /// The walk here is the speaker's own repeated lookup of a name in a hundred-player world, which
    /// is where a name that resolves to the wrong record shows up as the wrong level.
    /// </remarks>
    [Fact]
    public void AdvanceRaisesAHundredPlayers()
    {
        Stage stage = new(rooms: Rooms);
        List<Character> crowd = [];

        for (int index = 0; index < Players; index++)
        {
            crowd.Add(stage.Player(Name(index), stage.RoomAt(index % Rooms), level: 10));
        }

        Stopwatch elapsed = Stopwatch.StartNew();

        for (int index = 0; index < Players; index++)
        {
            stage.Run(stage.Watcher, "advance " + Name(index) + " 20");
        }

        elapsed.Stop();

        Assert.All(crowd, player => Assert.Equal(20, player.Level));
        Assert.True(elapsed.Elapsed < Ceiling, $"a hundred advances took {elapsed.Elapsed}.");
    }

    /// <summary>
    /// <c>stat obj</c> picks one record out of a thousand by its counted name, so the sweep is what
    /// the crowd makes interesting: the fifth hundredth trinket has to be that trinket.
    /// </summary>
    [Fact]
    public void StatFindsOneObjectInAThousand()
    {
        Stage stage = new(rooms: 4, objects: CatalogObjects);

        Stopwatch elapsed = Stopwatch.StartNew();
        string text = stage.Run(stage.Watcher, "stat obj 500.trinket");
        elapsed.Stop();

        Assert.Contains("trinket 500", text, StringComparison.Ordinal);
        Assert.True(elapsed.Elapsed < Ceiling, $"a stat over {CatalogObjects} objects took {elapsed.Elapsed}.");
    }

    /// <summary>The same counted lookup over two hundred mobiles, which is the other catalogue.</summary>
    [Fact]
    public void StatFindsOneMobileInTwoHundred()
    {
        Stage stage = new(rooms: 4, mobiles: CatalogMobiles);

        Stopwatch elapsed = Stopwatch.StartNew();
        string text = stage.Run(stage.Watcher, "stat mob 200.resident");
        elapsed.Stop();

        Assert.Contains("resident 0", text, StringComparison.Ordinal);
        Assert.True(elapsed.Elapsed < Ceiling, $"a stat over {CatalogMobiles} mobiles took {elapsed.Elapsed}.");
    }

    /// <summary>
    /// <c>purge</c> on a populated room empties its objects and extracts its mobiles while leaving
    /// every player standing, for a room holding hundreds of each.
    /// </summary>
    [Fact]
    public void PurgeEmptiesAPopulatedRoom()
    {
        Stage stage = new();
        Room crowded = stage.Watcher.InRoom!;

        for (int index = 0; index < 300; index++)
        {
            stage.Object(crowded);
        }

        for (int index = 0; index < 50; index++)
        {
            CommandFixtures.CreateMobile(stage.World, "mob" + index, "a resident", crowded);
        }

        stage.Player("Bystander", crowded);

        Stopwatch elapsed = Stopwatch.StartNew();
        stage.Run(stage.Watcher, "purge");
        elapsed.Stop();

        Assert.Null(crowded.Contents);
        Assert.Equal(2, Roommates(crowded));
        Assert.True(elapsed.Elapsed < Ceiling, $"purging a populated room took {elapsed.Elapsed}.");
    }

    /// <summary>
    /// <c>set char</c> and <c>flag char</c> reach one mobile out of a hundred by name, so a lookup
    /// that resolved the wrong record would change it.
    /// </summary>
    [Fact]
    public void SetAndFlagReachTheMobTheyName()
    {
        Stage stage = new(rooms: 4);
        List<Character> mobs = [];

        for (int index = 0; index < Players; index++)
        {
            mobs.Add(CommandFixtures.CreateMobile(
                stage.World,
                "mob" + index,
                "mob " + index,
                stage.RoomAt(index % 4)));
        }

        stage.Run(stage.Watcher, "set char mob77 level 30");
        stage.Run(stage.Watcher, "flag char mob77 act sentinel");

        Character target = Assert.Single(stage.World.Characters, character => character.Name == "mob77");

        Assert.Equal(30, target.Level);
        Assert.True(
            (target.Act & ActFlags.Sentinel) != 0,
            "flag char did not set the sentinel bit.");
        Assert.Equal(1, mobs.Count(mob => mob.Level == 30));
    }

    /// <summary>
    /// <c>ban</c> over a hundred sites and <c>allow</c> over the same list: every entry is recorded,
    /// and every one can be lifted by name.
    /// </summary>
    /// <remarks>
    /// The plan called the lifting verb <c>unban</c>, which ROT 1.4 does not have; the source's word
    /// is <c>allow</c>. The lookup runs over a hundred records for each edit, so a search that stopped
    /// at the first would leave most of them behind.
    /// </remarks>
    [Fact]
    public void BanAndAllowCoverAHundredSites()
    {
        Stage stage = new();

        Stopwatch elapsed = Stopwatch.StartNew();

        for (int index = 0; index < 100; index++)
        {
            stage.Run(stage.Watcher, "ban 10.0.0." + index);
        }

        Assert.Equal(100, stage.Bans.Entries.Count);

        for (int index = 0; index < 100; index++)
        {
            stage.Run(stage.Watcher, "allow 10.0.0." + index);
        }

        elapsed.Stop();

        Assert.Empty(stage.Bans.Entries);
        Assert.Equal(100, stage.Bans.Removed.Count);
        Assert.True(elapsed.Elapsed < Ceiling, $"two hundred ban edits took {elapsed.Elapsed}.");
    }

    /// <summary>
    /// <c>sockets</c> lists two hundred connections and its count line agrees with the rows it
    /// printed.
    /// </summary>
    [Fact]
    public void SocketsListsTwoHundredSessions()
    {
        Stage stage = new(rooms: 4, sockets: 200);

        Stopwatch elapsed = Stopwatch.StartNew();
        string text = stage.Run(stage.Watcher, "sockets");
        elapsed.Stop();

        string[] lines = text.Split('\n', StringSplitOptions.RemoveEmptyEntries);

        // A row per session and the count line under them. The watcher has no session of its own.
        Assert.Equal(201, lines.Length);
        Assert.Equal("200 users", lines[^1].Trim());
        Assert.True(elapsed.Elapsed < Ceiling, $"sockets over 200 sessions took {elapsed.Elapsed}.");
    }

    /// <summary>
    /// The two words that stop the world refuse to act on anything but the full spelling, so a
    /// mistyped halt in a crowded world is a sentence rather than an outage.
    /// </summary>
    /// <param name="line">Mistyped line a staff member types.</param>
    /// <param name="expected">The refusal it must answer.</param>
    [Theory]
    [InlineData("shutdow", "spell it out")]
    [InlineData("reboo", "spell it out")]
    public void AMistypedHaltIsRefused(string line, string expected)
    {
        Stage stage = new(rooms: Rooms);
        Fill(stage);

        string text = stage.Run(stage.Watcher, line);

        Assert.Contains(expected, text, StringComparison.Ordinal);
        Assert.Empty(stage.Control.Halts);
    }

    /// <summary>
    /// The spelled-out halt reaches the host once for a whole crowd, because it is a decision about
    /// the process rather than a walk over the characters.
    /// </summary>
    [Fact]
    public void AHaltReachesTheHostOnceForAWholeCrowd()
    {
        Stage stage = new(rooms: Rooms);
        Fill(stage);

        stage.Run(stage.Watcher, "shutdown now");

        (ServerHalt halt, _) = Assert.Single(stage.Control.Halts);

        Assert.Equal(ServerHalt.Shutdown, halt);
    }

    /// <summary>
    /// A crowd member's name. Padded, because <c>is_name</c> matches by prefix, so an unpadded
    /// <c>Walker1</c> also names <c>Walker10</c> through <c>Walker19</c>.
    /// </summary>
    /// <param name="index">Position in the crowd.</param>
    /// <returns>The name.</returns>
    private static string Name(int index) => "Walker" + index.ToString("00", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>Puts a hundred players across the stage's rooms.</summary>
    /// <param name="stage">Stage to fill.</param>
    private static void Fill(Stage stage)
    {
        for (int index = 0; index < Players; index++)
        {
            stage.Player(Name(index), stage.RoomAt(index % Rooms));
        }
    }

    /// <summary>How many characters stand in a room, by walking its list.</summary>
    /// <param name="room">Room to count.</param>
    /// <returns>The number of characters in it.</returns>
    private static int Roommates(Room room)
    {
        int count = 0;

        for (Character? person = room.People; person is not null; person = person.NextInRoom)
        {
            count++;
        }

        return count;
    }

    /// <summary>The object vnum the crowded-room case instances.</summary>
    private const int LitterVnum = 3900;

    /// <summary>
    /// A world with the population a case asks for, a watcher at the top of the ladder, and the three
    /// fakes a staff verb reaches the host through.
    /// </summary>
    private sealed class Stage
    {
        public Stage(int rooms = 4, int objects = 0, int mobiles = 0, int sockets = 0)
        {
            Area area = new(new AreaHeader
            {
                FileName = "scale.are",
                Name = "Scale",
                MinVnum = 3000,
                MaxVnum = 9999,
                Builders = "All",
                Security = 9,
            });

            for (int index = 0; index < rooms; index++)
            {
                area.Rooms.Add(new RoomData
                {
                    Vnum = 3000 + index,
                    Name = "Room " + index,
                    Description = "A room in a large area.\n\r",
                });
            }

            World.AddArea(area);

            World.AddObjectPrototype(new ObjectData
            {
                Vnum = LitterVnum,
                Name = "litter",
                ShortDescription = "some litter",
                Description = "Some litter lies here.\n\r",
                ItemType = ItemTypes.Trash,
                Level = 1,
                Value = new int[ObjectData.ValueCount],
            });

            Watcher = CommandFixtures.CreatePlayer(World, "Watcher", RoomAt(0), Levels.Implementor);
            Watcher.Security = 9;

            // The catalogue is live rather than prototypes, because stat resolves a record the way a
            // builder names one: the count.name form over the objects and mobiles in the world.
            for (int index = 0; index < objects; index++)
            {
                ObjectData prototype = new()
                {
                    Vnum = 4000 + index,
                    Name = "trinket",
                    ShortDescription = "trinket " + index,
                    Description = "A trinket lies here.\n\r",
                    ItemType = ItemTypes.Treasure,
                    Level = 1,
                    Value = new int[ObjectData.ValueCount],
                };

                World.AddObjectPrototype(prototype);

                GameObject item = GameObject.FromPrototype(prototype);

                World.AddGameObject(item);
                Watcher.InRoom!.AddObject(item);
            }

            for (int index = 0; index < mobiles; index++)
            {
                Character resident = CommandFixtures.CreateMobile(
                    World,
                    "resident" + index,
                    "resident " + index,
                    Watcher.InRoom!);

                resident.Level = 5;
            }

            for (int index = 0; index < sockets; index++)
            {
                Directory.Connected.Add(Player("Ghost" + index, RoomAt(index % rooms), level: 5));
            }
        }

        public MudWorld World { get; } = new();

        public RecordingSink Sink { get; } = new();

        public Character Watcher { get; }

        public FakeServerControl Control { get; } = new();

        public CountingDirectory Directory { get; } = new();

        public FakeBanControl Bans { get; } = new();

        public Room RoomAt(int index) => World.GetRoom(3000 + index)!;

        public Character Player(string name, Room room, int level = 10) =>
            CommandFixtures.CreatePlayer(World, name, room, level);

        /// <summary>Instances one piece of litter into a room.</summary>
        /// <param name="room">Room to drop it in.</param>
        public void Object(Room room)
        {
            GameObject item = GameObject.FromPrototype(World.GetObjectPrototype(LitterVnum)!);

            World.AddGameObject(item);
            room.AddObject(item);
        }

        /// <summary>Whether a character was sent anything at all, which is how a crowd case counts.</summary>
        /// <param name="character">Character to test.</param>
        /// <returns>Whether the sink holds a write for them.</returns>
        public bool Spoke(Character character) =>
            Sink.Writes.Any(write => ReferenceEquals(write.Target, character));

        /// <summary>Runs one line and answers only what that line wrote to the actor.</summary>
        /// <param name="actor">Character typing.</param>
        /// <param name="line">Line as typed.</param>
        /// <returns>The new text the actor was sent.</returns>
        public string Run(Character actor, string line)
        {
            int before = Sink.Writes.Count;

            CommandContext context = new(
                actor,
                World,
                Sink,
                new ScriptedRandom(0),
                Directory,
                Control,
                Bans);

            new Interpreter().Execute(context, line);

            return ColourText.Plain(string.Concat(Sink.Writes
                .Skip(before)
                .Where(write => ReferenceEquals(write.Target, actor))
                .Select(write => write.Line ? write.Text + "\n" : write.Text)));
        }
    }

    /// <summary>
    /// A connection directory over the registered characters, with the snapshot a staff listing
    /// walks.
    /// </summary>
    private sealed class CountingDirectory : IConnectionDirectory
    {
        public HashSet<Character> Connected { get; } = [];

        public IReadOnlyList<SessionInfo> Snapshot()
        {
            SessionInfo[] sessions = new SessionInfo[Connected.Count];
            int index = 0;

            foreach (Character character in Connected)
            {
                sessions[index] = new SessionInfo(index + 1, character, 3, "127.0.0.1");
                index++;
            }

            return sessions;
        }

        public bool Disconnect(long sessionId)
        {
            _ = sessionId;
            return true;
        }

        public bool HasSession(Character character) => Connected.Contains(character);

        public SnoopResult Snoop(Character watcher, Character target)
        {
            _ = watcher;
            _ = target;
            return SnoopResult.Started;
        }

        public void ClearSnoops(Character watcher) => _ = watcher;

        public bool SwitchInto(Character staff, Character mobile)
        {
            _ = staff;
            _ = mobile;
            return true;
        }

        public bool ReturnToBody(Character body)
        {
            _ = body;
            return true;
        }

        public bool IsSwitchedInto(Character mobile)
        {
            _ = mobile;
            return false;
        }
    }
}
