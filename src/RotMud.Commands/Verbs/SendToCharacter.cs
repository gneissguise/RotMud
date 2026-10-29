using RotMud.Commands.Interp;
using RotMud.Core.Domain;

namespace RotMud.Commands.Verbs;

/// <summary>
/// The <c>send_to_char</c> funnel: every verb writes through these helpers so no
/// output can bypass the recipient's colour handling.
/// </summary>
/// <remarks>
/// <para>
/// The helpers deliberately do not resolve colour. The sink implementation in
/// <c>RotMud.Server</c> reaches <c>PromptWriter</c>, which already applies
/// <c>PLR_COLOUR</c>, <c>ch-&gt;color</c>, and the brace-token to SGR transform
/// per recipient. Per-channel overrides stay that far down too.
/// </para>
/// <para>
/// Sentence assembly for the room goes through <see cref="Act"/>, which owns the
/// <c>$n</c>/<c>$N</c> token expansion. These helpers are the direct
/// <c>send_to_char</c> path that verbs use for the actor's own messages.
/// </para>
/// </remarks>
public static class SendToCharacter
{
    /// <summary>Writes text to the acting character with no terminator.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="text">Text with ROT brace tokens.</param>
    public static void Write(in CommandContext context, ReadOnlySpan<char> text) =>
        context.Sink.Send(context.Character, text);

    /// <summary>Writes text to one character with no terminator.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="target">Recipient.</param>
    /// <param name="text">Text with ROT brace tokens.</param>
    public static void Write(in CommandContext context, Character target, ReadOnlySpan<char> text) =>
        context.Sink.Send(target, text);

    /// <summary>Writes a line to the acting character.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="text">Text with ROT brace tokens.</param>
    public static void WriteLine(in CommandContext context, ReadOnlySpan<char> text) =>
        context.Sink.SendLine(context.Character, text);

    /// <summary>Writes a line to one character.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="target">Recipient.</param>
    /// <param name="text">Text with ROT brace tokens.</param>
    public static void WriteLine(in CommandContext context, Character target, ReadOnlySpan<char> text) =>
        context.Sink.SendLine(target, text);

    /// <summary>Writes a lone line break to the acting character.</summary>
    /// <param name="context">Command context.</param>
    public static void WriteBreak(in CommandContext context) =>
        context.Sink.Send(context.Character, "\n\r");

    /// <summary>Writes a lone line break to one character.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="target">Recipient.</param>
    public static void WriteBreak(in CommandContext context, Character target) =>
        context.Sink.Send(target, "\n\r");

    /// <summary>
    /// How one character is named to another: the short description for a mobile,
    /// the keyword name for a player, matching <c>PERS</c>.
    /// </summary>
    /// <param name="target">Character being named.</param>
    /// <returns>Text to show in a sentence.</returns>
    public static string Pers(Character target) =>
        target.IsNpc ? target.ShortDescription : target.Name;
}
