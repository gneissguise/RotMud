// Ported from RoT 1.4 (ROT1_4Src/src/olc_act.c and olc_save.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Interp;
using RotMud.Commands.Olc;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.IO.Area;

namespace RotMud.Tests.Integration;

/// <summary>
/// A builder's edit survives the whole way round: the editor changes a live prototype, the writer
/// turns that prototype into area text, the loader reads the text back, and the editor shows the
/// change.
/// </summary>
/// <remarks>
/// <para>
/// Each half of this already had a test and neither could see the join. `RoomEditorTests` and
/// `ObjectEditorTests` stop at the prototype, and `AreaSaveTests` starts from a prototype it built
/// itself. A field the editor writes but the writer drops, or one the writer spells in a way the
/// loader reads differently, is invisible to both and obvious here.
/// </para>
/// <para>
/// The writer is called directly rather than through <c>asave</c>, because what is under test is the
/// file format rather than the command that queues it; <c>asave</c> has its own cases.
/// </para>
/// </remarks>
[Trait("Suite", "Integration")]
[Trait("Speed", "Fast")]
public class RoundTripTests
{
    [Fact]
    public void ARoomEditSurvivesTheWriterAndTheLoader()
    {
        Fixture f = new();

        f.Redit("name The Long Hall");
        f.Redit("heal 150");
        f.Redit("mana 175");

        Area reloaded = f.SaveAndReload();
        RoomData room = Assert.Single(reloaded.Rooms, candidate => candidate.Vnum == 3001);

        Assert.Equal("The Long Hall", room.Name);
        Assert.Equal(150, room.HealRate);
        Assert.Equal(175, room.ManaRate);
    }

    [Fact]
    public void ARoomDescriptionAndExtraDescriptionSurvive()
    {
        Fixture f = new();

        f.Redit("ed add mural");
        f.Type("A faded mural covers the wall.");
        f.Type(string.Empty);
        f.Redit("desc");
        f.Type("The hall runs east to west.");
        f.Type(string.Empty);

        Area reloaded = f.SaveAndReload();
        RoomData room = Assert.Single(reloaded.Rooms, candidate => candidate.Vnum == 3001);

        Assert.Contains("The hall runs east to west.", room.Description, StringComparison.Ordinal);
        ExtraDescription mural = Assert.Single(room.ExtraDescriptions);
        Assert.Equal("mural", mural.Keywords);
        Assert.Contains("faded mural", mural.Description, StringComparison.Ordinal);
    }

    [Fact]
    public void ARoomFlagSurvivesAndReadsBackAsTheSameWord()
    {
        Fixture f = new();

        f.Redit("dark");

        Area reloaded = f.SaveAndReload();
        RoomData room = Assert.Single(reloaded.Rooms, candidate => candidate.Vnum == 3001);

        Assert.True(room.Flags.HasFlag(RoomFlags.Dark));
    }

    [Fact]
    public void AnObjectEditSurvivesTheWriterAndTheLoader()
    {
        Fixture f = new();

        f.Oedit("short a notched sword");
        f.Oedit("v1 4");

        Area reloaded = f.SaveAndReload();
        ObjectData sword = Assert.Single(reloaded.Objects, candidate => candidate.Vnum == 3004);

        Assert.Equal("a notched sword", sword.ShortDescription);
        Assert.Equal(4, sword.Value[1]);
    }

    [Fact]
    public void TheReloadedAreaOpensInTheEditorWithTheEditsInIt()
    {
        Fixture f = new();

        f.Redit("name The Long Hall");

        // A second world, built from the text the writer produced, with a fresh editor: the case is
        // that what a builder sees after a reboot is what they typed before it.
        Fixture reloaded = Fixture.From(f.SaveText());

        reloaded.Redit("show");

        Assert.Contains("[The Long Hall]", reloaded.Output, StringComparison.Ordinal);
    }

    [Fact]
    public void AnEditMarksTheAreaChangedSoAsaveWouldWriteIt()
    {
        Fixture f = new();

        Assert.False(f.Area.Changed);

        f.Redit("name The Long Hall");

        Assert.True(f.Area.Changed);
    }

    private sealed class Fixture
    {
        private Fixture(Area area)
        {
            Area = area;
            World = new MudWorld();
            World.AddArea(area);

            Character = CommandFixtures.CreatePlayer(
                World, "Tester", World.GetRoom(3001)!, Levels.Immortal);
            Character.Security = 9;
            Character.Act = (ActFlags)(ulong)PlayerFlags.Colour;

            Context = new CommandContext(Character, World, Sink, editor: Session);
        }

        public Fixture()
            : this(new Area(new AreaHeader
            {
                FileName = "test.are",
                Name = "Test",
                MinVnum = 3000,
                MaxVnum = 3999,
                Builders = "All",
                Credits = "Nobody",
                Security = 9,
            })
            {
                Rooms =
                [
                    CommandFixtures.CreateRoomData(3001, "The Test Room"),
                    CommandFixtures.CreateRoomData(3002, "The Other Room"),
                ],
                Objects = [Sword()],
            })
        {
        }

        public Area Area { get; }

        public MudWorld World { get; }

        public Character Character { get; }

        public RecordingSink Sink { get; } = new();

        public OlcSession Session { get; } = new();

        public CommandContext Context { get; }

        public string Output => string.Concat(Sink.Writes
            .Where(write => ReferenceEquals(write.Target, Character))
            .Select(write => write.Line ? write.Text + "\n\r" : write.Text));

        /// <summary>Builds a fixture over the text the writer produced.</summary>
        /// <param name="text">Area file text.</param>
        /// <returns>A fixture whose live area is the reloaded one.</returns>
        public static Fixture From(string text) =>
            new(WorldAssembler.Assemble([AreaLoader.Load(text, "test.are")]).Areas[0]);

        /// <summary>Turns the live area into text the loader can read.</summary>
        /// <returns>The area file text.</returns>
        public string SaveText() => AreaWriter.Write(Area);

        /// <summary>Writes the live area and builds a world from what the writer produced.</summary>
        /// <returns>The reloaded area.</returns>
        public Area SaveAndReload() => From(SaveText()).Area;

        /// <summary>Runs one line in the room editor, opening it first.</summary>
        /// <param name="line">Line as typed.</param>
        /// <returns>The editor's answer.</returns>
        public OlcOutcome Redit(string line)
        {
            Session.Open(OlcState.Room, 3001);
            return ModalInterpreters.Run(Session, Context, line);
        }

        /// <summary>Runs one line in the object editor, opening it first.</summary>
        /// <param name="line">Line as typed.</param>
        /// <returns>The editor's answer.</returns>
        public OlcOutcome Oedit(string line)
        {
            Session.Open(OlcState.Object, 3004);
            return ModalInterpreters.Run(Session, Context, line);
        }

        /// <summary>Feeds a line to the open string capture.</summary>
        /// <param name="line">Line as typed.</param>
        public void Type(string line) => StringEditorCommands.Add(Session, Context, line);

        private static ObjectData Sword() => new()
        {
            Vnum = 3004,
            Name = "sword long",
            ShortDescription = "a long sword",
            Description = "A long sword lies here.\n\r",
            Material = "steel",
            ItemType = ItemTypes.Weapon,
            WearFlags = WearFlags.Wield,
            Level = 10,
            Weight = 50,
            Cost = 500,
            Value = [0, 2, 6, 3, 0],
        };
    }
}
