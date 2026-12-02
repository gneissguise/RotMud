// Ported from RoT 1.4 (rot14-src/src/merc.h).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

namespace RotMud.Core.Domain;

/// <summary>
/// The length and count limits a player's own text runs into.
/// </summary>
/// <remarks>
/// These are the <c>merc.h</c> numbers the alias, prefix, title, and description verbs test
/// against. They live here rather than beside one verb because the input substitution and the
/// verbs must agree on the same cap.
/// </remarks>
public static class PlayerLimits
{
    /// <summary><c>MAX_ALIAS</c>: aliases one player may define.</summary>
    public const int MaxAliases = 5;

    /// <summary><c>MAX_FORGET</c>: names one player may screen out of channels.</summary>
    public const int MaxForget = 5;

    /// <summary><c>MAX_DUPES</c>: alternate accounts a staff member may record.</summary>
    public const int MaxDupes = 7;

    /// <summary><c>MAX_INPUT_LENGTH</c>: longest command line, prefix and alias included.</summary>
    public const int MaxInputLength = 256;

    /// <summary><c>MAX_STRING_LENGTH</c>: longest free text a player may store.</summary>
    public const int MaxStringLength = 4608;

    /// <summary>The width <c>do_title</c> truncates an earned title to, before it appends <c>{x</c>.</summary>
    public const int MaxTitleLength = 45;
}
