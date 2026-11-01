using RotMud.Core.Domain;
using RotMud.Core.Domain.Notes;

namespace RotMud.Commands.Interp;

/// <summary>
/// The <c>send_to_char</c> equivalent: the only way a command may produce text.
/// </summary>
/// <remarks>
/// <para>
/// The implementation lives in <c>RotMud.Server</c>, because staging, UTF-8
/// encoding, and the brace-token to SGR transform belong to the writer that owns
/// the connection buffer. Commands therefore emit ROT brace tokens such as
/// <c>{S</c> and leave colour resolution to the recipient's writer, which already
/// honours <c>PLR_COLOUR</c> and <c>ch-&gt;color</c>.
/// </para>
/// <para>
/// Every method runs on the pulse thread. A missing session is not an error: the
/// sink drops text for a character that has no descriptor, the way
/// <c>send_to_char</c> returns early on a null <c>desc</c>.
/// </para>
/// </remarks>
public interface ICommandSink
{
    /// <summary>
    /// Writes text to one character with no line terminator, matching
    /// <c>send_to_char</c>.
    /// </summary>
    /// <param name="target">Recipient.</param>
    /// <param name="text">Text with ROT brace tokens.</param>
    void Send(Character target, ReadOnlySpan<char> text);

    /// <summary>
    /// Writes text to one character as its own line, terminating with <c>\n\r</c>
    /// unless the text already ends with a break.
    /// </summary>
    /// <param name="target">Recipient.</param>
    /// <param name="text">Text with ROT brace tokens.</param>
    void SendLine(Character target, ReadOnlySpan<char> text);

    /// <summary>
    /// Ends the connection that owns a character, the way <c>do_quit</c> calls
    /// <c>close_socket</c>.
    /// </summary>
    /// <remarks>
    /// The implementation must commit any text already staged for the character
    /// before asking the transport to close, otherwise a farewell races the
    /// teardown. A character with no live session is a no-op.
    /// </remarks>
    /// <param name="target">Character whose connection should end.</param>
    void CloseSession(Character target);

    /// <summary>
    /// Queues a save of one character, the <c>save_char_obj</c> equivalent.
    /// </summary>
    /// <remarks>
    /// Called on the pulse thread, where the character's state is coherent. The
    /// implementation snapshots the character immediately and performs the write
    /// on a background worker, so a save never blocks the loop. A snapshot is
    /// atomic from the caller's point of view: later mutations do not reach the
    /// row until the next save.
    /// </remarks>
    /// <param name="target">Character to persist.</param>
    void SaveCharacter(Character target);

    /// <summary>
    /// Queues the removal of one character's stored record, the <c>unlink</c> at the end of
    /// <c>do_delete</c>.
    /// </summary>
    /// <remarks>
    /// Called on the pulse thread after the session has been asked to close. The
    /// implementation drops the row on a background worker for the same reason a save is
    /// queued, and a save that arrives afterwards cannot resurrect the character because a
    /// save is an update rather than an insert.
    /// </remarks>
    /// <param name="target">Character whose record should be removed.</param>
    void DeleteCharacter(Character target);

    /// <summary>
    /// Queues a write of every note board, the <c>save_notes</c> equivalent.
    /// </summary>
    /// <remarks>
    /// Called on the pulse thread after a post or a removal. The implementation
    /// snapshots the boards immediately and writes them on a background worker, for
    /// the same reason a character save is queued: no disk I/O on the pulse loop.
    /// </remarks>
    /// <param name="book">Boards to snapshot.</param>
    void SaveBoards(NoteBook book);

    /// <summary>
    /// Appends one line to a staff report file, the <c>append_file</c> behind
    /// <c>bug</c> and <c>typo</c>.
    /// </summary>
    /// <param name="channel">File stem, for example <c>bugs</c> or <c>typos</c>.</param>
    /// <param name="author">Character filing the report.</param>
    /// <param name="text">Report text.</param>
    void LogReport(ReadOnlySpan<char> channel, Character author, ReadOnlySpan<char> text);

    /// <summary>
    /// Copies a typed line to whoever is snooping on the character, the
    /// <c>snoop_by</c> block of the C interpreter.
    /// </summary>
    /// <remarks>
    /// Called for every line the interpreter accepts, before it is dispatched, so the
    /// snooper sees what was typed rather than the effects. A character with no session,
    /// or with nobody snooping, is a no-op.
    /// </remarks>
    /// <param name="target">Character who typed the line.</param>
    /// <param name="line">The line as typed, after substitution.</param>
    void SnoopLine(Character target, ReadOnlySpan<char> line);

    /// <summary>
    /// Queues a write of the immortal roster, the <c>save_wizlist</c> equivalent.
    /// </summary>
    /// <remarks>
    /// Called on the pulse thread after a roster change. The implementation snapshots the
    /// roster immediately and rewrites the file on a background worker, for the same reason a
    /// board save is queued: no disk I/O on the pulse loop.
    /// </remarks>
    /// <param name="roster">Roster to snapshot.</param>
    void SaveWizards(WizList roster);

    /// <summary>
    /// Writes one accepted command line to the server log, the <c>log_string</c> half of the
    /// interpreter's logging block.
    /// </summary>
    /// <param name="author">Character who typed the line.</param>
    /// <param name="line">The line as typed, after substitution.</param>
    void LogCommand(Character author, ReadOnlySpan<char> line);

    /// <summary>
    /// Pages text to one character, the <c>page_to_char</c> equivalent.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A page length of zero, or a recipient with no session, sends the whole text at once, which
    /// is what <c>page_to_char</c> does when <c>ch-&gt;lines</c> is zero. Otherwise the session
    /// holds the rest and hands out one page per empty line, so the paging state belongs to the
    /// descriptor and never to the character.
    /// </para>
    /// <para>
    /// A sink that is not attached to a transport, such as a recording sink in a test, may send
    /// the text straight through.
    /// </para>
    /// </remarks>
    /// <param name="target">Recipient.</param>
    /// <param name="text">Text with ROT brace tokens and one line per break.</param>
    void Page(Character target, ReadOnlySpan<char> text);

    /// <summary>
    /// Starts the masked password change, the exchange behind <c>password</c>.
    /// </summary>
    /// <remarks>
    /// The source reads the old and new passwords off the command line and verifies the old one
    /// with <c>crypt</c>. The port masks both instead, because an Argon2id verification cannot run
    /// on the pulse thread, so the exchange lives on the session and answers the character itself.
    /// </remarks>
    /// <param name="target">Character asking to change their credential.</param>
    /// <returns>
    /// <see langword="true"/> when the exchange started, or <see langword="false"/> when the sink
    /// has no credential store behind it, which is the REPL and unit-test case.
    /// </returns>
    bool BeginPasswordChange(Character target);
}
