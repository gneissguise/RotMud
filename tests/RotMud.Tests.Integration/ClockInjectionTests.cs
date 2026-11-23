using Microsoft.Data.Sqlite;
using RotMud.Server.Persistence;

namespace RotMud.Tests.Integration;

/// <summary>
/// The wall-clock reads that used to make a stored stamp untestable: area documents and report rows
/// now take an injected <see cref="TimeProvider"/>.
/// </summary>
[Collection("Sqlite")]
[Trait("Suite", "Integration")]
[Trait("Speed", "Fast")]
public class ClockInjectionTests
{
    [Fact]
    public void AreaStore_StampsTheDocumentWithTheInjectedClock()
    {
        using TempDatabase database = new();
        FakeTimeProvider clock = new(new DateTimeOffset(2001, 2, 3, 4, 5, 6, TimeSpan.Zero));
        AreaStore store = new(database.Database, clock);

        store.SaveArea(3000, "test.are", "text");

        Assert.Equal("2001-02-03T04:05:06Z", ReadStamp(database.Database, "area_documents", "updated_at"));
    }

    [Fact]
    public void NoteRepository_StampsTheReportWithTheInjectedClock()
    {
        using TempDatabase database = new();
        FakeTimeProvider clock = new(new DateTimeOffset(2001, 2, 3, 4, 5, 6, TimeSpan.Zero));

        NoteRepository.AppendReport(database.Database, "bugs", "Actor", "a bug", clock);

        Assert.Equal("2001-02-03 04:05:06Z", ReadStamp(database.Database, "reports", "stamp"));
    }

    private static string ReadStamp(SqliteDatabase database, string table, string column)
    {
        using SqliteConnection connection = database.Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = $"SELECT {column} FROM {table} ORDER BY rowid DESC LIMIT 1;";
        return (string)command.ExecuteScalar()!;
    }
}
