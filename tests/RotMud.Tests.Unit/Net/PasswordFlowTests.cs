using System.Net.WebSockets;
using System.Text;
using Microsoft.Data.Sqlite;
using RotMud.Core.Domain;
using RotMud.Core.Serialization;
using RotMud.Server.Net;
using RotMud.Server.Persistence;
using RotMud.Server.Security;

namespace RotMud.Tests.Unit.Net;

/// <summary>
/// The masked credential change behind <c>password</c>, driven over a real store: the old password,
/// the lockout a wrong one costs, the two ways a new one is refused, and the row a successful change
/// writes.
/// </summary>
/// <remarks>
/// <para>
/// This is the one place a player hands the server a secret on a pulse thread, and its interesting
/// behaviour is all in what it refuses: a wrong old password costs forty pulses and ends the exchange
/// rather than re-prompting, a short new one is refused before anything is hashed, and a row that will
/// not take the new verifier says so instead of claiming success. The three existing <c>Password_*</c>
/// cases only assert that the sink was handed the exchange, so none of that was reachable.
/// </para>
/// <para>
/// The hasher here is a fast stand-in: the real Argon2id costs sixty-four mebibytes and three passes a
/// call, which is the right price at a login and the wrong one for a case about branch order. The real
/// hasher, its PHC shape, and the constant-time comparison are pinned in the Security suite, and
/// <c>PasswordChangeTests</c> drives this same flow with the production hasher over the wire.
/// </para>
/// </remarks>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class PasswordFlowTests
{
    private static readonly TimeSpan PostedTimeout = TimeSpan.FromSeconds(5);

    /// <summary>The password the stored row is made from.</summary>
    private const string StoredPassword = "original-secret";

    /// <summary>The bootstrap password a row with no hash accepts.</summary>
    private const string DefaultPassword = "bootstrap-secret";

    /// <summary>
    /// The exchange starts, masks the terminal, and asks for the current password.
    /// </summary>
    [Fact]
    public void BeginAsksForTheOldPasswordAndMasksTheInput()
    {
        using Harness harness = new();

        Assert.True(harness.Flow.Begin(harness.Session));
        Assert.Equal(PasswordStep.Old, harness.Session.PasswordStep);

        string text = harness.Read();

        Assert.Contains(PasswordFlow.OldPasswordPrompt, text, StringComparison.Ordinal);
        Assert.Contains("\"mask\":true", text, StringComparison.Ordinal);
    }

    /// <summary>
    /// A session with no character, and one driving a mobile, are refused rather than prompted.
    /// </summary>
    [Fact]
    public void BeginRefusesASessionWithoutAPlayer()
    {
        using Harness harness = new();

        harness.Session.Character = null;

        Assert.False(harness.Flow.Begin(harness.Session));
        Assert.Equal(PasswordStep.None, harness.Session.PasswordStep);
        Assert.Equal("", harness.Read());

        harness.Session.Character = CommandFixtures.CreateMobile(
            harness.World,
            "guard",
            "the guard",
            harness.Room);

        Assert.False(harness.Flow.Begin(harness.Session));
    }

    /// <summary>The old password is verified, and the answer is the new-password prompt.</summary>
    [Fact]
    public async Task TheOldPasswordLeadsToTheNewPasswordPrompt()
    {
        using Harness harness = new();

        string text = await harness.SendAsync(StoredPassword);

        Assert.Contains(PasswordFlow.NewPasswordPrompt, text, StringComparison.Ordinal);
        Assert.Equal(PasswordStep.New, harness.Session.PasswordStep);
    }

    /// <summary>
    /// A wrong old password ends the exchange rather than re-prompting, costs the character forty
    /// pulses, and unmasks the terminal again.
    /// </summary>
    [Fact]
    public async Task AWrongOldPasswordCostsFortyPulsesAndEndsTheExchange()
    {
        using Harness harness = new();

        harness.Character.Wait = 0;

        string text = await harness.SendAsync("not-the-password");

        Assert.Contains(PasswordFlow.WrongPasswordLine, text, StringComparison.Ordinal);
        Assert.Equal(PasswordFlow.WrongPasswordPulses, harness.Character.Wait);
        Assert.Equal(PasswordStep.None, harness.Session.PasswordStep);
        Assert.Contains("\"mask\":false", text, StringComparison.Ordinal);
    }

    /// <summary>
    /// A refused change leaves the stored verifier alone, which is the invariant the lockout protects.
    /// </summary>
    [Fact]
    public async Task AWrongOldPasswordLeavesTheStoredHashAlone()
    {
        using Harness harness = new();
        string before = await harness.StoredHashAsync();

        await harness.SendAsync("not-the-password");

        Assert.Equal(before, await harness.StoredHashAsync());
    }

    /// <summary>
    /// A new password shorter than the login floor is refused before anything is hashed or stored.
    /// </summary>
    [Fact]
    public async Task AShortNewPasswordIsRefusedBeforeItIsHashed()
    {
        using Harness harness = new();

        await harness.SendAsync(StoredPassword);

        string before = await harness.StoredHashAsync();
        int hashes = harness.Hasher.Hashes;

        string text = await harness.SendAsync("abcd");

        Assert.Contains(PasswordFlow.ShortPasswordLine, text, StringComparison.Ordinal);
        Assert.Equal(PasswordStep.None, harness.Session.PasswordStep);
        Assert.Equal(before, await harness.StoredHashAsync());
        Assert.Equal(hashes, harness.Hasher.Hashes);
    }

    /// <summary>
    /// Exactly the floor is enough, which is the boundary the case above is one character short of.
    /// </summary>
    [Fact]
    public async Task TheShortestAllowedNewPasswordIsStored()
    {
        using Harness harness = new();

        await harness.SendAsync(StoredPassword);

        string text = await harness.SendAsync("abcde");

        Assert.Contains(PasswordFlow.SuccessLine, text, StringComparison.Ordinal);
        Assert.True(harness.Hasher.Matches("abcde", await harness.StoredHashAsync()));
    }

    /// <summary>
    /// A successful change replaces the stored verifier, and the old password stops matching the row.
    /// </summary>
    [Fact]
    public async Task ASuccessfulChangeReplacesTheStoredVerifier()
    {
        using Harness harness = new();
        string before = await harness.StoredHashAsync();

        await harness.SendAsync(StoredPassword);
        string text = await harness.SendAsync("a-new-secret");

        Assert.Contains(PasswordFlow.SuccessLine, text, StringComparison.Ordinal);
        Assert.Equal(PasswordStep.None, harness.Session.PasswordStep);

        string after = await harness.StoredHashAsync();

        Assert.NotEqual(before, after);
        Assert.True(harness.Hasher.Matches("a-new-secret", after));
        Assert.False(harness.Hasher.Matches(StoredPassword, after));
    }

    /// <summary>
    /// A row that will not take the new verifier answers the failure line rather than claiming
    /// success, which is the branch a repository returning false reaches.
    /// </summary>
    /// <remarks>
    /// The row is removed between the two prompts, so the update matches nothing and the store answers
    /// the way it answers a stale name. That is a real store fault rather than a monkey-patched one,
    /// and it exercises the same <see langword="false"/> return a failed update produces.
    /// </remarks>
    [Fact]
    public async Task ARowThatWillNotTakeTheHashSaysSoInsteadOfClaimingSuccess()
    {
        using Harness harness = new();

        await harness.SendAsync(StoredPassword);

        Assert.True(await harness.Repository.DeleteAsync("tester", TestContext.Current.CancellationToken));

        string text = await harness.SendAsync("a-new-secret");

        Assert.Contains(PasswordFlow.StoreFailureLine, text, StringComparison.Ordinal);
        Assert.DoesNotContain(PasswordFlow.SuccessLine, text, StringComparison.Ordinal);
        Assert.Equal("", await harness.StoredHashAsync());
    }

    /// <summary>
    /// A line typed while a hash is running is dropped rather than starting a second verification on
    /// top of the first, which is what the busy step is for.
    /// </summary>
    [Fact]
    public void ALineTypedWhileHashingIsDropped()
    {
        using Harness harness = new();

        harness.Session.PasswordStep = PasswordStep.Busy;

        Assert.True(harness.Flow.Handle(harness.Session, "typed-while-busy"));
        Assert.Equal(PasswordStep.Busy, harness.Session.PasswordStep);
        Assert.Equal("", harness.Read());
    }

    /// <summary>
    /// A line that does not belong to the exchange falls through to the game, which is how a player can
    /// still quit mid-prompt.
    /// </summary>
    [Fact]
    public void ALineWithNoExchangeInProgressFallsThrough()
    {
        using Harness harness = new();

        harness.Session.PasswordStep = PasswordStep.None;

        Assert.False(harness.Flow.Handle(harness.Session, "look"));
    }

    /// <summary>
    /// A session that closes while the hash is running ends the exchange without answering it.
    /// </summary>
    [Fact]
    public async Task ASessionThatClosesMidHashIsNotAnswered()
    {
        using Harness harness = new();

        Task posted = harness.World.WaitForActionAsync(TestContext.Current.CancellationToken);

        harness.Flow.Begin(harness.Session);
        harness.Read();
        harness.Flow.Handle(harness.Session, StoredPassword);

        await posted.WaitAsync(PostedTimeout, TestContext.Current.CancellationToken);

        harness.Session.Dispose();
        harness.World.DrainActions();

        Assert.Equal(PasswordStep.None, harness.Session.PasswordStep);
        Assert.Equal("", harness.Read());
    }

    /// <summary>
    /// The store is keyed by the normalised name, so a change works whichever case the character's own
    /// name holds.
    /// </summary>
    [Fact]
    public async Task TheStoreKeyIsTheNormalisedName()
    {
        using Harness harness = new(name: "AmErOtH");

        await harness.SendAsync(StoredPassword);
        string text = await harness.SendAsync("a-new-secret");

        Assert.Contains(PasswordFlow.SuccessLine, text, StringComparison.Ordinal);
        Assert.True(harness.Hasher.Matches("a-new-secret", await harness.StoredHashAsync()));
    }

    /// <summary>
    /// A row with no hash takes the configured default as the old password, stores a hash of the
    /// replacement, and clears the flag the login notice set.
    /// </summary>
    [Fact]
    public async Task AnEmptyHashTakesTheDefaultPasswordAsTheOldOne()
    {
        using Harness harness = new(defaultPassword: DefaultPassword);

        harness.BlankHash();
        harness.Session.MustChangePassword = true;

        string text = await harness.SendAsync(DefaultPassword);

        Assert.Contains(PasswordFlow.NewPasswordPrompt, text, StringComparison.Ordinal);

        text = await harness.SendAsync("brand-new-secret");

        Assert.Contains(PasswordFlow.SuccessLine, text, StringComparison.Ordinal);
        Assert.False(harness.Session.MustChangePassword);
        Assert.True(harness.Hasher.Matches("brand-new-secret", await harness.StoredHashAsync()));
    }

    /// <summary>
    /// A fast hasher, so a case about branch order does not pay sixty-four mebibytes a call.
    /// </summary>
    /// <remarks>
    /// The stored form is deliberately not a PHC string: it is a counter and the text, which is enough
    /// to tell one password from another and to see that the row changed. Nothing in the flow reads the
    /// shape of a hash, which is why the stand-in is legitimate here.
    /// </remarks>
    private sealed class FastHasher : IPasswordHasher
    {
        private int _hashes;

        /// <summary>How many passwords were hashed, which is how a refusal before the work is seen.</summary>
        public int Hashes => Volatile.Read(ref _hashes);

        /// <inheritdoc />
        public string Hash(ReadOnlySpan<char> password) =>
            "nohash:" + Interlocked.Increment(ref _hashes).ToString(
                System.Globalization.CultureInfo.InvariantCulture) + ":" + password.ToString();

        /// <inheritdoc />
        public bool Verify(ReadOnlySpan<char> password, ReadOnlySpan<char> phcString) =>
            Matches(password.ToString(), phcString.ToString());

        /// <summary>Whether one plaintext is what a stored value was made from.</summary>
        /// <param name="password">Plaintext.</param>
        /// <param name="stored">Stored value.</param>
        /// <returns>Whether they match.</returns>
        public bool Matches(string password, string stored) =>
            stored.EndsWith(":" + password, StringComparison.Ordinal);
    }

    /// <summary>
    /// A world, a session attached to a stored character, and the flow wired to a real database.
    /// </summary>
    private sealed class Harness : IDisposable
    {
        public Harness(string name = "Tester", string? defaultPassword = null)
        {
            Database = new TempDatabase();
            Repository = Database.CreateRepository();
            Hasher = new FastHasher();

            World = new MudWorld();

            Area area = new(new AreaHeader
            {
                FileName = "test.are",
                Name = "Test",
                MinVnum = 1000,
                MaxVnum = 3999,
            });

            area.Rooms.Add(new RoomData { Vnum = 3001, Name = "A room", Description = "It is plain." });
            World.AddArea(area);

            Room = World.GetRoom(3001)!;
            Character = CommandFixtures.CreatePlayer(World, name, Room);

            CharacterSaveData data = new()
            {
                Name = name,
                NameNormalized = CharacterSaveData.NormalizeName(name),
                RoomVnum = Room.Vnum,
            };

            Assert.True(Repository.CreateAsync(data, Hasher.Hash(StoredPassword)).AsTask().GetAwaiter().GetResult());

            Session = new DescriptorData(1, new ConnectionChannel(), new OutboundBuffer(), "test")
            {
                Character = Character,
            };

            Flow = new PasswordFlow(
                World,
                Repository,
                new CharacterCredentialVerifier(Hasher, defaultPassword),
                Writer,
                TimeProvider.System);
        }

        public TempDatabase Database { get; }

        public CharacterRepository Repository { get; }

        public FastHasher Hasher { get; }

        public MudWorld World { get; }

        public PromptWriter Writer { get; } = new();

        public Room Room { get; }

        public Character Character { get; }

        public DescriptorData Session { get; }

        public PasswordFlow Flow { get; }

        /// <summary>The hash the store holds for the character.</summary>
        /// <returns>The stored value, or an empty string when the row is gone.</returns>
        public async Task<string> StoredHashAsync() =>
            await Repository.LoadPasswordHashAsync(CharacterSaveData.NormalizeName(Character.Name))
                .ConfigureAwait(false) ?? "";

        /// <summary>Empties the stored hash, the shape the seeded rows ship with.</summary>
        public void BlankHash()
        {
            using SqliteConnection connection = Database.Database.Open();
            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = "UPDATE characters SET password_hash = '' WHERE name_normalized = @name;";
            command.Parameters.AddWithValue("@name", CharacterSaveData.NormalizeName(Character.Name));
            command.ExecuteNonQuery();
        }

        /// <summary>Sends one line of the exchange and reads everything it produced.</summary>
        /// <param name="line">Line as typed.</param>
        /// <returns>The text and control frames the flow emitted.</returns>
        public async Task<string> SendAsync(string line)
        {
            if (Session.PasswordStep == PasswordStep.None)
            {
                Flow.Begin(Session);
                _ = Read();
            }

            // Registered before the line is handled, so a callback posted from the pool between the
            // two cannot be missed.
            Task posted = World.WaitForActionAsync();

            Session.CommandSinceLastOutput = true;
            Flow.Handle(Session, line);

            StringBuilder text = new(Read());

            // A refusal is answered on the pulse thread and posts nothing; only the two steps that
            // hash leave the exchange busy.
            if (Session.PasswordStep == PasswordStep.Busy)
            {
                await posted.WaitAsync(PostedTimeout).ConfigureAwait(false);
                World.DrainActions();
                text.Append(Read());
            }

            return text.ToString();
        }

        /// <summary>Reads everything the flow has written so far.</summary>
        /// <returns>The text frames and the control frames, concatenated.</returns>
        public string Read()
        {
            Writer.Flush(Session);

            StringBuilder text = new();

            while (Session.Output.TryRead(out OutboundChunk chunk))
            {
                text.Append(Encoding.UTF8.GetString(chunk.Memory.Span));
                Session.Output.Release(chunk);
            }

            return text.ToString();
        }

        public void Dispose()
        {
            Session.Dispose();
            Database.Dispose();
        }
    }
}
