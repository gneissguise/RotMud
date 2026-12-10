// Ported from RoT 1.4 (rot14-src/src/note.c, rot14-src/src/act_comm.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using System.Globalization;
using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Core.Domain;
using RotMud.Core.Domain.Notes;

namespace RotMud.Commands.Verbs;

/// <summary>
/// The board commands: <c>note</c>, <c>idea</c>, <c>penalty</c>, <c>news</c>,
/// <c>changes</c>, and <c>weddings</c>, all of which are one <c>parse_note</c>
/// call with a different board, plus <c>unread</c> and the two report lines
/// <c>bug</c> and <c>typo</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// Unread tracking is a single stamp per board rather than a flag per note. A note
/// counts as unread when its posting stamp is newer than the board's stamp, which
/// is why <c>catchup</c> can mark a whole board read in one assignment and why the
/// store never has to remember who read what.
/// </para>
/// <para>
/// Two source quirks are kept. <c>read all</c> prints one note and returns, because
/// the loop it uses shares a <c>return</c> with the single-note path; and removing a
/// note somebody else addressed to several people only drops the remover's name from
/// the recipient list rather than deleting the note.
/// </para>
/// </remarks>
public static class NoteCommands
{
    /// <summary><c>ROOM_VNUM_CORNER</c>: the room a naughty player is sent to.</summary>
    public const int CornerRoomVnum = 3;

    /// <summary>Longest draft the source accepts, matching its 4096 byte check.</summary>
    public const int MaximumDraftLength = 4096;

    /// <summary>Trust needed to delete a note outright, the source's <c>MAX_LEVEL - 1</c>.</summary>
    public const int DeleteTrust = Levels.MaxLevel - 1;

    private const string CornerLine = "Just keep your nose in the corner like a good little player.";

    private const string ReadWhichLine = "Read which number?";

    private const string RemoveWhichLine = "Note remove which number?";

    private const string DeleteWhichLine = "Note delete which number?";

    private const string NoDraftLine = "You have no note in progress.";

    /// <summary>What <c>sign show</c> and <c>sign post</c> say with no draft, from <c>parse_sign</c>.</summary>
    private const string SignNoDraftLine = "You have no sign in progress.";

    private const string WrongBoardLine = "You aren't working on that kind of note.";

    private const string DifferentNoteLine = "You already have a different note in progress.";

    private const string NeedRecipientLine = "You need to provide a recipient (name, all, or immortal).";

    private const string NeedSubjectLine = "You need to provide a subject.";

    private const string NoteTooLongLine = "Note too long.";

    /// <summary>What <c>parse_sign</c> says when a sign draft passes the cap.</summary>
    /// <remarks>
    /// The source keeps the 4096 character check but not the sentence: <c>parse_sign</c> answers
    /// <c>Sign too long.</c> (<c>sign.c:108</c>) where <c>parse_note</c> answers
    /// <c>Note too long.</c> (<c>note.c:853</c>).
    /// </remarks>
    private const string SignTooLongLine = "Sign too long.";

    private const string NoLinesLine = "No lines left to remove.";

    private const string CannotLine = "You can't do that.";

    /// <summary>Runs <c>note</c>, the board the players use for mail.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Board verb and its argument.</param>
    public static void Note(in CommandContext context, ReadOnlySpan<char> argument) =>
        Parse(context, argument, NoteKind.Note);

    /// <summary>Runs <c>idea</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Board verb and its argument.</param>
    public static void Idea(in CommandContext context, ReadOnlySpan<char> argument) =>
        Parse(context, argument, NoteKind.Idea);

    /// <summary>Runs <c>penalty</c>, which only immortals may write.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Board verb and its argument.</param>
    public static void Penalty(in CommandContext context, ReadOnlySpan<char> argument) =>
        Parse(context, argument, NoteKind.Penalty);

    /// <summary>Runs <c>news</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Board verb and its argument.</param>
    public static void News(in CommandContext context, ReadOnlySpan<char> argument) =>
        Parse(context, argument, NoteKind.News);

    /// <summary>Runs <c>changes</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Board verb and its argument.</param>
    public static void Changes(in CommandContext context, ReadOnlySpan<char> argument) =>
        Parse(context, argument, NoteKind.Changes);

    /// <summary>Runs <c>weddings</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Board verb and its argument.</param>
    public static void Weddings(in CommandContext context, ReadOnlySpan<char> argument) =>
        Parse(context, argument, NoteKind.Weddings);

    /// <summary>Runs <c>bug</c>: appends the line to the bug report file.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Report text.</param>
    public static void Bug(in CommandContext context, ReadOnlySpan<char> argument)
    {
        context.Sink.LogReport("bugs", context.Character, argument);
        SendToCharacter.WriteLine(context, "Bug logged.");
    }

    /// <summary>Runs <c>typo</c>: appends the line to the typo report file.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Report text.</param>
    public static void Typo(in CommandContext context, ReadOnlySpan<char> argument)
    {
        context.Sink.LogReport("typos", context.Character, argument);
        SendToCharacter.WriteLine(context, "Typo logged.");
    }

    /// <summary>
    /// Runs <c>sign</c>: the <c>parse_sign</c> port from <c>sign.c:52</c>, which writes text into
    /// a floating sign object rather than onto a board.
    /// </summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Verb and its argument.</param>
    /// <remarks>
    /// <para>
    /// A sign is the seventh <c>pnote</c> type, but it has no board, no file, and no reader: the
    /// verbs are the six a draft needs, and <c>post</c>, <c>send</c>, or <c>save</c> drops
    /// <c>OBJ_VNUM_QUEST_SIGN</c> into the room with the draft attached as an extra description
    /// keyed <c>sign</c>. That is why <c>sign</c> is a room-object editor and not a board row.
    /// </para>
    /// <para>
    /// Two source behaviours are kept. A bare <c>sign</c> says nothing at all, because
    /// <c>parse_sign</c> returns before any message; and <c>-</c> says nothing either, unlike
    /// its board counterpart, because the removal branch returns without a reply.
    /// </para>
    /// </remarks>
    public static void Sign(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;

        if (actor.IsNpc)
        {
            return;
        }

        ReadOnlySpan<char> verb = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);

        if (verb.IsEmpty)
        {
            return;
        }

        ReadOnlySpan<char> body = SmashTilde(rest);

        if (verb.SequenceEqual("+"))
        {
            AppendLine(context, actor, NoteKind.Sign, body);
            return;
        }

        if (verb.SequenceEqual("-"))
        {
            DropLine(context, actor, NoteKind.Sign);
            return;
        }

        if (Starts(verb, "make"))
        {
            if (EnsureDraft(context, actor, NoteKind.Sign) is not DraftNote draft)
            {
                return;
            }

            draft.To = "";
            draft.Subject = "";
            SendToCharacter.WriteLine(context, "Ok.");
            return;
        }

        if (Starts(verb, "clear"))
        {
            // parse_sign clears whatever draft is open, board draft included, and the source
            // does it without looking at the type first.
            actor.DraftNote = null;
            SendToCharacter.WriteLine(context, "Ok.");
            return;
        }

        if (Starts(verb, "show"))
        {
            ShowSign(context, actor);
            return;
        }

        if (Starts(verb, "post") || Starts(verb, "send") || Starts(verb, "save"))
        {
            PostSign(context, actor);
            return;
        }

        SendToCharacter.WriteLine(context, CannotLine);
    }

    /// <summary>
    /// The <c>show</c> half of <c>parse_sign</c>, which prints the text alone: unlike a board
    /// draft there is no sender, recipient, or subject line to head it with.
    /// </summary>
    /// <param name="context">Command context.</param>
    /// <param name="actor">Author.</param>
    private static void ShowSign(in CommandContext context, Character actor)
    {
        if (actor.DraftNote is not DraftNote draft)
        {
            SendToCharacter.WriteLine(context, SignNoDraftLine);
            return;
        }

        if (draft.Kind != NoteKind.Sign)
        {
            SendToCharacter.WriteLine(context, WrongBoardLine);
            return;
        }

        SendToCharacter.Write(context, draft.Text);
    }

    /// <summary>
    /// The <c>post</c> half of <c>parse_sign</c>: put a floating sign carrying the draft text
    /// into the room.
    /// </summary>
    /// <param name="context">Command context.</param>
    /// <param name="actor">Author.</param>
    private static void PostSign(in CommandContext context, Character actor)
    {
        if (actor.DraftNote is not DraftNote draft)
        {
            SendToCharacter.WriteLine(context, SignNoDraftLine);
            return;
        }

        if (draft.Kind != NoteKind.Sign)
        {
            SendToCharacter.WriteLine(context, WrongBoardLine);
            return;
        }

        if (context.World.GetObjectPrototype(ObjectVnums.QuestSign) is not ObjectData prototype
            || actor.InRoom is not Room room)
        {
            // The source dereferences the missing prototype and takes the process with it.
            // A staff member in a world whose areas do not define the sign gets a refusal.
            SendToCharacter.WriteLine(context, CannotLine);
            return;
        }

        GameObject sign = GameObject.FromPrototype(prototype);
        sign.Level = actor.Level;
        sign.ExtraDescriptions.Add(new ExtraDescription
        {
            Keywords = "sign",
            Description = draft.Text,
        });

        context.World.AddGameObject(sign);
        sign.MoveToRoom(room);

        actor.DraftNote = null;
        SendToCharacter.WriteLine(context, "A sign now floats before you.");
    }

    /// <summary>Runs <c>unread</c>: one line per board with something new on it.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored.</param>
    public static void Unread(in CommandContext context, ReadOnlySpan<char> argument)
    {
        _ = argument;

        Character actor = context.Character;

        if (actor.IsNpc)
        {
            return;
        }

        bool found = false;
        int weddings = CountUnread(context, actor, NoteKind.Weddings);

        if (weddings > 0)
        {
            found = true;
            WriteCount(context, "There", weddings, "new wedding announcement", "waiting.");
        }

        int news = CountUnread(context, actor, NoteKind.News);

        if (news > 0)
        {
            found = true;
            WriteCount(context, "There", news, "new news article", "waiting.");
        }

        int changes = CountUnread(context, actor, NoteKind.Changes);

        if (changes > 0)
        {
            found = true;
            WriteCount(context, "There", changes, "change", "waiting to be read.");
        }

        int notes = CountUnread(context, actor, NoteKind.Note);

        if (notes > 0)
        {
            found = true;
            WriteCount(context, "You have", notes, "new note", "waiting.");
        }

        int ideas = CountUnread(context, actor, NoteKind.Idea);

        if (ideas > 0)
        {
            found = true;
            WriteCount(context, "You have", ideas, "unread idea", "to peruse.");
        }

        int penalties = CountUnread(context, actor, NoteKind.Penalty);

        if (penalties > 0 && TrustResolver.Resolve(actor) >= Levels.Immortal)
        {
            found = true;
            SendToCharacter.WriteLine(
                context,
                VerbText.Number(penalties) + (penalties > 1 ? " penalties have" : " penalty has")
                + " been added.");
        }

        if (!found)
        {
            SendToCharacter.WriteLine(context, "You have no unread notes.");
        }
    }

    /// <summary>
    /// The <c>parse_note</c> port: one routine behind all six board rows.
    /// </summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Verb and its argument.</param>
    /// <param name="kind">Board being read or written.</param>
    public static void Parse(in CommandContext context, ReadOnlySpan<char> argument, NoteKind kind)
    {
        Character actor = context.Character;

        if (actor.IsNpc)
        {
            return;
        }

        if (actor.InRoom?.Vnum == CornerRoomVnum && TrustResolver.Resolve(actor) < Levels.Immortal)
        {
            SendToCharacter.WriteLine(context, CornerLine);
            return;
        }

        NoteBoard board = context.World.Boards.Board(kind);
        string listName = NoteKinds.ListNameOf(kind);

        ReadOnlySpan<char> verb = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);
        ReadOnlySpan<char> body = SmashTilde(rest);

        if (verb.IsEmpty || Starts(verb, "read"))
        {
            Read(context, actor, board, kind, listName, body);
            return;
        }

        if (Starts(verb, "list"))
        {
            List(context, actor, board, kind);
            return;
        }

        if (Starts(verb, "remove"))
        {
            Remove(context, actor, board, kind, listName, body, delete: false);
            return;
        }

        if (Starts(verb, "delete") && TrustResolver.Resolve(actor) >= DeleteTrust)
        {
            Remove(context, actor, board, kind, listName, body, delete: true);
            return;
        }

        if (Starts(verb, "catchup"))
        {
            actor.SetNoteReadStamp(kind, Now(context));
            return;
        }

        if (!MayWrite(actor, kind))
        {
            SendToCharacter.WriteLine(context, "You aren't authorized to write " + listName + ".");
            return;
        }

        if (verb.SequenceEqual("+"))
        {
            AppendLine(context, actor, kind, body);
            return;
        }

        if (verb.SequenceEqual("-"))
        {
            DropLine(context, actor, kind);
            return;
        }

        if (Starts(verb, "subject"))
        {
            if (EnsureDraft(context, actor, kind) is not DraftNote draft)
            {
                return;
            }

            draft.Subject = body.ToString();
            SendToCharacter.WriteLine(context, "Ok.");
            return;
        }

        if (Starts(verb, "to"))
        {
            if (EnsureDraft(context, actor, kind) is not DraftNote draft)
            {
                return;
            }

            draft.To = body.ToString();
            SendToCharacter.WriteLine(context, "Ok.");
            return;
        }

        if (Starts(verb, "clear"))
        {
            actor.DraftNote = null;
            SendToCharacter.WriteLine(context, "Ok.");
            return;
        }

        if (Starts(verb, "show"))
        {
            Show(context, actor, kind);
            return;
        }

        if (Starts(verb, "post") || Starts(verb, "send"))
        {
            Post(context, actor, kind);
            return;
        }

        SendToCharacter.WriteLine(context, CannotLine);
    }

    private static void Read(
        in CommandContext context,
        Character actor,
        NoteBoard board,
        NoteKind kind,
        string listName,
        ReadOnlySpan<char> argument)
    {
        if (EqualsWord(argument, "all") || argument.IsEmpty || Starts(argument, "next"))
        {
            ReadNext(context, actor, board, kind, listName, all: EqualsWord(argument, "all"));
            return;
        }

        if (!TryParseIndex(argument, out int index))
        {
            SendToCharacter.WriteLine(context, ReadWhichLine);
            return;
        }

        int visible = 0;

        for (int position = 0; position < board.Count; position++)
        {
            NoteEntry note = board.Notes[position];

            if (!IsNoteTo(actor, note))
            {
                continue;
            }

            if (visible++ == index)
            {
                Print(context, actor, kind, position, note);
                return;
            }
        }

        SendToCharacter.WriteLine(context, "There aren't that many " + listName + ".");
    }

    private static void ReadNext(
        in CommandContext context,
        Character actor,
        NoteBoard board,
        NoteKind kind,
        string listName,
        bool all)
    {
        int visible = 0;

        for (int position = 0; position < board.Count; position++)
        {
            NoteEntry note = board.Notes[position];

            if (IsHidden(actor, kind, note))
            {
                if (IsNoteTo(actor, note))
                {
                    visible++;
                }

                continue;
            }

            Print(context, actor, kind, visible, note);
            return;
        }

        _ = all;

        SendToCharacter.WriteLine(context, "You have no unread " + listName + ".");
    }

    private static void Print(
        in CommandContext context,
        Character actor,
        NoteKind kind,
        int number,
        NoteEntry note)
    {
        SendToCharacter.WriteLine(
            context,
            "[" + VerbText.PadNumber(number, 3) + "] " + note.Sender + ": " + note.Subject);

        SendToCharacter.WriteLine(context, note.Date);
        SendToCharacter.WriteLine(context, "To: " + note.To);
        SendToCharacter.Write(context, note.Text);

        actor.MarkNoteRead(kind, note.Stamp);
    }

    private static void List(in CommandContext context, Character actor, NoteBoard board, NoteKind kind)
    {
        int visible = 0;

        for (int position = 0; position < board.Count; position++)
        {
            NoteEntry note = board.Notes[position];

            if (!IsNoteTo(actor, note))
            {
                continue;
            }

            SendToCharacter.WriteLine(
                context,
                "[" + VerbText.PadNumber(visible, 3) + (IsHidden(actor, kind, note) ? " " : "N") + "] "
                + note.Sender + ": " + note.Subject);

            visible++;
        }

        if (visible == 0)
        {
            SendToCharacter.WriteLine(context, NoteKinds.EmptyLineOf(kind));
        }
    }

    private static void Remove(
        in CommandContext context,
        Character actor,
        NoteBoard board,
        NoteKind kind,
        string listName,
        ReadOnlySpan<char> argument,
        bool delete)
    {
        if (!TryParseIndex(argument, out int index))
        {
            SendToCharacter.WriteLine(context, delete ? DeleteWhichLine : RemoveWhichLine);
            return;
        }

        int visible = 0;

        for (int position = 0; position < board.Count; position++)
        {
            NoteEntry note = board.Notes[position];

            if (!IsNoteTo(actor, note) || visible++ != index)
            {
                continue;
            }

            if (!delete && StripRecipient(actor, note) is string trimmed)
            {
                board.ReplaceRecipients(position, trimmed);
            }
            else
            {
                board.RemoveAt(position);
            }

            context.Sink.SaveBoards(context.World.Boards);
            SendToCharacter.WriteLine(context, "Ok.");
            return;
        }

        SendToCharacter.WriteLine(context, "There aren't that many " + listName + ".");
        _ = kind;
    }

    /// <summary>
    /// Rebuilds a recipient list without the reader, or answers
    /// <see langword="null"/> when the whole note should go instead.
    /// </summary>
    /// <param name="actor">Character removing themselves.</param>
    /// <param name="note">Note being touched.</param>
    /// <returns>The trimmed list, or null to delete the note.</returns>
    private static string? StripRecipient(Character actor, NoteEntry note)
    {
        if (string.Equals(actor.Name, note.Sender, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        List<string> kept = [];

        foreach (string word in note.To.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (!string.Equals(actor.Name, word, StringComparison.OrdinalIgnoreCase))
            {
                kept.Add(word);
            }
        }

        return kept.Count == 0 ? null : string.Join(' ', kept);
    }

    private static void AppendLine(
        in CommandContext context,
        Character actor,
        NoteKind kind,
        ReadOnlySpan<char> text)
    {
        if (EnsureDraft(context, actor, kind) is not DraftNote draft)
        {
            return;
        }

        if (draft.Text.Length + text.Length >= MaximumDraftLength)
        {
            SendToCharacter.WriteLine(context, kind == NoteKind.Sign ? SignTooLongLine : NoteTooLongLine);
            return;
        }

        draft.Text += text.ToString() + "\n\r";
        SendToCharacter.WriteLine(context, "Ok.");
    }

    private static void DropLine(in CommandContext context, Character actor, NoteKind kind)
    {
        if (EnsureDraft(context, actor, kind) is not DraftNote draft)
        {
            return;
        }

        if (draft.Text.Length == 0)
        {
            SendToCharacter.WriteLine(context, NoLinesLine);
            return;
        }

        int cut = draft.Text.LastIndexOf('\r', Math.Max(0, draft.Text.Length - 2));

        draft.Text = cut < 0 ? "" : draft.Text[..(cut + 1)];
    }

    private static void Show(in CommandContext context, Character actor, NoteKind kind)
    {
        if (actor.DraftNote is not DraftNote draft)
        {
            SendToCharacter.WriteLine(context, NoDraftLine);
            return;
        }

        if (draft.Kind != kind)
        {
            SendToCharacter.WriteLine(context, WrongBoardLine);
            return;
        }

        SendToCharacter.WriteLine(
            context,
            draft.Sender + ": " + draft.Subject + "\n\rTo: " + draft.To);

        SendToCharacter.Write(context, draft.Text);
    }

    private static void Post(in CommandContext context, Character actor, NoteKind kind)
    {
        if (actor.DraftNote is not DraftNote draft)
        {
            SendToCharacter.WriteLine(context, NoDraftLine);
            return;
        }

        if (draft.Kind != kind)
        {
            SendToCharacter.WriteLine(context, WrongBoardLine);
            return;
        }

        if (draft.To.Length == 0)
        {
            SendToCharacter.WriteLine(context, NeedRecipientLine);
            return;
        }

        if (draft.Subject.Length == 0)
        {
            SendToCharacter.WriteLine(context, NeedSubjectLine);
            return;
        }

        DateTimeOffset now = context.World.Clock.GetUtcNow();

        context.World.Boards.Board(kind).Add(new NoteEntry(
            draft.Sender,
            now.UtcDateTime.ToString("ddd MMM d HH:mm:ss yyyy", CultureInfo.InvariantCulture),
            now.ToUnixTimeSeconds(),
            draft.To,
            draft.Subject,
            draft.Text));

        actor.DraftNote = null;
        context.Sink.SaveBoards(context.World.Boards);
    }

    private static DraftNote? EnsureDraft(in CommandContext context, Character actor, NoteKind kind)
    {
        if (actor.DraftNote is DraftNote existing)
        {
            if (existing.Kind != kind)
            {
                SendToCharacter.WriteLine(context, DifferentNoteLine);
                return null;
            }

            return existing;
        }

        actor.DraftNote = new DraftNote(kind, actor.Name);
        return actor.DraftNote;
    }

    private static bool MayWrite(Character actor, NoteKind kind)
    {
        int trust = TrustResolver.Resolve(actor);

        return kind switch
        {
            NoteKind.News => trust >= Levels.Knight,
            NoteKind.Changes => trust >= DeleteTrust,
            NoteKind.Weddings => actor.Wedpost || trust >= Levels.Immortal,
            NoteKind.Penalty => trust >= Levels.Immortal,
            _ => true,
        };
    }

    private static int CountUnread(in CommandContext context, Character actor, NoteKind kind)
    {
        NoteBoard board = context.World.Boards.Board(kind);
        int count = 0;

        for (int position = 0; position < board.Count; position++)
        {
            if (!IsHidden(actor, kind, board.Notes[position]))
            {
                count++;
            }
        }

        return count;
    }

    private static void WriteCount(
        in CommandContext context,
        string lead,
        int count,
        string noun,
        string tail)
    {
        string verb = lead == "There"
            ? (count > 1 ? " are " : " is ")
            : " ";

        string plural = count > 1 ? "s" : "";

        SendToCharacter.WriteLine(
            context,
            lead + verb + VerbText.Number(count) + " " + noun + plural + " " + tail);
    }

    /// <summary>
    /// Whether a note is addressed to a character, the <c>is_note_to</c> port.
    /// </summary>
    /// <param name="actor">Reader.</param>
    /// <param name="note">Note being tested.</param>
    /// <returns>Whether the note names the reader or a group they belong to.</returns>
    public static bool IsNoteTo(Character actor, NoteEntry note)
    {
        if (string.Equals(actor.Name, note.Sender, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (KeywordResolver.IsName("all", note.To))
        {
            return true;
        }

        if (TrustResolver.Resolve(actor) >= Levels.Immortal && KeywordResolver.IsName("immortal", note.To))
        {
            return true;
        }

        if (actor.Clan != 0
            && KeywordResolver.IsName(ClanTable.NameOf(actor.Clan), note.To))
        {
            return true;
        }

        return KeywordResolver.IsExactName(actor.Name, note.To);
    }

    /// <summary>
    /// Whether a note counts as already read, the <c>hide_note</c> port.
    /// </summary>
    /// <param name="actor">Reader.</param>
    /// <param name="kind">Board kind the note belongs to.</param>
    /// <param name="note">Note being tested.</param>
    /// <returns>Whether the note should be treated as read or invisible.</returns>
    public static bool IsHidden(Character actor, NoteKind kind, NoteEntry note)
    {
        if (actor.IsNpc)
        {
            return true;
        }

        long lastRead = actor.GetNoteReadStamp(kind);

        if (note.Stamp <= lastRead)
        {
            return true;
        }

        if (string.Equals(actor.Name, note.Sender, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return !IsNoteTo(actor, note);
    }

    private static long Now(in CommandContext context) =>
        context.World.Clock.GetUtcNow().ToUnixTimeSeconds();

    /// <summary>
    /// The age at which a note is expired, the source's 864000 seconds: ten days.
    /// </summary>
    public const long ExpirySeconds = 864000;

    /// <summary>
    /// The <c>expire_notes</c> port from <c>note.c:1086</c>: drop the stale notes from the two
    /// boards the sweep touches.
    /// </summary>
    /// <param name="world">World whose boards are swept.</param>
    /// <param name="now">Current epoch seconds, the source's <c>current_time</c>.</param>
    /// <returns>How many notes were removed, across both boards.</returns>
    /// <remarks>
    /// <para>
    /// Only <c>note</c> and <c>idea</c> are swept. The other four boards, which are the staff and
    /// announcement ones, are kept for ever, and that is the source's choice rather than an
    /// omission here.
    /// </para>
    /// <para>
    /// The source's bug is kept with it: the sweep counts the notes older than ten days and then
    /// removes that many from the <b>head</b> of the board, so the board only loses its true
    /// oldest entries when the posting order happens to agree with the age order. A board of
    /// mixed-age notes therefore loses some young ones and keeps some old ones, which is what a
    /// running ROT 1.4 server has always done.
    /// </para>
    /// <para>
    /// The source saves the board file once per removed note; this returns the count instead, so
    /// a caller with a sink can queue one board save for the lot.
    /// </para>
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="world"/> is null.</exception>
    public static int Expire(MudWorld world, long now)
    {
        ArgumentNullException.ThrowIfNull(world);

        return Expire(world.Boards.Board(NoteKind.Note), now)
            + Expire(world.Boards.Board(NoteKind.Idea), now);
    }

    /// <summary>Sweeps one board, the body the source writes twice.</summary>
    /// <param name="board">Board to sweep.</param>
    /// <param name="now">Current epoch seconds.</param>
    /// <returns>How many notes were removed.</returns>
    private static int Expire(NoteBoard board, long now)
    {
        int stale = 0;

        for (int position = 0; position < board.Count; position++)
        {
            if (now - board.Notes[position].Stamp > ExpirySeconds)
            {
                stale++;
            }
        }

        int removed = 0;

        while (stale-- > 0 && board.RemoveAt(0))
        {
            removed++;
        }

        return removed;
    }

    /// <summary>
    /// The <c>smash_tilde</c> port: a tilde would terminate a note on the way out,
    /// so it becomes a hyphen on the way in.
    /// </summary>
    /// <param name="text">Text as typed.</param>
    /// <returns>The text with every tilde replaced.</returns>
    private static string SmashTilde(ReadOnlySpan<char> text) =>
        text.IndexOf('~') < 0 ? text.ToString() : text.ToString().Replace('~', '-');

    private static bool Starts(ReadOnlySpan<char> word, ReadOnlySpan<char> candidate) =>
        word.Length <= candidate.Length
        && candidate[..word.Length].Equals(word, StringComparison.OrdinalIgnoreCase);

    private static bool EqualsWord(ReadOnlySpan<char> word, ReadOnlySpan<char> candidate) =>
        word.Equals(candidate, StringComparison.OrdinalIgnoreCase);

    private static bool TryParseIndex(ReadOnlySpan<char> text, out int index) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out index);
}
