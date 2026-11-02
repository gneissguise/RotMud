// Ported from RoT 1.4 (ROT1_4Src/src/mob_prog.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

namespace RotMud.Core.Domain;

/// <summary>
/// The ambient state one MobProg invocation runs against, which is
/// <c>program_flow</c>'s argument list plus the pieces the C reached through globals.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// The C interpreter takes <c>(pvnum, source, mob, ch, arg1, arg2)</c> and reads the rest of
/// what a statement needs from the engine: the mobile's room, and <c>number_percent()</c> for
/// the <c>rand</c> check. This record is the same set in one place, so a compiled program
/// receives everything it may touch as a parameter instead of reaching for a global. Nothing
/// here is a command: the statement library (<c>mpecho</c>, <c>mpkill</c>, and the rest of
/// <c>mob_cmds.c</c>) arrives with 5.7 and is not part of this type.
/// </para>
/// <para>
/// It is a record rather than a class so a nested call can copy it: <c>mpcall</c> re-enters a
/// program with a different argument while every other field stays as it was, which is
/// <c>context with { Argument = ... }</c>.
/// </para>
/// <para>
/// The program's own vnum is deliberately absent. It belongs to the delegate rather than to the
/// invocation, because a diagnostic needs it before the program runs and nothing inside the
/// program can change it.
/// </para>
/// </remarks>
public sealed record ProgContext
{
    /// <summary>
    /// The mobile the program belongs to, the <c>mob</c> parameter of <c>program_flow</c> and
    /// the <c>ch</c> of every statement in <c>mob_cmds.c</c>.
    /// </summary>
    public required Character Character { get; init; }

    /// <summary>
    /// The character the program acts on, the <c>ch</c> argument of <c>program_flow</c>, or null
    /// for a trigger that carries no character such as <c>random</c> or <c>delay</c>.
    /// </summary>
    /// <remarks>
    /// For most triggers this is the character that fired it, so it is what the <c>$n</c> and
    /// <c>$N</c> substitutions read, and what the statements that take a target resolve against
    /// when they are given no name. A <c>give</c> trigger is the exception: the giver arrives
    /// here and the object is the trigger's argument.
    /// </remarks>
    public Character? Victim { get; init; }

    /// <summary>
    /// The room the mobile is standing in when the program starts, or null when it has been
    /// extracted.
    /// </summary>
    /// <remarks>
    /// Captured once at invocation rather than read through <see cref="Character.InRoom"/> on
    /// each statement, because a statement such as <c>mpgoto</c> moves the mobile and the rest
    /// of the program keeps speaking to the room it started in.
    /// </remarks>
    public Room? Room { get; init; }

    /// <summary>
    /// The trigger's argument text, the <c>argument</c> the C hands a statement.
    /// </summary>
    /// <remarks>
    /// Held as the raw string rather than a token list: a statement splits it with the same
    /// <c>one_argument</c> rules a player's line gets, so <c>$i</c> and a typed command behave
    /// identically. Empty for a trigger that carries no text.
    /// </remarks>
    public string Argument { get; init; } = "";

    /// <summary>
    /// Gameplay generator, which is what <c>rand</c> and <c>number_percent</c> draw from.
    /// </summary>
    /// <remarks>
    /// Defaults to <see cref="Random.Shared"/> because the checks are gameplay dice rather than
    /// security material, and a test passes a seeded one so a program's branch is reproducible.
    /// Secrets never come from here: those go through
    /// <see cref="System.Security.Cryptography.RandomNumberGenerator"/>.
    /// </remarks>
    public Random Generator { get; init; } = Random.Shared;
}
