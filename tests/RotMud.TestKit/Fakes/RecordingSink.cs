using RotMud.Commands.Interp;
using RotMud.Core.Domain;
using RotMud.Core.Domain.Notes;
using RotMud.Core.Flags;

namespace RotMud.TestKit;

/// An <see cref="ICommandSink"/> that records what each character was sent, so
/// command tests can assert on text without a connection.
/// </summary>
public sealed class RecordingSink : ICommandSink
{
    private readonly List<(Character Target, string Text, bool Line)> _writes = [];

    /// <summary>Every write in order.</summary>
    public IReadOnlyList<(Character Target, string Text, bool Line)> Writes => _writes;

    /// <summary>Characters whose sessions were asked to close, in order.</summary>
    public List<Character> ClosedSessions { get; } = [];

    /// <summary>Characters handed to the persistence hook, in order.</summary>
    public List<Character> SavedCharacters { get; } = [];

    /// <summary>Characters whose stored record was queued for removal, in order.</summary>
    public List<Character> DeletedCharacters { get; } = [];

    /// <summary>All text written to any character, with line breaks normalized to <c>\n</c>.</summary>
    public string Text => string.Concat(_writes.Select(write => write.Line ? write.Text + "\n" : write.Text));

    /// <inheritdoc />
    public void Send(Character target, ReadOnlySpan<char> text) =>
        _writes.Add((target, text.ToString(), false));

    /// <inheritdoc />
    public void SendLine(Character target, ReadOnlySpan<char> text) =>
        _writes.Add((target, text.ToString(), true));

    /// <inheritdoc />
    public void CloseSession(Character target) => ClosedSessions.Add(target);

    /// <inheritdoc />
    public void SaveCharacter(Character target) => SavedCharacters.Add(target);

    /// <inheritdoc />
    public void DeleteCharacter(Character target) => DeletedCharacters.Add(target);

    /// <summary>How many times a board write was queued.</summary>
    public int BoardSaves { get; private set; }

    /// <summary>Report lines filed through the sink, in order.</summary>
    public List<(string Channel, string Author, string Text)> Reports { get; } = [];

    /// <inheritdoc />
    public void SaveBoards(NoteBook book) => BoardSaves++;

    /// <summary>How many times a roster write was queued.</summary>
    public int WizardSaves { get; private set; }

    /// <inheritdoc />
    public void SaveWizards(WizList roster) => WizardSaves++;

    /// <inheritdoc />
    public void LogReport(ReadOnlySpan<char> channel, Character author, ReadOnlySpan<char> text) =>
        Reports.Add((channel.ToString(), author.Name, text.ToString()));

    /// <summary>Lines copied to a snooper, in order.</summary>
    public List<(Character Target, string Line)> Snooped { get; } = [];

    /// <summary>Lines written to the server log, in order.</summary>
    public List<(Character Author, string Line)> LoggedCommands { get; } = [];

    /// <inheritdoc />
    public void SnoopLine(Character target, ReadOnlySpan<char> line) =>
        Snooped.Add((target, line.ToString()));

    /// <inheritdoc />
    public void LogCommand(Character author, ReadOnlySpan<char> line) =>
        LoggedCommands.Add((author, line.ToString()));

    /// <summary>Characters whose text was handed to the pager, in order.</summary>
    public List<Character> Paged { get; } = [];

    /// <inheritdoc />
    public void Page(Character target, ReadOnlySpan<char> text)
    {
        Paged.Add(target);
        _writes.Add((target, text.ToString(), false));
    }

    /// <summary>Whether the sink pretends to have a credential store behind it.</summary>
    public bool HasCredentialStore { get; set; }

    /// <summary>Characters who asked to change their password, in order.</summary>
    public List<Character> PasswordChanges { get; } = [];

    /// <inheritdoc />
    public bool BeginPasswordChange(Character target)
    {
        PasswordChanges.Add(target);
        return HasCredentialStore;
    }

    /// <summary>Forgets every write, so one test can assert on a second command's output.</summary>
    public void Reset()
    {
        _writes.Clear();
        Paged.Clear();
    }

    /// <summary>All text written to one character.</summary>
    /// <param name="target">Character to filter on.</param>
    /// <returns>Concatenated text.</returns>
    public string TextFor(Character target) =>
        string.Concat(_writes
            .Where(write => ReferenceEquals(write.Target, target))
            .Select(write => write.Line ? write.Text + "\n" : write.Text));
}
