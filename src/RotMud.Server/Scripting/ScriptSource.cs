namespace RotMud.Server.Scripting;

/// <summary>Decides whether a buffered submission is finished or still waiting for more lines.</summary>
/// <remarks>
/// <para>
/// Roslyn's scripting API has no public "incomplete submission" flag for C#, so the REPL answers
/// the question itself with a lexical scan: it walks the text once, skipping comments and string
/// literals, and counts the three bracket kinds. A positive count at the end means the line is
/// unfinished and the session should keep buffering; a negative count is a mistake, not a
/// continuation, so it is reported complete and the compiler says what is wrong.
/// </para>
/// <para>
/// The distinction that matters for a string literal is whether it may span lines. A regular
/// literal may not, so an unterminated one is complete and the compiler reports the error at once;
/// a verbatim (<c>@""</c>) or raw (<c>""""""</c>) literal and a block comment may, so an
/// unterminated one of those asks for more input.
/// </para>
/// <para>
/// An interpolation hole is treated as part of its literal, so a brace inside <c>$"{x}"</c> is not
/// counted. That cannot misjudge a real submission: the braces of a hole are balanced within the
/// line that opens them.
/// </para>
/// </remarks>
public static class ScriptSource
{
    /// <summary>True when the text is finished, false when it is still waiting for more.</summary>
    /// <param name="code">The buffered submission.</param>
    public static bool IsComplete(ReadOnlySpan<char> code)
    {
        int braces = 0;
        int parens = 0;
        int brackets = 0;
        int i = 0;

        while (i < code.Length)
        {
            char c = code[i];

            if (c == '/' && i + 1 < code.Length)
            {
                if (code[i + 1] == '/')
                {
                    i = SkipLine(code, i + 2);
                    continue;
                }

                if (code[i + 1] == '*')
                {
                    int close = code[(i + 2)..].IndexOf("*/", StringComparison.Ordinal);
                    if (close < 0)
                    {
                        return false;
                    }

                    i += close + 4;
                    continue;
                }
            }

            if (c is '@' or '$')
            {
                bool verbatim = false;
                int prefix = i;

                while (prefix < code.Length && code[prefix] is '@' or '$')
                {
                    verbatim |= code[prefix] == '@';
                    prefix++;
                }

                if (prefix < code.Length && code[prefix] == '"')
                {
                    i = SkipLiteral(code, prefix, verbatim, out bool multiLine);
                    if (i < 0)
                    {
                        return !multiLine;
                    }

                    continue;
                }

                i++;
                continue;
            }

            switch (c)
            {
                case '"':
                    i = SkipLiteral(code, i, verbatim: false, out bool rawLines);
                    if (i < 0)
                    {
                        return !rawLines;
                    }

                    continue;

                case '\'':
                    i = SkipCharacter(code, i);
                    if (i < 0)
                    {
                        return true;
                    }

                    continue;

                case '{':
                    braces++;
                    break;

                case '}':
                    braces--;
                    break;

                case '(':
                    parens++;
                    break;

                case ')':
                    parens--;
                    break;

                case '[':
                    brackets++;
                    break;

                case ']':
                    brackets--;
                    break;
            }

            i++;
        }

        return braces <= 0 && parens <= 0 && brackets <= 0;
    }

    private static int SkipLine(ReadOnlySpan<char> code, int index)
    {
        int end = code[index..].IndexOfAny('\r', '\n');

        return end < 0 ? code.Length : index + end;
    }

    /// <summary>
    /// Returns the index just past a string literal, or -1 when the literal runs off the end.
    /// </summary>
    /// <param name="code">The buffered submission.</param>
    /// <param name="quote">The index of the opening quote.</param>
    /// <param name="verbatim">True for an <c>@""</c> or <c>@$""</c> literal.</param>
    /// <param name="multiLine">
    /// True when the literal kind may span lines, which decides whether running off the end is a
    /// continuation or a mistake.
    /// </param>
    private static int SkipLiteral(ReadOnlySpan<char> code, int quote, bool verbatim, out bool multiLine)
    {
        if (!verbatim && quote + 2 < code.Length && code[quote + 1] == '"' && code[quote + 2] == '"')
        {
            multiLine = true;

            int close = code[(quote + 3)..].IndexOf("\"\"\"", StringComparison.Ordinal);
            if (close < 0)
            {
                return -1;
            }

            return quote + 3 + close + 3;
        }

        multiLine = verbatim;

        int i = quote + 1;

        while (i < code.Length)
        {
            char c = code[i];

            if (verbatim)
            {
                if (c != '"')
                {
                    i++;
                    continue;
                }

                if (i + 1 < code.Length && code[i + 1] == '"')
                {
                    i += 2;
                    continue;
                }

                return i + 1;
            }

            if (c == '\\')
            {
                i += 2;
                continue;
            }

            if (c == '"')
            {
                return i + 1;
            }

            if (c is '\r' or '\n')
            {
                return -1;
            }

            i++;
        }

        return -1;
    }

    /// <summary>Returns the index just past a character literal, or -1 when it runs off the end.</summary>
    private static int SkipCharacter(ReadOnlySpan<char> code, int quote)
    {
        int i = quote + 1;

        while (i < code.Length)
        {
            char c = code[i];

            if (c == '\\')
            {
                i += 2;
                continue;
            }

            if (c == '\'')
            {
                return i + 1;
            }

            if (c is '\r' or '\n')
            {
                return -1;
            }

            i++;
        }

        return -1;
    }
}
