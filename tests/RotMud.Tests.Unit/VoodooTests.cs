using RotMud.Commands.Combat;
using RotMud.Commands.Interp;
using RotMud.Commands.Verbs;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Money;

namespace RotMud.Tests.Unit;

/// <summary>
/// Covers the voodoo subsystem: the three doll actions, the two queries the rest of the game
/// asks about a doll, and the priest's branch that destroys one.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class VoodooTests
{
    [Fact]
    public void Voodoo_WithNothingHeld_SaysNoDoll()
    {
        Fixture f = Setup();

        Assert.Contains(
            "You are not holding a voodoo doll.",
            f.Run("voodoo pin"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Voodoo_WithSomethingElseHeld_SaysNoDoll()
    {
        Fixture f = Setup();

        f.Hold(f.Give(f.Actor, "sword", ItemTypes.Weapon));

        Assert.Contains(
            "You are not holding a voodoo doll.",
            f.Run("voodoo pin"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Voodoo_WithNoAction_ShowsTheSyntax()
    {
        Fixture f = Setup();

        f.HoldDollNaming(f.Victim);

        Assert.Contains("Actions: pin trip throw", f.Run("voodoo"), StringComparison.Ordinal);
    }

    [Fact]
    public void Voodoo_WithAnUnknownAction_ShowsTheSyntax()
    {
        Fixture f = Setup();

        f.HoldDollNaming(f.Victim);

        Assert.Contains("Syntax: voodoo <action>", f.Run("voodoo pull"), StringComparison.Ordinal);
    }

    [Fact]
    public void VoodooPin_ShieldsTheVictimAndLeavesTheirHealthAlone()
    {
        Fixture f = Setup();

        f.HoldDollNaming(f.Victim);

        string output = f.Run("voodoo pin");

        Assert.Contains("You stick a pin into your voodoo doll.", output, StringComparison.Ordinal);
        Assert.Contains(
            "{RYou double over with a sudden pain in your gut!{x",
            f.Sink.TextFor(f.Victim),
            StringComparison.Ordinal);

        Assert.NotEqual(0UL, (ulong)(f.Victim.ShieldedBy & ShieldFlags.ProtectVoodoo));
        Assert.Equal(100, f.Victim.Vitals.Hit);
    }

    [Fact]
    public void VoodooPin_Twice_RefusesTheSecond()
    {
        Fixture f = Setup();

        f.HoldDollNaming(f.Victim);
        f.Run("voodoo pin");

        Assert.Contains(
            "They are still realing from a previous voodoo.",
            f.Run("voodoo pin"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void VoodooPin_OnAYoungVictim_Refuses()
    {
        Fixture f = Setup();

        f.Victim.Level = 19;
        f.HoldDollNaming(f.Victim);

        Assert.Contains(
            "They are a little too young for that.",
            f.Run("voodoo pin"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void VoodooPin_OnAStrongerImmortal_Refuses()
    {
        Fixture f = Setup();

        f.Victim.Level = Levels.Immortal;
        f.HoldDollNaming(f.Victim);

        Assert.Contains(
            "That's not a good idea.",
            f.Run("voodoo pin"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void VoodooPin_OnAnAbsentVictim_SaysTheyAreNotInTheRealm()
    {
        Fixture f = Setup();

        f.Hold(f.Doll("Nobody"));

        Assert.Contains(
            "Your victim doesn't seem to be in the realm.",
            f.Run("voodoo pin"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void VoodooTrip_SaysTheTripLines()
    {
        Fixture f = Setup();

        f.HoldDollNaming(f.Victim);

        Assert.Contains(
            "You slam your voodoo doll against the ground.",
            f.Run("voodoo trip"),
            StringComparison.Ordinal);

        Assert.Contains(
            "{RYou hit the ground face first!{x",
            f.Sink.TextFor(f.Victim),
            StringComparison.Ordinal);
    }

    [Fact]
    public void VoodooThrow_OnAFightingVictim_SlamsThemIntoAWall()
    {
        Fixture f = Setup();
        Character guard = CommandFixtures.CreateMobile(f.World, "guard", "the guard", f.Here);

        f.Victim.StartFighting(guard);
        f.HoldDollNaming(f.Victim);

        string output = f.Run("voodoo throw");

        Assert.Contains("You toss your voodoo doll into the air.", output, StringComparison.Ordinal);
        Assert.Contains("{RA sudden gust of wind throws you through the air!{x", f.Sink.TextFor(f.Victim), StringComparison.Ordinal);
        Assert.Contains("{RYou slam face first into the nearest wall!{x", f.Sink.TextFor(f.Victim), StringComparison.Ordinal);
        Assert.Same(f.Here, f.Victim.InRoom);
    }

    [Fact]
    public void VoodooThrow_MovesTheVictimThroughARandomExit()
    {
        Fixture f = Setup();

        f.HoldDollNaming(f.Victim);

        // Fifty one percent passes the one in four wall chance, and the low three bits of two
        // are two, which is south.
        f.Run("voodoo throw", new ScriptedRandom(50, 2));

        Assert.Same(f.South, f.Victim.InRoom);
        Assert.Contains(
            "A sudden gust of wind throws you through the air!",
            f.Sink.TextFor(f.Victim),
            StringComparison.Ordinal);

        // The room the victim was thrown out of sees the throw rather than a step.
        Assert.Contains(
            "A sudden gust of wind picks up Victim and throws",
            f.Sink.TextFor(f.Actor),
            StringComparison.Ordinal);
    }

    [Fact]
    public void RemoveDolls_TimesOnlyTheDollsNamingTheBuyer()
    {
        Fixture f = Setup();

        GameObject naming = f.DollCarriedBy(f.Victim, f.Actor.Name);
        GameObject other = f.DollCarriedBy(f.Actor, f.Victim.Name);

        Assert.True(VoodooCommands.RemoveDolls(f.World, f.Actor));
        Assert.Equal(1, naming.Timer);
        Assert.Equal(0, other.Timer);
    }

    [Fact]
    public void RemoveDolls_WithNoDoll_AnswersFalse()
    {
        Fixture f = Setup();

        Assert.False(VoodooCommands.RemoveDolls(f.World, f.Actor));
    }

    [Fact]
    public void CurseVoodoo_WithADoll_ChargesTheFullPriceAndSaysSo()
    {
        Fixture f = Setup();

        f.Shopkeeper(ActFlags.IsSatan, "satanist");
        f.DollCarriedBy(f.Victim, f.Actor.Name);

        // The dark prayer counts gold and silver only, so a purse of two hundred gold is what
        // it takes to buy a service priced at one platinum.
        f.Actor.Currency = new Currency(0, 200, 0);

        string output = f.Run("curse voodoo");

        Assert.Contains(
            "The voodoo curses on you will soon be destroyed.",
            output,
            StringComparison.Ordinal);
        Assert.Equal(10_000, f.Actor.Currency.TotalSilver);
    }

    [Fact]
    public void CurseVoodoo_WithoutADoll_ChargesAFifth()
    {
        Fixture f = Setup();

        f.Shopkeeper(ActFlags.IsSatan, "satanist");
        f.Actor.Currency = new Currency(0, 200, 0);

        string output = f.Run("curse voodoo");

        Assert.Contains(
            "I couldn't find any voodoo dolls with your name.",
            output,
            StringComparison.Ordinal);
        Assert.Equal(18_000, f.Actor.Currency.TotalSilver);
    }

    [Fact]
    public void IsSafe_LetsTheOwnerOfADollAttackWithoutAClan()
    {
        Fixture f = Setup();

        Fight fight = new(f.World, f.Sink, new ScriptedRandom(0));

        // No doll: the clan rules refuse a player fight and say why.
        Assert.True(fight.IsSafe(f.Actor, f.Victim));

        f.DollCarriedBy(f.Victim, f.Actor.Name);

        // A doll carrying the attacker's name is the one hole in those rules.
        Assert.False(fight.IsSafe(f.Actor, f.Victim));
    }

    private static Fixture Setup()
    {
        MudWorld world = CommandFixtures.CreateWorld(
            CommandFixtures.CreateRoomData(3501),
            CommandFixtures.CreateRoomData(3502));

        Room here = world.GetRoom(3501)!;
        Room south = world.GetRoom(3502)!;

        CommandFixtures.Link(here, Directions.South, south);

        Character actor = CommandFixtures.CreatePlayer(world, "Actor", here, level: 30);
        Character victim = CommandFixtures.CreatePlayer(world, "Victim", here, level: 30);

        foreach (Character character in new[] { actor, victim })
        {
            character.Vitals.MaxHit = 100;
            character.Vitals.Hit = 100;
            character.Vitals.MaxMove = 100;
            character.Vitals.Move = 100;
        }

        return new Fixture(world, here, south, actor, victim);
    }

    private sealed class Fixture(MudWorld world, Room here, Room south, Character actor, Character victim)
    {
        public MudWorld World { get; } = world;

        public Room Here { get; } = here;

        public Room South { get; } = south;

        public Character Actor { get; } = actor;

        public Character Victim { get; } = victim;

        public RecordingSink Sink { get; } = new();

        /// <summary>Builds a doll whose keywords name a player, as <c>spell_voodoo</c> does.</summary>
        public GameObject Doll(string name)
        {
            GameObject doll = new(new ObjectData
            {
                Vnum = ObjectVnums.Voodoo,
                Name = "voodoo doll",
                ShortDescription = "a voodoo doll",
                Description = "",
                ItemType = ItemTypes.Treasure,
                WearFlags = WearFlags.Take,
                Weight = 1,
                Value = [0, 0, 0, 0, 0],
            })
            {
                Keywords = string.Concat(name, " voodoo doll"),
            };

            World.AddGameObject(doll);
            return doll;
        }

        /// <summary>Builds a doll naming a player and leaves it in somebody else's hands.</summary>
        public GameObject DollCarriedBy(Character holder, string name)
        {
            GameObject doll = Doll(name);

            holder.AddCarried(doll);
            return doll;
        }

        /// <summary>Puts a doll naming the victim into the actor's hold slot.</summary>
        public GameObject HoldDollNaming(Character named)
        {
            GameObject doll = Doll(named.Name);

            Actor.AddCarried(doll);
            Hold(doll);
            return doll;
        }

        /// <summary>Puts an object into the actor's hold slot.</summary>
        public void Hold(GameObject item)
        {
            if (item.CarriedBy is null)
            {
                Actor.AddCarried(item);
            }

            Actor.Wear(item, WearSlots.Hold);
        }

        public GameObject Give(Character holder, string name, int itemType)
        {
            GameObject item = new(new ObjectData
            {
                Vnum = 5900 + World.GameObjects.Count,
                Name = name,
                ShortDescription = string.Concat("a ", name),
                Description = "",
                ItemType = itemType,
                WearFlags = WearFlags.Take | WearFlags.Hold,
                Weight = 1,
                Level = 1,
                Cost = 10,
                Value = [0, 1, 2, 0, 0],
            });

            World.AddGameObject(item);
            holder.AddCarried(item);

            return item;
        }

        public Character Shopkeeper(ActFlags flag, string shortDescription, int level = 20)
        {
            Character shopkeeper = CommandFixtures.CreateMobile(World, "keeper", shortDescription, Here);

            shopkeeper.Act |= flag;
            shopkeeper.Level = level;
            shopkeeper.Vitals.MaxHit = 100;
            shopkeeper.Vitals.Hit = 100;

            return shopkeeper;
        }

        public string Run(string line) => Run(line, new ScriptedRandom(0));

        public string Run(string line, Random random)
        {
            CommandContext context = new(Actor, World, Sink, random);
            new Interpreter().Execute(context, line);

            return Sink.TextFor(Actor);
        }
    }

    /// <summary>Answers each draw from a script, then zero, so a throw can be pinned.</summary>
    private sealed class ScriptedRandom(params int[] values) : Random
    {
        private readonly Queue<int> _values = new(values);

        public override int Next(int maxValue) =>
            _values.Count > 0 ? _values.Dequeue() % maxValue : 0;

        public override int Next(int minValue, int maxValue) =>
            _values.Count > 0 ? minValue + (_values.Dequeue() % (maxValue - minValue)) : minValue;
    }
}
