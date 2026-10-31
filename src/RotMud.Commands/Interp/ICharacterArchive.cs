using RotMud.Core.Domain;

namespace RotMud.Commands.Interp;

/// <summary>
/// The stored character records a player can ask about, which is the half of the player file
/// the command layer cannot read for itself.
/// </summary>
/// <remarks>
/// <para>
/// The source's <c>finger</c> opens <c>PLAYER_DIR/&lt;Name&gt;</c> and parses the record. In the
/// port that record is a database row, and reading it is disk work, which may not happen on the
/// pulse loop. So the lookup is a request with a reply: the implementation answers on a later
/// pulse, and a command must not assume the answer has arrived by the time
/// <see cref="LoadRecord"/> returns.
/// </para>
/// <para>
/// The interface lives here and the implementation in <c>RotMud.Server</c>, so nothing in the
/// command layer learns where a character is stored.
/// </para>
/// </remarks>
public interface ICharacterArchive
{
    /// <summary>Queues a lookup of one stored record.</summary>
    /// <param name="nameNormalized">Login key, already lowercased and trimmed.</param>
    /// <param name="reply">Receives the record, or null when the name is unknown.</param>
    void LoadRecord(ReadOnlySpan<char> nameNormalized, Action<PlayerRecord?> reply);
}
