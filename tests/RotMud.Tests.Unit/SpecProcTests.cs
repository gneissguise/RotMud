using RotMud.Commands.Combat;
using RotMud.Commands.Specials;
using RotMud.Core.Combat;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Money;
using RotMud.IO.Area;

namespace RotMud.Tests.Unit;

/// <summary>
/// The twenty five mobile special procedures of <c>special.c</c>.
/// </summary>
/// <remarks>
/// Each case reads a procedure through <see cref="SpecProcs.Run"/>, which is the call
/// <c>mobile_update</c> makes, with a scripted generator so the roll that decides the branch is
/// a fact of the test. A value of zero takes the first branch of every roll the procedure makes;
/// where a case needs a different branch it says which value it passes and why.
/// </remarks>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class SpecProcTests
{
    private const int RoomVnum = 3000;
    private const int GuardVnum = 3100;
    private const int OtherVnum = 3101;
    private const int ClaytonVnum = 10009;
    private const int FarRoomVnum = 3001;
    private const int WhistleVnum = 2116;

    private const int CorpseVnum = 3200;
    private const int TrashVnum = 3201;
    private const int LootVnum = 3202;
    private const int BodyVnum = 3203;
    private const int PatrolmanVnum = 2106;

    [Fact]
    public void Find_ResolvesEveryNamedProcedure()
    {
        Assert.Null(SpecProcs.Find(SpecFun.None));

        foreach (string name in SpecFuns.All)
        {
            Assert.True(SpecFuns.TryLookup(name, out SpecFun function), name);
            Assert.Equal(name, SpecFuns.NameOf(function).ToString());
            Assert.NotNull(SpecProcs.Find(function));
        }
    }

    [Fact]
    public void TryLookup_TakesTheFirstRowAPrefixReaches()
    {
        // The table is searched in order, so a prefix answers with the row it meets first.
        Assert.True(SpecFuns.TryLookup("spec_breath_", out SpecFun any));
        Assert.Equal(SpecFun.BreathAny, any);

        Assert.True(SpecFuns.TryLookup("spec_breath_acid", out SpecFun acid));
        Assert.Equal(SpecFun.BreathAcid, acid);

        Assert.True(SpecFuns.TryLookup("spec_cas", out SpecFun first));
        Assert.Equal(SpecFun.CastAdept, first);

        Assert.False(SpecFuns.TryLookup("spec_nonexistent", out SpecFun unknown));
        Assert.Equal(SpecFun.None, unknown);

        Assert.False(SpecFuns.TryLookup("", out _));
    }

    [Fact]
    public void Corpus_BindsEverySpecialProcedureTheFilesName()
    {
        IReadOnlyList<AreaFile> files = AreaCorpusLoader.LoadDirectory(CorpusAreaDirectory());
        MudWorld world = WorldAssembler.Assemble(files);

        Assert.DoesNotContain(
            world.Diagnostics,
            diagnostic => diagnostic.Contains("unknown special", StringComparison.Ordinal));

        foreach (AreaFile file in files)
        {
            foreach (string name in file.Specials.Values)
            {
                Assert.True(SpecFuns.TryLookup(name, out _), $"{file.Header.FileName}: {name}");
            }
        }

        int bound = world.Areas
            .SelectMany(area => area.Mobiles)
            .Count(prototype => prototype.SpecFun != SpecFun.None);

        // The 62 listed files name 532 mobiles, one line each, and every one of them binds.
        // Two procedures, spec_boaz and spec_cast_clan_adept, are reachable only through the
        // OLC editor, which is why the corpus never exercises them.
        Assert.Equal(532, bound);
    }

    [Fact]
    public void Run_IgnoresACharacterWithNoProcedure()
    {
        Harness harness = Setup(SpecFun.None);

        Assert.False(SpecProcs.Run(harness.Context));

        Character player = CommandFixtures.CreatePlayer(harness.World, "Player", harness.Room);

        Assert.False(SpecProcs.Run(new SpecContext(
            harness.World,
            player,
            harness.Sink,
            new ScriptedRandom(0),
            new Fight(harness.World, harness.Sink, new ScriptedRandom(0)))));
    }

    [Fact]
    public void Fido_EatsACorpseAndSpillsWhatItHeld()
    {
        Harness harness = Setup(SpecFun.Fido);
        Player(harness);

        GameObject corpse = Place(harness, CorpseVnum);
        GameObject loot = Make(harness, LootVnum);
        loot.MoveInto(corpse);

        Assert.True(SpecProcs.Run(harness.Context));

        Assert.DoesNotContain(corpse, harness.World.GameObjects);
        Assert.Same(harness.Room, loot.InRoom);
        Assert.Contains("savagely devours a corpse", harness.Sink.Text);
    }

    [Fact]
    public void Fido_LeavesAPlayerBodyAlone()
    {
        Harness harness = Setup(SpecFun.Fido, others: []);
        GameObject body = Place(harness, BodyVnum);

        // A player's body is not on the menu, so the procedure reports that it did nothing.
        Assert.False(SpecProcs.Run(harness.Context));
        Assert.Contains(body, harness.World.GameObjects);
        Assert.DoesNotContain("devours", harness.Sink.Text);
    }

    [Fact]
    public void Janitor_PicksUpOnePieceOfTrash()
    {
        Harness harness = Setup(SpecFun.Janitor);
        Player(harness);

        GameObject trash = Place(harness, TrashVnum);

        Assert.True(SpecProcs.Run(harness.Context));

        Assert.Same(harness.Mobile, trash.CarriedBy);
        Assert.Contains("picks up some trash", harness.Sink.Text);
    }

    [Fact]
    public void Thief_LiftsCoinsFromAPlayerItIsNotSeenRobbing()
    {
        // 32 is a clean draw of zero on five bits, and eleven on the awareness roll, so the
        // thief is not caught.
        Harness harness = Setup(SpecFun.Thief, sequence: [0, 11, 19, 19]);
        Character mark = Player(harness);

        mark.Currency = new Currency(0, 100, 200);

        Assert.True(SpecProcs.Run(harness.Context));

        Assert.Equal(10, harness.Mobile.Currency.Gold);
        Assert.Equal(20, harness.Mobile.Currency.Silver);
        Assert.Equal(90, mark.Currency.Gold);
        Assert.Equal(180, mark.Currency.Silver);
    }

    [Fact]
    public void Thief_IsCaughtByAnAwakeMark()
    {
        Harness harness = Setup(SpecFun.Thief);
        Character mark = Player(harness);

        mark.Currency = new Currency(0, 100, 200);

        Assert.True(SpecProcs.Run(harness.Context));

        Assert.Equal(100, mark.Currency.Gold);
        Assert.Contains("hands in your {zwallet!", harness.Sink.TextFor(mark));
    }

    [Fact]
    public void Nasty_TakesATenthOfTheGoldItIsFightingOver()
    {
        Harness harness = Setup(SpecFun.Nasty);
        Character mark = Player(harness);

        mark.Currency = new Currency(0, 100, 0);
        harness.Mobile.StartFighting(mark);

        Assert.True(SpecProcs.Run(harness.Context));

        Assert.Equal(10, harness.Mobile.Currency.Gold);
        Assert.Equal(90, mark.Currency.Gold);
    }

    [Fact]
    public void TrollMember_GoadsAnOgreIntoAFight()
    {
        Harness harness = Setup(SpecFun.TrollMember, level: 20, others: [Mobile(OtherVnum, SpecFun.None, 15, 2101)]);

        Spawn(harness, OtherVnum);

        Assert.True(SpecProcs.Run(harness.Context));
        Assert.Contains("I've been looking for you, punk!", harness.Sink.Text);
    }

    [Fact]
    public void TrollMember_BacksDownWhenTheWatchIsStandingThere()
    {
        Harness harness = Setup(
            SpecFun.TrollMember,
            level: 20,
            others:
            [
                Mobile(OtherVnum, SpecFun.None, 15, 2101),
                Mobile(PatrolmanVnum, SpecFun.Patrolman, 30, 0),
            ]);

        Spawn(harness, OtherVnum);
        Spawn(harness, PatrolmanVnum);

        Assert.False(SpecProcs.Run(harness.Context));
    }

    [Fact]
    public void Patrolman_BreaksUpTheHigherOfTwoFighters()
    {
        Harness harness = Setup(
            SpecFun.Patrolman,
            level: 50,
            others: [Mobile(OtherVnum, SpecFun.None, 20, 0)]);

        Character mark = Player(harness, level: 10);
        Character thug = Spawn(harness, OtherVnum);

        thug.StartFighting(mark);
        mark.StartFighting(thug);

        Assert.True(SpecProcs.Run(harness.Context));
        Assert.Contains("break it up", harness.Sink.Text);
    }

    [Fact]
    public void Patrolman_BlowsTheWhistleAcrossTheArea()
    {
        Harness harness = Setup(
            SpecFun.Patrolman,
            level: 50,
            others: [Mobile(OtherVnum, SpecFun.None, 20, 0)]);

        Character mark = Player(harness, level: 10);
        Character thug = Spawn(harness, OtherVnum);

        thug.StartFighting(mark);
        mark.StartFighting(thug);

        // The whistle hangs in the second neck slot, which the source's two-term test reaches.
        GameObject whistle = Make(harness, WhistleVnum);
        harness.Mobile.AddCarried(whistle);
        Assert.True(harness.Mobile.Wear(whistle, WearSlots.NeckSecond));

        Character watcher = CommandFixtures.CreatePlayer(
            harness.World,
            "Watcher",
            harness.World.GetRoom(FarRoomVnum)!);

        Assert.True(SpecProcs.Run(harness.Context));
        Assert.Contains("shrill whistling sound", harness.Sink.TextFor(watcher));
        Assert.Contains("WHEEEEEEEEEEEET", harness.Sink.Text);
    }

    [Fact]
    public void ClanAdept_IgnoresACharacterFromAnotherClan()
    {
        Harness harness = Setup(SpecFun.CastClanAdept);
        Character stranger = Player(harness);

        stranger.Clan = 5;

        Assert.False(SpecProcs.Run(harness.Context));
        Assert.Equal("", harness.Sink.TextFor(stranger));
    }

    [Fact]
    public void Guard_YellsAtATwittedPlayer()
    {
        Harness harness = Setup(SpecFun.Guard);
        Character criminal = Player(harness);

        criminal.Act |= (ActFlags)PlayerFlags.Twit;

        Assert.True(SpecProcs.Run(harness.Context));
        Assert.Contains("PROTECT THE INNOCENT!!  BANZAI!!", harness.Sink.TextFor(criminal));
    }

    [Fact]
    public void Executioner_YellsAtATwittedPlayer()
    {
        Harness harness = Setup(SpecFun.Executioner);
        Character criminal = Player(harness);

        criminal.Act |= (ActFlags)PlayerFlags.Twit;

        Assert.True(SpecProcs.Run(harness.Context));
        Assert.Contains("MORE BLOOOOD!!!", harness.Sink.TextFor(criminal));
    }

    [Fact]
    public void Dragon_BreathesOnWhoeverIsFightingIt()
    {
        Harness harness = Setup(SpecFun.BreathFire, level: 20);
        Character mark = Player(harness, level: 20);

        Engage(harness, mark);

        Assert.True(SpecProcs.Run(harness.Context));
        Assert.True(mark.Vitals.Hit < 500);
        Assert.Contains("cone of hot fire", harness.Sink.TextFor(mark));
    }

    [Fact]
    public void Dragon_DoesNothingWhenItIsNotFighting()
    {
        Harness harness = Setup(SpecFun.BreathFire);
        Player(harness);

        Assert.False(SpecProcs.Run(harness.Context));
        Assert.Equal(Positions.Standing, harness.Mobile.Position);
    }

    [Fact]
    public void BreathAny_ChoosesOneOfTheFive()
    {
        Harness harness = Setup(SpecFun.BreathAny, level: 20);
        Character mark = Player(harness, level: 20);

        Engage(harness, mark);

        // Zero on three bits takes the fire row.
        Assert.True(SpecProcs.Run(harness.Context));
        Assert.Contains("cone of hot fire", harness.Sink.TextFor(mark));
    }

    [Fact]
    public void Judge_CastsHighExplosive()
    {
        Harness harness = Setup(SpecFun.CastJudge, level: 20);
        Character mark = Player(harness, level: 20);

        Engage(harness, mark);

        // Four bits of zero short circuits the pick and two bits of zero finds the target.
        Assert.True(SpecProcs.Run(harness.Context));
        Assert.True(mark.Vitals.Hit < 500);
    }

    [Fact]
    public void Adept_BlessesAPasserByWithAWizardWord()
    {
        Harness harness = Setup(SpecFun.CastAdept);
        Character patient = Player(harness);

        Assert.True(SpecProcs.Run(harness.Context));
        Assert.Contains("abrazak", harness.Sink.TextFor(patient));
    }

    [Fact]
    public void DogPee_RelievesItselfOnAPlayer()
    {
        // One bit of zero picks the player and three bits of two pick the middle case.
        Harness harness = Setup(SpecFun.DogPee, roll: 2);
        Character victim = Player(harness);

        Assert.True(SpecProcs.Run(harness.Context));
        Assert.Contains("pees on your feet", harness.Sink.TextFor(victim));
    }

    [Fact]
    public void Mayor_StartsTheMorningWalkAtSix()
    {
        Harness harness = Setup(SpecFun.Mayor);
        Player(harness);

        harness.World.Time.Hour = MayorRoute.OpenHour;

        Assert.False(SpecProcs.Run(harness.Context));

        Assert.True(harness.World.Mayor.Moving);
        Assert.Equal(MayorRoute.OpenRoute, harness.World.Mayor.Path);
        Assert.Equal(1, harness.World.Mayor.Position);
        Assert.Equal(Positions.Standing, harness.Mobile.Position);
        Assert.Contains("awakens and groans loudly", harness.Sink.Text);
    }

    [Fact]
    public void Mayor_WaitsWhenThereIsNoWalkToMake()
    {
        Harness harness = Setup(SpecFun.Mayor);

        harness.World.Time.Hour = 13;

        Assert.False(SpecProcs.Run(harness.Context));
        Assert.False(harness.World.Mayor.Moving);
        Assert.Equal("", harness.Sink.Text);
    }

    /// <summary>
    /// The five aimed breaths and the gas cloud, each of which is its own row of the table but shares
    /// one body.
    /// </summary>
    /// <param name="function">Breath procedure.</param>
    [Theory]
    [InlineData(SpecFun.BreathAcid)]
    [InlineData(SpecFun.BreathFire)]
    [InlineData(SpecFun.BreathFrost)]
    [InlineData(SpecFun.BreathGas)]
    [InlineData(SpecFun.BreathLightning)]
    public void ANamedBreathBreathesOnWhoeverIsFightingIt(SpecFun function)
    {
        Harness harness = Setup(function, level: 20);
        Character mark = Player(harness, level: 20);

        Engage(harness, mark);

        // Three bits of zero find the fighter, and nothing about the mobile's own posture changes.
        Assert.True(SpecProcs.Run(harness.Context));
        Assert.True(mark.Vitals.Hit < 500, $"{function} left the fighter untouched.");
        Assert.Equal(Positions.Fighting, harness.Mobile.Position);
    }

    /// <summary>
    /// The three casters draw their spell from their own table. Row zero is what four bits of zero
    /// pick, and it is the one row every table teaches at level nothing.
    /// </summary>
    /// <param name="function">Caster procedure.</param>
    [Theory]
    [InlineData(SpecFun.CastCleric)]
    [InlineData(SpecFun.CastMage)]
    [InlineData(SpecFun.CastUndead)]
    public void ACasterDrawsTheSpellItsRollNames(SpecFun function)
    {
        // Ninety-six keeps the victim pick and the spell pick at row zero, and puts the victim's
        // saving throw high enough that the spell it draws lands.
        Harness harness = Setup(function, roll: 96, level: 20);
        Character mark = Player(harness, level: 20);

        Engage(harness, mark);

        Assert.True(SpecProcs.Run(harness.Context));
        Assert.True(
            mark.AffectedBy != AffectedBy.None || mark.Affects.Count > 0,
            $"{function} cast nothing at the fighter it was fighting.");
    }

    [Fact]
    public void Boaz_ShoutsWhenSomebodyStandsNearClayton()
    {
        Harness harness = Setup(
            SpecFun.Boaz,
            roll: 2,
            others: [Mobile(ClaytonVnum, SpecFun.None, 5, 0)]);

        Player(harness);
        Spawn(harness, ClaytonVnum);

        // Zero picks the child, two passes the gate that abandons seven rolls in ten, and the second
        // two lands the line the case names.
        Assert.True(SpecProcs.Run(harness.Context));
        Assert.Contains("Stop that! Stop that!", harness.Sink.Text);
    }

    [Fact]
    public void Boaz_SaysNothingWhenClaytonIsNotThere()
    {
        Harness harness = Setup(SpecFun.Boaz, roll: 2);

        Player(harness);

        Assert.False(SpecProcs.Run(harness.Context));
        Assert.Equal("", harness.Sink.Text);
    }

    [Fact]
    public void OgreMember_GoadsATrollIntoAFight()
    {
        // Two lands the taunt row rather than the line both members share.
        Harness harness = Setup(
            SpecFun.OgreMember,
            roll: 2,
            level: 20,
            others: [Mobile(OtherVnum, SpecFun.None, 15, 2100)]);

        Spawn(harness, OtherVnum);

        Assert.True(SpecProcs.Run(harness.Context));
        Assert.Contains("What's Troll filth like you doing around here?", harness.Sink.Text);
    }

    private static Harness Setup(
        SpecFun function,
        int roll = 0,
        int level = 20,
        int[]? sequence = null,
        params MobileData[] others)
    {
        List<MobileData> mobiles = [Prototype(GuardVnum, function, level, group: 0)];
        mobiles.AddRange(others);

        MudWorld world = new();
        Area area = new(new AreaHeader
        {
            FileName = "spec.are",
            Name = "Spec",
            MinVnum = 3000,
            MaxVnum = 3999,
        })
        {
            Rooms = [CommandFixtures.CreateRoomData(RoomVnum), CommandFixtures.CreateRoomData(FarRoomVnum)],
            Mobiles = mobiles,
        };

        world.AddArea(area);
        RegisterPrototypes(world);

        Room room = world.GetRoom(RoomVnum)!;
        Character mobile = Character.FromPrototype(world.GetMobilePrototype(GuardVnum)!, world.NewCharacterId(), new Random(2026));

        world.AddCharacter(mobile);
        room.AddCharacter(mobile);

        RecordingSink sink = new();
        Random random = sequence is null ? new ScriptedRandom(roll) : new ScriptedSequence(sequence);

        return new Harness(
            world,
            room,
            mobile,
            sink,
            new SpecContext(world, mobile, sink, random, new Fight(world, sink, random)));
    }

    private static MobileData Prototype(int vnum, SpecFun function, int level, int group) => new()
    {
        Vnum = vnum,
        PlayerName = "guard",
        ShortDescription = "the guard",
        LongDescription = "A guard stands here.\n\r",
        Description = "A guard.\n\r",
        Level = level,
        Group = group,
        Act = ActFlags.IsNpc,
        SpecFun = function,
        Damage = new DiceRoll(2, 6, 0),
        Hit = new DiceRoll(10, 10, 100),
        Mana = new DiceRoll(1, 10, 10),
        StartPosition = Positions.Standing,
        DefaultPosition = Positions.Standing,
    };

    private static MobileData Mobile(int vnum, SpecFun function, int level, int group) =>
        Prototype(vnum, function, level, group);

    private static Character Spawn(Harness harness, int vnum)
    {
        Character mobile = Character.FromPrototype(
            harness.World.GetMobilePrototype(vnum)!,
            harness.World.NewCharacterId(),
            new Random(2026));

        harness.World.AddCharacter(mobile);
        harness.Room.AddCharacter(mobile);
        return mobile;
    }

    /// <summary>Points two characters at each other, which is what a fight is in the source.</summary>
    /// <param name="harness">Test state.</param>
    /// <param name="opponent">Character the mobile should be fighting.</param>
    private static void Engage(Harness harness, Character opponent)
    {
        harness.Mobile.StartFighting(opponent);
        opponent.StartFighting(harness.Mobile);
    }

    private static Character Player(Harness harness, int level = 10)
    {
        Character player = CommandFixtures.CreatePlayer(harness.World, "Mark", harness.Room, level);

        player.Vitals.MaxHit = 500;
        player.Vitals.Hit = 500;
        return player;
    }

    private static void RegisterPrototypes(MudWorld world)
    {
        world.AddObjectPrototype(new ObjectData
        {
            Vnum = CorpseVnum,
            Name = "corpse",
            ShortDescription = "the corpse of a goblin",
            Description = "The corpse of a goblin lies here.\n\r",
            ItemType = ItemTypes.CorpseNpc,
            Level = 1,
            Value = new int[ObjectData.ValueCount],
        });

        world.AddObjectPrototype(new ObjectData
        {
            Vnum = TrashVnum,
            Name = "rubbish",
            ShortDescription = "some rubbish",
            Description = "Some rubbish lies here.\n\r",
            ItemType = ItemTypes.Trash,
            WearFlags = WearFlags.Take,
            Level = 1,
            Value = new int[ObjectData.ValueCount],
        });

        world.AddObjectPrototype(new ObjectData
        {
            Vnum = WhistleVnum,
            Name = "whistle",
            ShortDescription = "a brass whistle",
            Description = "A brass whistle lies here.\n\r",
            ItemType = ItemTypes.Trash,
            WearFlags = WearFlags.Take | WearFlags.WearNeck,
            Level = 1,
            Value = new int[ObjectData.ValueCount],
        });

        world.AddObjectPrototype(new ObjectData
        {
            Vnum = BodyVnum,
            Name = "corpse",
            ShortDescription = "the corpse of Mark",
            Description = "The corpse of Mark lies here.\n\r",
            ItemType = ItemTypes.CorpsePlayer,
            Level = 1,
            Value = new int[ObjectData.ValueCount],
        });

        world.AddObjectPrototype(new ObjectData
        {
            Vnum = LootVnum,
            Name = "coin",
            ShortDescription = "a coin",
            Description = "A coin lies here.\n\r",
            ItemType = ItemTypes.Trash,
            WearFlags = WearFlags.Take,
            Level = 1,
            Value = new int[ObjectData.ValueCount],
        });
    }

    private static GameObject Make(Harness harness, int vnum)
    {
        GameObject item = GameObject.FromPrototype(harness.World.GetObjectPrototype(vnum)!);
        harness.World.AddGameObject(item);
        return item;
    }

    private static GameObject Place(Harness harness, int vnum)
    {
        GameObject item = Make(harness, vnum);
        item.MoveToRoom(harness.Room);
        return item;
    }

    private static string CorpusAreaDirectory()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);

        while (directory is not null)
        {
            string candidate = Path.Combine(directory.FullName, "rot14-src", "area");

            if (File.Exists(Path.Combine(candidate, "area.lst")))
            {
                return candidate;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("The reference area corpus was not found.");
    }

    private sealed record Harness(
        MudWorld World,
        Room Room,
        Character Mobile,
        RecordingSink Sink,
        SpecContext Context);
}
