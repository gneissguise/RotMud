using RotMud.Core.Domain;

namespace RotMud.Server.Net;

/// <summary>
/// Phase 3 stand-in for the command interpreter. It answers <c>look</c> with the
/// room description and everything else with ROT's <c>Huh?</c> line, so the
/// transport can be exercised end to end before the command table exists.
/// </summary>
public sealed class PlaceholderCommandExecutor : ICommandExecutor
{
    private readonly PromptWriter _writer;

    /// <summary>Creates the executor.</summary>
    /// <param name="writer">Writer used for output.</param>
    public PlaceholderCommandExecutor(PromptWriter writer)
    {
        ArgumentNullException.ThrowIfNull(writer);

        _writer = writer;
    }

    /// <inheritdoc/>
    public void Execute(DescriptorData session, ReadOnlySpan<char> command)
    {
        ArgumentNullException.ThrowIfNull(session);

        Character? character = session.Character;

        if (character is null)
        {
            return;
        }

        if (IsLook(command))
        {
            RoomDescriber.WriteLook(session, _writer, character);
            return;
        }

        _writer.WriteLine(session, "Huh?");
    }

    private static bool IsLook(ReadOnlySpan<char> command)
    {
        ReadOnlySpan<char> trimmed = command.Trim();

        return trimmed.Equals("look", StringComparison.OrdinalIgnoreCase)
            || trimmed.Equals("l", StringComparison.OrdinalIgnoreCase);
    }
}
