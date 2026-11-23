using RotMud.Core.Combat;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Server.Loop;

namespace RotMud.Tests.Unit;

/// <summary>
/// The gates of <c>aggr_update</c> (<c>update.c:1100</c>): which player is scanned, which
/// aggressive mobile may swing, and who it may swing at.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class AggressionTests
{
    /// <summary>Always passes a one-in-two roll, so a gate test never depends on chance.</summary>
    private sealed class WillingRandom : Random
    {
        public override int Next(int maxValue) => maxValue <= 1 ? 0 : 1;

        public override int Next(int minValue, int maxValue) => minValue;
    }

    /// <summary>Always fails a one-in-two roll.</summary>
    private sealed class UnwillingRandom : Random
    {
        public override int Next(int maxValue) => 0;

        public override int Next(int minValue, int maxValue) => minValue;
    }

    private sealed class ScriptedRandom : Random
    {
        private readonly Queue<int> _values;

        public ScriptedRandom(params int[] values) => _values = new Queue<int>(values);

        public override int Next(int maxValue) => _values.Count > 0 ? _values.Dequeue() % maxValue : 0;

        public override int Next(int minValue, int maxValue) =>
            _values.Count > 0 ? minValue + (_values.Dequeue() % (maxValue - minValue)) : minValue;
    }

    [Fact]
    public void IsSubject_APlayerInALiveAreaIsScanned()
    {
        (MudWorld world, Character player, _) = Setup();
        _ = world;

        Assert.True(Aggression.IsSubject(player));
    }

    [Fact]
    public void IsSubject_AMobileIsNeverASubject()
    {
        (MudWorld world, Character player, Character mobile) = Setup();
        _ = world;

        Assert.False(Aggression.IsSubject(mobile));
        _ = player;
    }

    [Fact]
    public void IsSubject_AnImmortalIsLeftAlone()
    {
        (MudWorld world, Character player, _) = Setup();
        _ = world;

        player.Level = Levels.Immortal;

        Assert.False(Aggression.IsSubject(player));
    }

    [Fact]
    public void IsSubject_ACharacterInAnEmptyAreaIsSkipped()
    {
        (MudWorld world, Character player, _) = Setup();

        world.GetRoom(3001)!.Area!.IsEmpty = true;

        Assert.False(Aggression.IsSubject(player));
    }

    [Fact]
    public void IsSubject_ACharacterWithNoRoomIsSkipped()
    {
        (MudWorld world, Character player, _) = Setup();
        _ = world;

        player.LeaveRoom();

        Assert.False(Aggression.IsSubject(player));
    }

    [Fact]
    public void CanEngage_RequiresTheAggressiveFlag()
    {
        (MudWorld world, Character player, Character mobile) = Setup();
        _ = world;

        mobile.Act &= ~ActFlags.Aggressive;

        Assert.False(Aggression.CanEngage(mobile, player));

        mobile.Act |= ActFlags.Aggressive;

        Assert.True(Aggression.CanEngage(mobile, player));
    }

    [Fact]
    public void CanEngage_RefusesASafeRoom()
    {
        (MudWorld world, Character player, Character mobile) = Setup(safe: true);
        _ = world;

        Assert.False(Aggression.CanEngage(mobile, player));
    }

    [Fact]
    public void CanEngage_RefusesACalmAggressor()
    {
        (MudWorld world, Character player, Character mobile) = Setup();
        _ = world;

        mobile.AffectedBy |= AffectedBy.Calm;

        Assert.False(Aggression.CanEngage(mobile, player));
    }

    [Fact]
    public void CanEngage_RefusesACharmedAggressor()
    {
        (MudWorld world, Character player, Character mobile) = Setup();
        _ = world;

        mobile.AffectedBy |= AffectedBy.Charm;

        Assert.False(Aggression.CanEngage(mobile, player));
    }

    [Fact]
    public void CanEngage_RefusesAnAggressorAlreadyFighting()
    {
        (MudWorld world, Character player, Character mobile) = Setup();
        Character other = CommandFixtures.CreateMobile(world, "rat", "the rat", world.GetRoom(3002)!);

        mobile.StartFighting(other);

        Assert.False(Aggression.CanEngage(mobile, player));
    }

    [Fact]
    public void CanEngage_RefusesASleepingAggressor()
    {
        (MudWorld world, Character player, Character mobile) = Setup();
        _ = world;

        mobile.Position = Positions.Sleeping;

        Assert.False(Aggression.CanEngage(mobile, player));
    }

    [Fact]
    public void CanEngage_AWimpyAggressorIgnoresAnAwakePlayer()
    {
        (MudWorld world, Character player, Character mobile) = Setup();
        _ = world;

        mobile.Act |= ActFlags.Wimpy;

        Assert.False(Aggression.CanEngage(mobile, player));

        player.Position = Positions.Sleeping;

        Assert.True(Aggression.CanEngage(mobile, player));
    }

    [Fact]
    public void CanEngage_RefusesANonMobile()
    {
        (MudWorld world, Character player, _) = Setup();
        Character other = CommandFixtures.CreatePlayer(world, "Bystander", world.GetRoom(3001)!);

        Assert.False(Aggression.CanEngage(other, player));
    }

    [Fact]
    public void CanTarget_RefusesAMobileAndAnImmortalVictim()
    {
        (MudWorld world, Character player, Character mobile) = Setup();
        Character immortal = CommandFixtures.CreatePlayer(world, "Staffer", world.GetRoom(3001)!);
        immortal.Level = Levels.Immortal;

        Assert.False(Aggression.CanTarget(mobile, mobile));
        Assert.False(Aggression.CanTarget(mobile, immortal));
        Assert.True(Aggression.CanTarget(mobile, player));
    }

    [Fact]
    public void CanTarget_HoldsTheFiveLevelWindow()
    {
        (MudWorld world, Character player, Character mobile) = Setup();
        _ = world;

        mobile.Level = 10;

        player.Level = 15;
        Assert.True(Aggression.CanTarget(mobile, player));

        player.Level = 16;
        Assert.False(Aggression.CanTarget(mobile, player));
    }

    [Fact]
    public void CanTarget_AWimpyAggressorOnlyTakesASleepingVictim()
    {
        (MudWorld world, Character player, Character mobile) = Setup();
        _ = world;

        mobile.Act |= ActFlags.Wimpy;

        Assert.False(Aggression.CanTarget(mobile, player));

        player.Position = Positions.Sleeping;

        Assert.True(Aggression.CanTarget(mobile, player));
    }

    [Fact]
    public void ChooseVictim_WithNoCandidates_PicksNobody()
    {
        Assert.Null(Aggression.ChooseVictim([], new ScriptedRandom()));
    }

    [Fact]
    public void ChooseVictim_WithOneCandidate_TakesItWithoutADraw()
    {
        (MudWorld world, Character player, Character mobile) = Setup();
        _ = world;

        Assert.Same(player, Aggression.ChooseVictim([player], new ScriptedRandom()));
        _ = mobile;
    }

    [Fact]
    public void ChooseVictim_EveryZeroDraw_KeepsTheLastCandidate()
    {
        (MudWorld world, Character player, Character mobile) = Setup();
        Character second = CommandFixtures.CreatePlayer(world, "Second", world.GetRoom(3001)!);
        Character third = CommandFixtures.CreatePlayer(world, "Third", world.GetRoom(3001)!);
        Character[] candidates = [player, second, third];

        Assert.Same(third, Aggression.ChooseVictim(candidates, new ScriptedRandom(0, 0)));
        _ = mobile;
    }

    [Fact]
    public void ChooseVictim_AFailedDraw_KeepsTheEarlierPick()
    {
        (MudWorld world, Character player, Character mobile) = Setup();
        Character second = CommandFixtures.CreatePlayer(world, "Second", world.GetRoom(3001)!);
        Character third = CommandFixtures.CreatePlayer(world, "Third", world.GetRoom(3001)!);
        Character[] candidates = [player, second, third];

        Assert.Same(player, Aggression.ChooseVictim(candidates, new ScriptedRandom(1, 1)));
        _ = mobile;
    }

    [Fact]
    public void Handler_AnAggressiveMobileEngagesAnIdlePlayer()
    {
        (MudWorld world, Character player, Character mobile) = Setup();
        AggressionHandler handler = new(world, new RecordingSink(), new WillingRandom());

        handler.Execute();

        Assert.Same(player, mobile.Fighting);
        Assert.Same(mobile, player.Fighting);
    }

    [Fact]
    public void Handler_TheRollIsWhatKeepsTheRoomQuiet()
    {
        (MudWorld world, Character player, Character mobile) = Setup();
        AggressionHandler handler = new(world, new RecordingSink(), new UnwillingRandom());

        handler.Execute();

        Assert.Null(mobile.Fighting);
        Assert.Null(player.Fighting);
    }

    [Fact]
    public void Handler_RunsAfterEveryTimedPhase()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        AggressionHandler handler = new(world, new RecordingSink(), new WillingRandom());

        Assert.Equal(PulsePhase.Every, handler.Phase);
    }

    [Fact]
    public void Corpus_AnAggressiveMobileEngagesAPlayerWhoWalksIn()
    {
        MudWorld world = RotMud.IO.Area.WorldAssembler.Assemble(
            RotMud.IO.Area.AreaCorpusLoader.LoadDirectory(CorpusAreaDirectory()));

        Random seeded = new(1);

        foreach (Area area in world.Areas)
        {
            RotMud.Core.Resets.AreaReset.ResetArea(world, area, seeded);
        }

        (Room room, Character aggressor)? found = null;

        foreach (Room candidate in world.Rooms)
        {
            for (Character? occupant = candidate.People; occupant is not null; occupant = occupant.NextInRoom)
            {
                if (occupant.IsNpc
                    && (occupant.Act & ActFlags.Aggressive) != 0
                    && occupant.IsAwake
                    && (candidate.Flags & RoomFlags.Safe) == 0)
                {
                    found = (candidate, occupant);
                    break;
                }
            }

            if (found is not null)
            {
                break;
            }
        }

        Assert.True(found is not null, "the shipped corpus spawned no aggressive mobile");

        (Room home, Character mobile) = found.Value;
        Character player = CommandFixtures.CreatePlayer(world, "Tester", home, level: mobile.Level);

        player.Vitals.MaxHit = 5000;
        player.Vitals.Hit = 5000;
        player.ArmorClass = [100, 100, 100, 100];

        new AggressionHandler(world, new RecordingSink(), new WillingRandom()).Execute();

        Assert.Same(player, mobile.Fighting);
    }

    private static string CorpusAreaDirectory()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);

        while (directory is not null)
        {
            string candidate = Path.Combine(directory.FullName, "ROT1_4Src", "area");

            if (File.Exists(Path.Combine(candidate, "area.lst")))
            {
                return candidate;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("ROT1_4Src/area/area.lst was not found.");
    }

    private static (MudWorld World, Character Player, Character Mobile) Setup(bool safe = false)
    {
        RoomFlags flags = safe ? RoomFlags.Safe : RoomFlags.None;

        MudWorld world = CommandFixtures.CreateWorld(
            CommandFixtures.CreateRoomData(3001, flags: flags),
            CommandFixtures.CreateRoomData(3002));

        Room room = world.GetRoom(3001)!;
        Character player = CommandFixtures.CreatePlayer(world, "Tester", room, level: 5);
        Character mobile = CommandFixtures.CreateMobile(world, "guard", "the guard", room);

        mobile.Level = 10;
        mobile.Act |= ActFlags.Aggressive;
        mobile.Vitals.MaxHit = 100;
        mobile.Vitals.Hit = 100;
        mobile.ArmorClass = [100, 100, 100, 100];

        player.Vitals.MaxHit = 100;
        player.Vitals.Hit = 100;
        player.ArmorClass = [100, 100, 100, 100];

        return (world, player, mobile);
    }
}
