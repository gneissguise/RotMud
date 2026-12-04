// Ported from RoT 1.4 (rot14-src/src/mob_prog.c, program_flow).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

namespace RotMud.MobProg;

/// <summary>Text helpers shared by the parser, the interpreter, and the transpiler.</summary>
public static class MobProgText
{
    /// <summary>Drops the <c>mob</c> control word, which <c>mob_interpret</c> would strip itself.</summary>
    /// <param name="text">A statement line as written, including the prefix.</param>
    /// <returns>The line without the prefix and without the whitespace after it.</returns>
    public static string WithoutPrefix(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        ReadOnlySpan<char> rest = text;
        if (rest.StartsWith("mob", StringComparison.OrdinalIgnoreCase))
        {
            rest = rest[3..];
        }

        return rest.TrimStart().ToString();
    }
}
