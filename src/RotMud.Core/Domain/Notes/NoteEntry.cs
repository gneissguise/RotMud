// Ported from RoT 1.4 (ROT1_4Src/src/note.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

namespace RotMud.Core.Domain.Notes;

/// <summary>
/// One posted note, matching <c>NOTE_DATA</c> in <c>note.c:40</c>.
/// </summary>
/// <param name="Sender">Character name that posted it.</param>
/// <param name="Date">Human readable date, the source's <c>ctime</c> string.</param>
/// <param name="Stamp">Epoch seconds the note was posted.</param>
/// <param name="To">Space delimited recipient list.</param>
/// <param name="Subject">Subject line.</param>
/// <param name="Text">Body, which may hold several lines.</param>
/// <remarks>
/// Both the readable date and the stamp travel because the source keeps both: the
/// stamp decides whether a note is unread for a given player, and the date is what
/// the listing prints.
/// </remarks>
public sealed record NoteEntry(
    string Sender,
    string Date,
    long Stamp,
    string To,
    string Subject,
    string Text);

/// <summary>
/// A note being written but not yet posted, matching <c>char_data.pnote</c>.
/// </summary>
/// <remarks>
/// The draft is per character and in memory only. The source does not save it, so
/// an unfinished note is lost on logout, which is the behaviour kept here.
/// </remarks>
public sealed class DraftNote
{
    /// <summary>Creates a draft for one board.</summary>
    /// <param name="kind">Board the note is being written for.</param>
    /// <param name="sender">Name of the character writing it.</param>
    public DraftNote(NoteKind kind, string sender)
    {
        Kind = kind;
        Sender = sender;
    }

    /// <summary>Board the draft belongs to.</summary>
    public NoteKind Kind { get; }

    /// <summary>Name of the author.</summary>
    public string Sender { get; }

    /// <summary>Recipient list, empty until the author sets one.</summary>
    public string To { get; set; } = "";

    /// <summary>Subject line, empty until the author sets one.</summary>
    public string Subject { get; set; } = "";

    /// <summary>Body so far, with each appended line ending in a line break.</summary>
    public string Text { get; set; } = "";
}
