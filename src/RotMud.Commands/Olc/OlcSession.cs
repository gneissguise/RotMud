// Ported from RoT 1.4 (ROT1_4Src/src/olc.c, ROT1_4Src/src/olc.h, and ROT1_4Src/src/comm.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Core.Domain;

namespace RotMud.Commands.Olc;

/// <summary>
/// One connection's OLC state: the editor it has open, the record it is editing, and the
/// string it is capturing. This is the source's <c>DESCRIPTOR_DATA.editor</c>,
/// <c>pEdit</c>, and <c>pString</c> in one object.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// The C keeps one <c>editor</c> per descriptor, not a stack, so the port does too: a second
/// <c>edit</c> while an editor is open replaces it rather than nesting. <c>pEdit</c> is a
/// <c>void *</c> in C and the port stores the record's vnum, because every editor either
/// looks its record up again (the area, object, and mobile editors) or reads the room the
/// character stands in (<c>EDIT_ROOM</c> ignores <c>pEdit</c> entirely).
/// </para>
/// <para>
/// A dropped connection drops its session with it, because the object hangs off the
/// descriptor, which is what makes "a dropped session pops too" true without a teardown hook.
/// </para>
/// </remarks>
public sealed class OlcSession
{
    /// <summary>The editor this connection has open, or <see cref="OlcState.None"/>.</summary>
    public OlcState State { get; private set; }

    /// <summary>
    /// Vnum of the record being edited, the source's <c>pEdit-&gt;vnum</c>. A room editor
    /// reports the character's current room instead, and
    /// <see cref="TryGetEditorVnum"/> knows that.
    /// </summary>
    public int TargetVnum { get; private set; }

    /// <summary>The string being captured, or null when no string edit is in progress.</summary>
    public StringEditor? Text { get; private set; }

    /// <summary>Whether an editor is open.</summary>
    public bool IsEditing => State != OlcState.None;

    /// <summary>Whether a description is being captured.</summary>
    public bool IsEditingText => Text is not null;

    /// <summary>The editor's short name, the <c>olc_ed_name</c> port.</summary>
    /// <remarks>A descriptor with nothing open reports a single space, not an empty string.</remarks>
    public string EditorName => OlcNames.Of(State);

    /// <summary>Opens an editor on one record, the tail of the five <c>do_*edit</c> entry points.</summary>
    /// <param name="state">Editor to open.</param>
    /// <param name="targetVnum">Vnum of the record it edits.</param>
    public void Open(OlcState state, int targetVnum)
    {
        State = state;
        TargetVnum = targetVnum;
    }

    /// <summary>Closes the editor, the <c>edit_done</c> port.</summary>
    /// <remarks>
    /// <c>edit_done</c> clears <c>pEdit</c> and <c>editor</c> and leaves <c>pString</c> alone,
    /// which cannot matter in practice: a line typed while <c>pString</c> is set goes to the
    /// string editor, so <c>done</c> never reaches an editor with a capture open.
    /// </remarks>
    public void Close()
    {
        State = OlcState.None;
        TargetVnum = 0;
    }

    /// <summary>Starts capturing a description, the <c>d-&gt;pString = pString</c> assignment.</summary>
    /// <param name="editor">Editor that owns the text.</param>
    public void BeginTextEdit(StringEditor editor)
    {
        ArgumentNullException.ThrowIfNull(editor);

        Text = editor;
    }

    /// <summary>Ends the capture, the <c>d-&gt;pString = NULL</c> assignment.</summary>
    public void EndTextEdit() => Text = null;

    /// <summary>
    /// The vnum the prompt's <c>%R</c> token prints, the <c>olc_ed_vnum</c> port.
    /// </summary>
    /// <param name="character">Character whose room a room editor reports.</param>
    /// <param name="vnum">Vnum of the record being edited.</param>
    /// <returns><see langword="false"/> when no editor is open.</returns>
    /// <remarks>
    /// <c>EDIT_ROOM</c> reads <c>ch-&gt;in_room</c> rather than <c>pEdit</c>, so a room editor
    /// reports wherever the builder has walked to, which is what makes <c>goto</c> from inside
    /// the editor change the room being edited.
    /// </remarks>
    public bool TryGetEditorVnum(Character character, out int vnum)
    {
        if (State == OlcState.Room)
        {
            vnum = character.InRoom?.Vnum ?? 0;
            return true;
        }

        if (State == OlcState.None)
        {
            vnum = 0;
            return false;
        }

        vnum = TargetVnum;
        return true;
    }
}
