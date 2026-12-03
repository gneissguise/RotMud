using RotMud.Commands.Combat;
using RotMud.Commands.Interp;
using RotMud.Commands.MobCmds;
using RotMud.Commands.MobProg;
using RotMud.Core.Combat;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Server.Configuration;
using RotMud.Scripting.MobProg;

namespace RotMud.Tests.Unit;

/// <summary>
/// Behavioral tests for the seven trigger entry points, one case per trigger plus the guards the
/// source puts around them.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class MobProgTriggerTests
{
    [Fact]
    public void TheActSwitchIsPerWorld()
    {
        MudWorld first = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        MudWorld second = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3002));

        bool previous = MobTriggerGuard.Disable(first);

        try
        {
            // Both worlds are read on this thread on purpose. A process-wide switch would clear
            // the second world too, and a thread-static one would clear it as well, because this
            // thread is the only one addressing either of them. The pair of assertions is what
            // fails if either of those comes back, so no second thread is needed to see it.
            Assert.False(MobTriggerGuard.Enabled(first));
            Assert.True(MobTriggerGuard.Enabled(second));
        }
        finally
        {
            MobTriggerGuard.Restore(first, previous);
        }

        Assert.True(MobTriggerGuard.Enabled(first));
        Assert.True(MobTriggerGuard.Enabled(second));
    }

    [Fact]
    public void SpeechFiresOnAPhraseThePlayerSpoke()
    {
        Scene scene = Scene.Build("speech", "help", "mob echo The guard perks up.");

        string text = CommandFixtures.Run(scene.World, scene.Player, "say please help me", scene.Generator);

        Assert.Contains("The guard perks up.", text, StringComparison.Ordinal);
    }

    [Fact]
    public void SpeechIgnoresAPhraseNobodySaid()
    {
        Scene scene = Scene.Build("speech", "help", "mob echo The guard perks up.");

        string text = CommandFixtures.Run(scene.World, scene.Player, "say good morning", scene.Generator);

        Assert.DoesNotContain("The guard perks up.", text, StringComparison.Ordinal);
    }

    [Fact]
    public void SpeechNeedsTheMobileStandingAtItsDefaultPosition()
    {
        Scene scene = Scene.Build("speech", "help", "mob echo The guard perks up.");

        scene.Mobile.Position = Positions.Sleeping;

        string text = CommandFixtures.Run(scene.World, scene.Player, "say help", scene.Generator);

        Assert.DoesNotContain("The guard perks up.", text, StringComparison.Ordinal);
    }

    [Fact]
    public void SpeechFiresOnATellToTheMobile()
    {
        Scene scene = Scene.Build("speech", "help", "mob echo The guard perks up.");

        string text = CommandFixtures.Run(scene.World, scene.Player, "tell guard I need help", scene.Generator);

        Assert.Contains("The guard perks up.", text, StringComparison.Ordinal);
    }

    [Fact]
    public void ActFiresOnALineTheMobileIsIn()
    {
        Scene scene = Scene.Build("act", "bows", "mob echo The guard bows back.");

        string text = CommandFixtures.Run(scene.World, scene.Player, "emote bows deeply", scene.Generator);

        Assert.Contains("The guard bows back.", text, StringComparison.Ordinal);
    }

    [Fact]
    public void TheMobTriggerGuardStopsAnActTrigger()
    {
        Scene scene = Scene.Build("act", "bows", "mob echo The guard bows back.");

        bool previous = MobTriggerGuard.Disable(scene.World);
        string text;

        try
        {
            text = CommandFixtures.Run(scene.World, scene.Player, "emote bows deeply", scene.Generator);
        }
        finally
        {
            MobTriggerGuard.Restore(scene.World, previous);
        }

        Assert.DoesNotContain("The guard bows back.", text, StringComparison.Ordinal);
        Assert.True(MobTriggerGuard.Enabled(scene.World));
    }

    [Fact]
    public void ExitCancelsTheStepWhenItsProgramRuns()
    {
        Scene scene = Scene.Build("exit", "0", "mob echo The guard blocks the way.");

        string text = CommandFixtures.Run(scene.World, scene.Player, "north", scene.Generator);

        Assert.Contains("The guard blocks the way.", text, StringComparison.Ordinal);
        Assert.Same(scene.Room, scene.Player.InRoom);
    }

    [Fact]
    public void ExitIsRefusedWhileTheMobileIsBusy()
    {
        Scene scene = Scene.Build("exit", "0", "mob echo The guard blocks the way.");

        scene.Mobile.Position = Positions.Fighting;

        string text = CommandFixtures.Run(scene.World, scene.Player, "north", scene.Generator);

        Assert.DoesNotContain("The guard blocks the way.", text, StringComparison.Ordinal);
        Assert.Same(scene.Beyond, scene.Player.InRoom);
    }

    [Fact]
    public void ExallFiresEvenWhenTheMobileIsBusy()
    {
        Scene scene = Scene.Build("exall", "0", "mob echo The guard roars.");

        scene.Mobile.Position = Positions.Fighting;

        string text = CommandFixtures.Run(scene.World, scene.Player, "north", scene.Generator);

        Assert.Contains("The guard roars.", text, StringComparison.Ordinal);
    }

    [Fact]
    public void GreetFiresWhenAPlayerArrives()
    {
        Scene scene = Scene.Build("greet", "100", "mob echo Welcome.");

        scene.Player.LeaveRoom();
        scene.Beyond.AddCharacter(scene.Player);

        string text = CommandFixtures.Run(scene.World, scene.Player, "south", scene.Generator);

        Assert.Contains("Welcome.", text, StringComparison.Ordinal);
    }

    [Fact]
    public void EntryFiresForAMobileThatMovesOnItsOwn()
    {
        Scene scene = Scene.Build("entry", "100", "mob echo The guard arrives.");

        Character witness = CommandFixtures.CreatePlayer(scene.World, "witness", scene.Beyond);

        string text = CommandFixtures.Run(scene.World, scene.Mobile, "north", scene.Generator);

        Assert.NotNull(witness);
        Assert.Contains("The guard arrives.", text, StringComparison.Ordinal);
    }

    [Fact]
    public void GiveFiresOnAnObjectItsPhraseNames()
    {
        Scene scene = Scene.Build("give", "sword", "mob echo The guard weighs the sword.");
        GameObject sword = scene.PlayerItem(3100, "sword long", ItemTypes.Weapon);

        string text = CommandFixtures.Run(scene.World, scene.Player, "give sword guard", scene.Generator);

        Assert.Contains("The guard weighs the sword.", text, StringComparison.Ordinal);
        Assert.Same(scene.Mobile, sword.CarriedBy);
    }

    [Fact]
    public void GiveFiresOnAVnumPhrase()
    {
        Scene scene = Scene.Build("give", "3100", "mob echo The guard weighs the sword.");
        scene.PlayerItem(3100, "sword long", ItemTypes.Weapon);

        string text = CommandFixtures.Run(scene.World, scene.Player, "give sword guard", scene.Generator);

        Assert.Contains("The guard weighs the sword.", text, StringComparison.Ordinal);
    }

    [Fact]
    public void GiveIgnoresAnObjectThePhraseDoesNotName()
    {
        Scene scene = Scene.Build("give", "bread", "mob echo The guard weighs the sword.");
        scene.PlayerItem(3100, "sword long", ItemTypes.Weapon);

        string text = CommandFixtures.Run(scene.World, scene.Player, "give sword guard", scene.Generator);

        Assert.DoesNotContain("The guard weighs the sword.", text, StringComparison.Ordinal);
    }

    [Fact]
    public void BribeNeedsTheAmountItsPhraseNames()
    {
        Scene small = Scene.Build("bribe", "100", "mob echo The guard pockets the coins.");
        Scene large = Scene.Build("bribe", "100", "mob echo The guard pockets the coins.");

        small.Player.Currency = new Core.Money.Currency(0, 10, 0);
        large.Player.Currency = new Core.Money.Currency(0, 10, 0);

        string stingy = CommandFixtures.Run(small.World, small.Player, "give 50 silver guard", small.Generator);
        string generous = CommandFixtures.Run(large.World, large.Player, "give 200 silver guard", large.Generator);

        Assert.DoesNotContain("The guard pockets the coins.", stingy, StringComparison.Ordinal);
        Assert.Contains("The guard pockets the coins.", generous, StringComparison.Ordinal);
    }

    [Fact]
    public void KillFiresWhenTheMobileIsEngaged()
    {
        Scene scene = Scene.Build("kill", "100", "mob echo The guard snarls.");

        Fight fight = new(scene.World, scene.Sink, new Random(1));

        fight.Damage(scene.Player, scene.Mobile, 1, AttackTable.TypeUndefined, DamageClass.None, true);

        Assert.Contains("The guard snarls.", scene.Sink.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void AThrowingProgramIsReportedAndDoesNotEscape()
    {
        Scene scene = Scene.Build("kill", "100", "mob echo The guard snarls.");
        List<string> errors = [];

        scene.World.ErrorReporter = (message, exception) => errors.Add($"{message} {exception?.Message}");
        scene.World.Programs = static _ => static _ => throw new InvalidOperationException("program fault");

        Fight fight = new(scene.World, scene.Sink, new Random(1));

        // Compiled MobProg code runs on the pulse thread. A fault has to be contained and
        // reported, because the C source would have taken the process down with it.
        fight.Damage(scene.Player, scene.Mobile, 1, AttackTable.TypeUndefined, DamageClass.None, true);

        Assert.Single(errors);
        Assert.Contains("MobProg 3500", errors[0], StringComparison.Ordinal);
        Assert.Contains("program fault", errors[0], StringComparison.Ordinal);
    }

    [Fact]
    public void FightFiresOnEachRoundAndHpcntWhenTheWoundsAreDeepEnough()
    {
        Scene scene = Scene.Build("fight", "100", "mob echo The guard presses the attack.");
        scene.Mobile.Prototype!.MobProgFlags |= MobProgTrigger.Hpcnt;
        scene.Mobile.Prototype.MobProgs.Add(new MobProgBinding
        {
            Trigger = MobProgTrigger.Hpcnt,
            Vnum = 3500,
            Phrase = "100",
        });

        scene.Mobile.Vitals.MaxHit = 100;
        scene.Mobile.Vitals.Hit = 20;

        Fight fight = new(scene.World, scene.Sink, new Random(1));

        fight.SetFighting(scene.Mobile, scene.Player);
        fight.ViolenceUpdate();

        Assert.Contains("The guard presses the attack.", scene.Sink.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void HpcntStaysQuietWhileTheMobileIsHealthy()
    {
        Scene scene = Scene.Build("hpcnt", "50", "mob echo The guard is hurt.");

        scene.Mobile.Vitals.MaxHit = 100;
        scene.Mobile.Vitals.Hit = 100;

        Fight fight = new(scene.World, scene.Sink, new Random(1));

        fight.SetFighting(scene.Mobile, scene.Player);
        fight.ViolenceUpdate();

        Assert.DoesNotContain("The guard is hurt.", scene.Sink.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void DeathFiresBeforeTheBodyIsTornDown()
    {
        Scene scene = Scene.Build("death", "100", "mob echo The guard falls.");

        Fight fight = new(scene.World, scene.Sink, new Random(1));

        fight.Damage(scene.Player, scene.Mobile, 5000, AttackTable.TypeUndefined, DamageClass.None, true);

        Assert.Contains("The guard falls.", scene.Sink.Text, StringComparison.Ordinal);
        Assert.Null(scene.Mobile.InRoom);
    }

    [Fact]
    public void SurrenderLetsTheMobileAnswerInsteadOfSwattingTheCoward()
    {
        Scene scene = Scene.Build("surr", "100", "mob echo The guard accepts.");

        Fight fight = new(scene.World, scene.Sink, new Random(1));

        fight.SetFighting(scene.Player, scene.Mobile);

        string text = CommandFixtures.Run(scene.World, scene.Player, "surrender", scene.Generator);

        Assert.Contains("The guard accepts.", text, StringComparison.Ordinal);
        Assert.DoesNotContain("cowardly", text, StringComparison.Ordinal);
    }

    [Fact]
    public void APhraseOfOneHundredStillMissesOnARollOfOneHundred()
    {
        // number_percent is 1 to 100 and mp_percent_trigger fires only when the roll is below the
        // phrase, so the phrase a builder writes for "always" is one hundred times in a hundred
        // minus one. This pins that the port keeps the source's edge rather than treating 100 as
        // a certainty, and it is the only case here that samples the roll on purpose.
        Scene misses = Scene.Build("entry", "100", "mob echo The guard arrives.");
        Scene fires = Scene.Build("entry", "100", "mob echo The guard arrives.");

        CommandFixtures.CreatePlayer(misses.World, "witness", misses.Beyond);
        CommandFixtures.CreatePlayer(fires.World, "witness", fires.Beyond);

        // ScriptedRandom answers 1 + value % 100, so 99 rolls a 100 and 98 rolls a 99.
        string hundred = CommandFixtures.Run(misses.World, misses.Mobile, "north", new ScriptedRandom(99));
        string ninetynine = CommandFixtures.Run(fires.World, fires.Mobile, "north", new ScriptedRandom(98));

        Assert.DoesNotContain("The guard arrives.", hundred, StringComparison.Ordinal);
        Assert.Contains("The guard arrives.", ninetynine, StringComparison.Ordinal);
    }

    [Fact]
    public void ThePercentRollComesFromTheWorldGenerator()
    {
        Scene fires = Scene.Build("entry", "100", "mob echo The guard arrives.");
        Scene misses = Scene.Build("entry", "100", "mob echo The guard arrives.");

        CommandFixtures.CreatePlayer(fires.World, "witness", fires.Beyond);
        CommandFixtures.CreatePlayer(misses.World, "witness", misses.Beyond);

        CountingRandom firing = new(98);
        CountingRandom missing = new(99);

        fires.World.Generator = firing;
        misses.World.Generator = missing;

        // Neither call passes a generator, so both draw from the world they run in.
        string under = CommandFixtures.Run(fires.World, fires.Mobile, "north");
        string over = CommandFixtures.Run(misses.World, misses.Mobile, "north");

        Assert.Contains("The guard arrives.", under, StringComparison.Ordinal);
        Assert.DoesNotContain("The guard arrives.", over, StringComparison.Ordinal);

        // The count is the part that cannot pass by luck: a process-wide fallback would roll from
        // the shared generator and leave both worlds' dice untouched.
        Assert.True(firing.Rolls > 0, "the entry roll did not come from the world's generator");
        Assert.True(missing.Rolls > 0, "the entry roll did not come from the world's generator");
    }

    /// <summary>A generator that counts its draws and answers like a fixed script.</summary>
    private sealed class CountingRandom(int value) : Random, RotMud.Core.Dice.INumberSource
    {
        public int Rolls { get; private set; }

        public int NumberMm()
        {
            Rolls++;
            return value;
        }

        public int Percent()
        {
            Rolls++;
            return 1 + (value % 100);
        }

        public int Range(int from, int to)
        {
            Rolls++;
            return to <= from ? from : from + (value % (to - from + 1));
        }

        public int Bits(int width)
        {
            Rolls++;
            return value & ((1 << width) - 1);
        }

        public override int Next(int maxValue)
        {
            Rolls++;
            return maxValue <= 0 ? 0 : value % maxValue;
        }

        public override int Next(int minValue, int maxValue)
        {
            Rolls++;
            return maxValue <= minValue ? minValue : minValue + (value % (maxValue - minValue));
        }
    }

    /// <summary>
    /// The <c>random</c> trigger kind is parsed, stored on the prototype, and never dispatched.
    /// </summary>
    /// <remarks>
    /// <para>
    /// ROT 1.4 names the kind in <c>mprog_type_to_name</c> (<c>tables.c:438</c>) and has no
    /// <c>mp_random_trigger</c> anywhere in the tree, so a program bound to it never runs. That is a
    /// property of the source rather than a gap in the port, and the danger is one-directional: a
    /// reader who finds the kind named and unused adds a dispatch site "to fix it" and quietly
    /// changes what a builder's area does.
    /// </para>
    /// <para>
    /// So the case pins both halves. The kind survives a round trip through the name table and a
    /// prototype's flag word, and nothing in <c>src/</c> mentions it outside the two tables that
    /// name it. A dispatch site would add a third file and fail here, which is the decision this
    /// case exists to force.
    /// </para>
    /// </remarks>
    [Fact]
    public void TheRandomTriggerIsParsedStoredAndNeverDispatched()
    {
        Assert.Equal("random", MobProgTriggers.NameOf(MobProgTrigger.Random).ToString());

        MobileData prototype = new()
        {
            Vnum = 3601,
            PlayerName = "guard",
            ShortDescription = "the guard",
            LongDescription = "A guard stands here.",
            Description = "He looks bored.",
            DefaultPosition = Positions.Standing,
            MobProgFlags = MobProgTrigger.Random,
        };

        prototype.MobProgs.Add(new MobProgBinding
        {
            Trigger = MobProgTrigger.Random,
            Vnum = 3500,
            Phrase = "",
        });

        Assert.Equal(MobProgTrigger.Random, prototype.MobProgFlags);
        Assert.Equal(MobProgTrigger.Random, Assert.Single(prototype.MobProgs).Trigger);

        // The two files allowed to name the kind: the name table, and the loader's lookup.
        string[] allowed = ["RotMud.Core/Domain/MobProgData.cs", "RotMud.IO/Area/AreaLookups.cs"];
        string root = ContentPaths.LocateRepositoryRoot(AppContext.BaseDirectory);
        List<string> found = [];

        foreach (string file in Directory.EnumerateFiles(Path.Combine(root, "src"), "*.cs", SearchOption.AllDirectories))
        {
            if (file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                || file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            {
                continue;
            }

            if (File.ReadAllText(file).Contains("MobProgTrigger.Random", StringComparison.Ordinal))
            {
                found.Add(Path.GetRelativePath(Path.Combine(root, "src"), file).Replace('\\', '/'));
            }
        }

        Assert.Equal(allowed.Order(StringComparer.Ordinal), found.Order(StringComparer.Ordinal));
    }

    /// <summary>One room with a guard whose prototype carries one program and one binding.</summary>
    /// <remarks>
    /// <para>
    /// <see cref="Generator"/> is a scripted zero, so every percentage trigger answers a roll of
    /// 1 and fires, and every case here passes it rather than letting the context fall back to the
    /// world's generator. That fallback is the one the shipped server uses, and it made these tests
    /// a lottery while it was process-wide: <c>number_percent</c> is 1 to 100 and
    /// <c>mp_percent_trigger</c> fires only on a roll below the phrase, so a phrase of 100 misses
    /// one time in a hundred in the source too. A test that proves the wiring should not inherit
    /// that one percent, and <see cref="APhraseOfOneHundredStillMissesOnARollOfOneHundred"/> is
    /// where the real rule is pinned.
    /// </para>
    /// <para>
    /// <see cref="Build"/> asserts the program compiled, because a compile failure leaves a set
    /// with no program and every test here would then read as a behaviour bug rather than a build
    /// one.
    /// </para>
    /// </remarks>
    private sealed class Scene
    {
        private Scene(MudWorld world, Room room, Room beyond, Character player, Character mobile, RecordingSink sink)
        {
            World = world;
            Room = room;
            Beyond = beyond;
            Player = player;
            Mobile = mobile;
            Sink = sink;
        }

        public MudWorld World { get; }

        /// <summary>Generator the command context rolls from, scripted so a trigger cannot miss.</summary>
        public ScriptedRandom Generator { get; } = new(0);

        public Room Room { get; }

        public Room Beyond { get; }

        public Character Player { get; }

        public Character Mobile { get; }

        public RecordingSink Sink { get; }

        public static Scene Build(string trigger, string phrase, string source)
        {
            MudWorld world = CommandFixtures.CreateWorld(
                CommandFixtures.CreateRoomData(3001),
                CommandFixtures.CreateRoomData(3002));

            Room room = world.GetRoom(3001)!;
            Room beyond = world.GetRoom(3002)!;

            CommandFixtures.Link(room, Directions.North, beyond);
            CommandFixtures.Link(beyond, Directions.South, room);

            world.Areas[0].MobProgs.Add(new MobProgData { Vnum = 3500, Source = source });

            MobProgSet programs = MobProgSet.Compile("test.are", world.Areas[0].MobProgs);

            Assert.Empty(programs.Failures);

            world.Programs = programs.Find;

            MobProgTrigger kind = Enum.Parse<MobProgTrigger>(trigger, ignoreCase: true);

            MobileData prototype = new()
            {
                Vnum = 3501,
                PlayerName = "guard",
                ShortDescription = "the guard",
                LongDescription = "A guard stands here.",
                Description = "He looks bored.",
                DefaultPosition = Positions.Standing,
                MobProgFlags = kind,
            };

            prototype.MobProgs.Add(new MobProgBinding { Trigger = kind, Vnum = 3500, Phrase = phrase });

            world.AddMobile(world.Areas[0], prototype);

            Character mobile = new(world.NewCharacterId(), "guard")
            {
                Act = ActFlags.IsNpc,
                ShortDescription = "the guard",
                Prototype = prototype,
                Position = Positions.Standing,
                DefaultPosition = Positions.Standing,
            };

            world.AddCharacter(mobile);
            room.AddCharacter(mobile);

            Character player = CommandFixtures.CreatePlayer(world, "tester", room);

            return new Scene(world, room, beyond, player, mobile, new RecordingSink());
        }

        /// <summary>Puts one object in the player's hands and registers it in the world.</summary>
        public GameObject PlayerItem(int vnum, string keywords, int itemType)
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

            World.AddGameObject(item);
            Player.AddCarried(item);

            return item;
        }
    }
}
