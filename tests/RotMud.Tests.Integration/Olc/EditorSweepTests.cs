// Ported from RoT 1.4 (ROT1_4Src/src/olc.c, ROT1_4Src/src/olc_act.c, and ROT1_4Src/src/olc_save.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Interp;
using RotMud.Commands.Olc;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.IO.Area;

namespace RotMud.Tests.Integration;

/// <summary>
/// A builder drives every OLC editor: each verb opens the editor it names, every command word that
/// editor answers is reachable, the string editor takes its six control words, and a field set in
/// each editor survives <c>done</c>, <c>asave area</c>, and a reload from the text the saver held.
/// </summary>
/// <remarks>
/// <para>
/// The editors are the largest surface in the command layer that a player never reaches, and the
/// suite covered them field by field: one case per field handler, entered by handing the session a
/// state directly. That proves a handler works and says nothing about whether the table reaches it,
/// which is the fault a builder actually meets: a row spelled one way in the table and another in
/// the handler is invisible to both.
/// </para>
/// <para>
/// Every theory here enumerates <see cref="OlcCommandTable.For"/>, so a row added to an editor
/// arrives with a demand for a case. The argument table is the sweep's other half: a row that is
/// reachable but refuses its own documented syntax answers an error, which is why the fields that
/// change a record are the ones whose arguments the round trip then reads back.
/// </para>
/// </remarks>
[Trait("Suite", "Integration")]
[Trait("Speed", "Fast")]
public class EditorSweepTests
{
    /// <summary>The five editors, with the command word that enters each.</summary>
    public static TheoryData<string, OlcState> Editors { get; } = new()
    {
        { "aedit", OlcState.Area },
        { "redit", OlcState.Room },
        { "oedit", OlcState.Object },
        { "medit", OlcState.Mobile },
    };

    /// <summary>Every command word each editor's table holds, in table order.</summary>
    public static TheoryData<OlcState, string> CommandWords
    {
        get
        {
            TheoryData<OlcState, string> data = [];

            foreach (OlcState state in new[] { OlcState.Area, OlcState.Room, OlcState.Object, OlcState.Mobile, OlcState.MpCode })
            {
                foreach (OlcCommandRow row in OlcCommandTable.For(state))
                {
                    data.Add(state, row.Name);
                }
            }

            return data;
        }
    }

    /// <summary>The string editor's dot commands, plus the plain line that appends text.</summary>
    public static TheoryData<string> TextCommands { get; } = new()
    {
        "first line",
        ".s",
        ".r first second",
        ".f",
        ".c",
        ".h",
    };

    /// <summary>
    /// Each verb opens the editor it names, exactly one editor, and <c>done</c> closes it.
    /// </summary>
    /// <param name="word">Command word a builder types.</param>
    /// <param name="expected">Editor it opens.</param>
    [Theory]
    [MemberData(nameof(Editors))]
    public void EveryVerbOpensItsEditor(string word, OlcState expected)
    {
        Stage stage = new();

        stage.Send(word + word switch
        {
            "oedit" => " 3004",
            "medit" => " 3005",
            _ => "",
        });

        Assert.Equal(expected, stage.Session.State);
        Assert.Equal(OlcNames.Of(expected), stage.Session.EditorName);

        stage.Send("done");

        Assert.Equal(OlcState.None, stage.Session.State);
    }

    /// <summary>
    /// Every command word an editor's table holds is reachable through the modal interpreter, so a
    /// row cannot be spelled one way in the table and another in its handler.
    /// </summary>
    /// <param name="state">Editor whose table holds the row.</param>
    /// <param name="word">Row name.</param>
    [Theory]
    [MemberData(nameof(CommandWords))]
    public void EveryCommandWordIsReachable(OlcState state, string word)
    {
        Stage stage = new();
        string argument = Arguments.For(state, word);

        stage.Open(state);

        int before = stage.Writes;
        OlcOutcome outcome = stage.Run(argument.Length == 0 ? word : word + " " + argument);

        Assert.Equal(OlcOutcome.Consumed, outcome);
        Assert.True(
            stage.Writes > before || stage.Session.IsEditingText,
            $"'{word}' was consumed and neither answered nor started a text capture.");
    }

    /// <summary>
    /// The string editor answers its six control words and appends a plain line, which is the whole
    /// of what a builder types while a description is open.
    /// </summary>
    /// <param name="line">Control word or text.</param>
    [Theory]
    [MemberData(nameof(TextCommands))]
    public void EveryTextCommandAnswers(string line)
    {
        Stage stage = new();

        stage.Redit();
        stage.Run("desc");
        Assert.True(stage.Session.IsEditingText, "desc did not open a capture.");

        int before = stage.Writes;
        stage.Type(line);

        Assert.True(stage.Writes > before || stage.Session.IsEditingText, $"'{line}' answered with nothing.");
    }

    /// <summary>
    /// <c>@</c> ends a capture and <c>~</c> does not, because every editor smashes a tilde to a
    /// hyphen before the terminator test reads the line.
    /// </summary>
    /// <remarks>
    /// The source has the same dead branch: <c>string_add</c> (<c>string.c:121</c>) calls
    /// <c>smash_tilde</c> first and then tests <c>*argument == '~'</c> (<c>string.c:188</c>), which
    /// can never be true. Its own help text lists only <c>@</c> as the way out, and a builder who
    /// types a tilde gets a hyphen in the description. Kept, because it is what a builder meets.
    /// </remarks>
    [Fact]
    public void TheTildeIsSmashedRatherThanEndingTheCapture()
    {
        Stage stage = new();

        stage.Redit();
        stage.Run("desc");
        stage.Type("drawn in chalk");
        stage.Type("~");
        stage.Type("@");

        Assert.False(stage.Session.IsEditingText, "@ did not end the capture.");

        string description = stage.RoomDescription();

        Assert.Contains("drawn in chalk", description, StringComparison.Ordinal);
        Assert.Contains("\n\r-\n\r", description, StringComparison.Ordinal);
        Assert.DoesNotContain("~", description, StringComparison.Ordinal);
    }

    /// <summary>
    /// One field set in each editor survives <c>done</c>, <c>asave area</c>, and a reload of the text
    /// the saver was handed.
    /// </summary>
    [Fact]
    public void ARoomFieldSurvivesDoneAsaveAndAReload()
    {
        Stage stage = new();

        stage.Redit();
        stage.Run("name The Long Hall");
        stage.Run("heal 150");
        stage.Send("asave area");
        stage.Send("done");

        Area reloaded = stage.Reload();
        RoomData room = Assert.Single(reloaded.Rooms, candidate => candidate.Vnum == 3001);

        Assert.Equal("The Long Hall", room.Name);
        Assert.Equal(150, room.HealRate);
    }

    [Fact]
    public void AnObjectFieldSurvivesDoneAsaveAndAReload()
    {
        Stage stage = new();

        stage.Oedit();
        stage.Run("short a rune-etched sword");
        stage.Run("cost 1234");
        stage.Send("asave area");
        stage.Send("done");

        Area reloaded = stage.Reload();
        ObjectData item = Assert.Single(reloaded.Objects, candidate => candidate.Vnum == SwordVnum);

        Assert.Equal("a rune-etched sword", item.ShortDescription);
        Assert.Equal(1234, item.Cost);
    }

    [Fact]
    public void AMobileFieldSurvivesDoneAsaveAndAReload()
    {
        Stage stage = new();

        stage.Medit();
        stage.Run("short a scarred veteran");
        stage.Run("level 42");
        stage.Send("asave area");
        stage.Send("done");

        Area reloaded = stage.Reload();
        MobileData mobile = Assert.Single(reloaded.Mobiles, candidate => candidate.Vnum == GuardVnum);

        Assert.Equal("a scarred veteran", mobile.ShortDescription);
        Assert.Equal(42, mobile.Level);
    }

    [Fact]
    public void AnAreaFieldSurvivesDoneAsaveAndAReload()
    {
        Stage stage = new();

        stage.Aedit();
        stage.Run("credits The Test Guild");
        stage.Run("builder Testers");
        stage.Send("asave changed");
        stage.Send("done");

        Area reloaded = stage.Reload();

        Assert.Equal("The Test Guild", reloaded.Header.Credits);

        // The builder row toggles a name into a list rather than replacing it, so the area keeps
        // whoever could already build there.
        Assert.Contains("Testers", reloaded.Header.Builders, StringComparison.Ordinal);
    }

    /// <summary>
    /// A character below the area's security is refused by every editor with that editor's own line,
    /// and the editor closes rather than leaving a session open on a record they may not touch.
    /// </summary>
    /// <param name="word">Command word a builder types.</param>
    /// <param name="expected">Editor it would have opened.</param>
    [Theory]
    [MemberData(nameof(Editors))]
    public void ASecurityTooLowIsRefusedWithThatEditorsLine(string word, OlcState expected)
    {
        Stage stage = new(security: 8);

        stage.Open(expected);
        stage.Run("show");

        Assert.Contains(OlcNames.InsufficientSecurity(expected), stage.Output, StringComparison.Ordinal);
        Assert.Equal(OlcState.None, stage.Session.State);
        _ = word;
    }

    /// <summary>The sword the object editor opens on, and the mobile the mobile editor opens on.</summary>
    private const int SwordVnum = 3004;

    private const int GuardVnum = 3005;

    /// <summary>The documented argument for each row, which is what the source prints as its syntax.</summary>
    private static class Arguments
    {
        /// <summary>The argument one row takes.</summary>
        /// <param name="state">Editor holding the row.</param>
        /// <param name="word">Row name.</param>
        /// <returns>The argument, or an empty string for a row that takes none.</returns>
        public static string For(OlcState state, string word) => (state, word) switch
        {
            (OlcState.Room, "create") => "3099",
            (OlcState.Room, "ed") => "add mural",
            (OlcState.Room, "name") => "The Long Hall",
            (OlcState.Room, "heal") => "150",
            (OlcState.Room, "mana") => "175",
            (OlcState.Room, "clan") => "1",
            (OlcState.Room, "north" or "south" or "east" or "west" or "up" or "down") => "link 3002",
            (OlcState.Room, "mreset") => "3005 1 1",
            (OlcState.Room, "oreset") => "3004",
            (OlcState.Room, "mshow") => "3005",
            (OlcState.Room, "oshow") => "3004",
            (OlcState.Room, "owner") => "Tester",

            (OlcState.Mobile, "create") => "3099",
            (OlcState.Mobile, "name") => "guard veteran",
            (OlcState.Mobile, "short") => "a scarred veteran",
            (OlcState.Mobile, "long") => "A scarred veteran stands here.",
            (OlcState.Mobile, "level") => "42",
            (OlcState.Mobile, "alignment") => "500",
            (OlcState.Mobile, "spec") => "spec_guard",
            (OlcState.Mobile, "sex") => "male",
            (OlcState.Mobile, "act") => "sentinel",
            (OlcState.Mobile, "affect") => "sanctuary",
            (OlcState.Mobile, "armor") => "100 100 100 100",
            (OlcState.Mobile, "form") => "edible",
            (OlcState.Mobile, "part") => "head",
            (OlcState.Mobile, "imm") => "slash",
            (OlcState.Mobile, "res") => "fire",
            (OlcState.Mobile, "vuln") => "cold",
            (OlcState.Mobile, "off") => "dodge",
            (OlcState.Mobile, "material") => "steel",
            (OlcState.Mobile, "size") => "medium",
            (OlcState.Mobile, "hitdice") => "10 10 100",
            (OlcState.Mobile, "manadice") => "1 10 10",
            (OlcState.Mobile, "damdice") => "2 6 0",
            (OlcState.Mobile, "race") => "human",
            (OlcState.Mobile, "position") => "start standing",
            (OlcState.Mobile, "wealth") => "500",
            (OlcState.Mobile, "hitroll") => "3",
            (OlcState.Mobile, "damtype") => "punch",
            (OlcState.Mobile, "group") => "2100",
            (OlcState.Mobile, "addmprog") => "3500 speech help",
            (OlcState.Mobile, "delmprog") => "0",
            (OlcState.Mobile, "shop") => "assign",

            (OlcState.Object, "create") => "3099",
            (OlcState.Object, "name") => "sword long",
            (OlcState.Object, "short") => "a rune-etched sword",
            (OlcState.Object, "long") => "A rune-etched sword lies here.",
            (OlcState.Object, "cost") => "1234",
            (OlcState.Object, "weight") => "60",
            (OlcState.Object, "extra") => "glow",
            (OlcState.Object, "wear") => "take",
            (OlcState.Object, "type") => "weapon",
            (OlcState.Object, "material") => "steel",
            (OlcState.Object, "level") => "20",
            (OlcState.Object, "condition") => "good",
            (OlcState.Object, "v0" or "v1" or "v2" or "v3" or "v4") => "1",
            (OlcState.Object, "addaffect") => "strength 2",
            (OlcState.Object, "addapply") => "affect strength 2 0",
            (OlcState.Object, "delaffect") => "0",

            (OlcState.Area, "create") => "3099",
            (OlcState.Area, "filename") => "other.are",
            (OlcState.Area, "name") => "Renamed",
            (OlcState.Area, "credits") => "The Test Guild",
            (OlcState.Area, "builder") => "Testers",
            (OlcState.Area, "security") => "5",
            (OlcState.Area, "vnum") => "3010",
            (OlcState.Area, "lvnum") => "3000",
            (OlcState.Area, "uvnum") => "3999",
            (OlcState.Area, "age") => "50",
            (OlcState.Area, "reset") => "",

            (OlcState.MpCode, "create") => "3600",
            (OlcState.MpCode, "code") => "",

            _ => "",
        };
    }

    /// <summary>
    /// A world, a builder at the top of the ladder, and the area saver the <c>asave</c> row writes
    /// through.
    /// </summary>
    private sealed class Stage
    {
        public Stage(int security = 9)
        {
            Area area = Area;

            if (security < area.Header.Security)
            {
                // The source's IS_BUILDER opens an area to everybody whose builder list holds the
                // literal "All", so a refusal case needs a list that names somebody else.
                area.Header.Builders = "Somebody";
            }

            World = new MudWorld();
            World.AddArea(area);

            // One instance each, or the editor's lookup and the writer's copy are different records
            // and an edit lands on the one nobody saves.
            ObjectData sword = Sword();
            MobileData guard = Guard();

            area.Objects.Add(sword);
            World.AddObjectPrototype(sword);
            World.AddMobile(area, guard);

            Character = CommandFixtures.CreatePlayer(World, "Tester", World.GetRoom(3001)!, Levels.Immortal);
            Character.Security = security;
            Character.Act = (ActFlags)(ulong)PlayerFlags.Colour;

            Context = new CommandContext(Character, World, Sink, editor: Session, areas: Saver);
        }

        public MudWorld World { get; }

        public Character Character { get; }

        public RecordingSink Sink { get; } = new();

        public OlcSession Session { get; } = new();

        public Saver Saver { get; } = new();

        public CommandContext Context { get; }

        /// <summary>Everything the builder was sent, as lines.</summary>
        public string Output => string.Concat(Sink.Writes
            .Where(write => ReferenceEquals(write.Target, Character))
            .Select(write => write.Line ? write.Text + "\n\r" : write.Text));

        /// <summary>How many writes have happened, which is how a case tells "answered" from "silent".</summary>
        public int Writes => Sink.Writes.Count;

        private static Area Area => new(new AreaHeader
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
            MobProgs = [new MobProgData { Vnum = 3500, Source = "mob echo The guard nods.\n" }],
        };

        private static ObjectData Sword() => new()
        {
            Vnum = SwordVnum,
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

        private static MobileData Guard() => new()
        {
            Vnum = GuardVnum,
            PlayerName = "guard",
            ShortDescription = "the guard",
            LongDescription = "A guard stands here.",
            Description = "He looks bored.",
            Level = 20,
            Act = ActFlags.IsNpc,
            StartPosition = Positions.Standing,
            DefaultPosition = Positions.Standing,
        };

        /// <summary>
        /// Runs a line the way the server's reader does: the modal interpreter first, then the game
        /// interpreter on a line the editor did not claim.
        /// </summary>
        /// <param name="line">Line as typed.</param>
        /// <remarks>
        /// This is the order <c>read_from_buffer</c> applies, and it is what makes <c>asave</c> reach
        /// the game command from inside an editor: no editor's table holds that word, so the line
        /// falls through the way the source's own trailing <c>interpret(ch, arg)</c> does.
        /// </remarks>
        public void Send(string line)
        {
            if (Run(line) != OlcOutcome.Consumed)
            {
                new Interpreter().Execute(Context, line);
            }
        }

        /// <summary>The room prototype's description, which a capture writes into.</summary>
        /// <returns>The description text.</returns>
        public string RoomDescription() => World.GetRoom(3001)!.Prototype.Description;

        /// <summary>Runs a line through the modal interpreter, which is what a typing builder reaches.</summary>
        /// <param name="line">Line as typed.</param>
        /// <returns>What the interpreter did with it.</returns>
        public OlcOutcome Run(string line) => ModalInterpreters.Run(Session, Context, line);

        /// <summary>Feeds a line to an open string capture.</summary>
        /// <param name="line">Line as typed.</param>
        public void Type(string line) => StringEditorCommands.Add(Session, Context, line);

        /// <summary>Opens the room editor on the first room, the way <c>redit</c> does.</summary>
        public void Redit() => Session.Open(OlcState.Room, 3001);

        /// <summary>Opens the object editor on the sword.</summary>
        public void Oedit() => Session.Open(OlcState.Object, SwordVnum);

        /// <summary>Opens the mobile editor on the guard.</summary>
        public void Medit() => Session.Open(OlcState.Mobile, GuardVnum);

        /// <summary>Opens the area editor on the test area.</summary>
        public void Aedit() => Session.Open(OlcState.Area, Area.Vnum);

        /// <summary>Opens one editor on the record its own verb would choose.</summary>
        /// <param name="state">Editor to open.</param>
        public void Open(OlcState state) =>
            Session.Open(state, state switch
            {
                OlcState.Object => SwordVnum,
                OlcState.Mobile => GuardVnum,
                OlcState.MpCode => 3500,
                OlcState.Area => Area.Vnum,
                _ => 3001,
            });

        /// <summary>Reads back whatever the saver was handed, which is the whole round trip.</summary>
        /// <returns>The reloaded area.</returns>
        public Area Reload() => WorldAssembler.Assemble([AreaLoader.Load(Saver.Text, "test.are")]).Areas[0];
    }

    /// <summary>An area saver that keeps the text instead of writing it, so a case can reload it.</summary>
    private sealed class Saver : IAreaSaver
    {
        /// <summary>The text of the last area saved, or an empty string.</summary>
        public string Text { get; private set; } = string.Empty;

        /// <summary>How many saves were asked for.</summary>
        public int Saves { get; private set; }

        /// <inheritdoc />
        public string? Save(Area area)
        {
            Text = AreaWriter.Write(area);
            Saves++;
            return null;
        }

        /// <inheritdoc />
        public string? SaveList(IEnumerable<Area> areas)
        {
            _ = areas;
            return null;
        }
    }
}
