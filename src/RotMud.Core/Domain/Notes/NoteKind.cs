// Ported from RoT 1.4 (ROT1_4Src/src/note.c, ROT1_4Src/src/merc.h).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

namespace RotMud.Core.Domain.Notes;

/// <summary>
/// The six boards, matching the <c>NOTE_*</c> constants in <c>merc.h:543</c>.
/// </summary>
/// <remarks>
/// The source numbers them 0, 1, 2, 3, 4, and 6, with 5 left unused. The gap only
/// ever reached the C code through array indices that were never used, so the port
/// numbers them densely and keeps the source's names.
/// </remarks>
public enum NoteKind
{
    /// <summary><c>NOTE_NOTE</c>: player mail.</summary>
    Note = 0,

    /// <summary><c>NOTE_IDEA</c>: suggestions.</summary>
    Idea = 1,

    /// <summary><c>NOTE_PENALTY</c>: staff notes about a player.</summary>
    Penalty = 2,

    /// <summary><c>NOTE_NEWS</c>: articles.</summary>
    News = 3,

    /// <summary><c>NOTE_CHANGES</c>: the changelog.</summary>
    Changes = 4,

    /// <summary><c>NOTE_WEDDINGS</c>: announcements.</summary>
    Weddings = 5,
}

/// <summary>Helpers for the board kinds.</summary>
public static class NoteKinds
{
    /// <summary>Number of boards, which is the width of the per-character read list.</summary>
    public const int Count = 6;

    /// <summary>The plural noun a board uses in its lines, the source's <c>list_name</c>.</summary>
    /// <param name="kind">Board.</param>
    /// <returns>The noun, for example <c>notes</c> or <c>news</c>.</returns>
    public static string ListNameOf(NoteKind kind) => kind switch
    {
        NoteKind.Note => "notes",
        NoteKind.Idea => "ideas",
        NoteKind.Penalty => "penalties",
        NoteKind.News => "news",
        NoteKind.Changes => "changes",
        _ => "weddings",
    };

    /// <summary>
    /// The empty-board line, which the source spells out per board rather than
    /// deriving.
    /// </summary>
    /// <param name="kind">Board.</param>
    /// <returns>The line to print when the board has nothing for the reader.</returns>
    public static string EmptyLineOf(NoteKind kind) => kind switch
    {
        NoteKind.Note => "There are no notes for you.",
        NoteKind.Idea => "There are no ideas for you.",
        NoteKind.Penalty => "There are no penalties for you.",
        NoteKind.News => "There are no news for you.",
        NoteKind.Changes => "There are no changes for you.",
        _ => "There are no wedding announcements for you.",
    };

    /// <summary>The file a board is written to, from the <c>*_FILE</c> defines.</summary>
    /// <param name="kind">Board.</param>
    /// <returns>The file name, relative to the board directory.</returns>
    public static string FileNameOf(NoteKind kind) => kind switch
    {
        NoteKind.Note => "notes.not",
        NoteKind.Idea => "ideas.not",
        NoteKind.Penalty => "penal.not",
        NoteKind.News => "news.not",
        NoteKind.Changes => "chang.not",
        _ => "wedds.not",
    };
}
