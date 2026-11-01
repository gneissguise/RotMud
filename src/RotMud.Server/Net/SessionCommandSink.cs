using Microsoft.Extensions.Logging;
using RotMud.Commands.Interp;
using RotMud.Core.Domain;
using RotMud.Core.Domain.Notes;
using RotMud.Core.Serialization;
using RotMud.Server.Persistence;

namespace RotMud.Server.Net;

/// <summary>
/// Routes command output to the recipient's connection.
/// </summary>
/// <remarks>
/// <para>
/// This is the boundary the command layer cannot cross on its own: commands live
/// in <c>RotMud.Commands</c> and may not reference the transport, so they emit
/// text here and the writer that owns the connection buffer decides how it is
/// staged, encoded, and coloured.
/// </para>
/// <para>
/// Text aimed at a character with no live session is dropped, mirroring
/// <c>send_to_char</c> returning early on a null descriptor. Everything runs on
/// the pulse thread.
/// </para>
/// </remarks>
public sealed class SessionCommandSink : ICommandSink
{
    private readonly SessionRegistry _sessions;
    private readonly PromptWriter _writer;
    private readonly CharacterSaver _saver;
    private readonly CharacterDeleter _deleter;
    private readonly BoardSaver _boards;
    private readonly Pager? _pager;
    private readonly PasswordFlow? _passwords;
    private readonly ILogger<SessionCommandSink>? _logger;

    /// <summary>Creates the sink.</summary>
    /// <param name="sessions">Session index, used to find a recipient's connection.</param>
    /// <param name="writer">Output writer.</param>
    /// <param name="saver">Persistence queue for <c>save</c> and <c>quit</c>.</param>
    /// <param name="deleter">Persistence queue for <c>delete</c>.</param>
    /// <param name="boards">Persistence queue for the note boards and report lines.</param>
    /// <param name="pager">
    /// Listing pager behind <c>help</c> and the other long reports, or null when the sink has no
    /// session behind it, in which case text is sent unpaged.
    /// </param>
    /// <param name="passwords">
    /// Masked credential exchange behind <c>password</c>, or null when there is no credential
    /// store, in which case the verb says so.
    /// </param>
    /// <param name="logger">Server log, or null to drop logged command lines.</param>
    /// <exception cref="ArgumentNullException">A required argument is null.</exception>
    public SessionCommandSink(
        SessionRegistry sessions,
        PromptWriter writer,
        CharacterSaver saver,
        CharacterDeleter deleter,
        BoardSaver boards,
        Pager? pager = null,
        PasswordFlow? passwords = null,
        ILogger<SessionCommandSink>? logger = null)
    {
        ArgumentNullException.ThrowIfNull(sessions);
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(saver);
        ArgumentNullException.ThrowIfNull(deleter);
        ArgumentNullException.ThrowIfNull(boards);

        _sessions = sessions;
        _writer = writer;
        _saver = saver;
        _deleter = deleter;
        _boards = boards;
        _pager = pager;
        _passwords = passwords;
        _logger = logger;
    }

    /// <inheritdoc />
    public void Send(Character target, ReadOnlySpan<char> text)
    {
        ArgumentNullException.ThrowIfNull(target);

        if (_sessions.TryGetByCharacter(target.Id, out DescriptorData session))
        {
            _writer.WriteText(session, text);
        }
    }

    /// <inheritdoc />
    public void SendLine(Character target, ReadOnlySpan<char> text)
    {
        ArgumentNullException.ThrowIfNull(target);

        if (_sessions.TryGetByCharacter(target.Id, out DescriptorData session))
        {
            _writer.WriteLine(session, text);
        }
    }

    /// <inheritdoc />
    public void CloseSession(Character target)
    {
        ArgumentNullException.ThrowIfNull(target);

        if (!_sessions.TryGetByCharacter(target.Id, out DescriptorData session))
        {
            return;
        }

        // Commit the farewell before the transport closes: the normal pulse flush
        // would otherwise race the receive-loop teardown.
        _writer.Commit(session);
        session.RequestClose(WebSocketCloseCode.Normal);
    }

    /// <inheritdoc />
    public void SaveCharacter(Character target)
    {
        ArgumentNullException.ThrowIfNull(target);

        // The snapshot is taken here, on the pulse thread, where the character's
        // state is coherent; the worker writes it in the background.
        _saver.Save(target);
    }

    /// <inheritdoc />
    public void DeleteCharacter(Character target)
    {
        ArgumentNullException.ThrowIfNull(target);

        // Only the key is queued: the row itself is dropped by the background worker.
        _deleter.Delete(CharacterSaveData.NormalizeName(target.Name));
    }

    /// <inheritdoc />
    public void SaveBoards(NoteBook book) => _boards.Save(book);

    /// <inheritdoc />
    public void SaveWizards(WizList roster) => _boards.SaveWizards(roster);

    /// <inheritdoc />
    public void LogReport(ReadOnlySpan<char> channel, Character author, ReadOnlySpan<char> text)
    {
        ArgumentNullException.ThrowIfNull(author);

        _boards.LogReport(channel.ToString(), author.Name, text.ToString());
    }

    /// <inheritdoc />
    public void SnoopLine(Character target, ReadOnlySpan<char> line)
    {
        ArgumentNullException.ThrowIfNull(target);

        if (!_sessions.TryGetByCharacter(target.Id, out DescriptorData session)
            || session.SnoopBy is not DescriptorData reader
            || reader.IsClosed)
        {
            return;
        }

        _writer.WriteText(reader, "% ");
        _writer.WriteText(reader, line);
        _writer.WriteLine(reader, "");
    }

    /// <inheritdoc />
    public void LogCommand(Character author, ReadOnlySpan<char> line)
    {
        ArgumentNullException.ThrowIfNull(author);

        _logger?.LogInformation("Log {Author}: {Line}", author.Name, line.ToString());
    }

    /// <inheritdoc />
    public void Page(Character target, ReadOnlySpan<char> text)
    {
        ArgumentNullException.ThrowIfNull(target);

        if (!_sessions.TryGetByCharacter(target.Id, out DescriptorData session))
        {
            return;
        }

        if (_pager is null)
        {
            _writer.WriteText(session, text);
            return;
        }

        _pager.Page(session, text);
    }

    /// <inheritdoc />
    public bool BeginPasswordChange(Character target)
    {
        ArgumentNullException.ThrowIfNull(target);

        return _passwords is not null
            && _sessions.TryGetByCharacter(target.Id, out DescriptorData session)
            && _passwords.Begin(session);
    }
}