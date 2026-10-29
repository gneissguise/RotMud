// Ported from RoT 1.4 (ROT1_4Src/src/note.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

namespace RotMud.Core.Domain.Notes;

/// <summary>
/// One board: the ordered notes of a single kind, matching one of the source's
/// <c>note_list</c> style globals.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// The order is posting order, head first, because the source appends to the tail
/// of a linked list and then numbers the entries from the head. A <see cref="List{T}"/>
/// gives the same order and the same index arithmetic.
/// </para>
/// </remarks>
public sealed class NoteBoard
{
    private readonly List<NoteEntry> _notes = [];

    /// <summary>Creates a board.</summary>
    /// <param name="kind">Which board this is.</param>
    public NoteBoard(NoteKind kind) => Kind = kind;

    /// <summary>Which board this is.</summary>
    public NoteKind Kind { get; }

    /// <summary>Notes in posting order.</summary>
    public IReadOnlyList<NoteEntry> Notes => _notes;

    /// <summary>Number of notes on the board.</summary>
    public int Count => _notes.Count;

    /// <summary>Appends a note, which is where the source links it to the tail.</summary>
    /// <param name="note">Note to append.</param>
    /// <exception cref="ArgumentNullException"><paramref name="note"/> is null.</exception>
    public void Add(NoteEntry note)
    {
        ArgumentNullException.ThrowIfNull(note);

        _notes.Add(note);
    }

    /// <summary>Appends every note in order, which is how a stored board is loaded.</summary>
    /// <param name="notes">Notes to append.</param>
    public void AddRange(IEnumerable<NoteEntry> notes)
    {
        ArgumentNullException.ThrowIfNull(notes);

        _notes.AddRange(notes);
    }

    /// <summary>Removes the note at one position.</summary>
    /// <param name="index">Position in posting order.</param>
    /// <returns><see langword="true"/> when something was removed.</returns>
    public bool RemoveAt(int index)
    {
        if ((uint)index >= (uint)_notes.Count)
        {
            return false;
        }

        _notes.RemoveAt(index);
        return true;
    }

    /// <summary>Replaces the recipients of one note, which is what a partial removal does.</summary>
    /// <param name="index">Position in posting order.</param>
    /// <param name="to">New recipient list.</param>
    /// <returns><see langword="true"/> when the note was found.</returns>
    public bool ReplaceRecipients(int index, string to)
    {
        if ((uint)index >= (uint)_notes.Count)
        {
            return false;
        }

        _notes[index] = _notes[index] with { To = to };
        return true;
    }

    /// <summary>Empties the board.</summary>
    public void Clear() => _notes.Clear();
}
