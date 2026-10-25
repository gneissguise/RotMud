namespace RotMud.Server.Net;

/// <summary>
/// Executes a command for a character that is in play.
/// </summary>
/// <remarks>
/// Phase 4 supplies the real implementation,
/// <c>RotMud.Commands.Interp.Interpreter</c>, which owns the ordered command
/// table and prefix matching. Keeping the seam here means the transport does not
/// need to change when that lands.
/// </remarks>
public interface ICommandExecutor
{
    /// <summary>Runs one command on the pulse thread.</summary>
    /// <param name="session">Session that sent the command.</param>
    /// <param name="command">Canonical command line, without its terminator.</param>
    void Execute(DescriptorData session, ReadOnlySpan<char> command);
}
