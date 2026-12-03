using RotMud.Commands.Interp;
using RotMud.Core.Domain;
using RotMud.Core.Domain.Notes;

namespace RotMud.Benchmarks;

/// <summary>
/// A command sink that discards every line, so a benchmark can cross the real command boundary
/// without a socket or a recording buffer.
/// </summary>
internal sealed class BenchmarkSink : ICommandSink
{
    /// <summary>The one instance every benchmark shares. The sink holds no state.</summary>
    public static BenchmarkSink Instance { get; } = new();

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
