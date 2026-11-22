using System.Globalization;
using Microsoft.Data.Sqlite;

namespace RotMud.Server.Persistence;

/// <summary>One stored area document: the text of an area a builder saved.</summary>
/// <param name="AreaVnum">OLC number the area held when it was saved.</param>
/// <param name="FileName">Area file name, which is the corpus identity of the area.</param>
/// <param name="Text">Full <c>AreaWriter</c> output.</param>
public sealed record StoredArea(int AreaVnum, string FileName, string Text);

/// <summary>
/// Reads and writes the area documents that stand in for the corpus files a builder edited.
/// </summary>
/// <remarks>
/// <para>
/// <c>asave</c> used to write <c>.are</c> files. It writes rows now, because the corpus is
/// read-only ground truth and a container has one writable path, the database. The text is the
/// same <c>AreaWriter</c> output, so a stored document is parsed by the same loader the corpus
/// uses and nothing else has to know where an area came from.
/// </para>
/// <para>
/// Every method blocks on SQLite, so the reads run once at boot and the writes run on
/// <see cref="AreaSaveWorker"/>'s thread. Nothing here is called from the pulse loop.
/// </para>
/// </remarks>
public sealed class AreaStore
{
    /// <summary>Key the startup listing is stored under in <c>world_documents</c>.</summary>
    public const string ListKey = "area.lst";

    private readonly SqliteDatabase _database;
    private readonly TimeProvider _clock;

    /// <summary>Creates the store.</summary>
    /// <param name="database">Database the area documents live in.</param>
    /// <param name="clock">Clock for the row stamp, or null for the system clock.</param>
    /// <exception cref="ArgumentNullException"><paramref name="database"/> is null.</exception>
    public AreaStore(SqliteDatabase database, TimeProvider? clock = null)
    {
        ArgumentNullException.ThrowIfNull(database);

        _database = database;
        _clock = clock ?? TimeProvider.System;
    }

    /// <summary>Loads every stored area document, in area-number order.</summary>
    /// <returns>The documents, empty when none was saved.</returns>
    public IReadOnlyList<StoredArea> LoadAreas()
    {
        List<StoredArea> documents = [];

        using SqliteConnection connection = _database.Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText =
            "SELECT area_vnum, file_name, text FROM area_documents ORDER BY file_name;";

        using SqliteDataReader reader = command.ExecuteReader();

        while (reader.Read())
        {
            documents.Add(new StoredArea(reader.GetInt32(0), reader.GetString(1), reader.GetString(2)));
        }

        return documents;
    }

    /// <summary>Loads the stored startup listing.</summary>
    /// <returns>The listing text, or null when a builder never saved one.</returns>
    public string? LoadList()
    {
        using SqliteConnection connection = _database.Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT text FROM world_documents WHERE name = $name LIMIT 1;";
        command.Parameters.AddWithValue("$name", ListKey);

        object? text = command.ExecuteScalar();

        return text as string;
    }

    /// <summary>Replaces the stored document for one area.</summary>
    /// <param name="areaVnum">OLC number the area held when it was saved.</param>
    /// <param name="fileName">Area file name.</param>
    /// <param name="text">Full <c>AreaWriter</c> output.</param>
    /// <exception cref="ArgumentNullException"><paramref name="fileName"/> or <paramref name="text"/> is null.</exception>
    public void SaveArea(int areaVnum, string fileName, string text)
    {
        ArgumentNullException.ThrowIfNull(fileName);
        ArgumentNullException.ThrowIfNull(text);

        using SqliteConnection connection = _database.Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText =
            """
            INSERT INTO area_documents (file_name, area_vnum, text, updated_at)
            VALUES ($file, $vnum, $text, $updated)
            ON CONFLICT (file_name) DO UPDATE SET
                area_vnum  = excluded.area_vnum,
                text       = excluded.text,
                updated_at = excluded.updated_at;
            """;
        command.Parameters.AddWithValue("$file", fileName);
        command.Parameters.AddWithValue("$vnum", areaVnum);
        command.Parameters.AddWithValue("$text", text);
        command.Parameters.AddWithValue("$updated", Timestamp());

        command.ExecuteNonQuery();
    }

    /// <summary>Replaces the stored startup listing.</summary>
    /// <param name="text">Listing text, one file name per line.</param>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is null.</exception>
    public void SaveList(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        using SqliteConnection connection = _database.Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText =
            """
            INSERT INTO world_documents (name, text, updated_at)
            VALUES ($name, $text, $updated)
            ON CONFLICT (name) DO UPDATE SET
                text       = excluded.text,
                updated_at = excluded.updated_at;
            """;
        command.Parameters.AddWithValue("$name", ListKey);
        command.Parameters.AddWithValue("$text", text);
        command.Parameters.AddWithValue("$updated", Timestamp());

        command.ExecuteNonQuery();
    }

    private string Timestamp() =>
        _clock.GetUtcNow().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);
}
