using RotMud.Commands.Interp;
using RotMud.Commands.World;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Progression;

namespace RotMud.Tests.Unit;

/// <summary>
/// The tick that now covers all of <c>char_update</c>: regeneration, standing back up, a burning
/// torch, the four condition counters, and then the affect half the pulse already ran.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class CharUpdateTests
{
    [Fact]
    public void Tick_RegeneratesAStandingMobile()
    {
        (MudWorld world, Character subject, _) = Mobile(level: 10);
        RecordingSink sink = new();

        subject.Position = Positions.Standing;
        subject.Vitals.Hit = 50;

        CharUpdate.Tick(world, sink, new ScriptedRandom(1));

        // 15 base, halved for standing, then a 100 rate against the 90 scale.
        Assert.Equal(57, subject.Vitals.Hit);
    }

    [Fact]
    public void Tick_RegeneratesNothingBelowStunned()
    {
        (MudWorld world, Character subject, _) = Mobile(level: 10);
        RecordingSink sink = new();

        subject.Position = Positions.Incap;
        subject.Vitals.Hit = -1;

        CharUpdate.Tick(world, sink, new ScriptedRandom(1));

        Assert.Equal(-1, subject.Vitals.Hit);
        Assert.Equal(Positions.Incap, subject.Position);
    }

    [Fact]
    public void Tick_StandsAStunnedCharacterBackUp()
    {
        (MudWorld world, Character subject, _) = Mobile(level: 10);
        RecordingSink sink = new();

        subject.Position = Positions.Stunned;
        subject.Vitals.Hit = 20;

        CharUpdate.Tick(world, sink, new ScriptedRandom(1));

        Assert.Equal(Positions.Standing, subject.Position);
    }

    [Fact]
    public void Tick_PinsVitalsAtTheirMaximum()
    {
        (MudWorld world, Character subject, _) = Mobile(level: 10);
        RecordingSink sink = new();

        subject.Vitals.Hit = 140;
        subject.Vitals.Mana = 140;
        subject.Vitals.Move = 140;

        CharUpdate.Tick(world, sink, new ScriptedRandom(1));

        Assert.Equal(100, subject.Vitals.Hit);
        Assert.Equal(100, subject.Vitals.Mana);
        Assert.Equal(100, subject.Vitals.Move);
    }

    [Fact]
    public void Tick_BurnsALitTorchDownAndExtractsIt()
    {
        (MudWorld world, Character subject, Room room) = Player();
        Character watcher = CommandFixtures.CreatePlayer(world, "Watcher", room, level: 5);
        RecordingSink sink = new();

        GameObject torch = Torch(world, charges: 2);
        subject.AddCarried(torch);
        Assert.True(subject.Wear(torch, WearSlots.Light));
        room.Light = 1;

        CharUpdate.Tick(world, sink, new ScriptedRandom(1));

        // Any hour at five or under flickers, so the last one warns before it dies.
        Assert.Equal(1, torch.Value[2]);
        Assert.Contains("A torch flickers.", sink.TextFor(subject));

        CharUpdate.Tick(world, sink, new ScriptedRandom(1));

        Assert.Equal(0, room.Light);
        Assert.Null(subject.GetEquipment(WearSlots.Light));
        Assert.DoesNotContain(torch, world.GameObjects);
        Assert.Contains("A torch goes out.", sink.TextFor(watcher));
        Assert.Contains("A torch flickers and goes out.", sink.TextFor(subject));
    }

    [Fact]
    public void Tick_WarnsWhenATorchIsNearlyOut()
    {
        (MudWorld world, Character subject, _) = Player();
        RecordingSink sink = new();

        GameObject torch = Torch(world, charges: 6);
        subject.AddCarried(torch);
        Assert.True(subject.Wear(torch, WearSlots.Light));

        CharUpdate.Tick(world, sink, new ScriptedRandom(1));

        Assert.Equal(5, torch.Value[2]);
        Assert.Contains("A torch flickers.", sink.TextFor(subject));
    }

    [Fact]
    public void Tick_LeavesAMobileTorchAlone()
    {
        (MudWorld world, Character subject, _) = Mobile(level: 10);
        RecordingSink sink = new();

        GameObject torch = Torch(world, charges: 2);
        subject.AddCarried(torch);
        Assert.True(subject.Wear(torch, WearSlots.Light));

        CharUpdate.Tick(world, sink, new ScriptedRandom(1));

        Assert.Equal(2, torch.Value[2]);
    }

    [Fact]
    public void Tick_AnnouncesHungerTheTickTheCounterEmpties()
    {
        (MudWorld world, Character subject, _) = Player();
        RecordingSink sink = new();

        subject.Conditions[Conditions.Hunger] = 1;

        CharUpdate.Tick(world, sink, new ScriptedRandom(1));

        Assert.Equal(0, subject.Conditions[Conditions.Hunger]);
        Assert.Contains("You are hungry.", sink.TextFor(subject));
    }

    [Fact]
    public void Tick_AnnouncesThirstAndSobriety()
    {
        (MudWorld world, Character subject, _) = Player();
        RecordingSink sink = new();

        subject.Conditions[Conditions.Thirst] = 1;
        subject.Conditions[Conditions.Drunk] = 1;

        CharUpdate.Tick(world, sink, new ScriptedRandom(1));

        Assert.Contains("You are thirsty.", sink.TextFor(subject));
        Assert.Contains("You are sober.", sink.TextFor(subject));
    }

    [Fact]
    public void Tick_BurnsMoreFoodForALargeCharacter()
    {
        (MudWorld world, Character subject, _) = Player();
        RecordingSink sink = new();

        subject.Size = Sizes.Large;
        subject.Conditions[Conditions.Full] = 10;
        subject.Conditions[Conditions.Hunger] = 10;

        CharUpdate.Tick(world, sink, new ScriptedRandom(1));

        Assert.Equal(6, subject.Conditions[Conditions.Full]);
        Assert.Equal(8, subject.Conditions[Conditions.Hunger]);
    }

    [Fact]
    public void Tick_LeavesAnImmortalWellFed()
    {
        (MudWorld world, Character subject, _) = Player(level: Levels.Immortal);
        RecordingSink sink = new();

        CharUpdate.Tick(world, sink, new ScriptedRandom(1));

        Assert.Equal(Conditions.StartingValue, subject.Conditions[Conditions.Full]);
        Assert.Equal(Conditions.StartingValue, subject.Conditions[Conditions.Hunger]);
    }

    [Fact]
    public void Tick_DropsAWeaponTheCharacterCanNoLongerLift()
    {
        (MudWorld world, Character subject, Room room) = Player(level: 20);

        GameObject greatSword = OverweightSword(world);
        subject.AddCarried(greatSword);

        Assert.True(subject.Wear(greatSword, WearSlots.Wield));

        // Strength 13 can lift 130 weight; dropping it to the floor of 3 leaves 30, so the
        // weapon in hand is now too heavy for the arm holding it.
        subject.ModStats[Stats.Strength] = -10;

        RecordingSink sink = new();
        CharUpdate.Tick(world, sink, new ScriptedRandom(1));

        Assert.Null(subject.GetEquipment(WearSlots.Wield));
        Assert.Same(room, greatSword.InRoom);
        Assert.Contains("You drop a great sword.", sink.TextFor(subject));
    }

    [Fact]
    public void Tick_WeaponDropGuardIsPerCharacterAndClearsAfterTheDrop()
    {
        (MudWorld world, Character subject, _) = Player(level: 20);
        GameObject greatSword = OverweightSword(world);
        greatSword.Affects.Add(new Affect
        {
            Where = AffectWhere.Affects,
            Type = 0,
            Location = ApplyLocations.Strength,
            Modifier = -1,
        });
        subject.AddCarried(greatSword);

        Assert.True(subject.Wear(greatSword, WearSlots.Wield));
        subject.ModStats[Stats.Strength] = -10;

        // This is the state a re-entrant drop sees while the outer call is unwearing the weapon
        // and unapplying the affect the weapon carries.
        subject.SuppressWeaponDrop = true;
        CharUpdate.Tick(world, new RecordingSink(), new ScriptedRandom(1));

        Assert.NotNull(subject.GetEquipment(WearSlots.Wield));
        Assert.True(subject.SuppressWeaponDrop);

        subject.SuppressWeaponDrop = false;
        CharUpdate.Tick(world, new RecordingSink(), new ScriptedRandom(1));

        Assert.Null(subject.GetEquipment(WearSlots.Wield));
        Assert.False(subject.SuppressWeaponDrop);

        // A second character has its own guard, so the first character's drop cannot block it.
        (MudWorld otherWorld, Character other, _) = Player(level: 20);
        GameObject otherSword = OverweightSword(otherWorld);
        other.AddCarried(otherSword);

        Assert.True(other.Wear(otherSword, WearSlots.Wield));
        other.ModStats[Stats.Strength] = -10;

        CharUpdate.Tick(otherWorld, new RecordingSink(), new ScriptedRandom(1));

        Assert.Null(other.GetEquipment(WearSlots.Wield));
        Assert.False(other.SuppressWeaponDrop);
    }

    [Fact]
    public void Regenerate_TrainsFastHealingWhenTheRollComesOff()
    {
        (MudWorld world, Character subject, Room _) = Player(level: 20);

        subject.Class = 3;
        subject.SetLearned(RegenSkills.FastHealing, 20);
        subject.Vitals.Hit = 50;
        subject.Position = Positions.Standing;

        RecordingSink sink = new();
        ScriptedRandom random = new(0);
        CommandContext context = new(subject, world, sink, random);

        CharUpdate.Regenerate(context, subject, random);

        Assert.Equal(21, subject.GetLearned(RegenSkills.FastHealing));
    }

    private static (MudWorld World, Character Subject, Room Room) Mobile(int level)
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Room room = world.GetRoom(3001)!;
        Character subject = CommandFixtures.CreateMobile(world, "guard", "the guard", room);

        subject.Level = level;
        Fill(subject);

        return (world, subject, room);
    }

    private static (MudWorld World, Character Subject, Room Room) Player(int level = 1)
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Room room = world.GetRoom(3001)!;
        Character subject = CommandFixtures.CreatePlayer(world, "Hero", room, level);

        Fill(subject);

        return (world, subject, room);
    }

    private static void Fill(Character subject)
    {
        subject.Vitals.MaxHit = 100;
        subject.Vitals.Hit = 100;
        subject.Vitals.MaxMana = 100;
        subject.Vitals.Mana = 100;
        subject.Vitals.MaxMove = 100;
        subject.Vitals.Move = 100;
    }

    private static GameObject OverweightSword(MudWorld world)
    {
        GameObject sword = new(new ObjectData
        {
            Vnum = 3400,
            Name = "sword great",
            ShortDescription = "a great sword",
            Description = "",
            ItemType = ItemTypes.Weapon,
            WearFlags = WearFlags.Take | WearFlags.Wield,
            Weight = 50,
        });

        world.AddGameObject(sword);
        return sword;
    }

    private static GameObject Torch(MudWorld world, int charges)
    {
        GameObject torch = new(new ObjectData
        {
            Vnum = 3300,
            Name = "torch",
            ShortDescription = "a torch",
            Description = "",
            ItemType = ItemTypes.Light,
            WearFlags = WearFlags.Take,
            Value = [0, 0, charges, 0, 0],
        });

        world.AddGameObject(torch);
        return torch;
    }
}
