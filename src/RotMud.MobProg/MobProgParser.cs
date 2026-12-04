// Ported from RoT 1.4 (rot14-src/src/mob_prog.c, program_flow).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

namespace RotMud.MobProg;

/// <summary>
/// Parses one <c>#MOBPROGS</c> record into a <see cref="MobProgProgram"/>.
/// </summary>
/// <remarks>
/// <para>
/// The program language is line based. Blank lines and lines whose first character is <c>*</c> are
/// skipped; the first word of every other line is the control word and the rest is its argument.
/// The control words are <c>if</c>, <c>and</c>, <c>or</c>, <c>else</c>, <c>endif</c>, <c>break</c>
/// (or its synonym <c>end</c>), <c>mob</c>, and everything else, which is a game command. Matching
/// is case insensitive, as <c>str_cmp</c> is.
/// </para>
/// <para>
/// This is a compile step and it is strict. Every fault the source's driver logs a bug for and
/// abandons the program over is a diagnostic here, and the parse stops at the first one, as the
/// driver does. Where the parser is stricter than the C the milestone records it; the two cases are
/// an <c>if</c> with no <c>endif</c>, which the C leaves dangling at the end of the program, and an
/// <c>and</c> or <c>or</c> after the block's first command, which the C accepts and then applies to a
/// condition it has already tested.
/// </para>
/// <para>
/// <c>exists</c> and <c>class</c> are in the source's keyword table and in none of <c>cmd_eval</c>'s
/// cases, so a program that uses either logs a syntax error on every evaluation and takes the false
/// branch. The parser rejects both instead of porting a check that can never be true.
/// </para>
/// </remarks>
public static class MobProgParser
{
    /// <summary>
    /// The most <c>if</c> blocks that may nest, which is the source's <c>MAX_NESTED_LEVEL</c>.
    /// </summary>
    public const int MaxNestedLevel = 12;

    /// <summary>Parses a program.</summary>
    /// <param name="source">The record body, as the area loader read it.</param>
    /// <returns>
    /// The tree, or the fault that stopped the parse. A rejected program leaves its mobile without
    /// that trigger, which is what the source does with a program that logs a bug.
    /// </returns>
    public static MobProgParseResult Parse(string source)
    {
        ArgumentNullException.ThrowIfNull(source);

        List<MobProgDiagnostic> diagnostics = [];
        MobProgProgram? program = Build(Lex(source), diagnostics);

        return new MobProgParseResult { Program = program, Diagnostics = diagnostics };
    }

    /// <summary>
    /// Splits the source into its significant lines, recording the line numbers so a diagnostic can
    /// point at the source file the record came from.
    /// </summary>
    private static List<Line> Lex(string source)
    {
        List<Line> lines = [];
        ReadOnlySpan<char> remaining = source;
        int number = 0;

        while (!remaining.IsEmpty)
        {
            int newline = remaining.IndexOf('\n');
            ReadOnlySpan<char> text;

            if (newline < 0)
            {
                text = remaining;
                remaining = [];
            }
            else
            {
                text = remaining[..newline];
                remaining = remaining[(newline + 1)..];
            }

            number++;

            if (!text.IsEmpty && text[^1] == '\r')
            {
                text = text[..^1];
            }

            text = text.Trim();
            if (text.IsEmpty || text[0] == '*')
            {
                continue;
            }

            SplitFirstWord(text, out ReadOnlySpan<char> word, out ReadOnlySpan<char> rest);
            lines.Add(new Line(number, word.ToString(), rest.ToString(), text.ToString()));
        }

        return lines;
    }

    /// <summary>
    /// Walks the significant lines with a stack of open blocks, which is the resolution of the
    /// source's <c>state[]</c>/<c>cond[]</c> arrays into a tree.
    /// </summary>
    private static MobProgProgram? Build(List<Line> lines, List<MobProgDiagnostic> diagnostics)
    {
        List<MobProgStatement> body = [];
        List<Frame> open = [];

        foreach (Line line in lines)
        {
            if (Is(line.Word, "if"))
            {
                if (open.Count >= MaxNestedLevel)
                {
                    diagnostics.Add(new MobProgDiagnostic(
                        line.Number,
                        $"this if is nested past the {MaxNestedLevel} levels the source allows"));
                    return null;
                }

                MobProgTest? test = ParseTest(line, MobProgJoin.None, diagnostics);
                if (test is null)
                {
                    return null;
                }

                open.Add(new Frame(line.Number, test));
            }
            else if (Is(line.Word, "and") || Is(line.Word, "or"))
            {
                if (open.Count == 0)
                {
                    diagnostics.Add(new MobProgDiagnostic(
                        line.Number,
                        $"'{line.Word}' with no if to extend"));
                    return null;
                }

                Frame frame = open[^1];
                if (frame.Current.Count > 0)
                {
                    diagnostics.Add(new MobProgDiagnostic(
                        line.Number,
                        $"'{line.Word}' after the block's first command, where the source would apply"
                        + " it to a condition it has already tested"));
                    return null;
                }

                MobProgJoin join = Is(line.Word, "and") ? MobProgJoin.And : MobProgJoin.Or;
                MobProgTest? test = ParseTest(line, join, diagnostics);
                if (test is null)
                {
                    return null;
                }

                frame.Tests.Add(test);
            }
            else if (Is(line.Word, "else"))
            {
                if (open.Count == 0)
                {
                    diagnostics.Add(new MobProgDiagnostic(line.Number, "else with no if to invert"));
                    return null;
                }

                Frame frame = open[^1];
                if (frame.InElse)
                {
                    diagnostics.Add(new MobProgDiagnostic(line.Number, "a second else in one block"));
                    return null;
                }

                frame.EnterElse();
            }
            else if (Is(line.Word, "endif"))
            {
                if (open.Count == 0)
                {
                    diagnostics.Add(new MobProgDiagnostic(line.Number, "endif with no if to close"));
                    return null;
                }

                Frame frame = open[^1];
                open.RemoveAt(open.Count - 1);
                Current(open, body).Add(new MobProgConditional
                {
                    Tests = frame.Tests,
                    Then = frame.Then,
                    Else = frame.ElseBody,
                });
            }
            else if (Is(line.Word, "break") || Is(line.Word, "end"))
            {
                Current(open, body).Add(new MobProgBreak());
            }
            else
            {
                bool mobOnly = Is(line.Word, "mob");
                Current(open, body).Add(new MobProgAction
                {
                    Text = line.Text,
                    MobOnly = mobOnly,
                    MobText = mobOnly ? MobProgText.WithoutPrefix(line.Text) : null,
                });
            }
        }

        if (open.Count > 0)
        {
            diagnostics.Add(new MobProgDiagnostic(open[^1].Line, "if with no endif"));
            return null;
        }

        return new MobProgProgram { Body = body };
    }

    /// <summary>Parses one test, which is the whole argument of an <c>if</c>, <c>and</c>, or <c>or</c>.</summary>
    private static MobProgTest? ParseTest(Line line, MobProgJoin join, List<MobProgDiagnostic> diagnostics)
    {
        ReadOnlySpan<char> arguments = line.Rest;
        SplitFirstWord(arguments, out ReadOnlySpan<char> keyword, out arguments);

        if (keyword.IsEmpty)
        {
            diagnostics.Add(new MobProgDiagnostic(line.Number, $"'{line.Word}' with no check"));
            return null;
        }

        if (!MobProgChecks.TryMatch(keyword, out MobProgCheck check))
        {
            diagnostics.Add(new MobProgDiagnostic(
                line.Number,
                $"'{keyword.ToString()}' is not a MobProg check"));
            return null;
        }

        MobProgCheckShape shape = MobProgChecks.ShapeOf(check);
        if (shape == MobProgCheckShape.Unimplemented)
        {
            diagnostics.Add(new MobProgDiagnostic(
                line.Number,
                $"'{MobProgChecks.NameOf(check)}' is in the source's keyword table but in none of"
                + " its cases, so a program using it could never take the true branch"));
            return null;
        }

        MobProgActor actor = MobProgActor.None;
        string operand = "";
        MobProgComparison comparison = MobProgComparison.None;
        int value = 0;

        if (shape is MobProgCheckShape.Actor
            or MobProgCheckShape.ActorValue
            or MobProgCheckShape.ActorComparison)
        {
            SplitFirstWord(arguments, out ReadOnlySpan<char> code, out arguments);
            if (!MobProgActors.TryMatch(code, out actor))
            {
                diagnostics.Add(new MobProgDiagnostic(
                    line.Number,
                    code.IsEmpty
                        ? $"'{MobProgChecks.NameOf(check)}' needs an actor such as $n"
                        : $"'{code.ToString()}' is not an actor; expected $i, $n, $t, $r, $o, $p, or $q"));
                return null;
            }
        }

        if (shape == MobProgCheckShape.Value)
        {
            SplitFirstWord(arguments, out ReadOnlySpan<char> word, out _);
            operand = word.ToString();
            value = Atoi(word);
        }

        if (shape is MobProgCheckShape.Comparison or MobProgCheckShape.ActorComparison)
        {
            SplitFirstWord(arguments, out ReadOnlySpan<char> op, out arguments);
            if (!MobProgComparisons.TryMatch(op, out comparison))
            {
                diagnostics.Add(new MobProgDiagnostic(
                    line.Number,
                    op.IsEmpty
                        ? $"'{MobProgChecks.NameOf(check)}' needs a comparison"
                        : $"'{op.ToString()}' is not a comparison; expected ==, >=, <=, >, <, or !="));
                return null;
            }

            SplitFirstWord(arguments, out ReadOnlySpan<char> number, out _);
            value = Atoi(number);
        }

        if (shape == MobProgCheckShape.ActorValue)
        {
            SplitFirstWord(arguments, out ReadOnlySpan<char> word, out _);
            operand = word.ToString();
        }

        return new MobProgTest
        {
            Check = check,
            Join = join,
            Actor = actor,
            Operand = operand,
            Comparison = comparison,
            Value = value,
        };
    }

    /// <summary>Splits the first word off a line or an argument list.</summary>
    private static void SplitFirstWord(
        ReadOnlySpan<char> text,
        out ReadOnlySpan<char> word,
        out ReadOnlySpan<char> rest)
    {
        int end = 0;
        while (end < text.Length && !char.IsWhiteSpace(text[end]))
        {
            end++;
        }

        word = text[..end];

        int next = end;
        while (next < text.Length && char.IsWhiteSpace(text[next]))
        {
            next++;
        }

        rest = text[next..];
    }

    /// <summary>The source's <c>atoi</c>: an optional sign, then digits, stopping at the first other character.</summary>
    /// <remarks>
    /// A word that is not a number reads as zero, which is why <c>if rand</c> with no percentage is a
    /// nearly always true test rather than a diagnostic. Overflow saturates where the C would wrap,
    /// because no check in the language wants a value outside <see cref="int"/>.
    /// </remarks>
    private static int Atoi(ReadOnlySpan<char> text)
    {
        int index = 0;
        int sign = 1;

        while (index < text.Length && char.IsWhiteSpace(text[index]))
        {
            index++;
        }

        if (index < text.Length && (text[index] == '-' || text[index] == '+'))
        {
            sign = text[index] == '-' ? -1 : 1;
            index++;
        }

        int value = 0;
        while (index < text.Length && char.IsAsciiDigit(text[index]))
        {
            if (value > (int.MaxValue - 9) / 10)
            {
                return sign * int.MaxValue;
            }

            value = (value * 10) + (text[index] - '0');
            index++;
        }

        return sign * value;
    }

    private static bool Is(string word, string keyword) =>
        word.Equals(keyword, StringComparison.OrdinalIgnoreCase);

    /// <summary>The statement list a new statement belongs to.</summary>
    private static List<MobProgStatement> Current(List<Frame> open, List<MobProgStatement> body) =>
        open.Count == 0 ? body : open[^1].Current;

    private readonly record struct Line(int Number, string Word, string Rest, string Text);

    /// <summary>One open <c>if</c> block and the statements collected for it so far.</summary>
    private sealed class Frame(int line, MobProgTest test)
    {
        public int Line { get; } = line;

        public List<MobProgTest> Tests { get; } = [test];

        public List<MobProgStatement> Then { get; } = [];

        public List<MobProgStatement> ElseBody { get; } = [];

        public bool InElse { get; private set; }

        public List<MobProgStatement> Current => InElse ? ElseBody : Then;

        public void EnterElse() => InElse = true;
    }
}

/// <summary>One fault in a program source.</summary>
/// <param name="Line">The line of the record body the fault is on, counting from one.</param>
/// <param name="Message">What is wrong with it.</param>
public readonly record struct MobProgDiagnostic(int Line, string Message)
{
    /// <summary>The fault as one line, for a log or a test failure.</summary>
    public override string ToString() => $"line {Line}: {Message}";
}

/// <summary>The outcome of one parse.</summary>
public sealed record MobProgParseResult
{
    /// <summary>
    /// The tree, or null when the source was rejected. A program with any
    /// <see cref="Diagnostics"/> at all is rejected, so the two are never both set.
    /// </summary>
    public MobProgProgram? Program { get; init; }

    /// <summary>What stopped the parse. Empty when <see cref="Program"/> is set.</summary>
    public IReadOnlyList<MobProgDiagnostic> Diagnostics { get; init; } = [];

    /// <summary>True when the source parsed into a tree.</summary>
    public bool Success => Program is not null;
}
