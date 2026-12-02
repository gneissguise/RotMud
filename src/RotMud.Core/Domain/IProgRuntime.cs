// Ported from RoT 1.4 (rot14-src/src/mob_prog.c, cmd_eval and program_flow).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

namespace RotMud.Core.Domain;

/// <summary>
/// The two things a compiled MobProg can do: test the world and run a command in it.
/// </summary>
/// <remarks>
/// <para>
/// A transpiled program is a plain C# method over <see cref="ProgContext"/>, so everything it
/// touches has to be a call the compiler can bind. Core owns the contract because Core is the only
/// assembly both sides of it can see: <c>RotMud.Scripting</c> generates the calls, and
/// <c>RotMud.Commands</c> answers them, since only the command layer can resolve a keyword, move a
/// character, or write a line to a descriptor.
/// </para>
/// <para>
/// The test arguments are the numeric values of the checked program's own vocabulary
/// (<c>MobProgCheck</c>, <c>MobProgActor</c>, and <c>MobProgComparison</c> in
/// <c>RotMud.Scripting.MobProg</c>), passed as <see cref="int"/> because those types cannot be
/// named from Core. Generated code casts them, so the source a builder dumps still reads
/// <c>MobProgCheck.IsPc</c> rather than a bare number.
/// </para>
/// </remarks>
public interface IProgRuntime
{
    /// <summary>Evaluates one if-check against the world the program is running in.</summary>
    /// <param name="context">The invocation the program is running under.</param>
    /// <param name="check">A <c>MobProgCheck</c> value: which test to run.</param>
    /// <param name="actor">A <c>MobProgActor</c> value: the <c>$</c> code the test reads.</param>
    /// <param name="operand">The word after the actor, or the only word of a test that takes none.</param>
    /// <param name="comparison">A <c>MobProgComparison</c> value, or its <c>None</c> member.</param>
    /// <param name="value">The right-hand number of a comparison, or the percentage of <c>rand</c>.</param>
    /// <returns>True when the check holds, exactly as <c>cmd_eval</c> would answer.</returns>
    bool Test(ProgContext context, int check, int actor, string operand, int comparison, int value);

    /// <summary>Runs one game command as the mobile, the source's <c>interpret</c> call.</summary>
    /// <param name="context">The invocation the program is running under.</param>
    /// <param name="line">The line as written, with its <c>$</c> tokens still in place.</param>
    void Command(ProgContext context, string line);

    /// <summary>
    /// Runs one mob-only command as the mobile, the source's <c>mob_interpret</c> call behind the
    /// <c>mob</c> prefix.
    /// </summary>
    /// <param name="context">The invocation the program is running under.</param>
    /// <param name="line">The line with the <c>mob</c> prefix removed.</param>
    void MobCommand(ProgContext context, string line);
}
