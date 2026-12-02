// Ported from RoT 1.4 (rot14-src/src/fight.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Interp;

namespace RotMud.Commands.Combat;

/// <summary>
/// The skill verbs of <c>cmd_table</c> that land in <c>Fight.Skills.cs</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// Each wrapper exists only because the command table wants a static delegate and the skill
/// needs the running fight. The engine is rebuilt from the context, which is what
/// <c>KillCommand</c> does too, and costs three field copies.
/// </para>
/// </remarks>
public static class SkillCommands
{
    /// <summary>Runs <c>backstab</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Target keyword list.</param>
    public static void Backstab(in CommandContext context, ReadOnlySpan<char> argument) =>
        Engine(context).Backstab(context.Character, argument);

    /// <summary>Runs <c>bash</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Target keyword list, or empty for the current opponent.</param>
    public static void Bash(in CommandContext context, ReadOnlySpan<char> argument) =>
        Engine(context).Bash(context.Character, argument);

    /// <summary>Runs <c>berserk</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored.</param>
    public static void Berserk(in CommandContext context, ReadOnlySpan<char> argument) =>
        Engine(context).Berserk(context.Character, argument);

    /// <summary>Runs <c>circle</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored.</param>
    public static void Circle(in CommandContext context, ReadOnlySpan<char> argument) =>
        Engine(context).Circle(context.Character, argument);

    /// <summary>Runs <c>dirt</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Target keyword list, or empty for the current opponent.</param>
    public static void Dirt(in CommandContext context, ReadOnlySpan<char> argument) =>
        Engine(context).Dirt(context.Character, argument);

    /// <summary>Runs <c>disarm</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored.</param>
    public static void Disarm(in CommandContext context, ReadOnlySpan<char> argument) =>
        Engine(context).Disarm(context.Character, argument);

    /// <summary>Runs <c>feed</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored; the source only ever bites the current opponent.</param>
    public static void Feed(in CommandContext context, ReadOnlySpan<char> argument) =>
        Engine(context).Feed(context.Character, argument);

    /// <summary>Runs <c>gouge</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Target keyword list, or empty for the current opponent.</param>
    public static void Gouge(in CommandContext context, ReadOnlySpan<char> argument) =>
        Engine(context).Gouge(context.Character, argument);

    /// <summary>Runs <c>kick</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored.</param>
    public static void Kick(in CommandContext context, ReadOnlySpan<char> argument) =>
        Engine(context).Kick(context.Character, argument);

    /// <summary>Runs <c>rescue</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Name of the character to pull out of a fight.</param>
    public static void Rescue(in CommandContext context, ReadOnlySpan<char> argument) =>
        Engine(context).Rescue(context.Character, argument);

    /// <summary>Runs <c>trip</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Target keyword list, or empty for the current opponent.</param>
    public static void Trip(in CommandContext context, ReadOnlySpan<char> argument) =>
        Engine(context).Trip(context.Character, argument);

    private static Fight Engine(in CommandContext context) =>
        new(context.World, context.Sink, context.Generator);
}
