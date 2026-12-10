using Microsoft.Data.Sqlite;
using RotMud.Server.Migrations;
using RotMud.Server.Persistence;
using RotMud.Server.Persistence.Migrations;
using RotMud.TestKit;

namespace RotMud.Tests.Security;

/// <summary>
/// The two places a name decides where something is written, and the one place it looks like a
/// path but is a key.
/// </summary>
/// <remarks>
/// <para>
/// A snapshot turns a table name into a directory name under the migrations directory, so a name
/// carrying a separator or a parent reference would write outside it. The writer refuses anything
/// that is not a short lowercase identifier, and the refusal comes before the database is opened,
/// which is why the cases need no file.
/// </para>
/// <para>
/// An area's file name is the other side of the same question and the answer is the interesting
/// part: since 6.18 the corpus is read-only and <c>asave</c> writes a row keyed by the name, so a
/// hostile name lands in a column and creates no file. The case asserts the absence of the file as
/// well as the presence of the row, because the failure it guards is somebody reintroducing a
/// write.
/// </para>
/// </remarks>
[Collection(TestCollections.Sqlite)]
[Trait("Suite", "Security")]
[Trait("Speed", "Slow")]
public class PathTraversalTests
{
    [Theory]
    [InlineData("../escape")]
    [InlineData("a/../b")]
    [InlineData("a/b")]
    [InlineData("/etc/passwd")]
    [InlineData("../../content/migrations/0003_evil")]
    [InlineData("characters;--")]
    [InlineData("Characters")]
    [InlineData(" characters")]
    [InlineData("two words")]
    [InlineData("1characters")]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    public void ASnapshotNameMustBeASafeIdentifier(string table)
    {
        using TempDirectory directory = new();

        // The database exists, so the only thing left that can refuse this is the name itself.
        string databasePath = Path.Combine(directory.Path, "rotmud.db");
        File.WriteAllBytes(databasePath, []);

        MigrationException error = Assert.Throws<MigrationException>(() =>
            SnapshotWriter.Write(databasePath, directory.Path, table));

        Assert.Contains("is not a table name", error.Message, StringComparison.Ordinal);
        Assert.Empty(Directory.GetDirectories(directory.Path));
    }

    [Fact]
    public void ABlankSnapshotNameIsAnArgumentError()
    {
        using TempDirectory directory = new();

        Assert.Throws<ArgumentException>(() =>
            SnapshotWriter.Write(Path.Combine(directory.Path, "rotmud.db"), directory.Path, " "));
    }

    [Fact]
    public void AValidSnapshotNameStillWritesOneVersion()
    {
        using TempDirectory directory = new();

        // A history of one version that creates the table, so the writer has something earlier to
        // replay when it proves the snapshot it is about to write.
        string first = Path.Combine(directory.Path, "0001_create_probe");
        Directory.CreateDirectory(first);
        File.WriteAllText(Path.Combine(first, "up.sql"), "CREATE TABLE probe (id INTEGER PRIMARY KEY, name TEXT NOT NULL);\n");
        File.WriteAllText(Path.Combine(first, "down.sql"), "DROP TABLE probe;\n");

        MigrationCatalog catalog = MigrationCatalog.Load(directory.Path);

        using TempDatabase database = new(catalog);

        using (SqliteConnection connection = new($"Data Source={database.Path}"))
        {
            connection.Open();

            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = "INSERT INTO probe (name) VALUES ('one'), ('two');";
            command.ExecuteNonQuery();
        }

        SnapshotResult result = SnapshotWriter.Write(database.Path, directory.Path, "probe");

        Assert.Equal(2, result.Version);
        Assert.Equal("seed_probe", result.Name);
        Assert.Equal(directory.Path, Path.GetDirectoryName(result.Directory));
        Assert.True(File.Exists(Path.Combine(result.Directory, "up.sql")));
        Assert.True(File.Exists(Path.Combine(result.Directory, "down.sql")));
    }

    [Fact]
    public void AnAreaFileNameIsAKeyAndCreatesNoFile()
    {
        using TempDatabase database = new();
        using TempDirectory directory = new();

        AreaStore store = new(database.Database);

        store.SaveArea(9000, "../../escape.are", "#AREADATA\nName Hostile~\nEnd\n");

        StoredArea stored = Assert.Single(store.LoadAreas());

        Assert.Equal("../../escape.are", stored.FileName);
        Assert.Empty(Directory.GetFileSystemEntries(directory.Path));
        Assert.False(File.Exists(Path.Combine(directory.Path, "escape.are")));
    }
}
