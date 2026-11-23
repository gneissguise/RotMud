using System.Data;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using RotMud.Server.Persistence;
using RotMud.Server.Persistence.Migrations;

namespace RotMud.Tests.Integration;

/// <summary>
/// The <see cref="IDatabase"/> seam: delegation by default and the store failure paths through a
/// faulting handle and a corrupt row.
/// </summary>
[Collection("Sqlite")]
[Trait("Suite", "Integration")]
[Trait("Speed", "Fast")]
public class DatabaseSeamTests
{
    [Fact]
    public void FaultingDatabase_DelegatesEveryCallByDefault()
    {
        using TempDatabase temp = new();
        FaultingDatabase database = new(temp.Database);

        Assert.Equal(temp.Path, database.DatabasePath);

        using SqliteConnection connection = database.Open();
        Assert.Equal(ConnectionState.Open, connection.State);

        MigrationReport report = database.Initialize(MigrationCatalog.Shipped);
        Assert.Equal(0, report.Pending);
    }

    [Fact]
    public void FaultingDatabase_InitializeFaultIsThrown()
    {
        using TempDatabase temp = new();
        FaultingDatabase database = new(temp.Database)
        {
            InitializeFault = new InvalidOperationException("migration refused"),
        };

        Assert.Throws<InvalidOperationException>(() => database.Initialize());
    }

    [Fact]
    public async Task CharacterRepository_SurfacesABusyOpen()
    {
        using TempDatabase temp = new();
        FaultingDatabase database = new(temp.Database)
        {
            OpenFault = new SqliteException("database is locked", 5),
        };

        CharacterRepository repository = new(database);

        SqliteException error = await Assert.ThrowsAsync<SqliteException>(
            async () => await repository.LoadAsync("tester"));

        Assert.Equal(5, error.SqliteErrorCode);
    }

    [Fact]
    public void BanStore_SurfacesACannotOpenFault()
    {
        using TempDatabase temp = new();
        FaultingDatabase database = new(temp.Database)
        {
            OpenFault = new SqliteException("unable to open database file", 14),
        };

        BanStore store = new(database);

        SqliteException error = Assert.Throws<SqliteException>(() => store.Load());

        Assert.Equal(14, error.SqliteErrorCode);
    }

    [Fact]
    public void AreaStore_SurfacesAFaultOnLoad()
    {
        using TempDatabase temp = new();
        FaultingDatabase database = new(temp.Database)
        {
            OpenFault = new SqliteException("disk I/O error", 10),
        };

        AreaStore store = new(database);

        Assert.Throws<SqliteException>(() => store.LoadAreas());
    }

    [Fact]
    public void NoteRepository_SurfacesAFaultOnCount()
    {
        using TempDatabase temp = new();
        FaultingDatabase database = new(temp.Database)
        {
            OpenFault = new SqliteException("database is locked", 5),
        };

        Assert.Throws<SqliteException>(() => NoteRepository.Count(database));
    }

    [Fact]
    public async Task CharacterRepository_SurfacesACorruptDocument()
    {
        using TempDatabase temp = new();
        using (SqliteConnection connection = temp.Database.Open())
        using (SqliteCommand command = connection.CreateCommand())
        {
            command.CommandText =
                """
                INSERT INTO characters (name_normalized, level, password_hash, updated_at, data)
                VALUES ('corrupt', 1, 'not-a-hash', '2001-01-01T00:00:00Z', '{not json');
                """;
            command.ExecuteNonQuery();
        }

        CharacterRepository repository = new(temp.Database);

        await Assert.ThrowsAsync<JsonException>(async () => await repository.LoadAsync("corrupt"));
    }
}
