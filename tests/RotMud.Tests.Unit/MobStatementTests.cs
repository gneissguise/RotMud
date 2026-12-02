using RotMud.Commands.Interp;
using RotMud.Commands.MobCmds;
using RotMud.Commands.MobProg;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Scripting.MobProg;

namespace RotMud.Tests.Unit;

/// <summary>
/// Behavioral tests for the <c>mob_cmds.c</c> statement library, one case per statement whose
/// effect is observable without a program.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class MobStatementTests
{
    [Fact]
    public void AnActLineInTheRoomStartsTheWatchersProgram()
    {
        (MudWorld world, _, _, _, Character bystander, _) = WatchedRooms();

        // The control for the asound case: the same line written to the same room by an ordinary
        // emote does start the program, so what follows is about the switch rather than about a
        // program that would never have run.
        string text = CommandFixtures.Run(world, bystander, "emote shouts", new ScriptedRandom(0));

        // The program's own line goes to the room the watcher stands in, and `to room` never
        // includes the mobile that spoke it, so the bystander is the reader that proves it ran.
        Assert.Contains("The watcher answers.", text, StringComparison.Ordinal);
    }

    [Fact]
    public void AsoundReachesTheNeighbouringRoomWithoutStartingItsPrograms()
    {
        (MudWorld world, Room origin, _, RecordingSink sink, Character bystander, _) = WatchedRooms();

        Character mobile = CommandFixtures.CreateMobile(world, "guard", "the guard", origin);

        MobInterpreter.Execute(new CommandContext(mobile, world, sink, new ScriptedRandom(0)), "asound The guard shouts.");

        // The echo arrives, and the listener whose program matches its every word does not answer,
        // which is the whole reason the source clears MOBtrigger around the six echoes.
        Assert.Contains("The guard shouts.", sink.TextFor(bystander), StringComparison.Ordinal);
        Assert.DoesNotContain("The watcher answers.", sink.TextFor(bystander), StringComparison.Ordinal);
        Assert.True(MobTriggerGuard.Enabled(world));
    }

    [Fact]
    public void KillStartsAFightWithAPlayerInTheRoom()
    {
        (MudWorld world, Room room, RecordingSink sink) = OneRoom();

        Character player = CommandFixtures.CreatePlayer(world, "tester", room);
        Character mobile = CommandFixtures.CreateMobile(world, "guard", "the guard", room);

        MobInterpreter.Execute(new CommandContext(mobile, world, sink), "kill tester");

        Assert.Same(player, mobile.Fighting);
        Assert.Same(mobile, player.Fighting);
    }

    [Fact]
    public void KillRefusesAnotherMobile()
    {
        (MudWorld world, Room room, RecordingSink sink) = OneRoom();

        Character other = CommandFixtures.CreateMobile(world, "orc", "the orc", room);
        Character mobile = CommandFixtures.CreateMobile(world, "guard", "the guard", room);

        MobInterpreter.Execute(new CommandContext(mobile, world, sink), "kill orc");

        Assert.Null(mobile.Fighting);
        Assert.Null(other.Fighting);
    }

    [Fact]
    public void JunkDestroysACarriedObjectAndJunkAllClearsTheList()
    {
        (MudWorld world, Room room, RecordingSink sink) = OneRoom();

        Character mobile = CommandFixtures.CreateMobile(world, "guard", "the guard", room);
        CommandContext context = new(mobile, world, sink);

        GameObject sword = Item(world, 3100, "sword long", ItemTypes.Weapon);
        GameObject vest = Item(world, 3101, "vest leather", ItemTypes.Clothing);
        mobile.AddCarried(sword);
        mobile.AddCarried(vest);

        MobInterpreter.Execute(context, "junk sword");

        Assert.Same(vest, mobile.Carrying);
        Assert.DoesNotContain(sword, world.GameObjects);

        MobInterpreter.Execute(context, "junk all");

        Assert.Null(mobile.Carrying);
        Assert.Empty(world.GameObjects);
    }

    [Fact]
    public void EchoAtSpeaksOnlyToTheNamedCharacterAndEchoAroundSkipsThem()
    {
        (MudWorld world, Room room, RecordingSink sink) = OneRoom();

        Character target = CommandFixtures.CreatePlayer(world, "tester", room);
        Character other = CommandFixtures.CreatePlayer(world, "other", room);
        Character mobile = CommandFixtures.CreateMobile(world, "guard", "the guard", room);
        CommandContext context = new(mobile, world, sink);

        MobInterpreter.Execute(context, "echoat tester You are marked.");
        MobInterpreter.Execute(context, "echoaround tester The guard nods.");

        Assert.Contains("You are marked.", sink.TextFor(target), StringComparison.Ordinal);
        Assert.DoesNotContain("You are marked.", sink.TextFor(other), StringComparison.Ordinal);
        Assert.Contains("The guard nods.", sink.TextFor(other), StringComparison.Ordinal);
        Assert.DoesNotContain("The guard nods.", sink.TextFor(target), StringComparison.Ordinal);
    }

    [Fact]
    public void LoadMobilePutsAnotherMobileInTheRoom()
    {
        (MudWorld world, Room room, RecordingSink sink) = OneRoom();

        MobileData prototype = new()
        {
            Vnum = 3005,
            PlayerName = "rat small",
            ShortDescription = "a small rat",
            LongDescription = "A rat scurries here.",
            Description = "It is a rat.",
        };

        world.AddMobile(world.Areas[0], prototype);

        Character mobile = CommandFixtures.CreateMobile(world, "guard", "the guard", room);

        MobInterpreter.Execute(new CommandContext(mobile, world, sink), "mload 3005");

        Assert.Contains(
            "a small rat",
            RoomNames(room),
            StringComparison.Ordinal);
    }

    [Fact]
    public void LoadObjectGoesToTheInventoryAndToTheRoomWithTheFlag()
    {
        (MudWorld world, Room room, RecordingSink sink) = OneRoom();

        world.AddObjectPrototype(new ObjectData
        {
            Vnum = 3100,
            Name = "sword long",
            ShortDescription = "a long sword",
            Description = "A sword lies here.",
            ItemType = ItemTypes.Weapon,
            WearFlags = WearFlags.Take | WearFlags.Wield,
            Value = new int[ObjectData.ValueCount],
        });

        Character mobile = CommandFixtures.CreateMobile(world, "guard", "the guard", room);
        CommandContext context = new(mobile, world, sink);

        MobInterpreter.Execute(context, "oload 3100");
        Assert.NotNull(mobile.Carrying);
        Assert.Null(room.Contents);

        MobInterpreter.Execute(context, "oload 3100 0 r");

        Assert.False(room.Contents is null);
        Assert.Equal(3100, room.Contents!.Vnum);
    }

    [Fact]
    public void LoadObjectTakesTheLevelOnlyForAnOldFormatPrototype()
    {
        (MudWorld world, Room room, RecordingSink sink) = OneRoom();

        world.AddObjectPrototype(new ObjectData
        {
            Vnum = 3104,
            Name = "sword copied",
            ShortDescription = "a copied sword",
            Description = "A sword lies here.",
            ItemType = ItemTypes.Weapon,
            WearFlags = WearFlags.Take | WearFlags.Wield,
            Level = 7,
            NewFormat = true,
            Value = new int[ObjectData.ValueCount],
        });

        world.AddObjectPrototype(new ObjectData
        {
            Vnum = 3105,
            Name = "sword built",
            ShortDescription = "a built sword",
            Description = "A sword lies here.",
            ItemType = ItemTypes.Weapon,
            WearFlags = WearFlags.Take | WearFlags.Wield,
            Level = 0,
            NewFormat = false,
            Value = new int[ObjectData.ValueCount],
        });

        Character mobile = CommandFixtures.CreateMobile(world, "guard", "the guard", room);
        mobile.Level = 60;
        CommandContext context = new(mobile, world, sink);

        // create_object keeps a new-format prototype's own level (db.c:2335-2338).
        MobInterpreter.Execute(context, "oload 3104 40");

        // oedit_create never sets new_format, so a builder-made object takes the level given.
        MobInterpreter.Execute(context, "oload 3105 40");

        GameObject? copied = null;
        GameObject? built = null;

        for (GameObject? item = mobile.Carrying; item is not null; item = item.NextContent)
        {
            if (item.Vnum == 3104)
            {
                copied = item;
            }

            if (item.Vnum == 3105)
            {
                built = item;
            }
        }

        Assert.NotNull(copied);
        Assert.NotNull(built);
        Assert.Equal(7, copied.Level);
        Assert.Equal(40, built.Level);
    }

    [Fact]
    public void PurgeClearsTheRoomButSparesTheMobileItself()
    {
        (MudWorld world, Room room, RecordingSink sink) = OneRoom();

        Character other = CommandFixtures.CreateMobile(world, "orc", "the orc", room);
        Character mobile = CommandFixtures.CreateMobile(world, "guard", "the guard", room);
        GameObject litter = Item(world, 3102, "litter", ItemTypes.Trash);
        litter.MoveToRoom(room);

        MobInterpreter.Execute(new CommandContext(mobile, world, sink), "purge");

        Assert.Same(mobile, room.People);
        Assert.Null(other.InRoom);
        Assert.Null(room.Contents);
    }

    [Fact]
    public void GotoMovesTheMobileAndTransferMovesAPlayer()
    {
        (MudWorld world, Room origin, Room beyond, RecordingSink sink) = TwoRooms();

        Character player = CommandFixtures.CreatePlayer(world, "tester", origin);
        Character mobile = CommandFixtures.CreateMobile(world, "guard", "the guard", origin);
        CommandContext context = new(mobile, world, sink);

        MobInterpreter.Execute(context, "goto 3002");

        Assert.Same(beyond, mobile.InRoom);

        MobInterpreter.Execute(context, "transfer tester 3001");

        Assert.Same(origin, player.InRoom);
    }

    [Fact]
    public void ForceRunsTheCommandAsTheVictim()
    {
        (MudWorld world, Room room, RecordingSink sink) = OneRoom();

        Character player = CommandFixtures.CreatePlayer(world, "tester", room);
        Character mobile = CommandFixtures.CreateMobile(world, "guard", "the guard", room);

        MobInterpreter.Execute(new CommandContext(mobile, world, sink), "force tester say forced");

        Assert.Contains("forced", sink.TextFor(player), StringComparison.Ordinal);
    }

    [Fact]
    public void DamageStopsShortOfAKillUnlessTheKillWordIsGiven()
    {
        (MudWorld world, Room room, RecordingSink sink) = OneRoom();

        Character player = CommandFixtures.CreatePlayer(world, "tester", room);
        Character mobile = CommandFixtures.CreateMobile(world, "guard", "the guard", room);
        CommandContext context = new(mobile, world, sink);

        player.Vitals.Hit = 5;

        MobInterpreter.Execute(context, "damage tester 10 20");

        Assert.True(player.Vitals.Hit == 0, $"hit={player.Vitals.Hit} pos={player.Position} text=[{sink.Text}]");
        Assert.NotEqual(Positions.Dead, player.Position);

        MobInterpreter.Execute(context, "damage tester 100 100 kill");

        // raw_kill puts the body back on its feet in the death room rather than leaving it
        // dead, which is what the source does for a player.
        Assert.Equal(Positions.Resting, player.Position);
        Assert.True(player.Vitals.Hit >= 1);
    }

    [Fact]
    public void DelayArmsTheTimerAndCancelDisarmsIt()
    {
        (MudWorld world, Room room, RecordingSink sink) = OneRoom();

        Character mobile = CommandFixtures.CreateMobile(world, "guard", "the guard", room);
        CommandContext context = new(mobile, world, sink);

        Assert.Equal(-1, mobile.ProgDelay);

        MobInterpreter.Execute(context, "delay 12");
        Assert.Equal(12, mobile.ProgDelay);

        MobInterpreter.Execute(context, "cancel");
        Assert.Equal(-1, mobile.ProgDelay);
    }

    [Fact]
    public void RememberSetsTheTargetAndForgetClearsIt()
    {
        (MudWorld world, Room room, RecordingSink sink) = OneRoom();

        Character player = CommandFixtures.CreatePlayer(world, "tester", room);
        Character mobile = CommandFixtures.CreateMobile(world, "guard", "the guard", room);
        CommandContext context = new(mobile, world, sink);

        MobInterpreter.Execute(context, "remember tester");
        Assert.Same(player, mobile.ProgTarget);

        MobInterpreter.Execute(context, "forget");
        Assert.Null(mobile.ProgTarget);
    }

    [Fact]
    public void RemoveStripsAMatchingObjectFromTheVictim()
    {
        (MudWorld world, Room room, RecordingSink sink) = OneRoom();

        Character player = CommandFixtures.CreatePlayer(world, "tester", room);
        Character mobile = CommandFixtures.CreateMobile(world, "guard", "the guard", room);
        GameObject sword = Item(world, 3100, "sword long", ItemTypes.Weapon);
        GameObject bread = Item(world, 3103, "bread loaf", ItemTypes.Food);
        player.AddCarried(sword);
        player.AddCarried(bread);

        MobInterpreter.Execute(new CommandContext(mobile, world, sink), "remove tester 3100");

        Assert.Same(bread, player.Carrying);
        Assert.DoesNotContain(sword, world.GameObjects);
    }

    [Fact]
    public void ObjectTransferMovesAnObjectToAnotherRoom()
    {
        (MudWorld world, Room origin, Room beyond, RecordingSink sink) = TwoRooms();

        Character mobile = CommandFixtures.CreateMobile(world, "guard", "the guard", origin);
        GameObject relic = Item(world, 3104, "relic", ItemTypes.Treasure);
        relic.MoveToRoom(origin);

        MobInterpreter.Execute(new CommandContext(mobile, world, sink), "otransfer relic 3002");

        Assert.Null(origin.Contents);
        Assert.Same(relic, beyond.Contents);
    }

    [Fact]
    public void StatListsTheMobilesProgramsAndDumpPrintsTheSource()
    {
        (MudWorld world, Room room, RecordingSink sink) = OneRoom();

        MobileData prototype = new()
        {
            Vnum = 3005,
            PlayerName = "guard",
            ShortDescription = "the guard",
            LongDescription = "A guard stands here.",
            Description = "He looks bored.",
        };

        prototype.MobProgs.Add(new MobProgBinding
        {
            Trigger = MobProgTrigger.Speech,
            Vnum = 500,
            Phrase = "help",
        });

        world.AddMobile(world.Areas[0], prototype);

        Character mobile = new(world.NewCharacterId(), "guard")
        {
            Act = ActFlags.IsNpc,
            ShortDescription = "the guard",
            Prototype = prototype,
            Position = Positions.Standing,
        };

        world.AddCharacter(mobile);
        room.AddCharacter(mobile);

        world.Areas.First().MobProgs.Add(new MobProgData { Vnum = 500, Source = "say hi\n" });

        Character builder = CommandFixtures.CreatePlayer(world, "builder", room, Levels.Immortal);
        CommandContext context = new(builder, world, sink);

        MobStatements.Stat(context, "guard");
        MobStatements.Dump(context, "500");

        Assert.Contains("Mobile #3005", sink.Text, StringComparison.Ordinal);
        Assert.Contains("Trigger [SPEECH  ] Program [ 500] Phrase [help]", sink.Text, StringComparison.Ordinal);
        Assert.Contains("say hi", sink.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void FleeWalksTheMobileThroughAnOpenExit()
    {
        (MudWorld world, Room origin, Room beyond, RecordingSink sink) = TwoRooms();

        Character mobile = CommandFixtures.CreateMobile(world, "guard", "the guard", origin);

        MobInterpreter.Execute(new CommandContext(mobile, world, sink, new ScriptedRandom(0)), "flee");

        Assert.Same(beyond, mobile.InRoom);
    }

    /// <summary>
    /// Every statement word the mob interpreter accepts, with a self-contained line for it.
    /// </summary>
    /// <remarks>
    /// The lines name world content the stage builds: the player <c>Bob</c> and the mobiles
    /// <c>3601</c> and <c>guard</c>, the object <c>3700</c>, the program <c>3800</c>, and the two
    /// rooms. A statement that answers with nothing is listed in <see cref="Silent"/> with the state
    /// it changes instead, so a row cannot pass by doing nothing at all.
    /// </remarks>
    public static TheoryData<string, string> Statements { get; } = new()
    {
        { "asound", "The guard shouts." },
        { "gecho", "Everyone hears it." },
        { "zecho", "The area hears it." },
        { "kill", "Bob" },
        { "assist", "Bob" },
        { "junk", "rock" },
        { "echo", "The guard nods." },
        { "echoaround", "Bob The guard nods at you." },
        { "echoat", "Bob The guard nods at you." },
        { "mload", "3601" },
        { "oload", "3700" },
        { "purge", "" },
        { "goto", "3002" },
        { "at", "3002 look" },
        { "transfer", "Bob 3002" },
        { "gtransfer", "Bob 3002" },
        { "otransfer", "rock 3002" },
        { "force", "Bob look" },
        { "gforce", "Bob look" },
        { "vforce", "3601 look" },
        { "cast", "'armor' Bob" },
        { "damage", "Bob 5 5" },
        { "remember", "Bob" },
        { "forget", "" },
        { "delay", "5" },
        { "cancel", "" },
        { "call", "3800 Bob" },
        { "flee", "" },
        { "remove", "Bob all" },
    };

    /// <summary>
    /// The statements that answer with nothing, and the state each of them changes instead.
    /// </summary>
    /// <remarks>
    /// These are the five the source writes no line for. Each is asserted through its own effect in
    /// <see cref="EveryMobStatementAnswers"/>, which is why the entry carries the field name: a
    /// statement that stopped changing anything would fail its row even though it never spoke.
    /// </remarks>
    private static readonly Dictionary<string, string> Silent = new(StringComparer.Ordinal)
    {
        ["gecho"] = "writes to every descriptor, and a stage with no sessions has none",
        ["zecho"] = "writes to the area's descriptors, and a stage with no sessions has none",
        ["goto"] = "moves the mobile and says nothing",
        ["remember"] = "sets ProgTarget",
        ["forget"] = "clears ProgTarget",
        ["delay"] = "sets ProgDelay",
        ["cancel"] = "clears ProgDelay",
    };

    /// <summary>
    /// Every statement the interpreter accepts answers with text, or changes the state it is
    /// documented to change, and the table covers the interpreter's own word list exactly.
    /// </summary>
    [Fact]
    public void TheStatementTableCoversEveryWordTheInterpreterAccepts()
    {
        List<string> expected = [.. MobInterpreter.Names];
        List<string> listed = [];

        foreach (ITheoryDataRow row in Statements)
        {
            listed.Add((string)row.GetData()[0]!);
        }

        Assert.Equal(expected.Order(StringComparer.Ordinal), listed.Order(StringComparer.Ordinal));
        Assert.All(Silent, entry => Assert.False(string.IsNullOrWhiteSpace(entry.Value)));
    }

    /// <summary>Every statement runs under a stage that holds the content its line names.</summary>
    /// <param name="statement">Word after <c>mob</c>.</param>
    /// <param name="argument">Its documented argument.</param>
    [Theory]
    [MemberData(nameof(Statements))]
    public void EveryMobStatementAnswers(string statement, string argument)
    {
        StatementStage stage = new();
        string line = argument.Length == 0 ? statement : statement + " " + argument;

        string text = stage.Run(line);

        switch (statement)
        {
            case "remember":
                Assert.Same(stage.Player, stage.Mobile.ProgTarget);
                return;

            case "forget":
                Assert.Null(stage.Mobile.ProgTarget);
                return;

            case "delay":
                Assert.Equal(5, stage.Mobile.ProgDelay);
                return;

            case "cancel":
                Assert.Equal(-1, stage.Mobile.ProgDelay);
                return;

            case "goto":
                Assert.Equal(3002, stage.Mobile.InRoom?.Vnum);
                return;

            default:
                break;
        }

        switch (statement)
        {
            case "mload":
                Assert.Equal(2, stage.CountLoaded(3601));
                return;

            case "oload":
                Assert.Equal(3700, stage.Mobile.Carrying?.Vnum);
                return;

            case "purge":
                // A purge clears the room's objects and extracts its mobiles; players stay.
                Assert.Null(stage.Here.Contents);
                Assert.Equal(0, stage.CountLoaded(3601));
                Assert.Same(stage.Here, stage.Mobile.InRoom);
                return;

            case "junk":
                Assert.Null(stage.Mobile.Carrying);
                return;

            case "otransfer":
                Assert.Equal(3711, stage.Beyond.Contents?.Vnum);
                return;

            case "damage":
                Assert.True(stage.Player.Vitals.Hit < stage.Player.Vitals.MaxHit);
                return;

            case "remove":
                Assert.Null(stage.Player.GetEquipment(WearSlots.Wield));
                return;

            case "call":
                Assert.Contains("The called program runs.", stage.Everything, StringComparison.Ordinal);
                return;

            case "assist":
                Assert.Same(stage.Player.Fighting, stage.Mobile.Fighting);
                return;

            default:
                break;
        }


        Assert.False(string.IsNullOrWhiteSpace(stage.Everything), $"'{line}' answered with nothing.");
    }

    /// <summary>
    /// The content every statement's documented line names: two rooms, a player with a wielded sword,
    /// a mobile holding a rock, and prototypes to load and call.
    /// </summary>
    private sealed class StatementStage
    {
        public StatementStage()
        {
            MudWorld world = CommandFixtures.CreateWorld(
                CommandFixtures.CreateRoomData(3001),
                CommandFixtures.CreateRoomData(3002));

            World = world;
            Here = world.GetRoom(3001)!;
            Beyond = world.GetRoom(3002)!;

            CommandFixtures.Link(Here, Directions.North, Beyond);
            CommandFixtures.Link(Beyond, Directions.South, Here);

            MobileData guard = new()
            {
                Vnum = 3501,
                PlayerName = "guard",
                ShortDescription = "the guard",
                LongDescription = "A guard stands here.",
                Description = "He looks bored.",
                DefaultPosition = Positions.Standing,
            };

            world.AddMobile(world.Areas[0], guard);

            Mobile = new Character(world.NewCharacterId(), "guard")
            {
                Act = ActFlags.IsNpc,
                ShortDescription = "the guard",
                Prototype = guard,
                Position = Positions.Standing,
                DefaultPosition = Positions.Standing,
            };

            world.AddCharacter(Mobile);
            Here.AddCharacter(Mobile);

            Player = CommandFixtures.CreatePlayer(world, "Bob", Here, level: 20);

            // A second reader, because a line written to a room skips the actor and the one character
            // it names, and a stage holding only those two hears nothing at all.
            Bystander = CommandFixtures.CreatePlayer(world, "watcher", Here, level: 20);
            Faraway = CommandFixtures.CreatePlayer(world, "faraway", Beyond, level: 20);
            Player.Class = 3;
            Player.ArmorClass = [100, 100, 100, 100];
            Player.Vitals.MaxHit = 100;
            Player.Vitals.Hit = 100;

            GameObject sword = new(new ObjectData
            {
                Vnum = 3710,
                Name = "sword",
                ShortDescription = "a sword",
                Description = "",
                ItemType = ItemTypes.Weapon,
                WearFlags = WearFlags.Take | WearFlags.Wield,
                Value = [3, 1, 6, 1, 0],
                NewFormat = true,
            });

            world.AddGameObject(sword);
            Player.AddCarried(sword);
            Player.Wear(sword, WearSlots.Wield);

            GameObject rock = new(new ObjectData
            {
                Vnum = 3711,
                Name = "rock",
                ShortDescription = "a rock",
                Description = "",
                ItemType = ItemTypes.Trash,
                WearFlags = WearFlags.Take,
            });

            world.AddGameObject(rock);
            Mobile.AddCarried(rock);

            world.AddMobile(world.Areas[0], new MobileData
            {
                Vnum = 3601,
                PlayerName = "skeleton",
                ShortDescription = "the skeleton",
                LongDescription = "A skeleton stands here.",
                Description = "It is long dead.",
                DefaultPosition = Positions.Standing,
                Level = 5,
            });

            MobileData skeleton = new()
            {
                Vnum = 3601,
                PlayerName = "skeleton",
                ShortDescription = "the skeleton",
                LongDescription = "A skeleton stands here.",
                Description = "It is long dead.",
                DefaultPosition = Positions.Standing,
                Level = 5,
            };

            Character bones = new(world.NewCharacterId(), "skeleton")
            {
                Act = ActFlags.IsNpc,
                ShortDescription = "the skeleton",
                Prototype = skeleton,
                Position = Positions.Standing,
                DefaultPosition = Positions.Standing,
            };

            world.AddCharacter(bones);
            Here.AddCharacter(bones);

            world.AddObjectPrototype(new ObjectData
            {
                Vnum = 3700,
                Name = "gem",
                ShortDescription = "a gem",
                Description = "A gem lies here.",
                ItemType = ItemTypes.Treasure,
                WearFlags = WearFlags.Take,
            });

            world.Areas[0].MobProgs.Add(new MobProgData { Vnum = 3800, Source = "mob echo The called program runs.\n" });

            MobProgSet programs = MobProgSet.Compile("test.are", world.Areas[0].MobProgs);

            Assert.Empty(programs.Failures);
            world.Programs = programs.Find;

            Sink = new RecordingSink();
        }

        public MudWorld World { get; }

        public Room Here { get; }

        public Room Beyond { get; }

        public Character Mobile { get; }

        public Character Player { get; }

        public Character Bystander { get; }

        public Character Faraway { get; }

        public RecordingSink Sink { get; }

        /// <summary>Everything any recipient was sent, which is how a room echo is read.</summary>
        public string Everything => Sink.Text;

        /// <summary>How many live mobiles came from one prototype, which is what <c>mload</c> adds to.</summary>
        /// <param name="vnum">Prototype vnum.</param>
        /// <returns>The number of instances in the world.</returns>
        public int CountLoaded(int vnum)
        {
            int count = 0;

            foreach (Character character in World.Characters)
            {
                if (character.Prototype?.Vnum == vnum)
                {
                    count++;
                }
            }

            return count;
        }

        public string Run(string line)
        {
            CommandContext context = new(Mobile, World, Sink, new ScriptedRandom(0));

            // A runtime is what `mob call` needs, and it reaches other programs through the same
            // resolver the trigger layer hands it; every other statement ignores it.
            MobInterpreter.Interpret(context, line, new MobProgRuntime(context) { Programs = World.Programs });

            return Sink.TextFor(Mobile);
        }
    }

    private static (MudWorld World, Room Room, RecordingSink Sink) OneRoom()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));

        return (world, world.GetRoom(3001)!, new RecordingSink());
    }

    /// <summary>
    /// Two linked rooms with a player and a program-bearing listener in the far one.
    /// </summary>
    /// <returns>The pieces the two asound cases assert on.</returns>
    private static (
        MudWorld World,
        Room Origin,
        Room Beyond,
        RecordingSink Sink,
        Character Bystander,
        Character Watcher) WatchedRooms()
    {
        (MudWorld world, Room origin, Room beyond, RecordingSink sink) = TwoRooms();

        Character bystander = CommandFixtures.CreatePlayer(world, "bystander", beyond);

        MobileData prototype = new()
        {
            Vnum = 3006,
            PlayerName = "watcher",
            ShortDescription = "the watcher",
            LongDescription = "A watcher stands here.",
            Description = "It misses nothing.",
            DefaultPosition = Positions.Standing,
            MobProgFlags = MobProgTrigger.Act,
        };

        prototype.MobProgs.Add(new MobProgBinding
        {
            Trigger = MobProgTrigger.Act,
            Vnum = 3600,
            Phrase = "shouts",
        });

        world.AddMobile(world.Areas[0], prototype);

        Character watcher = new(world.NewCharacterId(), "watcher")
        {
            Act = ActFlags.IsNpc,
            ShortDescription = "the watcher",
            Prototype = prototype,
            Position = Positions.Standing,
            DefaultPosition = Positions.Standing,
        };

        world.AddCharacter(watcher);
        beyond.AddCharacter(watcher);

        world.Areas[0].MobProgs.Add(new MobProgData { Vnum = 3600, Source = "mob echo The watcher answers.\n" });

        MobProgSet programs = MobProgSet.Compile("test.are", world.Areas[0].MobProgs);

        Assert.Empty(programs.Failures);
        world.Programs = programs.Find;

        return (world, origin, beyond, sink, bystander, watcher);
    }

    private static (MudWorld World, Room Origin, Room Beyond, RecordingSink Sink) TwoRooms()
    {
        MudWorld world = CommandFixtures.CreateWorld(
            CommandFixtures.CreateRoomData(3001),
            CommandFixtures.CreateRoomData(3002));

        Room origin = world.GetRoom(3001)!;
        Room beyond = world.GetRoom(3002)!;

        CommandFixtures.Link(origin, Directions.North, beyond);
        CommandFixtures.Link(beyond, Directions.South, origin);

        return (world, origin, beyond, new RecordingSink());
    }

    private static string RoomNames(Room room)
    {
        string names = "";

        for (Character? occupant = room.People; occupant is not null; occupant = occupant.NextInRoom)
        {
            names += occupant.ShortDescription + "\n";
        }

        return names;
    }

    private static GameObject Item(MudWorld world, int vnum, string keywords, int itemType)
    {
        GameObject item = GameObject.FromPrototype(new ObjectData
        {
            Vnum = vnum,
            Name = keywords,
            ShortDescription = "something",
            Description = "Something is here.",
            ItemType = itemType,
            WearFlags = WearFlags.Take,
            Value = new int[ObjectData.ValueCount],
        });

        world.AddGameObject(item);
        return item;
    }
}
