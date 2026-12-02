// Ported from RoT 1.4 (rot14-src/src/string.c and rot14-src/src/olc.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using System.Text;
using RotMud.Commands.Interp;
using RotMud.Commands.Verbs;

namespace RotMud.Commands.Olc;

/// <summary>
/// The multi-line string being edited, the source's <c>d-&gt;pString</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// The C holds a <c>char **</c> into whatever field is being edited, so every keystroke
/// writes the field directly. The port holds the text and a store callback instead, and
/// calls it whenever the text changes: entering the editor clears the field, each accepted
/// line appends to it, and <c>.c</c>, <c>.r</c>, and <c>.f</c> rewrite it. That keeps the
/// source's observable behaviour, which is that an abandoned edit leaves the field empty
/// rather than untouched.
/// </para>
/// </remarks>
public sealed class StringEditor
{
    private readonly StringBuilder _text = new();
    private readonly Action<string> _store;

    /// <summary>Creates an editor over the field it writes back.</summary>
    /// <param name="initial">Text to start from, which <c>string_append</c> keeps.</param>
    /// <param name="store">Callback that receives the text every time it changes.</param>
    /// <exception cref="ArgumentNullException">The callback is null.</exception>
    public StringEditor(string initial, Action<string> store)
    {
        ArgumentNullException.ThrowIfNull(store);

        _store = store;
        _text.Append(initial);
    }

    /// <summary>Current text.</summary>
    public string Text => _text.ToString();

    /// <summary>How many characters are in the buffer.</summary>
    public int Length => _text.Length;

    /// <summary>Empties the buffer, the <c>.c</c> dot command.</summary>
    public void Clear()
    {
        _text.Clear();
        Store();
    }

    /// <summary>
    /// Appends one accepted line and its break, the tail of <c>string_add</c>.
    /// </summary>
    /// <param name="line">Line as typed, already tilde-smashed.</param>
    public void Append(ReadOnlySpan<char> line)
    {
        _text.Append(line);
        _text.Append('\n');
        _text.Append('\r');
        Store();
    }

    /// <summary>Replaces the buffer, the <c>.r</c> and <c>.f</c> dot commands.</summary>
    /// <param name="text">New contents.</param>
    public void Replace(string text)
    {
        _text.Clear();
        _text.Append(text);
        Store();
    }

    private void Store() => _store(Text);
}

/// <summary>
/// The three entry points and the interpreter of the source's string editor
/// (<c>string_edit</c>, <c>string_append</c>, and <c>string_add</c>).
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// The line arrives here before the command interpreter, because the source checks
/// <c>d-&gt;pString</c> ahead of <c>run_olc_editor</c>. Nothing typed while a description is
/// being edited can reach a game command, which is why <c>@</c> on a line of its own is the
/// only way out.
/// </para>
/// <para>
/// One source quirk is kept: <c>string_add</c> calls <c>smash_tilde</c> before it tests the
/// first character for <c>~</c>, so the tilde terminator the banner advertises can never
/// fire. Only <c>@</c> ends a capture in ROT 1.4, and a typed <c>~</c> becomes a hyphen in the
/// text, which is exactly what this port does.
/// </para>
/// </remarks>
public static class StringEditorCommands
{
    /// <summary>Longest text the editor keeps, four short of <c>MAX_STRING_LENGTH</c>.</summary>
    private const int LengthLimit = OlcText.MaxStringLength - 4;

    /// <summary>Puts a character into edit mode with an empty string, the <c>string_edit</c> port.</summary>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="context">Command context.</param>
    /// <param name="store">Callback that receives the finished text.</param>
    public static void Edit(OlcSession session, in CommandContext context, Action<string> store)
    {
        SendToCharacter.Write(context,
            "-========- Entering EDIT Mode -=========-\n\r"
            + "    Type .h on a new line for help\n\r"
            + " Terminate with a ~ or @ on a blank line.\n\r"
            + "-=======================================-\n\r");

        StringEditor editor = new("", store);
        session.BeginTextEdit(editor);
        editor.Clear();
    }

    /// <summary>
    /// Puts a character into append mode over an existing string, the <c>string_append</c> port.
    /// </summary>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="context">Command context.</param>
    /// <param name="initial">Text to append to.</param>
    /// <param name="store">Callback that receives the finished text.</param>
    public static void Append(OlcSession session, in CommandContext context, string initial, Action<string> store)
    {
        SendToCharacter.Write(context,
            "-=======- Entering APPEND Mode -========-\n\r"
            + "    Type .h on a new line for help\n\r"
            + " Terminate with a ~ or @ on a blank line.\n\r"
            + "-=======================================-\n\r");

        session.BeginTextEdit(new StringEditor(initial, store));

        if (initial.Length > 0)
        {
            SendToCharacter.Write(context, initial);

            if (initial[^1] != '\r')
            {
                SendToCharacter.Write(context, "\n\r");
            }
        }
    }

    /// <summary>Interprets one line of a string edit, the <c>string_add</c> port.</summary>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="context">Command context.</param>
    /// <param name="line">Line as typed.</param>
    public static void Add(OlcSession session, in CommandContext context, ReadOnlySpan<char> line)
    {
        if (session.Text is not StringEditor editor)
        {
            return;
        }

        ReadOnlySpan<char> text = SmashTilde(line);

        if (!text.IsEmpty && text[0] == '.')
        {
            OnDotCommand(editor, context, text);
            return;
        }

        if (!text.IsEmpty && text[0] is '~' or '@')
        {
            session.EndTextEdit();
            return;
        }

        if (editor.Length + text.Length >= LengthLimit)
        {
            SendToCharacter.WriteLine(context, "String too long, last line skipped.");
            session.EndTextEdit();
            return;
        }

        editor.Append(text);
    }

    /// <summary>Handles one <c>.</c> command inside a string edit.</summary>
    /// <param name="editor">Editor being driven.</param>
    /// <param name="context">Command context.</param>
    /// <param name="line">Line as typed, starting with the dot.</param>
    private static void OnDotCommand(StringEditor editor, in CommandContext context, ReadOnlySpan<char> line)
    {
        ReadOnlySpan<char> rest = OlcText.FirstArgument(line, out ReadOnlySpan<char> command);
        rest = OlcText.FirstArgument(rest, out ReadOnlySpan<char> oldText);
        OlcText.FirstArgument(rest, out ReadOnlySpan<char> newText);

        if (command.SequenceEqual(".c"))
        {
            SendToCharacter.WriteLine(context, "String cleared.");
            editor.Clear();
            return;
        }

        if (command.SequenceEqual(".s"))
        {
            SendToCharacter.Write(context, "String so far:\n\r");
            SendToCharacter.Write(context, editor.Text);
            return;
        }

        if (command.SequenceEqual(".r"))
        {
            if (oldText.IsEmpty)
            {
                SendToCharacter.WriteLine(context, "usage:  .r \"old string\" \"new string\"");
                return;
            }

            editor.Replace(OlcText.Replace(editor.Text, oldText, SmashTilde(newText)));
            SendToCharacter.WriteLine(context, $"'{oldText.ToString()}' replaced with '{newText.ToString()}'.");
            return;
        }

        if (command.SequenceEqual(".f"))
        {
            editor.Replace(OlcText.Format(editor.Text));
            SendToCharacter.WriteLine(context, "String formatted.");
            return;
        }

        if (command.SequenceEqual(".h"))
        {
            SendToCharacter.Write(context,
                "Sedit help (commands on blank line):   \n\r"
                + ".r 'old' 'new'   - replace a substring \n\r"
                + "                   (requires '', \"\") \n\r"
                + ".h               - get help (this info)\n\r"
                + ".s               - show string so far  \n\r"
                + ".f               - (word wrap) string  \n\r"
                + ".c               - clear string so far \n\r"
                + "@                - end string          \n\r");
            return;
        }

        SendToCharacter.WriteLine(context, "SEdit:  Invalid dot command.");
    }

    /// <summary>Replaces a tilde with a hyphen, the <c>smash_tilde</c> port.</summary>
    /// <param name="line">Line to clean.</param>
    /// <returns>The line, unchanged when it carries no tilde.</returns>
    private static ReadOnlySpan<char> SmashTilde(ReadOnlySpan<char> line)
    {
        if (line.IndexOf('~') >= 0)
        {
            // The interpreter owns this rewrite for game lines; a description line has to do
            // its own because it never reaches the interpreter.
            char[] buffer = line.ToArray();

            for (int index = 0; index < buffer.Length; index++)
            {
                if (buffer[index] == '~')
                {
                    buffer[index] = '-';
                }
            }

            return buffer;
        }

        return line;
    }
}
