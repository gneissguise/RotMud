using Microsoft.Data.Sqlite;
using RotMud.Server.Persistence;

namespace RotMud.Tests;

/// <summary>
/// A throwaway SQLite file for persistence tests, deleted when the test ends.
/// </summary>
internal sealed class TempDatabase : IDisposable
{
    public TempDatabase()
    {
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"rotmud-test-{Guid.NewGuid():N}.db");
        Database = new SqliteDatabase(Path);
        Database.Initialize();

        // A fresh install runs the shipped content snapshots, and those rows are not what a store
        // test measures: a case that counts characters counts its own. The ledger keeps every row,
        // so the file still looks like a booted database apart from the content. A future
        // snapshot that writes another table adds that table here.
        ClearSeededContent();
    }

    /// <summary>Absolute path of the database file.</summary>
    public string Path { get; }

    /// <summary>Initialised handle.</summary>
    public SqliteDatabase Database { get; }

    /// <summary>Creates a repository bound to this database.</summary>
    /// <returns>A new repository.</returns>
    public CharacterRepository CreateRepository() => new(Database);

    private void ClearSeededContent()
    {
        using SqliteConnection connection = Database.Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "DELETE FROM characters;";
        command.ExecuteNonQuery();
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        // The provider pools connections, so the file stays open until the pool is
        // cleared.
        SqliteConnection.ClearAllPools();

        foreach (string path in new[] { Path, Path + "-wal", Path + "-shm" })
        {
            try
            {
                File.Delete(path);
            }
            catch (IOException)
            {
                // A leftover temp file is harmless.
            }
        }
    }
}
