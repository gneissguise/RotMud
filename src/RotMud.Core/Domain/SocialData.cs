namespace RotMud.Core.Domain;

/// <summary>
/// One <c>#SOCIALS</c> record, the <c>struct social_type</c> equivalent from
/// <c>merc.h:2255</c>.
/// </summary>
/// <remarks>
/// <para>
/// Each message is an <c>act</c> format string. An empty string means the source
/// gave <c>$</c> (or ended the record with <c>#</c>), which suppresses that
/// message entirely rather than printing a blank line.
/// </para>
/// <para>
/// The field order matches <c>load_socials</c> (<c>db2.c:59</c>): the
/// <c>char_</c> form comes before the <c>others_</c> form in each pair.
/// </para>
/// </remarks>
public sealed record SocialData
{
    /// <summary>Command word, matched with first-character plus prefix semantics.</summary>
    public required string Name { get; init; }

    /// <summary>Seen by the actor when no target is given.</summary>
    public string CharNoArg { get; init; } = "";

    /// <summary>Seen by the room when no target is given.</summary>
    public string OthersNoArg { get; init; } = "";

    /// <summary>Seen by the actor when a target is given.</summary>
    public string CharFound { get; init; } = "";

    /// <summary>Seen by the other occupants when a target is given.</summary>
    public string OthersFound { get; init; } = "";

    /// <summary>Seen by the target.</summary>
    public string VictFound { get; init; } = "";

    /// <summary>Seen by the actor when the target is not present.</summary>
    public string CharNotFound { get; init; } = "";

    /// <summary>Seen by the actor when they target themselves.</summary>
    public string CharAuto { get; init; } = "";

    /// <summary>Seen by the room when the actor targets themselves.</summary>
    public string OthersAuto { get; init; } = "";
}
