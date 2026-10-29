namespace RotMud.Commands.Interp;

/// <summary>
/// A command implementation, the <c>DO_FUN</c> equivalent of
/// <c>merc.h:168</c>.
/// </summary>
/// <param name="context">Acting character, world, and text sink.</param>
/// <param name="argument">
/// Remainder of the line after the command word, with leading whitespace
/// removed and the caller's capitalisation preserved, matching <c>interpret</c>.
/// </param>
public delegate void CommandHandler(in CommandContext context, ReadOnlySpan<char> argument);
