using RotMud.Commands.Combat;
using RotMud.Commands.Interp;
using RotMud.Commands.Spells;
using RotMud.Core.Combat;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Tests.Unit;

/// <summary>
/// The five breath weapons: <c>acid breath</c>, <c>fire breath</c>, <c>frost breath</c>,
/// <c>gas breath</c>, and <c>lightning breath</c>.
/// </summary>
/// <remarks>
/// <para>
/// The cones and the cloud are room-wide, so the point of most of these cases is who is hit and
/// by how much: the aimed victim takes the roll, the rest of the room takes half, and the gas
/// cloud takes no aim at all.
/// </para>
/// <para>
/// The scripted generator decides everything. Nine hundred and ninety-nine fails every saving
/// throw, because a percentage roll answers <c>1 + value % 100</c> and a save needs the roll
/// below the chance; one passes the save and still beats the one-in-five chance that an object
/// is spared, which is what the acid case needs to reach the armour.
/// </para>
/// </remarks>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class BreathSpellTests
{
    private const int NoSave = 999;
    private const int SaveButNotSpared = 1;

    private const int RoomVnum = 3000;
    private const int ArmourVnum = 2400;
    private const int FoodVnum = 3200;

    [Fact]
    public void FireBreath_HitsTheTargetHarderThanTheRestOfTheRoom()
    {
        Harness harness = Setup(NoSave);
        Character victim = harness.Spawn("goblin", "a goblin");
        Character bystander = harness.Spawn("orc", "an orc");

        Cast(harness, SpellSlots.FireBreath, victim);

        int aimed = 500 - victim.Vitals.Hit;
        int splash = 500 - bystander.Vitals.Hit;

        Assert.True(aimed > 0);
        Assert.True(splash > 0);
        Assert.True(aimed > splash);
        Assert.Contains("breathes a cone of hot fire over you!", harness.Sink.TextFor(victim));
    }

    [Fact]
    public void FrostBreath_SplashesTheWholeRoom()
    {
        Harness harness = Setup(NoSave);
        Character victim = harness.Spawn("goblin", "a goblin");
        Character bystander = harness.Spawn("orc", "an orc");

        Cast(harness, SpellSlots.FrostBreath, victim);

        Assert.True(victim.Vitals.Hit < 500);
        Assert.True(bystander.Vitals.Hit < 500);
        Assert.Contains("You breath out a cone of frost.", harness.Sink.TextFor(harness.Caster));
    }

    [Fact]
    public void GasBreath_SparesTheBreather()
    {
        Harness harness = Setup(NoSave);
        short before = harness.Caster.Vitals.Hit;

        Character bystander = harness.Spawn("orc", "an orc");

        Cast(harness, SpellSlots.GasBreath, bystander);

        Assert.Equal(before, harness.Caster.Vitals.Hit);
        Assert.True(bystander.Vitals.Hit < 500);
        Assert.Contains("You breath out a cloud of poisonous gas.", harness.Sink.TextFor(harness.Caster));
    }

    [Fact]
    public void GasBreath_SoursTheFoodOnTheFloor()
    {
        Harness harness = Setup(SaveButNotSpared);
        Character bystander = harness.Spawn("orc", "an orc");

        GameObject food = GameObject.FromPrototype(harness.World.GetObjectPrototype(FoodVnum)!);
        harness.World.AddGameObject(food);
        food.MoveToRoom(harness.Caster.InRoom!);

        Cast(harness, SpellSlots.GasBreath, bystander);

        Assert.Equal(1, food.Value[3]);
        Assert.True(bystander.Vitals.Hit < 500);
    }

    [Fact]
    public void AcidBreath_EtchesWornArmourInsteadOfDestroyingIt()
    {
        Harness harness = Setup(SaveButNotSpared);
        Character victim = harness.Spawn("goblin", "a goblin");

        GameObject armour = GameObject.FromPrototype(harness.World.GetObjectPrototype(ArmourVnum)!);
        harness.World.AddGameObject(armour);
        victim.AddCarried(armour);
        Assert.True(victim.Wear(armour, WearSlots.Body));

        int[] before = (int[])victim.ArmorClass.Clone();

        Cast(harness, SpellSlots.AcidBreath, victim);

        Assert.True(armour.Enchanted);
        Assert.Same(victim, armour.CarriedBy);
        Assert.Equal(1, Assert.Single(armour.Affects).Modifier);

        for (int slot = 0; slot < before.Length; slot++)
        {
            Assert.Equal(before[slot] + 1, victim.ArmorClass[slot]);
        }

        Assert.Contains("You spit acid at ", harness.Sink.TextFor(harness.Caster));
    }

    [Fact]
    public void AcidBreath_StillHurtsTheTarget()
    {
        Harness harness = Setup(NoSave);
        Character victim = harness.Spawn("goblin", "a goblin");

        Cast(harness, SpellSlots.AcidBreath, victim);

        Assert.True(victim.Vitals.Hit < 500);
        Assert.Contains("spits a stream of corrosive acid at you.", harness.Sink.TextFor(victim));
    }

    [Fact]
    public void LightningBreath_HitsTheTarget()
    {
        Harness harness = Setup(NoSave);
        Character victim = harness.Spawn("goblin", "a goblin");

        Cast(harness, SpellSlots.LightningBreath, victim);

        Assert.True(victim.Vitals.Hit < 500);
        Assert.Contains("breathes a bolt of lightning at you!", harness.Sink.TextFor(victim));
    }

    [Fact]
    public void FireBreath_NeedsATargetInARoom()
    {
        Harness harness = Setup(NoSave);

        Cast(harness, SpellSlots.FireBreath, victim: null);

        // Nothing to aim at, so nothing happens and nothing is said beyond the caster's line.
        Assert.Contains("You breath forth a cone of fire.", harness.Sink.TextFor(harness.Caster));
    }

    private static void Cast(Harness harness, int slot, Character? victim) =>
        Spells.Find(slot)!(harness.Context, slot, 20, harness.Caster, victim, null);

    private static Harness Setup(int roll)
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(RoomVnum));

        world.AddObjectPrototype(new ObjectData
        {
            Vnum = ArmourVnum,
            Name = "vest",
            ShortDescription = "a leather vest",
            Description = "A leather vest lies here.\n\r",
            ItemType = ItemTypes.Armor,
            WearFlags = WearFlags.Take | WearFlags.WearBody,
            Level = 1,
            Value = new int[ObjectData.ValueCount],
        });

        world.AddObjectPrototype(new ObjectData
        {
            Vnum = FoodVnum,
            Name = "bread",
            ShortDescription = "a loaf of bread",
            Description = "A loaf of bread lies here.\n\r",
            ItemType = ItemTypes.Food,
            WearFlags = WearFlags.Take,
            Level = 1,
            Value = new int[ObjectData.ValueCount],
        });

        Character caster = CommandFixtures.CreatePlayer(world, "Caster", world.GetRoom(RoomVnum)!, level: 20);
        caster.Vitals.MaxHit = 500;
        caster.Vitals.Hit = 500;
        caster.Vitals.MaxMana = 500;
        caster.Vitals.Mana = 500;

        RecordingSink sink = new();
        ScriptedRandom random = new(roll);

        return new Harness(
            world,
            caster,
            sink,
            new SpellContext(world, sink, random, new Fight(world, sink, random)));
    }

    private sealed record Harness(MudWorld World, Character Caster, RecordingSink Sink, SpellContext Context)
    {
        /// <summary>Puts a mobile with plenty of hit points in the caster's room.</summary>
        /// <param name="keywords">Keyword list.</param>
        /// <param name="shortDescription">Short description.</param>
        /// <returns>The mobile.</returns>
        public Character Spawn(string keywords, string shortDescription)
        {
            Character mobile = CommandFixtures.CreateMobile(
                World,
                keywords,
                shortDescription,
                Caster.InRoom!);

            mobile.Level = 10;
            mobile.Vitals.MaxHit = 500;
            mobile.Vitals.Hit = 500;
            return mobile;
        }
    }
}
