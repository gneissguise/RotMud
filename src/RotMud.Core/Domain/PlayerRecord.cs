namespace RotMud.Core.Domain;

/// <summary>
/// What the character store remembers about somebody who is not logged in, which is all
/// <c>finger</c> needs.
/// </summary>
/// <remarks>
/// The source reads the whole player file through <c>fread_char</c> and then uses two fields:
/// the level, for the rank refusal, and <c>llogoff</c>, for the last line it prints. ROT writes
/// <c>llogoff</c> from <c>current_time</c> inside <c>fwrite_char</c>, so it is the moment of the
/// last save rather than the moment of logout, which is exactly what the store's
/// <c>updated_at</c> column already records.
/// </remarks>
/// <param name="Level">Stored level, used for the rank refusal.</param>
/// <param name="LastSaved">When the record was last written, the <c>llogoff</c> analogue.</param>
public readonly record struct PlayerRecord(int Level, DateTimeOffset LastSaved);
