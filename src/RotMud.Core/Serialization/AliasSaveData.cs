// Ported from RoT 1.4 (rot14-src/src/save.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

namespace RotMud.Core.Serialization;

/// <summary>
/// One alias pair in the save document, the <c>Alias</c> and <c>AliasSub</c> keys of
/// <c>save_char_obj</c>.
/// </summary>
/// <param name="Name">Word the player types.</param>
/// <param name="Substitution">Text it stands for.</param>
public sealed record AliasSaveData
{
    /// <summary>Word the player types.</summary>
    public string Name { get; init; } = "";

    /// <summary>Text it stands for.</summary>
    public string Substitution { get; init; } = "";
}
