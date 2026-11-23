// Ported from RoT 1.4 (ROT1_4Src/src/act_info.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Interp;
using RotMud.Commands.Verbs;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Tests.Unit;

/// <summary>
/// The status affixes, title, furniture clause, shield lines, worn sheet, and automatic peek
/// that <c>look</c> puts around a character (<c>act_info.c:293</c> and
/// <c>act_info.c:487</c>).
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class LookAffixTests
{
    /// <summary>The compact bracket with every slot still on its dot.</summary>
    private static readonly string EmptyBracket = "{x[{y.{D.{c.{b.{w.{C.{r.{B.{R.{Y.{W.{G.{x]";

    [Fact]
    public void Look_AtAPlayerWithNoMarkers_ShowsNoBracket()
    {
        Fixture f = Setup();

        string text = f.RunRoom();

        Assert.Contains("Bob is here.", text, StringComparison.Ordinal);
        Assert.DoesNotContain("{x[{y.", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Look_WithSanctuary_FillsTheSanctuarySlot()
    {
        Fixture f = Setup();
        f.Victim.ShieldedBy |= ShieldFlags.Sanctuary;

        string text = f.RunRoom();

        Assert.Contains(Bracket(35, 'S') + " Bob is here.", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Look_WithTwoMarkers_FillsBothSlots()
    {
        Fixture f = Setup();
        f.Victim.AffectedBy |= AffectedBy.Charm;
        f.Victim.AffectedBy |= AffectedBy.PassDoor;

        string text = f.RunRoom();

        char[] expected = EmptyBracket.ToCharArray();
        expected[11] = 'C';
        expected[14] = 'T';

        Assert.Contains(new string(expected) + " Bob is here.", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Look_WithTheLongComm_SpellsTheMarkersOut()
    {
        Fixture f = Setup();
        f.Viewer.Comm |= CommFlags.Long;
        f.Victim.ShieldedBy |= ShieldFlags.Ice;

        string text = f.RunRoom();

        Assert.Contains("({DGrey Aura{x) Bob is here.", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Look_AtAnEvilVictim_ShowsTheAuraOnlyToADetectingViewer()
    {
        Fixture f = Setup();
        f.Viewer.Comm |= CommFlags.Long;
        f.Victim.Alignment = -500;

        string without = f.RunRoom();

        f.Viewer.AffectedBy |= AffectedBy.DetectEvil;
        string with = f.RunRoom();

        Assert.DoesNotContain("Red Aura", without, StringComparison.Ordinal);
        Assert.Contains("({RRed Aura{x)", with, StringComparison.Ordinal);
    }

    [Fact]
    public void Look_AtAnAfkVictim_ShowsTheAfkTagInBothForms()
    {
        Fixture f = Setup();
        f.Victim.Comm |= CommFlags.Afk;

        string compact = f.RunRoom();

        f.Viewer.Comm |= CommFlags.Long;
        string longForm = f.RunRoom();

        Assert.Contains("[{yAFK{x]", compact, StringComparison.Ordinal);
        Assert.Contains("[{yAFK{x]", longForm, StringComparison.Ordinal);
    }

    [Fact]
    public void Look_AtATwit_ShowsTheTwitTag()
    {
        Fixture f = Setup();
        f.Victim.Act = (ActFlags)((ulong)f.Victim.Act | (ulong)PlayerFlags.Twit);

        string text = f.RunRoom();

        Assert.Contains("({rTWIT{x)", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Look_ShowsTheTitleOfAStandingPlayer()
    {
        Fixture f = Setup();
        f.Victim.Title = " the Bold";

        string text = f.RunRoom();

        Assert.Contains("Bob the Bold is here.", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Look_OmitsTheTitleWhenTheViewerIsBrief()
    {
        Fixture f = Setup();
        f.Victim.Title = " the Bold";
        f.Viewer.Comm |= CommFlags.Brief;

        string text = f.RunRoom();

        Assert.Contains("Bob is here.", text, StringComparison.Ordinal);
        Assert.DoesNotContain("the Bold", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Look_OnFurniture_NamesThePieceAndItsPreposition()
    {
        Fixture f = Setup();
        GameObject bench = f.Furniture(FurnitureFlags.RestOn);
        f.Victim.Position = Positions.Resting;
        f.Victim.On = bench;

        string text = f.RunRoom();

        Assert.Contains("Bob is resting on a wooden bench.", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Look_AtABed_DefaultsToIn()
    {
        Fixture f = Setup();
        GameObject bench = f.Furniture(0);
        f.Victim.Position = Positions.Resting;
        f.Victim.On = bench;

        string text = f.RunRoom();

        Assert.Contains("Bob is resting in a wooden bench.", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Look_AtSomebodySleepingAtAPiece_UsesAt()
    {
        Fixture f = Setup();
        GameObject bench = f.Furniture(FurnitureFlags.SleepAt);
        f.Victim.Position = Positions.Sleeping;
        f.Victim.On = bench;

        string text = f.RunRoom();

        Assert.Contains("Bob is sleeping at a wooden bench.", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Look_ShowsEachElementalShield()
    {
        Fixture f = Setup();
        f.Victim.ShieldedBy |= ShieldFlags.Ice | ShieldFlags.Fire | ShieldFlags.Shock;

        string text = f.Run("look bob");

        Assert.Contains("Bob is surrounded by an {Cicy{x shield.", text, StringComparison.Ordinal);
        Assert.Contains("Bob is surrounded by a {Rfiery{x shield.", text, StringComparison.Ordinal);
        Assert.Contains("Bob is surrounded by a {Bcrackling{x shield.", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Look_ListsWhatTheVictimIsWearing()
    {
        Fixture f = Setup();
        GameObject vest = f.Wearable();

        f.Victim.AddCarried(vest);
        Assert.True(f.Victim.Wear(vest, WearSlots.Body));

        string text = f.Run("look bob");

        Assert.Contains("Bob is using:{x", text, StringComparison.Ordinal);
        Assert.Contains("a leather vest", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Look_PeeksAtTheInventoryForAnObserverWithTheSkill()
    {
        Fixture f = Setup();
        f.Victim.AddCarried(f.Wearable());
        f.Viewer.Act = (ActFlags)((ulong)f.Viewer.Act | (ulong)PlayerFlags.AutoPeek);
        f.LearnPeek();

        string text = f.Run("look bob");

        Assert.Contains("{GYou peek at the inventory:{x", text, StringComparison.Ordinal);
        Assert.Contains("a leather vest", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Look_WithoutTheAutoPeekFlag_KeepsTheInventoryPrivate()
    {
        Fixture f = Setup();
        f.Victim.AddCarried(f.Wearable());
        f.LearnPeek();

        string text = f.Run("look bob");

        Assert.DoesNotContain("You peek at the inventory:", text, StringComparison.Ordinal);
    }

    private static Fixture Setup()
    {
        MudWorld world = CommandFixtures.CreateWorld(
            CommandFixtures.CreateRoomData(3001, "The Square", "A wide square.\n\r"));

        Room room = world.GetRoom(3001)!;
        Character viewer = CommandFixtures.CreatePlayer(world, "Tester", room);
        Character victim = CommandFixtures.CreatePlayer(world, "Bob", room);

        return new Fixture(world, room, viewer, victim);
    }

    private static string Bracket(int index, char letter)
    {
        char[] bracket = EmptyBracket.ToCharArray();
        bracket[index] = letter;
        return new string(bracket);
    }

    private sealed class Fixture(MudWorld world, Room room, Character viewer, Character victim)
    {
        public MudWorld World { get; } = world;

        public Room Room { get; } = room;

        public Character Viewer { get; } = viewer;

        public Character Victim { get; } = victim;

        public RecordingSink Sink { get; } = new();

        /// <summary>
        /// Runs one line for the viewer against a generator whose every roll is the lowest
        /// possible one, so the automatic peek always makes its skill check.
        /// </summary>
        public string Run(string line)
        {
            CommandContext context = new(Viewer, World, Sink, new LowRoll());

            new Interpreter().Execute(context, line);
            return Sink.Text;
        }

        /// <summary>Runs the bare look, which is the room listing that carries the affixes.</summary>
        public string RunRoom() => Run("look");

        /// <summary>Teaches the viewer peek at the lowest class that can learn it in time.</summary>
        public void LearnPeek()
        {
            int peek = SkillTable.Lookup("peek");

            Viewer.Level = 20;

            for (int cls = 0; cls < SkillTable.ClassCount; cls++)
            {
                if (SkillTable.LevelOf(peek, cls) <= Viewer.Level)
                {
                    Viewer.Class = cls;
                    break;
                }
            }

            Viewer.SetLearned(peek, 100);
        }

        /// <summary>Registers and spawns a piece of furniture carrying the given flags.</summary>
        public GameObject Furniture(int flags)
        {
            ObjectData prototype = new()
            {
                Vnum = 5800,
                Name = "bench",
                ShortDescription = "a wooden bench",
                Description = "A wooden bench is here.",
                ItemType = ItemTypes.Furniture,
                Value = new int[ObjectData.ValueCount],
            };

            prototype.Value[2] = flags;

            World.AddObjectPrototype(prototype);

            GameObject bench = GameObject.FromPrototype(prototype);

            World.AddGameObject(bench);
            Room.AddObject(bench);

            return bench;
        }

        /// <summary>Spawns a body slot garment the victim can wear.</summary>
        public GameObject Wearable()
        {
            ObjectData prototype = new()
            {
                Vnum = 5801,
                Name = "vest leather",
                ShortDescription = "a leather vest",
                Description = "A leather vest lies here.",
                ItemType = ItemTypes.Clothing,
                WearFlags = WearFlags.Take | WearFlags.WearBody,
                Value = new int[ObjectData.ValueCount],
            };

            World.AddObjectPrototype(prototype);

            GameObject vest = GameObject.FromPrototype(prototype);

            World.AddGameObject(vest);
            return vest;
        }
    }

    /// <summary>A generator that always returns the bottom of the range.</summary>
    private sealed class LowRoll : Random
    {
        public override int Next(int maxValue) => 0;

        public override int Next(int minValue, int maxValue) => minValue;
    }
}
