// Ported from RoT 1.4 (rot14-src/src/mob_prog.c, program_flow and cmd_eval).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Core.Domain;

namespace RotMud.MobProg;

/// <summary>
/// Runs a parsed MobProg directly over <see cref="ProgContext"/>.
/// </summary>
/// <remarks>
/// <para>
/// This is the reflection-free replacement for the Roslyn-generated delegate. It walks the same
/// <see cref="MobProgProgram"/> the transpiler consumes and calls the same
/// <see cref="ProgContext.Test"/>, <see cref="ProgContext.Command"/>, and
/// <see cref="ProgContext.MobCommand"/> surface, so the two execution paths have one contract.
/// </para>
/// <para>
/// The condition fold is deliberately left to right with the bitwise <c>&amp;</c> and <c>|</c>
/// operators, matching <c>program_flow</c>: every test in an open condition is evaluated even
/// after the answer is settled, so a <c>rand</c> draw on the right still happens. A <c>break</c>
/// leaves the program from any depth, which is the transpiler's <c>return</c>.
/// </para>
/// </remarks>
public static class MobProgInterpreter
{
    /// <summary>Runs one program.</summary>
    /// <param name="program">The parsed program.</param>
    /// <param name="context">The invocation the program runs against.</param>
    /// <exception cref="ArgumentNullException">A required argument is null.</exception>
    public static void Run(MobProgProgram program, in ProgContext context)
    {
        ArgumentNullException.ThrowIfNull(program);
        Execute(program.Body, context);
    }

    /// <summary>Runs a statement list. Returns true when a <c>break</c> left the program.</summary>
    private static bool Execute(IReadOnlyList<MobProgStatement> statements, in ProgContext context)
    {
        for (int index = 0; index < statements.Count; index++)
        {
            MobProgStatement statement = statements[index];

            switch (statement)
            {
                case MobProgBreak:
                    return true;

                case MobProgAction action:
                    if (action.MobOnly)
                    {
                        context.MobCommand(action.MobText ?? MobProgText.WithoutPrefix(action.Text));
                    }
                    else
                    {
                        context.Command(action.Text);
                    }

                    break;

                case MobProgConditional conditional:
                    if (Evaluate(conditional.Tests, context))
                    {
                        if (Execute(conditional.Then, context))
                        {
                            return true;
                        }
                    }
                    else if (Execute(conditional.Else, context))
                    {
                        return true;
                    }

                    break;

                default:
                    throw new ArgumentOutOfRangeException(
                        nameof(statements),
                        statement,
                        "a MobProg statement the interpreter does not know");
            }
        }

        return false;
    }

    /// <summary>Folds the tests left to right, evaluating every one.</summary>
    private static bool Evaluate(IReadOnlyList<MobProgTest> tests, in ProgContext context)
    {
        if (tests.Count == 0)
        {
            return false;
        }

        bool result = Test(tests[0], context);

        for (int index = 1; index < tests.Count; index++)
        {
            MobProgTest test = tests[index];
            bool next = Test(test, context);

            result = test.Join == MobProgJoin.And ? result & next : result | next;
        }

        return result;
    }

    private static bool Test(MobProgTest test, in ProgContext context) =>
        context.Test(
            (int)test.Check,
            (int)test.Actor,
            test.Operand,
            (int)test.Comparison,
            test.Value);
}
