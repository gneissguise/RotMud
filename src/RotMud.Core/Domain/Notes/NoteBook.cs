// Ported from RoT 1.4 (ROT1_4Src/src/note.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

namespace RotMud.Core.Domain.Notes;

/// <summary>
/// The six boards, matching the source's six list globals.
/// </summary>
/// <remarks>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>. The book hangs off <see cref="MudWorld"/> rather
/// than sitting in a static, so a test can build a world with its own boards.
/// </remarks>
public sealed class NoteBook
{
    private readonly NoteBoard[] _boards =
    [
        new(NoteKind.Note),
        new(NoteKind.Idea),
        new(NoteKind.Penalty),
        new(NoteKind.News),
        new(NoteKind.Changes),
        new(NoteKind.Weddings),
    ];

    /// <summary>The board for one kind.</summary>
    /// <param name="kind">Board to fetch.</param>
    /// <returns>The board, which is never null.</returns>
    public NoteBoard Board(NoteKind kind) => _boards[(int)kind];

    /// <summary>Every board, in kind order.</summary>
    public IReadOnlyList<NoteBoard> Boards => _boards;
}
