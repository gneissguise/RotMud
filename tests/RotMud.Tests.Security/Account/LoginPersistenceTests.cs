using System.Net.WebSockets;
using System.Text;
using Microsoft.Data.Sqlite;
using RotMud.Commands.Interp;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Progression;
using RotMud.Core.Serialization;
using RotMud.Server.Net;
using RotMud.Server.Persistence;
using RotMud.Server.Security;

namespace RotMud.Tests.Security;

/// <summary>
/// Drives the production login flow, including character creation, over a real
/// SQLite file.
/// </summary>
[Collection("Sqlite")]
[Trait("Suite", "Security")]
[Trait("Speed", "Slow")]
public class LoginPersistenceTests
{
    private static readonly TimeSpan PostedTimeout = TimeSpan.FromSeconds(2);

    /// <summary>Class index of the warrior, the class the default creation walk picks.</summary>
    private const int WarriorClass = 3;

    private sealed class Harness : IDisposable
    {
        public Harness(TempDatabase database, params int[] roomVnums)
        {
            Database = database;
            World = new MudWorld();
            Writer = new PromptWriter();
            Sessions = new SessionRegistry();
            Session = new DescriptorData(1, new ConnectionChannel(), new OutboundBuffer(), "test");
            Repository = database.CreateRepository();

            Area area = new(new AreaHeader
            {
                FileName = "test.are",
                Name = "Test",
                MinVnum = 1000,
                MaxVnum = 3999,
            });

            Area = area;

            foreach (int vnum in roomVnums)
            {
                area.Rooms.Add(new RoomData
                {
                    Vnum = vnum,
                    Name = "A room",
                    Description = "It is plain.",
                });
            }

            World.AddArea(area);

            Argon2idPasswordHasher hasher = new();

            SessionCommandSink sink = new(
                Sessions,
                Writer,
                new CharacterSaver(TimeProvider.System),
                new CharacterDeleter(),
                new BoardSaver(new SqliteDatabase(
                    Path.Combine(Path.GetTempPath(), "rotmud-boards-test.db"))));

            Flow = new LoginFlow(
                World,
                new PersistentAuthenticator(
                    Repository,
                    new CharacterCredentialVerifier(hasher, null),
                    TimeProvider.System),
                new CharacterRegistrar(Repository),
                hasher,
                TimeProvider.System,
                Writer,
                new LoginOptions(),
                Sessions,
                new GameCommandExecutor(World, new Interpreter(), sink),
                sink,
                new BanStore(database.Database),
                new FakeServerControl());
        }

        public TempDatabase Database { get; }

        /// <summary>Area the harness loaded, so a test can add object prototypes to it.</summary>
        public Area Area { get; }

        public MudWorld World { get; }

        public CharacterRepository Repository { get; }

        public PromptWriter Writer { get; }

        public SessionRegistry Sessions { get; }

        public DescriptorData Session { get; }

        public LoginFlow Flow { get; }

        /// <summary>Logs an existing character in: the name, then the password.</summary>
        /// <param name="name">Name to type.</param>
        /// <param name="password">Password to type.</param>
        /// <returns>Everything the writer emitted.</returns>
        public async Task<string> LoginAsync(string name, string password)
        {
            Flow.Begin(Session);
            Flush();

            string text = await SubmitAsync(name) + await SubmitAsync(password);

            if (Session.State == ConnectionState.ReadMotd)
            {
                text += Submit(" ");
            }

            return text;
        }

        /// <summary>Creates a character through every creation state.</summary>
        /// <param name="name">Name to claim.</param>
        /// <param name="password">Password to set and confirm.</param>
        /// <param name="race">Race word.</param>
        /// <param name="sex">Sex letter.</param>
        /// <param name="className">Class word.</param>
        /// <param name="alignment">Alignment letter.</param>
        /// <param name="customize">Answer to the customization question.</param>
        /// <param name="weapon">Weapon word, or null to take the first one offered.</param>
        /// <returns>Everything the writer emitted.</returns>
        public async Task<string> CreateAsync(
            string name,
            string password,
            string race = "human",
            string sex = "m",
            string className = "warrior",
            string alignment = "n",
            string customize = "n",
            string? weapon = null)
        {
            StringBuilder text = new(await CreateUntilCustomizeAsync(name, password, race, sex, className, alignment));

            string offered = Submit(customize);
            text.Append(offered);
            text.Append(await SubmitAsync(weapon ?? OfferedWeapon(offered)));

            if (Session.State == ConnectionState.ReadMotd)
            {
                text.Append(Submit(" "));
            }

            return text.ToString();
        }

        /// <summary>Walks creation up to the customization question.</summary>
        /// <param name="name">Name to claim.</param>
        /// <param name="password">Password to set and confirm.</param>
        /// <param name="race">Race word.</param>
        /// <param name="sex">Sex letter.</param>
        /// <param name="className">Class word.</param>
        /// <param name="alignment">Alignment letter.</param>
        /// <returns>Everything the writer emitted.</returns>
        public async Task<string> CreateUntilCustomizeAsync(
            string name,
            string password,
            string race = "human",
            string sex = "m",
            string className = "warrior",
            string alignment = "n")
        {
            Flow.Begin(Session);
            Flush();

            StringBuilder text = new();
            text.Append(await SubmitAsync(name));
            text.Append(Submit("y"));
            text.Append(await SubmitAsync(password));
            text.Append(await SubmitAsync(password));
            text.Append(Submit(race));
            text.Append(Submit(sex));
            text.Append(Submit(className));
            text.Append(await SubmitAsync(alignment));

            return text.ToString();
        }

        /// <summary>
        /// Reads the first weapon name the prompt offered, so the harness does not have to
        /// know which weapon skill a race and class combination starts with.
        /// </summary>
        /// <param name="text">Text the customization answer produced.</param>
        /// <returns>The first offered name, or <c>sword</c> when none was found.</returns>
        private static string OfferedWeapon(string text)
        {
            const string Header = "choices:";

            int header = text.LastIndexOf(Header, StringComparison.Ordinal);

            if (header < 0)
            {
                return "sword";
            }

            int start = header + Header.Length;

            while (start < text.Length && (text[start] == '\r' || text[start] == '\n'))
            {
                start++;
            }

            int end = start;

            while (end < text.Length && !char.IsWhiteSpace(text[end]))
            {
                end++;
            }

            return end > start ? text[start..end] : "sword";
        }

        /// <summary>Sends a line whose handling is synchronous.</summary>
        /// <param name="line">Line to send.</param>
        /// <returns>Text emitted.</returns>
        public string Submit(string line)
        {
            Session.CommandSinceLastOutput = true;
            Flow.Handle(Session, line);

            return Flush();
        }

        /// <summary>
        /// Sends a line whose handling finishes on the thread pool, then waits for
        /// the posted callback and runs it.
        /// </summary>
        /// <param name="line">Line to send.</param>
        /// <returns>Text emitted by both halves.</returns>
        public async Task<string> SubmitAsync(string line)
        {
            // Registered before the line is handled, so a callback posted from the pool between the
            // two cannot be missed.
            Task posted = World.WaitForActionAsync();

            Session.CommandSinceLastOutput = true;
            Flow.Handle(Session, line);

            StringBuilder text = new(Flush());

            try
            {
                await posted.WaitAsync(PostedTimeout).ConfigureAwait(false);
            }
            catch (TimeoutException)
            {
                // A line whose handling is synchronous posts nothing, and the drain below tolerates
                // an empty queue.
            }

            World.DrainActions();
            text.Append(Flush());

            return text.ToString();
        }

        public void Dispose() => Session.Output.Dispose();

        private string Flush()
        {
            Writer.Flush(Session);
            return Drain();
        }

        private string Drain()
        {
            StringBuilder text = new();

            while (Session.Output.TryRead(out OutboundChunk chunk))
            {
                if (chunk.MessageType == WebSocketMessageType.Text)
                {
                    text.Append(Encoding.UTF8.GetString(chunk.Memory.Span));
                }

                Session.Output.Release(chunk);
            }

            return text.ToString();
        }
    }

    [Fact]
    public async Task CreationWalksEveryStateAndRegistersTheCharacter()
    {
        using TempDatabase database = new();
        using Harness harness = new(database, 3001);

        _ = await harness.CreateAsync("Ameroth", "hunter2");

        Assert.NotNull(harness.Session.Character);
        Assert.Same(harness.Session.Character, harness.World.Characters[0]);
        Assert.Equal(3001, harness.Session.Character.InRoom?.Vnum);
        Assert.Equal(ConnectionState.Playing, harness.Session.State);

        CharacterSaveData? stored = await harness.Repository.LoadAsync("ameroth", TestContext.Current.CancellationToken);

        Assert.NotNull(stored);
        Assert.Equal("Ameroth", stored.Name);
        Assert.Equal(1, stored.Level);
        Assert.Equal(RaceTable.Lookup("human")!.Index, stored.Race);
        Assert.Equal(1, stored.Sex);
        Assert.Equal(3, stored.Class);
        Assert.Equal(0, stored.Alignment);
        Assert.Equal(100, stored.MaxHit);
        Assert.All(stored.ArmorClass, slot => Assert.Equal(100, slot));
    }

    private static async Task<string> LoginCreate(Harness harness) =>
        await harness.CreateAsync("Ameroth", "hunter2");

    [Fact]
    public async Task ANewCharacterStampsTheSessionAndTheSheetReadsTheAgeBack()
    {
        using TempDatabase database = new();
        using Harness harness = new(database, 3001);

        _ = await LoginCreate(harness);

        Character character = harness.Session.Character!;

        // clear_char stamps logon when the struct is allocated, so the clock starts here.
        Assert.True(character.Logon > 0);
        Assert.Equal(0, character.Played);

        string sheet = CommandFixtures.Run(harness.World, character, "score");

        Assert.Contains("Level {B1{x,  {B17{x years old.", sheet, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ASaveAfterALoginBanksTheSessionItJustSpent()
    {
        using TempDatabase database = new();
        using Harness harness = new(database, 3001);

        _ = await LoginCreate(harness);

        Character character = harness.Session.Character!;
        long now = harness.World.NowSeconds;

        // Two banked hours plus the hour this session has run for.
        character.Played = 7_200;
        character.Logon = now - 3_600;

        CharacterSaveData save = CharacterSaveData.FromCharacter(
            character,
            DateTimeOffset.FromUnixTimeSeconds(now));

        Assert.Equal(10_800, save.Played);
    }

    [Fact]
    public async Task CreationReportsThePromptsInSourceOrder()
    {
        using TempDatabase database = new();
        using Harness harness = new(database, 3001);

        string output = await harness.CreateAsync("Ameroth", "hunter2");

        Assert.Contains("New character.", output, StringComparison.Ordinal);
        Assert.Contains("Give me a password for Ameroth:", output, StringComparison.Ordinal);
        Assert.Contains("Please retype password:", output, StringComparison.Ordinal);
        Assert.Contains("The following races are available:", output, StringComparison.Ordinal);
        Assert.Contains("What is your sex (M/F/N)?", output, StringComparison.Ordinal);
        Assert.Contains("The following classes are available:", output, StringComparison.Ordinal);
        Assert.Contains("Which alignment (G/N/E)?", output, StringComparison.Ordinal);
        Assert.Contains("Customize (Y/N)?", output, StringComparison.Ordinal);
        Assert.Contains("Please pick a weapon from the following choices:", output, StringComparison.Ordinal);
        Assert.Contains("Welcome to ROT 1.4.", output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AShortPasswordIsRefusedAndRetried()
    {
        using TempDatabase database = new();
        using Harness harness = new(database, 3001);
        harness.Flow.Begin(harness.Session);

        Assert.Equal(ConnectionState.GetName, harness.Session.State);
        await harness.SubmitAsync("Ameroth");
        harness.Submit("y");

        Assert.Equal(ConnectionState.GetNewPassword, harness.Session.State);

        string refusal = harness.Submit("abc");

        Assert.Contains("Password must be at least five characters long.", refusal, StringComparison.Ordinal);
        Assert.Equal(ConnectionState.GetNewPassword, harness.Session.State);
    }

    [Fact]
    public async Task AMismatchedConfirmationAsksAgain()
    {
        using TempDatabase database = new();
        using Harness harness = new(database, 3001);
        harness.Flow.Begin(harness.Session);
        await harness.SubmitAsync("Ameroth");
        harness.Submit("y");
        await harness.SubmitAsync("hunter2");

        Assert.Equal(ConnectionState.ConfirmNewPassword, harness.Session.State);

        string mismatch = await harness.SubmitAsync("different");

        Assert.Contains("Passwords don't match.", mismatch, StringComparison.Ordinal);
        Assert.Equal(ConnectionState.GetNewPassword, harness.Session.State);
    }

    [Fact]
    public async Task AnUnknownRaceAndAWrongTierClassAreRefused()
    {
        using TempDatabase database = new();
        using Harness harness = new(database, 3001);
        harness.Flow.Begin(harness.Session);
        await harness.SubmitAsync("Ameroth");
        harness.Submit("y");
        await harness.SubmitAsync("hunter2");
        await harness.SubmitAsync("hunter2");

        Assert.Equal(ConnectionState.GetNewRace, harness.Session.State);
        Assert.Contains("That is not a valid race.", harness.Submit("wombat"), StringComparison.Ordinal);

        harness.Submit("human");
        Assert.Equal(ConnectionState.GetNewSex, harness.Session.State);
        Assert.Contains("That's not a sex.", harness.Submit("x"), StringComparison.Ordinal);

        harness.Submit("m");
        Assert.Equal(ConnectionState.GetNewClass, harness.Session.State);

        // Only the first seven classes are offered to a new player.
        Assert.Contains("That's not a first tier class.", harness.Submit("lich"), StringComparison.Ordinal);
        Assert.Equal(ConnectionState.GetNewClass, harness.Session.State);

        harness.Submit("mage");
        Assert.Equal(ConnectionState.GetAlignment, harness.Session.State);
        Assert.Contains("That's not a valid alignment.", harness.Submit("z"), StringComparison.Ordinal);
        Assert.Equal(ConnectionState.GetAlignment, harness.Session.State);
    }

    [Fact]
    public async Task DecliningCustomizationBuysTheClassDefaultGroup()
    {
        using TempDatabase database = new();
        using Harness harness = new(database, 3001);

        string output = await harness.CreateAsync("Ameroth", "hunter2", customize: "n");

        Assert.Contains("Please pick a weapon from the following choices:", output, StringComparison.Ordinal);

        CharacterSaveData? stored = await harness.Repository.LoadAsync("ameroth", TestContext.Current.CancellationToken);
        int warriorDefault = GroupTable.Lookup("warrior default");

        Assert.NotNull(stored);

        // The deduct argument charges the package to the point total, which a human warrior
        // can afford because the race itself costs nothing.
        Assert.Equal(GroupTable.RatingOf(warriorDefault, WarriorClass), stored.CreationPoints);
        Assert.True(stored.KnownGroups[warriorDefault]);
        Assert.True(stored.Learned[SkillTable.Lookup("bash")] > 0);
    }

    [Fact]
    public async Task CustomizingKeepsTheGroupItBoughtAndTheWeaponItPicked()
    {
        using TempDatabase database = new();
        using Harness harness = new(database, 3001);

        await harness.CreateUntilCustomizeAsync("Ameroth", "hunter2");

        harness.Submit("y");

        // combat is a mage package, so a warrior is told it is not on offer.
        Assert.Contains(
            "That group is not available.",
            harness.Submit("add combat"),
            StringComparison.Ordinal);

        Assert.Contains(
            "weaponsmaster group added",
            harness.Submit("add weaponsmaster"),
            StringComparison.Ordinal);

        string summary = harness.Submit("done");

        Assert.Contains("Creation points: 20", summary, StringComparison.Ordinal);
        Assert.Contains("Experience per level: 1000", summary, StringComparison.Ordinal);
        Assert.Contains("Please pick a weapon from the following choices:", summary, StringComparison.Ordinal);

        await harness.SubmitAsync("axe");

        CharacterSaveData? stored = await harness.Repository.LoadAsync("ameroth", TestContext.Current.CancellationToken);
        int weaponsmaster = GroupTable.Lookup("weaponsmaster");

        Assert.NotNull(stored);
        Assert.Equal(GroupTable.RatingOf(weaponsmaster, WarriorClass), stored.CreationPoints);
        Assert.True(stored.KnownGroups[weaponsmaster]);
        Assert.Equal(40, stored.Learned[SkillTable.Lookup("axe")]);
        Assert.True(stored.Learned[SkillTable.Lookup("dagger")] > 0);
    }

    [Fact]
    public async Task AnUnknownWeaponIsRefusedWithTheChoices()
    {
        using TempDatabase database = new();
        using Harness harness = new(database, 3001);

        await harness.CreateUntilCustomizeAsync("Ameroth", "hunter2");
        harness.Submit("n");

        string refusal = harness.Submit("banana");

        Assert.Contains("That's not a valid selection. Choices are:", refusal, StringComparison.Ordinal);
        Assert.Contains("sword", refusal, StringComparison.Ordinal);
        Assert.Contains("Your choice?", refusal, StringComparison.Ordinal);
        Assert.Equal(ConnectionState.PickWeapon, harness.Session.State);
    }

    [Fact]
    public async Task CreationAppliesTheRaceAttributes()
    {
        using TempDatabase database = new();
        using Harness harness = new(database, 3001);

        await harness.CreateAsync("Ameroth", "hunter2", race: "elf", sex: "f", className: "thief", alignment: "e");

        CharacterSaveData? stored = await harness.Repository.LoadAsync("ameroth", TestContext.Current.CancellationToken);
        PlayerRace elf = RaceTable.Lookup("elf")!;

        Assert.NotNull(stored);
        Assert.Equal(elf.Index, stored.Race);
        Assert.Equal(elf.Size, stored.Size);
        Assert.Equal((ulong)elf.AffectedBy, stored.AffectedBy);
        Assert.Equal(2, stored.Sex);
        Assert.Equal(2, stored.Class);
        Assert.Equal(-750, stored.Alignment);

        // CharacterCreation adds three to the class prime, which for a thief is dexterity.
        int[] expected = [.. elf.StartingStats];
        expected[Stats.Dexterity] += 3;

        Assert.Equal(expected, stored.PermStats);
    }

    [Fact]
    public async Task CreationFinishesTheCharacterLikeNanny()
    {
        using TempDatabase database = new();
        using Harness harness = new(database, 3001);

        await harness.CreateAsync("Ameroth", "hunter2", race: "human", sex: "m", className: "warrior", alignment: "n");

        CharacterSaveData? stored = await harness.Repository.LoadAsync("ameroth", TestContext.Current.CancellationToken);

        Assert.NotNull(stored);
        Assert.Equal(1, stored.Level);
        Assert.Equal(CharacterCreation.StartingPractice, stored.Practice);
        Assert.Equal(CharacterCreation.StartingTrain, stored.Train);
        Assert.Equal(" the Swordpupil", stored.Title);
        Assert.Equal(Experience.Cost(harness.Session.Character!), stored.Experience);
        Assert.Equal(stored.MaxHit, stored.Hit);
        Assert.Equal(stored.MaxMana, stored.Mana);
        Assert.Equal(stored.MaxMove, stored.Move);
    }

    [Fact]
    public async Task ASecondSessionRestoresTheStoredStateAndRoom()
    {
        using TempDatabase database = new();

        using (Harness first = new(database, 3001, 3050))
        {
            await first.CreateAsync("Ameroth", "hunter2");

            Character character = first.Session.Character!;
            character.Level = 30;
            character.Currency = new Core.Money.Currency(3, 0, 0);

            Room elsewhere = first.World.GetRoom(3050)!;
            character.LeaveRoom();
            character.MoveToRoom(elsewhere);

            CharacterSaveData save = CharacterSaveData.FromCharacter(character, DateTimeOffset.UtcNow);
            Assert.True(await first.Repository.SaveAsync(save, TestContext.Current.CancellationToken));
        }

        using Harness second = new(database, 3001, 3050);
        await second.LoginAsync("Ameroth", "hunter2");

        Character restored = second.Session.Character!;

        Assert.Equal(30, restored.Level);
        Assert.Equal(3L, restored.Currency.Platinum);
        Assert.Equal(3050, restored.InRoom?.Vnum);
    }

    [Fact]
    public async Task ASecondSessionRestoresARestringedAndEnchantedObject()
    {
        using TempDatabase database = new();

        using (Harness first = new(database, 3001))
        {
            await first.CreateAsync("Ameroth", "hunter2");

            Character character = first.Session.Character!;
            GameObject worn = SpawnVest(first);
            character.AddCarried(worn);

            // What restring and the two enchantments leave behind.
            worn.ShortDescription = "a runed leather vest{x";
            worn.Enchanted = true;
            worn.Affects.Add(new Affect
            {
                Where = AffectWhere.Object,
                Type = 0,
                Level = 20,
                Duration = -1,
                Location = ApplyLocations.ArmorClass,
                Modifier = -4,
            });

            CharacterSaveData save = CharacterSaveData.FromCharacter(character, DateTimeOffset.UtcNow);
            Assert.True(await first.Repository.SaveAsync(save, TestContext.Current.CancellationToken));
        }

        using Harness second = new(database, 3001);

        // The second world is built from scratch, so the prototype has to be there for the vnum
        // in the document to resolve.
        AddVestPrototype(second);
        await second.LoginAsync("Ameroth", "hunter2");

        Character restored = second.Session.Character!;
        GameObject? vest = null;

        for (GameObject? item = restored.Carrying; item is not null; item = item.NextContent)
        {
            if (item.Vnum == 3101)
            {
                vest = item;
            }
        }

        Assert.NotNull(vest);
        Assert.Equal("a runed leather vest{x", vest.ShortDescription);
        Assert.True(vest.Enchanted);
        Assert.Equal(ApplyLocations.ArmorClass, Assert.Single(vest.Affects).Location);
    }

    /// <summary>Adds the 3101 vest prototype to a harness's world.</summary>
    /// <param name="harness">Harness whose world the prototype joins.</param>
    /// <returns>The prototype, which the world now indexes.</returns>
    private static ObjectData AddVestPrototype(Harness harness)
    {
        ObjectData prototype = new()
        {
            Vnum = 3101,
            Name = "vest leather",
            ShortDescription = "a leather vest",
            Description = "A leather vest lies here.",
            ItemType = ItemTypes.Clothing,
            WearFlags = WearFlags.Take | WearFlags.WearBody,
            Weight = 3,
            Cost = 120,
        };

        Assert.NotNull(harness.World.AddObject(harness.Area, prototype));

        return prototype;
    }

    /// <summary>Adds the vest and hands back one instance of it.</summary>
    /// <param name="harness">Harness whose world the prototype and the instance join.</param>
    /// <returns>The spawned object.</returns>
    private static GameObject SpawnVest(Harness harness)
    {
        GameObject vest = GameObject.FromPrototype(AddVestPrototype(harness));
        harness.World.AddGameObject(vest);

        return vest;
    }

    [Fact]
    public async Task ASecondSessionRestoresTheHungerTheWimpAndTheSavingThrow()
    {
        using TempDatabase database = new();

        using (Harness first = new(database, 3001))
        {
            await first.CreateAsync("Ameroth", "hunter2");

            Character character = first.Session.Character!;
            character.Conditions = [0, 9, 0, 3];
            character.Wimpy = 20;
            character.SavingThrow = -15;

            CharacterSaveData save = CharacterSaveData.FromCharacter(character, DateTimeOffset.UtcNow);
            Assert.True(await first.Repository.SaveAsync(save, TestContext.Current.CancellationToken));
        }

        using Harness second = new(database, 3001);
        await second.LoginAsync("Ameroth", "hunter2");

        Character restored = second.Session.Character!;

        // Hungry, thirsty, and a wimp-out they set: all three were reset at every login before
        // the document carried them.
        Assert.Equal([0, 9, 0, 3], restored.Conditions);
        Assert.Equal(20, restored.Wimpy);
        Assert.Equal(-15, restored.SavingThrow);
    }

    [Fact]
    public async Task ASecondSessionWithAWrongPasswordStaysAtTheNamePrompt()
    {
        using TempDatabase database = new();

        using (Harness first = new(database, 3001))
        {
            await first.CreateAsync("Ameroth", "hunter2");
        }

        using Harness second = new(database, 3001);
        string output = await second.LoginAsync("Ameroth", "wrong-password");

        Assert.Null(second.Session.Character);
        Assert.Equal(ConnectionState.GetName, second.Session.State);
        Assert.Contains("Wrong name or password.", output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ACharacterFromANewerBuildIsRefusedAndNothingIsWritten()
    {
        using TempDatabase database = new();

        string stored;

        using (Harness first = new(database, 3001))
        {
            await first.CreateAsync("Ameroth", "hunter2");

            CharacterSaveData future = CharacterSaveData.FromCharacter(
                first.Session.Character!,
                DateTimeOffset.UtcNow) with
            {
                Version = CharacterSaveData.CurrentVersion + 1,
            };

            Assert.True(await first.Repository.SaveAsync(future, TestContext.Current.CancellationToken));
            stored = await ReadRawDocumentAsync(database);
        }

        using Harness second = new(database, 3001);
        string output = await second.LoginAsync("Ameroth", "hunter2");

        Assert.Contains(LoginFlow.IncompatibleCharacterMessage, output, StringComparison.Ordinal);
        Assert.Null(second.Session.Character);
        Assert.Equal((int)WebSocketCloseCode.PolicyViolation, second.Session.RequestedCloseCode);

        // The refusal is not the generic wrong-password line, and the row is still the row the
        // newer build wrote.
        Assert.DoesNotContain("Wrong name or password.", output, StringComparison.Ordinal);
        Assert.Equal(stored, await ReadRawDocumentAsync(database));
    }

    private static async Task<string> ReadRawDocumentAsync(TempDatabase database)
    {
        await using SqliteConnection connection = database.Database.Open();
        await using SqliteCommand command = connection.CreateCommand();

        command.CommandText = "SELECT data FROM characters WHERE name_normalized = @name LIMIT 1;";
        command.Parameters.AddWithValue("@name", "ameroth");

        return Assert.IsType<string>(await command.ExecuteScalarAsync());
    }

    [Fact]
    public async Task AStoredRoomVnumMissingFromTheWorldFallsBackToTheStartRoom()
    {
        using TempDatabase database = new();

        using (Harness first = new(database, 3001, 3050))
        {
            await first.CreateAsync("Ameroth", "hunter2");

            CharacterSaveData save = CharacterSaveData.FromCharacter(first.Session.Character!, DateTimeOffset.UtcNow) with
            {
                RoomVnum = 9999,
            };

            Assert.True(await first.Repository.SaveAsync(save, TestContext.Current.CancellationToken));
        }

        using Harness second = new(database, 3001);
        await second.LoginAsync("Ameroth", "hunter2");

        Assert.Equal(3001, second.Session.Character?.InRoom?.Vnum);
    }

    [Fact]
    public async Task TheSurvivalPackComesBackAfterARelog()
    {
        using TempDatabase database = new();

        using (Harness first = new(database, 3001))
        {
            AddNewbieObjects(first);
            await first.CreateAsync("Ameroth", "hunter2");

            Character character = first.Session.Character!;

            // nanny hands out the pack when the new character enters play.
            Assert.NotNull(character.Carrying);
            Assert.Equal(NewbieEquipment.SurvivalPackVnum, character.Carrying.Vnum);

            CharacterSaveData save = CharacterSaveData.FromCharacter(character, DateTimeOffset.UtcNow);
            Assert.True(await first.Repository.SaveAsync(save, TestContext.Current.CancellationToken));
        }

        using Harness second = new(database, 3001);
        AddNewbieObjects(second);
        await second.LoginAsync("Ameroth", "hunter2");

        GameObject? restored = second.Session.Character!.Carrying;

        Assert.NotNull(restored);
        Assert.Equal(NewbieEquipment.SurvivalPackVnum, restored.Vnum);
        Assert.True(restored.ContentsCount > 0, "the pack contents are rebuilt from the document");
    }

    private static void AddNewbieObjects(Harness harness)
    {
        foreach (ObjectData prototype in NewbieObjects())
        {
            harness.Area.Objects.Add(prototype);
            harness.World.AddObjectPrototype(prototype);
        }
    }

    private static ObjectData[] NewbieObjects() =>
    [
        new ObjectData
        {
            Vnum = NewbieEquipment.SurvivalPackVnum,
            Name = "pack survival",
            ShortDescription = "a survival pack",
            Description = "",
            ItemType = ItemTypes.Container,
            WearFlags = WearFlags.Take,
        },
        new ObjectData
        {
            Vnum = 1304,
            Name = "bread loaf",
            ShortDescription = "a loaf of bread",
            Description = "",
            ItemType = ItemTypes.Food,
            WearFlags = WearFlags.Take,
        },
    ];
}
