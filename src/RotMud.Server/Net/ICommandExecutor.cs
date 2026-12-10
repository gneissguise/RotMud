using RotMud.Commands.Interp;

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
    /// <summary>
    /// The host capabilities the executor gives every context it builds.
    /// </summary>
    /// <remarks>
    /// The router reads this once when it builds the route context, and the executor uses the
    /// same value for a line it runs itself. A stand-in has none, which is the unit-test case.
    /// </remarks>
    CommandServices Services => CommandServices.None;

    /// <summary>Runs one command on the pulse thread.</summary>
    /// <param name="session">Session that sent the command.</param>
    /// <param name="command">Canonical command line, without its terminator.</param>
    void Execute(DescriptorData session, ReadOnlySpan<char> command);

    /// <summary>
    /// Runs one line the way a second <c>interpret</c> call does: no prefix or alias rewrite.
    /// </summary>
    /// <param name="session">Session that sent the command.</param>
    /// <param name="command">Canonical command line, without its terminator.</param>
    /// <remarks>
    /// An OLC editor body in the source ends in <c>interpret(ch, arg)</c>, and
    /// <c>substitute_alias</c> is never called on a line that reached an editor, so an alias
    /// does not expand inside one. The default forwards to <see cref="Execute(DescriptorData, ReadOnlySpan{char})"/>, which is
    /// the right answer for a stand-in that has no aliases to expand.
    /// </remarks>
    void ExecuteLiteral(DescriptorData session, ReadOnlySpan<char> command) => Execute(session, command);

    /// <summary>Runs one command through a context the router already built.</summary>
    /// <param name="context">Context for this dispatch.</param>
    /// <param name="command">Canonical command line, without its terminator.</param>
    void Execute(in CommandContext context, ReadOnlySpan<char> command);

    /// <summary>Runs one line through a context without alias or prefix rewriting.</summary>
    /// <param name="context">Context for this dispatch.</param>
    /// <param name="command">Canonical command line, without its terminator.</param>
    void ExecuteLiteral(in CommandContext context, ReadOnlySpan<char> command) =>
        Execute(context, command);
}
