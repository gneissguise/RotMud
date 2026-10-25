namespace RotMud.Core.Domain;

/// <summary>
/// EXTRA_DESCR_DATA: a keyword phrase and the text shown when it matches.
/// </summary>
public sealed record ExtraDescription
{
    /// <summary>Space-delimited keywords, matched with <c>is_name</c> semantics.</summary>
    public required string Keywords { get; init; }

    /// <summary>Text displayed by <c>look</c> or <c>examine</c>.</summary>
    public required string Description { get; init; }
}
