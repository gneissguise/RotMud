using RotMud.Core.Domain;
using RotMud.Core.Serialization;
using RotMud.IO.Area;
using RotMud.Server.Configuration;
using RotMud.Server.Migrations;
using RotMud.Server.Persistence;
using RotMud.Server.Security;
using RotMud.TestKit;

namespace RotMud.Tests.Security;

/// <summary>
/// Player and operator text is data: a name, a line, a table argument, or a description never
/// becomes part of a statement or a record terminator.
/// </summary>
/// <remarks>
/// <para>
/// Every case here is a string that would do something if the code built a statement by
/// concatenation. The repository compares a bound parameter, the dump verb asks
/// <c>sqlite_master</c> whether the name exists before it quotes it, and the area writer strips the
/// two characters its format cannot carry, so each attempt reads as a value and finds nothing.
/// </para>
/// <para>
/// The last case is the one a format string would break: a description full of quotes, semicolons,
/// braces, and a brace token survives a save and a load unchanged, because nothing between the
/// socket and the row treats it as a template.
/// </para>
/// </remarks>
[Collection(TestCollections.Sqlite)]
[Trait("Suite", "Security")]
[Trait("Speed", "Slow")]
public class InjectionTests
{
    private static readonly string Migrations = Path.Combine(
        ContentPaths.LocateRepositoryRoot(AppContext.BaseDirectory),
        "content",
        "migrations");

    [Theory]
    [InlineData("' OR 1=1 --")]
    [InlineData("ameroth'--")]
    [InlineData("ameroth'; DROP TABLE characters; --")]
    [InlineData("1' UNION SELECT password_hash FROM characters --")]
    public async Task ASqlMetacharacterInANameIsAValueAndFindsNothing(string attempt)
    {
        using TempDatabase database = new();

        await RegisterAsync(database, "Ameroth", "hunter2");

        string name = CharacterSaveData.NormalizeName(attempt);

        Assert.Null(await database.CreateRepository().LoadAsync(name, TestContext.Current.CancellationToken));
        Assert.Null(await database.CreateRepository().LoadPasswordHashAsync(name, TestContext.Current.CancellationToken));

        // The row the attempt was aimed at is still there and still only reachable by its own name.
        Assert.NotNull(await database.CreateRepository().LoadAsync("ameroth", TestContext.Current.CancellationToken));
        Assert.Equal(1, await database.CreateRepository().CountAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ALikeWildcardInANameMatchesNothingElse()
    {
        using TempDatabase database = new();

        await RegisterAsync(database, "Ameroth", "hunter2");
        await RegisterAsync(database, "Ambrose", "hunter2");

        // The lookup is an equality against an indexed column, so a wildcard is a character.
        Assert.Null(await database.CreateRepository().LoadAsync("%", TestContext.Current.CancellationToken));
        Assert.Null(await database.CreateRepository().LoadAsync("_meroth", TestContext.Current.CancellationToken));
        Assert.Null(await database.CreateRepository().LoadAsync("%eroth%", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task TheDumpVerbReadsTheTableAsANameAndTheTableSurvives()
    {
        using TempDatabase database = new();
        await RegisterAsync(database, "Ameroth", "hunter2");

        MigrationRequest request = MigrateVerbs.Parse(
            ["--migrate", "dump", "--table", "characters; DROP TABLE characters; --"],
            out _);

        StringWriter output = new();
        StringWriter error = new();

        int exit = MigrateVerbs.Run(request, database.Path, Migrations, output, error);

        Assert.Equal(1, exit);
        Assert.Contains("There is no table named", error.ToString(), StringComparison.Ordinal);
        Assert.Equal(1, await database.CreateRepository().CountAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public void ATildeCannotEndARecordEarly()
    {
        Area area = new(new AreaHeader
        {
            FileName = "inject.are",
            Name = "Inject",
            MinVnum = 4000,
            MaxVnum = 4099,
        })
        {
            Rooms =
            [
                new RoomData
                {
                    Vnum = 4000,
                    Name = "A room",
                    Description = "The wall says: ~\n#OBJECTS\n#4001\nshield~\nAn object appears.\n~\n",
                },
            ],
        };

        AreaFile reloaded = AreaLoader.Load(AreaWriter.Write(area), "inject.are");

        // fix_string drops the terminator, so the paragraph is one field rather than a record
        // boundary, and the file still holds exactly the record it was meant to.
        Assert.Single(reloaded.Rooms);
        Assert.Empty(reloaded.Objects);
        Assert.DoesNotContain('~', reloaded.Rooms[0].Description);
        Assert.Contains("#OBJECTS", reloaded.Rooms[0].Description, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ADescriptionFullOfStatementCharactersRoundTripsUnchanged()
    {
        const string hostile =
            "He said \"hi\"; DROP TABLE characters; -- {rred{x ' OR 1=1 -- {{braces}} 100% \\ %s %d {0}";

        using TempDatabase database = new();

        CharacterSaveData save = CharacterSaveData.FromCharacter(
            new Character(1, "Ameroth") { Description = hostile },
            new DateTimeOffset(2026, 11, 25, 12, 0, 0, TimeSpan.Zero));

        await database.CreateRepository().CreateAsync(
            save,
            new Argon2idPasswordHasher(Argon2Options.CheapForTests).Hash("hunter2"), TestContext.Current.CancellationToken);

        CharacterSaveData? reloaded = await database.CreateRepository().LoadAsync("ameroth", TestContext.Current.CancellationToken);

        Assert.NotNull(reloaded);
        Assert.Equal(hostile, reloaded.Description);
    }

    private static async Task RegisterAsync(TempDatabase database, string name, string password)
    {
        CharacterSaveData save = CharacterSaveData.FromCharacter(
            new Character(0, name),
            new DateTimeOffset(2026, 11, 25, 12, 0, 0, TimeSpan.Zero));

        await database.CreateRepository().CreateAsync(save, new Argon2idPasswordHasher().Hash(password));
    }
}
