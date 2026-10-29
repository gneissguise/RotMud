namespace RotMud.Core.Domain;

/// <summary>
/// One <c>#HELPS</c> record, the <c>HELP_DATA</c> equivalent from
/// <c>merc.h</c>.
/// </summary>
/// <remarks>
/// <para>
/// Help records are licence-bearing data, not just player documentation. The
/// DikuMud licence requires the <c>credits</c> command to carry the original
/// authors' names and addresses, and <c>credits</c> is defined as a lookup of the
/// <c>diku</c> help entry. The RoT and ROM licences add the same requirement for
/// their own entries, so these records must survive loading unaltered. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// <see cref="Level"/> follows <c>HELP_DATA.level</c>: a negative value is
/// readable by everyone, anything else is gated by trust. A negative level also
/// suppresses the keyword header that <c>do_help</c> normally prints.
/// </para>
/// </remarks>
public sealed record HelpData
{
    /// <summary>Minimum trust required to read the entry, or a negative value for everyone.</summary>
    public required int Level { get; init; }

    /// <summary>Space-delimited keywords used for lookup.</summary>
    public required string Keywords { get; init; }

    /// <summary>Entry body. A leading period preserves leading blank lines.</summary>
    public required string Text { get; init; }
}
