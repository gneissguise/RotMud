namespace RotMud.Core.Domain;

/// <summary>
/// The page length bounds and their offset, the <c>PAGELEN</c> constant and the numbers
/// <c>do_scroll</c> accepts.
/// </summary>
/// <remarks>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// <para>
/// The stored value is two less than what the player sees, because the source's pager leaves room
/// for the prompt and a blank line beneath a page. That is why a character boots with
/// <see cref="Default"/> and is told they display <c>24</c> lines: <c>PAGELEN</c> is 22 and
/// <c>do_scroll</c> adds <see cref="Overhead"/> when it reports. The mismatch is in the source and
/// is kept.
/// </para>
/// </remarks>
public static class PageLengths
{
    /// <summary><c>PAGELEN</c>: the page length a new character boots with.</summary>
    public const int Default = 22;

    /// <summary>Shortest page <c>do_scroll</c> accepts.</summary>
    public const int Minimum = 10;

    /// <summary>Longest page <c>do_scroll</c> accepts.</summary>
    public const int Maximum = 100;

    /// <summary>The two lines <c>do_scroll</c> subtracts on the way in and adds on the way out.</summary>
    public const int Overhead = 2;
}
