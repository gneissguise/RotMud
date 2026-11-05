using Microsoft.Extensions.Logging;
using RotMud.Commands.Interp;
using RotMud.Core.Domain;
using RotMud.Server.Persistence;

namespace RotMud.Server.Net;

/// <summary>
/// Answers <see cref="ICharacterArchive"/> from the character store, off the pulse loop.
/// </summary>
/// <remarks>
/// The query runs on the thread pool because reading a row is disk work and the pulse loop may
/// not wait for one. The reply is queued back onto the world, so a command handler always runs
/// on the thread that owns the world even though the answer arrives a pulse late.
/// </remarks>
public sealed class CharacterArchive : ICharacterArchive
{
    private readonly CharacterRepository _characters;
    private readonly MudWorld _world;
    private readonly ILogger<CharacterArchive>? _logger;

    /// <summary>Creates the archive.</summary>
    /// <param name="characters">Character store to read.</param>
    /// <param name="world">World the replies are queued on.</param>
    /// <param name="logger">Server log for a failed read, or null to stay silent.</param>
    /// <exception cref="ArgumentNullException">The store or the world is null.</exception>
    public CharacterArchive(CharacterRepository characters, MudWorld world, ILogger<CharacterArchive>? logger = null)
    {
        ArgumentNullException.ThrowIfNull(characters);
        ArgumentNullException.ThrowIfNull(world);

        _characters = characters;
        _world = world;
        _logger = logger;
    }

    /// <inheritdoc />
    public void LoadRecord(ReadOnlySpan<char> nameNormalized, Action<PlayerRecord?> reply)
    {
        ArgumentNullException.ThrowIfNull(reply);

        string key = nameNormalized.ToString();

        _ = Task.Run(async () =>
        {
            PlayerRecord? record = null;

            try
            {
                record = await _characters.LoadRecordAsync(key).ConfigureAwait(false);
            }
            catch (Exception error)
            {
                // The reply must always run: the verb that asked is waiting on it, and a faulted
                // task nobody observes would leave that player with no answer at all.
                _logger?.LogError(error, "Reading the stored record for {Name} failed.", key);
            }

            _world.EnqueueAction(() => reply(record));
        });
    }
}
