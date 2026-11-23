using RotMud.Commands.Interp;
using RotMud.Commands.Verbs;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Domain.Notes;
using RotMud.Core.Flags;

namespace RotMud.Tests.Unit;

/// <summary>
/// The six boards behind <c>note</c>, <c>idea</c>, <c>penalty</c>, <c>news</c>,
/// <c>changes</c>, and <c>weddings</c>, plus <c>unread</c> and the two report rows
/// <c>bug</c> and <c>typo</c>.
/// </summary>
/// <remarks>
/// Every board row is the same <c>parse_note</c> routine with a different board, so
/// most cases use <c>note</c> and the rest spot-check the wiring: the authorization
/// gates, the corner room, and the immortal penalty board.
/// </remarks>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class NoteCommandTests
{
    // -------------------------------------------------------------- writing

    [Fact]
    public void Note_Post_RequiresARecipientThenASubject()
    {
        Fixture f = Setup();

        f.Run("note + hello");
        Assert.Contains("You need to provide a recipient", f.Run("note post"), StringComparison.Ordinal);

        f.Run("note to all");
        Assert.Contains("You need to provide a subject", f.Run("note send"), StringComparison.Ordinal);

        // Nothing was posted while the two fields were missing.
        Assert.Equal(0, f.World.Boards.Board(NoteKind.Note).Count);
    }

    [Fact]
    public void Note_Post_AppendsToTheBoardAndClearsTheDraft()
    {
        Fixture f = Setup();

        f.Run("note + the body");
        f.Run("note to all");
        f.Run("note subject Greetings");
        f.Run("note post");

        NoteBoard board = f.World.Boards.Board(NoteKind.Note);

        Assert.Equal(1, board.Count);
        Assert.Equal("Greetings", board.Notes[0].Subject);
        Assert.Equal("the body\n\r", board.Notes[0].Text);
        Assert.Equal("all", board.Notes[0].To);
        Assert.Null(f.Actor.DraftNote);
        Assert.Equal(1, f.Sink.BoardSaves);
    }

    [Fact]
    public void Note_AppendAndDrop_EditsTheDraft()
    {
        Fixture f = Setup();

        f.Run("note + first");
        f.Run("note + second");
        f.Run("note -");

        Assert.Equal("first\n\r", f.Actor.DraftNote?.Text);

        f.Run("note -");

        Assert.Equal("", f.Actor.DraftNote?.Text);
        Assert.Contains("No lines left to remove", f.Run("note -"), StringComparison.Ordinal);
    }

    [Fact]
    public void Note_Clear_ThrowsTheDraftAway()
    {
        Fixture f = Setup();

        f.Run("note + text");
        f.Run("note clear");

        Assert.Null(f.Actor.DraftNote);
        Assert.Contains("You have no note in progress", f.Run("note show"), StringComparison.Ordinal);
    }

    [Fact]
    public void Note_Show_PrintsTheDraftHeader()
    {
        Fixture f = Setup();

        f.Run("note + body");
        f.Run("note to bob");
        f.Run("note subject Hi");

        string text = f.Run("note show");

        Assert.Contains("Actor: Hi", text, StringComparison.Ordinal);
        Assert.Contains("To: bob", text, StringComparison.Ordinal);
        Assert.Contains("body", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Note_ASecondBoard_RefusesToShareTheDraft()
    {
        Fixture f = Setup();

        f.Run("note + body");

        Assert.Contains(
            "You already have a different note in progress",
            f.Run("idea + other"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Note_AnOverlongDraft_IsRefused()
    {
        Fixture f = Setup();

        string refused = f.Run("note + " + new string('x', NoteCommands.MaximumDraftLength));

        Assert.Contains("Note too long.", refused, StringComparison.Ordinal);
    }

    [Fact]
    public void Note_ATildeBecomesAHyphen()
    {
        Fixture f = Setup();

        f.Run("note + a ~ b");
        f.Run("note to all");
        f.Run("note subject Tilde");
        f.Run("note post");

        Assert.Contains("a - b", f.World.Boards.Board(NoteKind.Note).Notes[0].Text, StringComparison.Ordinal);
    }

    // --------------------------------------------------------------- reading

    [Fact]
    public void Note_List_ShowsTheUnreadMarkerAndTheEmptyLine()
    {
        Fixture f = Setup();

        Assert.Contains(
            NoteKinds.EmptyLineOf(NoteKind.Note),
            f.Run("note list"),
            StringComparison.Ordinal);

        f.Post(NoteKind.Note, "Actor", "all", "One", "body");

        // The poster is not told their own note is unread, so the listing is checked
        // from a second character's point of view.
        Assert.Contains("[  0N]", f.RunAs(f.Viewer, "note list"), StringComparison.Ordinal);
    }

    [Fact]
    public void Note_Read_PrintsTheNewestUnreadNote()
    {
        Fixture f = Setup();

        f.Post(NoteKind.Note, "Sender", "all", "Subject", "the text");

        string text = f.Run("note read");

        Assert.Contains("Sender: Subject", text, StringComparison.Ordinal);
        Assert.Contains("the text", text, StringComparison.Ordinal);
        Assert.True(f.Actor.GetNoteReadStamp(NoteKind.Note) > 0);
    }

    [Fact]
    public void Note_Read_WithNothingUnread_SaysSo()
    {
        Fixture f = Setup();

        Assert.Contains(
            "You have no unread notes.",
            f.Run("note read"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Note_Read_A_Number_ReadsThatOne()
    {
        Fixture f = Setup();

        f.Post(NoteKind.Note, "First", "all", "One", "a");
        f.Post(NoteKind.Note, "Second", "all", "Two", "b");

        string text = f.Run("note read 1");

        Assert.Contains("Second: Two", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Note_Read_OutOfRange_SaysThereArentThatMany()
    {
        Fixture f = Setup();

        f.Post(NoteKind.Note, "First", "all", "One", "a");

        Assert.Contains("There aren't that many notes.", f.Run("note read 5"), StringComparison.Ordinal);
    }

    [Fact]
    public void Note_Read_ANonNumber_AsksWhich()
    {
        Fixture f = Setup();

        Assert.Contains("Read which number?", f.Run("note read banana"), StringComparison.Ordinal);
    }

    [Fact]
    public void Note_Read_APostedNoteIsNoLongerUnread()
    {
        Fixture f = Setup();

        f.Post(NoteKind.Note, "Sender", "all", "Subject", "text");
        f.Run("note read");

        Assert.Contains("You have no unread notes.", f.Run("note read"), StringComparison.Ordinal);
    }

    [Fact]
    public void Note_ACatchupMarksTheBoardRead()
    {
        Fixture f = Setup();

        f.Post(NoteKind.Note, "Sender", "all", "Subject", "text");
        f.Run("note catchup");

        Assert.Equal(0, f.Unread(NoteKind.Note));
    }

    [Fact]
    public void Note_APrivateNoteIsInvisibleToSomebodyNotNamed()
    {
        Fixture f = Setup();

        f.Post(NoteKind.Note, "Sender", "bob", "Subject", "text");

        Assert.Equal(0, f.Unread(NoteKind.Note));
        Assert.Contains(
            NoteKinds.EmptyLineOf(NoteKind.Note),
            f.Run("note list"),
            StringComparison.Ordinal);
    }

    // --------------------------------------------------------------- removal

    [Fact]
    public void Note_Remove_FromSomebodyElsesNote_OnlyDropsTheRecipient()
    {
        Fixture f = Setup();

        f.Post(NoteKind.Note, "Sender", "all actor", "Subject", "text");

        Assert.Contains("Ok.", f.Run("note remove 0"), StringComparison.Ordinal);

        NoteBoard board = f.World.Boards.Board(NoteKind.Note);

        Assert.Equal(1, board.Count);
        Assert.Equal("all", board.Notes[0].To);
    }

    [Fact]
    public void Note_Remove_YourOwnNote_DeletesIt()
    {
        Fixture f = Setup();

        f.Post(NoteKind.Note, "Actor", "all", "Subject", "text");

        f.Run("note remove 0");

        Assert.Equal(0, f.World.Boards.Board(NoteKind.Note).Count);
    }

    [Fact]
    public void Note_Delete_NeedsCreatorTrust()
    {
        Fixture f = Setup();

        f.Post(NoteKind.Note, "Sender", "all", "Subject", "text");

        // The delete branch is gated on trust, so a mortal's "delete" falls through
        // the write section to the catch-all rather than to a refusal of its own.
        Assert.Contains("You can't do that.", f.Run("note delete 0"), StringComparison.Ordinal);
        Assert.Equal(1, f.World.Boards.Board(NoteKind.Note).Count);
    }

    [Fact]
    public void Note_Delete_AsACreator_RemovesAnybodysNote()
    {
        Fixture f = Setup(level: Levels.MaxLevel - 1);

        f.Post(NoteKind.Note, "Sender", "all", "Subject", "text");
        f.Run("note delete 0");

        Assert.Equal(0, f.World.Boards.Board(NoteKind.Note).Count);
    }

    // ---------------------------------------------------------------- unread

    [Fact]
    public void Unread_SaysNothingIsWaitingByDefault()
    {
        Fixture f = Setup();

        Assert.Contains("You have no unread notes.", f.Run("unread"), StringComparison.Ordinal);
    }

    [Fact]
    public void Unread_CountsEachBoardItFinds()
    {
        Fixture f = Setup();

        f.Post(NoteKind.News, "Scribe", "all", "News", "text");
        f.Post(NoteKind.Note, "Sender", "all", "Mail", "text");

        string text = f.Run("unread");

        Assert.Contains("new news article", text, StringComparison.Ordinal);
        Assert.Contains("new note waiting", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Unread_PenaltiesAreForImmortalsOnly()
    {
        Fixture f = Setup();

        f.Post(NoteKind.Penalty, "Wizard", "all", "Penalty", "text");

        Assert.DoesNotContain("penalty", f.Run("unread"), StringComparison.Ordinal);
    }

    // ------------------------------------------------------------ the gates

    [Fact]
    public void Note_InTheCornerRoom_IsRefusedToAMortal()
    {
        Fixture f = Setup();
        MudWorld world = CommandFixtures.CreateWorld(
            CommandFixtures.CreateRoomData(NoteCommands.CornerRoomVnum));
        Room corner = world.GetRoom(NoteCommands.CornerRoomVnum)!;
        Character naughty = CommandFixtures.CreatePlayer(world, "Naughty", corner, level: 20);
        RecordingSink sink = new();

        CommandContext context = new(naughty, world, sink, new ScriptedRandom(0));
        new Interpreter().Execute(context, "note list");

        Assert.Contains("keep your nose in the corner", sink.TextFor(naughty), StringComparison.Ordinal);
        Assert.NotNull(f);
    }

    [Fact]
    public void News_NeedsKnightTrustToWrite()
    {
        Fixture f = Setup();

        Assert.Contains(
            "You aren't authorized to write news.",
            f.Run("news + article"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Changes_NeedsCreatorTrustToWrite()
    {
        Fixture f = Setup(level: Levels.Knight);

        Assert.Contains(
            "You aren't authorized to write changes.",
            f.Run("changes + entry"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Weddings_NeedsTheFlagOrImmortality()
    {
        Fixture f = Setup();

        Assert.Contains(
            "You aren't authorized to write weddings.",
            f.Run("weddings + announcement"),
            StringComparison.Ordinal);

        f.Actor.Wedpost = true;

        Assert.Contains("Ok.", f.Run("weddings + announcement"), StringComparison.Ordinal);
    }

    [Fact]
    public void Penalty_IsImmortalGatedAtTheTable()
    {
        Fixture f = Setup();

        // The row carries the immortal level, so a mortal is refused before the
        // board's own authorization check can run.
        Assert.Contains("Huh?", f.Run("penalty + note"), StringComparison.Ordinal);
    }

    [Fact]
    public void Penalty_HandlerRefusesAMortalCalledDirectly()
    {
        Fixture f = Setup();
        CommandContext context = new(f.Actor, f.World, f.Sink, new ScriptedRandom(0));

        NoteCommands.Parse(context, "+ note", NoteKind.Penalty);

        Assert.Contains(
            "You aren't authorized to write penalties.",
            f.Sink.TextFor(f.Actor),
            StringComparison.Ordinal);
    }

    [Fact]
    public void EveryBoard_HasItsOwnHandler()
    {
        Fixture f = Setup(level: Levels.Implementor);

        foreach (string row in new[] { "note", "idea", "news", "changes", "weddings", "penalty" })
        {
            Assert.Contains("There are no", f.Run(row + " list"), StringComparison.Ordinal);
        }
    }

    // ---------------------------------------------------------------- signs

    [Fact]
    public void Sign_AppendsAndShowsTheTextAlone()
    {
        Fixture f = Setup(level: Levels.Immortal);

        Assert.Equal("Ok.", f.Run("sign + first line").Trim());
        f.Run("sign + second line");

        Assert.Equal("first line\n\rsecond line\n\r", f.Actor.DraftNote?.Text);
        Assert.Equal(NoteKind.Sign, f.Actor.DraftNote?.Kind);

        // parse_sign's show prints the body with no sender, subject, or recipient header.
        Assert.Equal("first line\n\rsecond line\n\r", f.Run("sign show"));
    }

    [Fact]
    public void Sign_BareAndDropAreSilent()
    {
        Fixture f = Setup(level: Levels.Immortal);

        Assert.Equal("", f.Run("sign"));

        f.Run("sign + only line");

        // The removal branch of parse_sign returns without a reply, unlike its board twin.
        Assert.Equal("", f.Run("sign -"));
        Assert.Equal("", f.Actor.DraftNote?.Text);
    }

    [Fact]
    public void Sign_AnOverlongDraftSaysSignNotNote()
    {
        Fixture f = Setup(level: Levels.Immortal);

        string refused = f.Run("sign + " + new string('x', NoteCommands.MaximumDraftLength));

        // parse_sign keeps the board's 4096 character cap but words the refusal its own way.
        Assert.Contains("Sign too long.", refused, StringComparison.Ordinal);
        Assert.DoesNotContain("Note too long.", refused, StringComparison.Ordinal);
        Assert.Equal("", f.Actor.DraftNote?.Text);
    }

    [Fact]
    public void Sign_PostDropsAFloatingSignCarryingTheText()
    {
        Fixture f = Setup(level: Levels.Immortal);
        RegisterSign(f.World);

        f.Run("sign + Mind the gap.");
        f.Run("sign post");

        GameObject? posted = f.Room.Contents;

        Assert.NotNull(posted);
        Assert.Null(posted.NextContent);
        Assert.Equal(ObjectVnums.QuestSign, posted.Vnum);

        ExtraDescription extra = Assert.Single(posted.ExtraDescriptions);

        Assert.Equal("sign", extra.Keywords);
        Assert.Equal("Mind the gap.\n\r", extra.Description);
        Assert.Null(f.Actor.DraftNote);
    }

    [Fact]
    public void Sign_PostWithoutThePrototypeRefuses()
    {
        // The source dereferences a null prototype and dies. A world without the sign
        // gets a refusal instead, and the draft survives so the text is not lost.
        Fixture f = Setup(level: Levels.Immortal);

        f.Run("sign + kept");

        Assert.Equal("You can't do that.", f.Run("sign post").Trim());
        Assert.Null(f.Room.Contents);
        Assert.NotNull(f.Actor.DraftNote);
    }

    [Fact]
    public void Sign_RefusesAnotherKindOfDraft()
    {
        Fixture f = Setup(level: Levels.Immortal);

        f.Run("note + a note line");

        Assert.Contains(
            "You already have a different note in progress",
            f.Run("sign + a sign line"),
            StringComparison.Ordinal);

        // parse_sign's clear is unconditional: it discards whatever draft is open.
        Assert.Equal("Ok.", f.Run("sign clear").Trim());
        Assert.Null(f.Actor.DraftNote);
    }

    [Fact]
    public void Sign_ShowWithoutADraftNamesTheSign()
    {
        Fixture f = Setup(level: Levels.Immortal);

        Assert.Equal("You have no sign in progress.", f.Run("sign show").Trim());
        Assert.Equal("You have no sign in progress.", f.Run("sign post").Trim());
    }

    // -------------------------------------------------------------- reports

    [Fact]
    public void Bug_LogsAReport()
    {
        Fixture f = Setup();

        Assert.Contains("Bug logged.", f.Run("bug the door is stuck"), StringComparison.Ordinal);
        Assert.Equal(("bugs", "Actor", "the door is stuck"), f.Sink.Reports[^1]);
    }

    [Fact]
    public void Typo_LogsAReport()
    {
        Fixture f = Setup();

        Assert.Contains("Typo logged.", f.Run("typo teh"), StringComparison.Ordinal);
        Assert.Equal(("typos", "Actor", "teh"), f.Sink.Reports[^1]);
    }

    private static Fixture Setup(int level = 20)
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3501));
        Room here = world.GetRoom(3501)!;
        Character actor = CommandFixtures.CreatePlayer(world, "Actor", here, level);
        Character viewer = CommandFixtures.CreatePlayer(world, "Viewer", here, level: 20);

        return new Fixture(world, actor, viewer);
    }

    /// <summary>Registers <c>OBJ_VNUM_QUEST_SIGN</c>, which <c>sign post</c> instantiates.</summary>
    /// <param name="world">World to add the prototype to.</param>
    private static void RegisterSign(MudWorld world) =>
        world.AddObjectPrototype(new ObjectData
        {
            Vnum = ObjectVnums.QuestSign,
            Name = "sign quest",
            ShortDescription = "a floating sign",
            Description = "A sign is floating in the air.\n\r",
            ItemType = ItemTypes.Furniture,
            WearFlags = WearFlags.Take | WearFlags.Hold,
            Level = 1,
            Value = new int[ObjectData.ValueCount],
        });

    private sealed class Fixture(MudWorld world, Character actor, Character viewer)
    {
        public MudWorld World { get; } = world;

        public Character Actor { get; } = actor;

        public Character Viewer { get; } = viewer;

        public Room Room { get; } = actor.InRoom!;

        public RecordingSink Sink { get; } = new();

        public void Post(NoteKind kind, string sender, string to, string subject, string text) =>
            World.Boards.Board(kind).Add(new NoteEntry(
                sender,
                "Mon Oct 27 12:00:00 2026",
                1_700_000_000 + World.Boards.Board(kind).Count,
                to,
                subject,
                text));

        public int Unread(NoteKind kind)
        {
            int count = 0;

            foreach (NoteEntry note in World.Boards.Board(kind).Notes)
            {
                if (!NoteCommands.IsHidden(Actor, kind, note))
                {
                    count++;
                }
            }

            return count;
        }

        public string Run(string line) => RunAs(Actor, line);

        public string RunAs(Character ch, string line)
        {
            int before = Sink.Writes.Count;

            CommandContext context = new(ch, World, Sink, new ScriptedRandom(0));
            new Interpreter().Execute(context, line);

            return string.Concat(Sink.Writes
                .Skip(before)
                .Where(write => ReferenceEquals(write.Target, ch))
                .Select(write => write.Line ? write.Text + "\n" : write.Text));
        }
    }
}
