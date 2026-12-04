// Ported from RoT 1.4 (rot14-src/src/mob_prog.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Core.Dice;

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
/// receives everything it may touch as a parameter instead of reaching for a global.
/// </para>
/// <para>
/// The statements themselves are not here. A transpiled program reaches the world through
/// <see cref="Runtime"/>, an <see cref="IProgRuntime"/> the command layer implements, because
/// <c>mpecho</c>, <c>mpkill</c>, and the rest of <c>mob_cmds.c</c> need the interpreter and the
/// descriptors that Core must not know about.
/// </para>
/// <para>
/// It is a <see langword="readonly"/> record struct rather than a class: every invocation would
/// otherwise put one short-lived object on the heap, and the fields are immutable once the trigger
/// builds them. A nested call copies it with <c>context with { Argument = ... }</c>, which is
/// <c>mpcall</c> re-entering a program with a different argument while every other field stays as
/// it was.
/// </para>
/// <para>
/// The runtime takes it by readonly reference at the boundary because it never stores the
/// context; the compiled delegate keeps its <c>Action&lt;ProgContext&gt;</c> shape and copies it
/// once when the host invokes the program.
/// </para>
/// <para>
/// The program's own vnum is deliberately absent. It belongs to the delegate rather than to the
/// invocation, because a diagnostic needs it before the program runs and nothing inside the
/// program can change it.
/// </para>
/// </remarks>
public readonly record struct ProgContext
{
    /// <summary>Builds a context with the trigger defaults; the character is still required.</summary>
    public ProgContext()
    {
    }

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
    /// Defaults to <see cref="GameplayRandom.Shared"/> because the checks are gameplay dice rather than
    /// security material, and a test passes a seeded one so a program's branch is reproducible.
    /// Secrets never come from here: those go through
    /// <see cref="System.Security.Cryptography.RandomNumberGenerator"/>.
    /// </remarks>
    public Random Generator { get; init; } = GameplayRandom.Shared;

    /// <summary>
    /// The trigger's first object argument, the <c>arg1</c> of <c>program_flow</c> and the
    /// <c>$o</c> and <c>$O</c> of an expansion.
    /// </summary>
    /// <remarks>
    /// A <c>give</c> trigger is the only one the shipped corpus can fire with an object, and
    /// <c>mpcall</c> passes two more; a context built for any other trigger leaves both null and
    /// the tokens expand to <c>something</c>, which is what the source does.
    /// </remarks>
    public GameObject? PrimaryObject { get; init; }

    /// <summary>
    /// The trigger's second character argument, the <c>vch</c> of <c>cmd_eval</c> and the
    /// <c>$t</c>, <c>$T</c>, <c>$e</c>, <c>$E</c>, <c>$m</c>, <c>$M</c>, <c>$s</c>, and <c>$S</c>
    /// tokens.
    /// </summary>
    /// <remarks>
    /// The C stores this in the same untyped <c>arg2</c> slot as <see cref="SecondaryObject"/>;
    /// a trigger carries one or the other, never both, so the port types them separately and a
    /// context that has neither expands those tokens to <c>someone</c>.
    /// </remarks>
    public Character? SecondaryCharacter { get; init; }

    /// <summary>The trigger's second object argument, the <c>arg2</c> and the <c>$p</c> and <c>$P</c>.</summary>
    public GameObject? SecondaryObject { get; init; }

    /// <summary>
    /// What a transpiled program calls to test the world and to run a command in it.
    /// </summary>
    /// <remarks>
    /// Null until a host supplies one, which a test may deliberately leave out when it is only
    /// interested in the data. The three members below are the generated code's whole vocabulary,
    /// so a program cannot reach anything the host did not hand it.
    /// </remarks>
    public IProgRuntime? Runtime { get; init; }

    /// <summary>Evaluates one if-check. See <see cref="IProgRuntime.Test"/>.</summary>
    public bool Test(int check, int actor, string operand, int comparison, int value) =>
        Require().Test(this, check, actor, operand, comparison, value);

    /// <summary>Runs one game command as the mobile. See <see cref="IProgRuntime.Command"/>.</summary>
    public void Command(string line) => Require().Command(this, line);

    /// <summary>Runs one mob-only command as the mobile. See <see cref="IProgRuntime.MobCommand"/>.</summary>
    public void MobCommand(string line) => Require().MobCommand(this, line);

    /// <summary>
    /// The runtime, or a fault. A compiled program that runs without one would silently do nothing,
    /// which is worse than the throw: the source logs a bug where the port can name the mistake.
    /// </summary>
    private IProgRuntime Require() =>
        Runtime ?? throw new InvalidOperationException(
            "A MobProg needs an IProgRuntime to test the world or act in it; this ProgContext has none.");
}
