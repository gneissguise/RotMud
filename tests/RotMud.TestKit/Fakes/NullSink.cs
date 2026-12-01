using RotMud.Commands.Interp;
using RotMud.Core.Domain;
using RotMud.Core.Domain.Notes;

namespace RotMud.TestKit;

/// <summary>
/// An <see cref="ICommandSink"/> that discards everything, for a case that measures a path rather
/// than reads its text.
/// </summary>
/// <remarks>
/// A recording sink would hold every message a soak produces, so the run would be measuring its own
/// transcript. Every method here is a no-op, which is also the cheapest way to say the case is about
/// the work rather than about the wording.
/// </remarks>
public sealed class NullSink : ICommandSink
{
    /// <inheritdoc />
    public void Send(Character target, ReadOnlySpan<char> text)
    {
    }

    /// <inheritdoc />
    public void SendLine(Character target, ReadOnlySpan<char> text)
    {
    }

    /// <inheritdoc />
    public void CloseSession(Character target)
    {
    }

    /// <inheritdoc />
    public void SaveCharacter(Character target)
    {
    }

    /// <inheritdoc />
    public void DeleteCharacter(Character target)
    {
    }

    /// <inheritdoc />
    public void SaveBoards(NoteBook book)
    {
    }

    /// <inheritdoc />
    public void LogReport(ReadOnlySpan<char> channel, Character author, ReadOnlySpan<char> text)
    {
    }

    /// <inheritdoc />
    public void SnoopLine(Character target, ReadOnlySpan<char> line)
    {
    }

    /// <inheritdoc />
    public void SaveWizards(WizList roster)
    {
    }

    /// <inheritdoc />
    public void LogCommand(Character author, ReadOnlySpan<char> line)
    {
    }

    /// <inheritdoc />
    public void Page(Character target, ReadOnlySpan<char> text)
    {
    }

    /// <inheritdoc />
    public bool BeginPasswordChange(Character target) => false;
}
