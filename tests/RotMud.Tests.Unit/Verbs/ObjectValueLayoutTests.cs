using RotMud.Commands.Interp;
using RotMud.Commands.Olc;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.TestKit;

namespace RotMud.Tests.Unit.Verbs;

/// <summary>
/// Every item type's value vocabulary, through the editor a builder meets it in.
/// </summary>
/// <remarks>
/// <para>
/// <c>value[]</c> means one thing for a weapon, another for a wand, and nothing at all for a treasure,
/// and the block that says which is what a builder reads before typing a number. It is printed by one
/// switch with sixteen cases and a default that prints nothing, which is exactly the shape where a
/// type loses its block in a refactor and nobody notices: the slot still sets, the dump still looks
/// plausible, and only the person authoring that one item type finds out.
/// </para>
/// <para>
/// The theory enumerates the flag table rather than a list written here, so a type added to the table
/// arrives with a case demanding its vocabulary, and an existing case is a promise about the labels
/// and their order. The types whose default applies are named with the source's reason: they carry no
/// values, so the routine falls through and prints nothing.
/// </para>
/// </remarks>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class ObjectValueLayoutTests
{
    /// <summary>
    /// The labels each type's block carries, in slot order, as the dump prints them; an empty array
    /// means the type has no vocabulary, which is the source's default case.
    /// </summary>
    /// <remarks>
    /// Written out by type rather than by group, because the point of the case is that two types
    /// sharing a block still print their own: a wand and a staff do, and a potion and a pill do, and
    /// merging them back into one entry would hide the day one of them stops.
    /// </remarks>
    private static readonly Dictionary<string, string[]> Labels = new(StringComparer.Ordinal)
    {
        ["light"] = ["[v2] Light:"],
        ["scroll"] = ["[v0] Level:", "[v1] Spell:", "[v2] Spell:", "[v3] Spell:", "[v4] Spell:"],
        ["wand"] = ["[v0] Level:", "[v1] Charges Total:", "[v2] Charges Left:", "[v3] Spell:"],
        ["staff"] = ["[v0] Level:", "[v1] Charges Total:", "[v2] Charges Left:", "[v3] Spell:"],
        ["weapon"] =
        [
            "[v0] Weapon class:",
            "[v1] Number of dice:",
            "[v2] Type of dice:",
            "[v3] Type:",
            "[v4] Special type:",
        ],
        ["treasure"] = [],
        ["armor"] = ["[v0] Ac pierce", "[v1] Ac bash", "[v2] Ac slash", "[v3] Ac exotic"],
        ["potion"] = ["[v0] Level:", "[v1] Spell:", "[v2] Spell:", "[v3] Spell:", "[v4] Spell:"],
        ["furniture"] =
        [
            "[v0] Max people:",
            "[v1] Max weight:",
            "[v2] Furniture Flags:",
            "[v3] Heal bonus:",
            "[v4] Mana bonus:",
        ],
        ["trash"] = [],
        ["container"] = ["[v0] Weight:", "[v1] Flags:", "[v2] Key:", "[v3] Capacity", "[v4] Weight Mult"],
        ["drinkcontainer"] = ["[v0] Liquid Total:", "[v1] Liquid Left:", "[v2] Liquid:", "[v3] Poisoned:"],
        ["key"] = [],
        ["food"] = ["[v0] Food hours:", "[v1] Full hours:", "[v3] Poisoned:"],
        ["money"] = ["[v0] Gold:"],
        ["boat"] = [],
        ["npccorpse"] = [],
        ["fountain"] = ["[v0] Liquid Total:", "[v1] Liquid Left:", "[v2] Liquid:"],
        ["pill"] = ["[v0] Level:", "[v1] Spell:", "[v2] Spell:", "[v3] Spell:", "[v4] Spell:"],
        ["protect"] = [],
        ["map"] = [],
        ["portal"] = ["[v0] Charges:", "[v1] Exit Flags:", "[v2] Portal Flags:", "[v3] Goes to (vnum):"],
        ["warpstone"] = [],
        ["roomkey"] = [],
        ["gem"] = [],
        ["jewelry"] = [],
        ["jukebox"] = [],
    };

    private const int Vnum = 3004;

    /// <summary>Every item type the editor can set, named as a builder types it.</summary>
    public static TheoryData<string> Types
    {
        get
        {
            TheoryData<string> types = [];

            foreach (FlagEntry entry in FlagTables.EntriesOf(FlagTable.ItemType))
            {
                if (entry.Settable)
                {
                    types.Add(entry.Name);
                }
            }

            return types;
        }
    }

    /// <summary>
    /// The dump of a type prints that type's own labels and nothing for a type with no vocabulary.
    /// </summary>
    /// <param name="name">Item type as a builder types it.</param>
    [Theory]
    [MemberData(nameof(Types))]
    public void EveryItemTypePrintsItsOwnValueBlock(string name)
    {
        Fixture fixture = new();

        fixture.Run("type " + name);

        Assert.True(Labels.ContainsKey(name), $"The flag table names an item type no case covers: '{name}'.");

        string dump = ColourText.Plain(fixture.RunAndRead("show"));
        string[] expected = Labels[name];

        if (expected.Length == 0)
        {
            Assert.DoesNotContain("[v0]", dump, StringComparison.Ordinal);
            return;
        }

        int previous = -1;

        foreach (string label in expected)
        {
            int at = dump.IndexOf(label, StringComparison.Ordinal);

            Assert.True(at >= 0, $"'{name}' does not print '{label}'. It printed: {dump}");
            Assert.True(at > previous, $"'{name}' printed '{label}' out of slot order.");
            previous = at;
        }
    }

    /// <summary>
    /// The liquid block names the liquid by name rather than by number, and a fountain has no poison
    /// slot because a fountain is never carried.
    /// </summary>
    [Fact]
    public void ADrinkContainerNamesItsLiquidAndAFountainHasNoPoisonSlot()
    {
        Fixture fixture = new();

        fixture.Run("type drinkcontainer");
        fixture.Run("v2 beer");

        string drink = ColourText.Plain(fixture.RunAndRead("show"));

        Assert.Contains("Liquid:       beer", drink, StringComparison.Ordinal);

        fixture.Run("type fountain");

        string fountain = ColourText.Plain(fixture.RunAndRead("show"));

        Assert.Contains("Liquid Total:", fountain, StringComparison.Ordinal);
        Assert.DoesNotContain("Poisoned:", fountain, StringComparison.Ordinal);
    }

    /// <summary>
    /// A container's key slot names the piece the vnum points at, which is the one slot whose block
    /// reads the world rather than the object.
    /// </summary>
    [Fact]
    public void AContainerNamesItsKeyFromTheWorld()
    {
        Fixture fixture = new();

        fixture.Run("type container");
        fixture.Run("v2 3005");

        string dump = ColourText.Plain(fixture.RunAndRead("show"));

        Assert.Contains("Key:     a brass key [3005]", dump, StringComparison.Ordinal);
    }

    /// <summary>An editor session over the fixture's one object.</summary>
    private sealed class Fixture
    {
        public Fixture()
        {
            Area = new Area(new AreaHeader
            {
                FileName = "test.are",
                Name = "Test",
                MinVnum = 3000,
                MaxVnum = 3999,
                Builders = "All",
            })
            {
                Rooms = [CommandFixtures.CreateRoomData(3001, "The Test Room")],
                Objects = [Thing(), Key()],
            };

            World = new MudWorld();
            World.AddArea(Area);

            Character = CommandFixtures.CreatePlayer(World, "Tester", World.GetRoom(3001)!, Levels.Immortal);
            Session.Open(OlcState.Object, Vnum);
        }

        public Area Area { get; }

        public MudWorld World { get; }

        public Character Character { get; }

        public RecordingSink Sink { get; } = new();

        public OlcSession Session { get; } = new();

        public ObjectData Item => Area.Objects[0];

        public void Run(string line)
        {
            Sink.Reset();
            ModalInterpreters.Run(Session, new CommandContext(Character, World, Sink, editor: Session), line);
        }

        public string RunAndRead(string line)
        {
            Run(line);

            return Sink.TextFor(Character);
        }

        private static ObjectData Thing() => new()
        {
            Vnum = Vnum,
            Name = "thing",
            ShortDescription = "a thing",
            Description = "An ordinary thing.",
        };

        private static ObjectData Key() => new()
        {
            Vnum = 3005,
            Name = "key brass",
            ShortDescription = "a brass key",
            Description = "A small brass key.",
            ItemType = ItemTypes.Key,
        };
    }
}
