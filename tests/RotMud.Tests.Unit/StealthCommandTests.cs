using RotMud.Commands.Interp;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Money;

namespace RotMud.Tests.Unit;

/// <summary>
/// <c>hide</c>, <c>sneak</c>, <c>visible</c>, and <c>steal</c>.
/// </summary>
/// <remarks>
/// Every case is deterministic because the skill roll is a percentage against the learned value and
/// the generator answers one fixed number: a character at a hundred passes on the scripted roll of
/// one, and a character at zero fails on it. `steal` needs a clan, because ROT 1.4 fails every
/// attempt from a clanless player.
/// </remarks>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class StealthCommandTests
{
    private static readonly int GsnHide = SkillTable.Lookup("hide");
    private static readonly int GsnSneak = SkillTable.Lookup("sneak");
    private static readonly int GsnSteal = SkillTable.Lookup("steal");
    private static readonly int GsnInvis = SkillTable.Lookup("invis");
    private static readonly int GsnMassInvis = SkillTable.Lookup("mass invis");

    // The thief learns every stealth skill between level one and level seven, so a level twenty
    // thief has a real chance with all four. Another class would return a chance of zero and the
    // rolls would prove nothing.
    private const int ThiefClass = 2;

    [Fact]
    public void Hide_WithTheSkill_SetsTheBit()
    {
        Fixture f = Setup(learned: 100);

        string text = f.Run("hide");

        Assert.Contains("You attempt to hide.", text, StringComparison.Ordinal);
        Assert.NotEqual(0UL, (ulong)(f.Actor.AffectedBy & AffectedBy.Hide));
    }

    [Fact]
    public void Hide_WhenTheRollFails_LeavesTheCharacterSeen()
    {
        Fixture f = Setup(learned: 0);

        f.Run("hide");

        Assert.Equal(0UL, (ulong)(f.Actor.AffectedBy & AffectedBy.Hide));
    }

    [Fact]
    public void Hide_DropsAnEarlierHideBeforeItRolls()
    {
        Fixture f = Setup(learned: 0);

        f.Actor.AffectedBy |= AffectedBy.Hide;

        f.Run("hide");

        Assert.Equal(0UL, (ulong)(f.Actor.AffectedBy & AffectedBy.Hide));
    }

    [Fact]
    public void Sneak_WithTheSkill_AddsTheAffect()
    {
        Fixture f = Setup(learned: 100);

        string text = f.Run("sneak");

        Assert.Contains("You attempt to move silently.", text, StringComparison.Ordinal);
        Assert.NotEqual(0UL, (ulong)(f.Actor.AffectedBy & AffectedBy.Sneak));
        Assert.Contains(f.Actor.Affects, affect => affect.Type == GsnSneak);
    }

    [Fact]
    public void Sneak_WhenTheRollFails_AddsNothing()
    {
        Fixture f = Setup(learned: 0);

        f.Run("sneak");

        Assert.Equal(0UL, (ulong)(f.Actor.AffectedBy & AffectedBy.Sneak));
        Assert.DoesNotContain(f.Actor.Affects, affect => affect.Type == GsnSneak);
    }

    [Fact]
    public void Sneak_StripsAnEarlierSneakFirst()
    {
        Fixture f = Setup(learned: 0);

        f.Actor.AffectedBy |= AffectedBy.Sneak;
        f.Actor.Affects.Add(new Affect
        {
            Where = AffectWhere.Affects,
            Type = GsnSneak,
            Level = 20,
            Duration = 20,
            BitVector = (ulong)AffectedBy.Sneak,
        });

        f.Run("sneak");

        Assert.DoesNotContain(f.Actor.Affects, affect => affect.Type == GsnSneak);
    }

    [Fact]
    public void Visible_ClearsEveryStealthEffect()
    {
        Fixture f = Setup(learned: 100);

        f.Actor.AffectedBy |= AffectedBy.Hide | AffectedBy.Sneak;
        f.Actor.ShieldedBy |= ShieldFlags.Invisible;

        f.Actor.Affects.Add(new Affect
        {
            Where = AffectWhere.Affects,
            Type = GsnInvis,
            Level = 20,
            Duration = 20,
            BitVector = (ulong)ShieldFlags.Invisible,
        });

        f.Actor.Affects.Add(new Affect
        {
            Where = AffectWhere.Affects,
            Type = GsnMassInvis,
            Level = 20,
            Duration = 20,
            BitVector = (ulong)ShieldFlags.Invisible,
        });

        string text = f.Run("visible");

        Assert.Contains("Ok.", text, StringComparison.Ordinal);
        Assert.Equal(0UL, (ulong)(f.Actor.AffectedBy & (AffectedBy.Hide | AffectedBy.Sneak)));
        Assert.Equal(0UL, (ulong)(f.Actor.ShieldedBy & ShieldFlags.Invisible));
        Assert.DoesNotContain(f.Actor.Affects, affect => affect.Type == GsnInvis);
        Assert.DoesNotContain(f.Actor.Affects, affect => affect.Type == GsnMassInvis);
    }

    [Fact]
    public void Steal_WithNoArguments_AsksWhat()
    {
        Fixture f = Setup(learned: 100);

        Assert.Contains("Steal what from whom?", f.Run("steal"), StringComparison.Ordinal);
    }

    [Fact]
    public void Steal_WhenTheMarkIsAbsent_SaysTheyAreNotHere()
    {
        Fixture f = Setup(learned: 100);

        Assert.Contains("They aren't here.", f.Run("steal coins nobody"), StringComparison.Ordinal);
    }

    /// <remarks>
    /// The shared room search answers the <c>self</c> keyword with the actor, so that is the
    /// spelling that reaches this branch. A literal copy of the actor's name is skipped by the
    /// search and reads as an absent mark.
    /// </remarks>
    [Fact]
    public void Steal_FromYourself_IsPointless()
    {
        Fixture f = Setup(learned: 100);

        Assert.Contains("That's pointless.", f.Run("steal coins self"), StringComparison.Ordinal);
    }

    [Fact]
    public void Steal_CoinsFromAMobile_TakesAShare()
    {
        Fixture f = Setup(learned: 100);
        Character mark = f.Mobile("mark");

        mark.Currency = new Currency(Platinum: 0, Gold: 600, Silver: 300);

        string text = f.Run("steal coins mark");

        Assert.Contains("Bingo!  You got", text, StringComparison.Ordinal);
        Assert.True(f.Actor.Currency.Gold > 0);
        Assert.True(f.Actor.Currency.Silver > 0);
        Assert.True(mark.Currency.Gold < 600);
        Assert.True(mark.Currency.Silver < 300);
    }

    [Fact]
    public void Steal_FromAnAbsurdlyRichPurse_KeepsTheSharePositive()
    {
        Fixture f = Setup(learned: 100);
        Character mark = f.Mobile("mark");
        const long purse = 200_000_000_000;

        mark.Currency = new Currency(Platinum: 0, Gold: 0, Silver: purse);

        string text = f.Run("steal coins mark");

        // The share is the purse times the roll divided by sixty. Narrowed to an int, even the
        // smallest roll wraps this purse negative and the theft reports nothing to take.
        Assert.Contains("Bingo!", text, StringComparison.Ordinal);
        Assert.True(f.Actor.Currency.Silver > 0);
        Assert.Equal(purse, f.Actor.Currency.Silver + mark.Currency.Silver);
    }

    [Fact]
    public void Steal_CoinsFromAnEmptyPurse_GetsNothing()
    {
        Fixture f = Setup(learned: 100);

        f.Mobile("mark");

        Assert.Contains("You couldn't get any coins.", f.Run("steal coins mark"), StringComparison.Ordinal);
    }

    [Fact]
    public void Steal_AnObjectFromAMobile_MovesIt()
    {
        Fixture f = Setup(learned: 100);
        Character mark = f.Mobile("mark");
        GameObject sword = f.Give(mark, Item(5701, "sword"));

        string text = f.Run("steal sword mark");

        Assert.Contains("Got it!", text, StringComparison.Ordinal);
        Assert.Same(sword, f.Actor.Carrying);
        Assert.Null(mark.Carrying);
    }

    [Fact]
    public void Steal_AnObjectTheMarkDoesNotHave_SaysItCannotFindIt()
    {
        Fixture f = Setup(learned: 100);

        f.Mobile("mark");

        Assert.Contains("You can't find it.", f.Run("steal sword mark"), StringComparison.Ordinal);
    }

    [Fact]
    public void Steal_AnObjectAboveTheThiefLevel_CannotBePriedAway()
    {
        Fixture f = Setup(learned: 100);
        Character mark = f.Mobile("mark");

        f.Give(mark, Item(5702, "relic") with { Level = 100 });

        Assert.Contains("You can't pry it away.", f.Run("steal relic mark"), StringComparison.Ordinal);
    }

    [Fact]
    public void Steal_WithoutAClan_AlwaysFails()
    {
        Fixture f = Setup(learned: 100, clan: 0);
        Character mark = f.Mobile("mark");

        mark.Currency = new Currency(Platinum: 0, Gold: 600, Silver: 300);

        string text = f.Run("steal coins mark");

        Assert.Contains("Oops.", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Bingo!", text, StringComparison.Ordinal);
        Assert.Equal(600, mark.Currency.Gold);
    }

    [Fact]
    public void Steal_AFailureTellsTheRoomAndTheVictimYells()
    {
        Fixture f = Setup(learned: 0);
        Character mark = f.Mobile("mark");

        mark.Currency = new Currency(Platinum: 0, Gold: 600, Silver: 300);

        string text = f.Run("steal coins mark");

        Assert.Contains("Oops.", text, StringComparison.Ordinal);
        Assert.Contains("is a lousy thief!", text, StringComparison.Ordinal);
        Assert.Contains("tried to steal from", f.Sink.TextFor(f.Bystander), StringComparison.Ordinal);
    }

    [Fact]
    public void Steal_ChargesTheLagEvenWhenItFails()
    {
        Fixture f = Setup(learned: 0);

        f.Mobile("mark");

        f.Run("steal coins mark");

        Assert.True(f.Actor.Wait >= SkillTable.BeatsOf(GsnSteal));
    }

    [Fact]
    public void Steal_FromAFightingMobile_Refuses()
    {
        Fixture f = Setup(learned: 100);
        Character mark = f.Mobile("mark");

        mark.Position = Positions.Fighting;

        string text = f.Run("steal coins mark");

        Assert.Contains("Kill stealing is not permitted.", text, StringComparison.Ordinal);
        Assert.Contains("You'd better not -- you might get hit.", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Steal_InASafeRoom_Refuses()
    {
        Fixture f = Setup(learned: 100);
        Character mark = f.Mobile("mark");

        f.Actor.InRoom!.Flags |= RoomFlags.Safe;

        mark.Currency = new Currency(Platinum: 0, Gold: 600, Silver: 300);

        Assert.Contains("Not in this room.", f.Run("steal coins mark"), StringComparison.Ordinal);
        Assert.Equal(600, mark.Currency.Gold);
    }

    /// <remarks>
    /// The theft is refused before any roll, by the same player-killing check every attack uses.
    /// The purse is untouched because nothing was ever rolled.
    /// </remarks>
    [Fact]
    public void Steal_FromAPlayerFarAboveTheThief_IsRefusedByTheSafeCheck()
    {
        Fixture f = Setup(learned: 100);
        Character rich = CommandFixtures.CreatePlayer(f.World, "Rich", f.Actor.InRoom!, level: 40);

        rich.Clan = 2;
        rich.Currency = new Currency(Platinum: 0, Gold: 600, Silver: 300);

        Assert.Contains("Pick on someone your own size.", f.Run("steal coins rich"), StringComparison.Ordinal);
        Assert.Equal(600, rich.Currency.Gold);
    }

    [Fact]
    public void Steal_FromASleepingMark_IsEasierThanFromAnAwakeOne()
    {
        Fixture f = Setup(learned: 100);
        Character mark = f.Mobile("mark");

        mark.Position = Positions.Sleeping;
        mark.Currency = new Currency(Platinum: 0, Gold: 600, Silver: 300);

        Assert.Contains("Bingo!", f.Run("steal coins mark"), StringComparison.Ordinal);
    }

    private static Fixture Setup(int learned, int clan = 1)
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Room room = world.GetRoom(3001)!;

        Character actor = CommandFixtures.CreatePlayer(world, "Actor", room, level: 20);
        Character bystander = CommandFixtures.CreatePlayer(world, "Bystander", room);

        actor.Class = ThiefClass;
        actor.Clan = clan;
        actor.SetLearned(GsnHide, learned);
        actor.SetLearned(GsnSneak, learned);
        actor.SetLearned(GsnSteal, learned);
        actor.SetLearned(GsnInvis, learned);
        actor.SetLearned(GsnMassInvis, learned);

        return new Fixture(world, actor, bystander);
    }

    private static ObjectData Item(int vnum, string name) =>
        new()
        {
            Vnum = vnum,
            Name = name,
            ShortDescription = $"a {name}",
            Description = "",
            ItemType = ItemTypes.Weapon,
            WearFlags = WearFlags.Take,
            Value = [0, 1, 6, 0, 0],
        };

    private sealed class Fixture(MudWorld world, Character actor, Character bystander)
    {
        public MudWorld World { get; } = world;

        public Character Actor { get; } = actor;

        public Character Bystander { get; } = bystander;

        public RecordingSink Sink { get; } = new();

        /// <summary>Places a mobile in the room, which is a mark for `steal`.</summary>
        /// <param name="name">Keyword list.</param>
        /// <returns>The mobile.</returns>
        public Character Mobile(string name) =>
            CommandFixtures.CreateMobile(World, name, "the " + name, Actor.InRoom!);

        /// <summary>Puts an object in a character's pack.</summary>
        /// <param name="owner">Character to receive it.</param>
        /// <param name="prototype">Object prototype.</param>
        /// <returns>The object.</returns>
        public GameObject Give(Character owner, ObjectData prototype)
        {
            GameObject item = new(prototype);

            World.AddGameObject(item);
            owner.AddCarried(item);

            return item;
        }

        public string Run(string line)
        {
            CommandContext context = new(Actor, World, Sink, new ScriptedRandom(0));
            new Interpreter().Execute(context, line);

            return Sink.TextFor(Actor);
        }
    }
}
