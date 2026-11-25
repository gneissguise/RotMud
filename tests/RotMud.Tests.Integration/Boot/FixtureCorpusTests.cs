using System.Diagnostics;
using Microsoft.Data.Sqlite;
using RotMud.Core.Domain;
using RotMud.Server.Boot;
using RotMud.Server.Persistence;
using RotMud.Server.Persistence.Migrations;

namespace RotMud.Tests.Integration;

/// <summary>
/// The checked-in fixture corpus: a boot with known counts, the licence help entries it supplies,
/// and the migration pair beside it.
/// </summary>
[Collection("Sqlite")]
[Trait("Suite", "Integration")]
[Trait("Speed", "Fast")]
public class FixtureCorpusTests
{
    [Fact]
    public void FixtureCorpus_BootsWithKnownCounts()
    {
        using TempDatabase database = new();
        Stopwatch elapsed = Stopwatch.StartNew();

        WorldBootResult result = FixtureCorpus.Boot(new AreaStore(database.Database), database.Database);

        elapsed.Stop();

        Assert.True(
            elapsed.Elapsed < TimeSpan.FromSeconds(1),
            $"The fixture corpus took {elapsed.Elapsed.TotalMilliseconds:F0} ms to boot.");

        Assert.Equal(FixtureCorpus.Areas, result.CorpusAreas);
        Assert.Equal(FixtureCorpus.Areas, result.World.Areas.Count);
        Assert.Equal(FixtureCorpus.Rooms, result.World.Rooms.Count);
        Assert.Equal(FixtureCorpus.Helps, result.World.Helps.Count);
        Assert.Equal(FixtureCorpus.Notes, result.Notes);
        Assert.Equal(0, result.Wizards);

        int mobiles = 0;
        int objects = 0;
        int resets = 0;
        int shops = 0;
        int specials = 0;

        foreach (Area area in result.World.Areas)
        {
            mobiles += area.Mobiles.Count;
            objects += area.Objects.Count;
            shops += area.Shops.Count;
            specials += area.Specials.Count;

            foreach (RoomData room in area.Rooms)
            {
                resets += room.Resets.Count;
            }
        }

        Assert.Equal(FixtureCorpus.Mobiles, mobiles);
        Assert.Equal(FixtureCorpus.Objects, objects);
        Assert.Equal(FixtureCorpus.Resets, resets);
        Assert.Equal(FixtureCorpus.Shops, shops);
        Assert.Equal(FixtureCorpus.Specials, specials);
        Assert.Empty(result.World.Diagnostics);
    }

    [Fact]
    public void FixtureCorpus_CarriesTheLicenceHelpEntries()
    {
        using TempDatabase database = new();

        WorldBootResult result = FixtureCorpus.Boot(new AreaStore(database.Database), database.Database);

        foreach (string keyword in new[] { "merc", "rom", "rot" })
        {
            HelpData help = Assert.Single(
                result.World.Helps,
                entry => entry.Keywords.Split(' ').Contains(keyword, StringComparer.OrdinalIgnoreCase));

            Assert.True(help.Level < 0);
        }
    }

    [Fact]
    public void FixtureCorpus_AppliesAndRevertsItsMigration()
    {
        MigrationCatalog migrations = MigrationCatalog.Load(FixtureCorpus.MigrationsDirectory);

        using TempDatabase database = new(migrations);

        using (SqliteConnection connection = database.Database.Open())
        {
            Assert.Equal(1, MigrationLedger.NewestVersion(connection));
            Assert.True(TableExists(connection, "fixture_rows"));
        }

        RollbackReport report = MigrationRunner.Downgrade(database.Database, migrations, toVersion: 0, force: true);

        Assert.Equal(1, report.Reverted);
        Assert.Equal(0, report.Version);

        using (SqliteConnection connection = database.Database.Open())
        {
            Assert.Equal(0, MigrationLedger.NewestVersion(connection));
            Assert.False(TableExists(connection, "fixture_rows"));
        }
    }

    private static bool TableExists(SqliteConnection connection, string table)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT count(*) FROM sqlite_master WHERE type = 'table' AND name = $name;";
        command.Parameters.AddWithValue("$name", table);

        return Convert.ToInt64(
            command.ExecuteScalar(),
            System.Globalization.CultureInfo.InvariantCulture) == 1;
    }
}
