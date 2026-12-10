using System.Globalization;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using RotMud.Core.Domain;
using RotMud.Core.Serialization;

namespace RotMud.Server.Persistence;

/// <summary>
/// Reads and writes character documents, one JSON blob per row.
/// </summary>
/// <remarks>
/// <para>
/// Loading is a single unique-index seek on <c>name_normalized</c>, which is the
/// whole point of the hybrid layout: no joins, no per-skill rows, no graph
/// traversal. Saving is an update of the same row plus the cached columns that
/// cross-player queries need.
/// </para>
/// <para>
/// Writes are serialised through one semaphore, because SQLite in WAL mode
/// allows a single writer and two concurrent <c>Busy</c> retries are slower than
/// a queue. Reads open their own connection and never wait for a writer.
/// </para>
/// <para>
/// Everything is a <see cref="ValueTask{TResult}"/> so the pulse loop can start a
/// save without allocating a state machine and without awaiting it.
/// </para>
/// </remarks>
public sealed class CharacterRepository : IDisposable
{
    private readonly IDatabase _database;
    private readonly SemaphoreSlim _writeLock = new(1, 1);

    /// <summary>Creates the repository.</summary>
    /// <param name="database">Database handle.</param>
    /// <exception cref="ArgumentNullException"><paramref name="database"/> is null.</exception>
    public CharacterRepository(IDatabase database)
    {
        ArgumentNullException.ThrowIfNull(database);

        _database = database;
    }

    /// <summary>Loads one character document by its normalised name.</summary>
    /// <param name="nameNormalized">Login key, already lowercased and trimmed.</param>
    /// <param name="cancellationToken">Cancels the query.</param>
    /// <returns>The document, or <see langword="null"/> when the name is unknown.</returns>
    public async ValueTask<CharacterSaveData?> LoadAsync(string nameNormalized, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(nameNormalized);

        await using SqliteConnection connection = _database.Open();
        await using SqliteCommand command = connection.CreateCommand();

        command.CommandText =
            "SELECT data FROM characters WHERE name_normalized = @name LIMIT 1;";
        command.Parameters.AddWithValue("@name", nameNormalized);

        object? result = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);

        if (result is not string json)
        {
            return null;
        }

        return JsonSerializer.Deserialize(json, CharacterSaveJsonContext.Default.CharacterSaveData);
    }

    /// <summary>Reads the stored Argon2id PHC string for one character.</summary>
    /// <param name="nameNormalized">Login key.</param>
    /// <param name="cancellationToken">Cancels the query.</param>
    /// <returns>The hash, or <see langword="null"/> when the name is unknown.</returns>
    public async ValueTask<string?> LoadPasswordHashAsync(string nameNormalized, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(nameNormalized);

        await using SqliteConnection connection = _database.Open();
        await using SqliteCommand command = connection.CreateCommand();

        command.CommandText =
            "SELECT password_hash FROM characters WHERE name_normalized = @name LIMIT 1;";
        command.Parameters.AddWithValue("@name", nameNormalized);

        object? result = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);

        return result as string;
    }

    /// <summary>Registers a new character row.</summary>
    /// <param name="save">Initial document.</param>
    /// <param name="passwordHash">Argon2id PHC string for the account.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    /// <returns><see langword="true"/> when the row was created.</returns>
    /// <remarks>
    /// A duplicate name returns <see langword="false"/> rather than overwriting,
    /// so a race between two logins can never replace an existing character.
    /// </remarks>
    public async ValueTask<bool> CreateAsync(
        CharacterSaveData save,
        string passwordHash,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(save);
        ArgumentException.ThrowIfNullOrWhiteSpace(passwordHash);

        await _writeLock.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            await using SqliteConnection connection = _database.Open();
            await using SqliteCommand command = connection.CreateCommand();

            command.CommandText =
                """
                INSERT INTO characters (name_normalized, account_id, level, clan_id, password_hash, updated_at, data)
                VALUES (@name, NULL, @level, NULL, @hash, @updated, @data)
                ON CONFLICT (name_normalized) DO NOTHING;
                """;

            BindDocument(command, save);
            command.Parameters.AddWithValue("@hash", passwordHash);

            return await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false) == 1;
        }
        finally
        {
            _writeLock.Release();
        }
    }

    /// <summary>Writes an existing character document.</summary>
    /// <param name="save">Document to store.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    /// <returns><see langword="true"/> when a row was updated.</returns>
    /// <remarks>
    /// An update rather than an upsert, because the row owns the credential: a
    /// character must be registered through <see cref="CreateAsync"/> before it
    /// can be saved, and a save must never write a password column.
    /// </remarks>
    public async ValueTask<bool> SaveAsync(CharacterSaveData save, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(save);

        await _writeLock.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            await using SqliteConnection connection = _database.Open();
            await using SqliteCommand command = connection.CreateCommand();

            command.CommandText =
                """
                UPDATE characters
                   SET level      = @level,
                       updated_at = @updated,
                       data       = @data
                 WHERE name_normalized = @name;
                """;

            BindDocument(command, save);

            return await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false) == 1;
        }
        finally
        {
            _writeLock.Release();
        }
    }

    /// <summary>Rewrites the credential of one character, the tail of <c>password</c>.</summary>
    /// <param name="nameNormalized">Login key of the character.</param>
    /// <param name="passwordHash">New Argon2id PHC string.</param>
    /// <param name="updatedAt">Moment the row was touched.</param>
    /// <param name="cancellationToken">Cancels the statement.</param>
    /// <returns><see langword="true"/> when a row was updated.</returns>
    /// <remarks>
    /// Only the hash and the timestamp move, so the write never touches the document and
    /// cannot race a save from the autosave worker. It takes the write lock like every other
    /// write, which is what keeps two changes to the same row from interleaving.
    /// </remarks>
    public async ValueTask<bool> SetPasswordHashAsync(
        string nameNormalized,
        string passwordHash,
        DateTimeOffset updatedAt,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(nameNormalized);
        ArgumentException.ThrowIfNullOrWhiteSpace(passwordHash);

        await _writeLock.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            await using SqliteConnection connection = _database.Open();
            await using SqliteCommand command = connection.CreateCommand();

            command.CommandText =
                """
                UPDATE characters
                   SET password_hash = @hash,
                       updated_at    = @updated
                 WHERE name_normalized = @name;
                """;

            command.Parameters.AddWithValue("@name", nameNormalized);
            command.Parameters.AddWithValue("@hash", passwordHash);
            command.Parameters.AddWithValue("@updated", FormatTimestamp(updatedAt));

            return await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false) == 1;
        }
        finally
        {
            _writeLock.Release();
        }
    }

    /// <summary>Removes a character row, the file removal behind <c>delete</c>.</summary>
    /// <param name="nameNormalized">Login key of the character to remove.</param>
    /// <param name="cancellationToken">Cancels the statement.</param>
    /// <returns><see langword="true"/> when a row was removed.</returns>
    /// <remarks>
    /// The credential lives on the same row, so removing the row removes the account.
    /// The statement takes the write lock like any other write, which is what keeps a
    /// delete from interleaving with a registration of the same name.
    /// </remarks>
    public async ValueTask<bool> DeleteAsync(string nameNormalized, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(nameNormalized);

        await _writeLock.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            await using SqliteConnection connection = _database.Open();
            await using SqliteCommand command = connection.CreateCommand();

            command.CommandText = "DELETE FROM characters WHERE name_normalized = @name;";
            command.Parameters.AddWithValue("@name", nameNormalized);

            return await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false) == 1;
        }
        finally
        {
            _writeLock.Release();
        }
    }

    /// <summary>Counts stored characters, for the health endpoint.</summary>
    /// <param name="cancellationToken">Cancels the query.</param>
    /// <returns>Number of rows.</returns>
    public async ValueTask<int> CountAsync(CancellationToken cancellationToken = default)
    {
        await using SqliteConnection connection = _database.Open();
        await using SqliteCommand command = connection.CreateCommand();

        command.CommandText = "SELECT COUNT(*) FROM characters;";

        object? result = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);

        return result is long count ? (int)count : 0;
    }

    /// <summary>Reads the two columns <c>finger</c> needs, the <c>load_char_obj</c> half it uses.</summary>
    /// <param name="nameNormalized">Login key.</param>
    /// <param name="cancellationToken">Cancels the query.</param>
    /// <returns>The record, or <see langword="null"/> when the name is unknown.</returns>
    /// <remarks>
    /// A projection rather than a document load: the source reads the whole player file only
    /// because the file format forces it, and these two columns answer both questions the verb
    /// asks.
    /// </remarks>
    public async ValueTask<PlayerRecord?> LoadRecordAsync(
        string nameNormalized,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(nameNormalized);

        await using SqliteConnection connection = _database.Open();
        await using SqliteCommand command = connection.CreateCommand();

        command.CommandText = "SELECT level, updated_at FROM characters WHERE name_normalized = @name LIMIT 1;";
        command.Parameters.AddWithValue("@name", nameNormalized);

        await using SqliteDataReader reader = await command
            .ExecuteReaderAsync(cancellationToken)
            .ConfigureAwait(false);

        if (!await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            return null;
        }

        return new PlayerRecord(reader.GetInt32(0), ParseTimestamp(reader.GetString(1)));
    }

    private static void BindDocument(SqliteCommand command, CharacterSaveData save)
    {
        string json = JsonSerializer.Serialize(save, CharacterSaveJsonContext.Default.CharacterSaveData);

        command.Parameters.AddWithValue("@name", string.IsNullOrEmpty(save.NameNormalized)
            ? CharacterSaveData.NormalizeName(save.Name)
            : save.NameNormalized);
        command.Parameters.AddWithValue("@level", save.Level);
        command.Parameters.AddWithValue("@updated", FormatTimestamp(save.SavedAt));
        command.Parameters.AddWithValue("@data", json);
    }

    private static string FormatTimestamp(DateTimeOffset savedAt) =>
        savedAt.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);

    private static DateTimeOffset ParseTimestamp(string text) =>
        DateTimeOffset.TryParseExact(
            text,
            "yyyy-MM-dd'T'HH:mm:ss'Z'",
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
            out DateTimeOffset value)
            ? value
            : DateTimeOffset.UnixEpoch;
    /// <summary>Releases the writer semaphore. The owner disposes it at shutdown.</summary>
    public void Dispose()
    {
        _writeLock.Dispose();
        GC.SuppressFinalize(this);
    }
}
