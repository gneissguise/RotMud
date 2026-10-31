using RotMud.Core.Serialization;
using RotMud.Server.Persistence;

namespace RotMud.Server.Net;

/// <summary>
/// Turns a finished character-creation document into a stored row.
/// </summary>
/// <remarks>
/// Creation is split from authentication because the two answers differ: an
/// authenticator says whether a name is taken, while a registrar commits the
/// player's choices. The registrar also owns the credential write, so the
/// password column is only ever filled by a completed creation.
/// </remarks>
public interface ICharacterRegistrar
{
    /// <summary>Creates the row for a finished character.</summary>
    /// <param name="save">Document assembled by the creation flow.</param>
    /// <param name="passwordHash">Argon2id PHC string for the new account.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    /// <returns>A success result carrying the document, or a rejection.</returns>
    ValueTask<LoginResult> RegisterAsync(
        CharacterSaveData save,
        string passwordHash,
        CancellationToken cancellationToken);

    /// <summary>Overwrites the row of a rerolled character.</summary>
    /// <param name="save">Document assembled by the rerolled creation flow.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    /// <returns>A success result carrying the document, or a rejection.</returns>
    /// <remarks>
    /// A reroll keeps the name and the credential and throws the body away, so the row already
    /// exists and an insert would be refused. This is a separate entry point rather than a flag
    /// on <see cref="RegisterAsync"/> so that an ordinary creation can never overwrite an
    /// account by accident.
    /// </remarks>
    ValueTask<LoginResult> ReplaceAsync(
        CharacterSaveData save,
        CancellationToken cancellationToken);
}

/// <summary>The SQLite-backed registrar.</summary>
/// <remarks>
/// Runs off the pulse loop. A duplicate name is a rejection rather than an
/// overwrite, so two simultaneous creations of the same name cannot clobber one
/// another.
/// </remarks>
public sealed class CharacterRegistrar : ICharacterRegistrar
{
    private readonly CharacterRepository _repository;

    /// <summary>Creates the registrar.</summary>
    /// <param name="repository">Character store.</param>
    /// <exception cref="ArgumentNullException"><paramref name="repository"/> is null.</exception>
    public CharacterRegistrar(CharacterRepository repository)
    {
        ArgumentNullException.ThrowIfNull(repository);

        _repository = repository;
    }

    /// <inheritdoc/>
    public ValueTask<LoginResult> RegisterAsync(
        CharacterSaveData save,
        string passwordHash,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(save);

        return new ValueTask<LoginResult>(RegisterCoreAsync(save, passwordHash, cancellationToken));
    }

    private async Task<LoginResult> RegisterCoreAsync(
        CharacterSaveData save,
        string passwordHash,
        CancellationToken cancellationToken)
    {
        try
        {
            bool created = await _repository.CreateAsync(save, passwordHash, cancellationToken).ConfigureAwait(false);

            return created ? LoginResult.Success(save) : LoginResult.Rejected();
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception)
        {
            // A storage fault must never look like a successful registration.
            return LoginResult.Rejected();
        }
    }

    /// <inheritdoc/>
    public ValueTask<LoginResult> ReplaceAsync(
        CharacterSaveData save,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(save);

        return new ValueTask<LoginResult>(ReplaceCoreAsync(save, cancellationToken));
    }

    private async Task<LoginResult> ReplaceCoreAsync(
        CharacterSaveData save,
        CancellationToken cancellationToken)
    {
        try
        {
            // An update, so the credential column the account already has is untouched.
            bool saved = await _repository.SaveAsync(save, cancellationToken).ConfigureAwait(false);

            return saved ? LoginResult.Success(save) : LoginResult.Rejected();
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception)
        {
            return LoginResult.Rejected();
        }
    }
}
