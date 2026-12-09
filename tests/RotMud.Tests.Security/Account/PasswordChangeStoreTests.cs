using System.Net.WebSockets;
using System.Text;
using RotMud.Core.Domain;
using RotMud.Core.Serialization;
using RotMud.Server.Net;
using RotMud.Server.Persistence;
using RotMud.Server.Security;

namespace RotMud.Tests.Security;

/// <summary>
/// What a <c>password</c> change leaves in the store: a production-strength verifier in place of the
/// old one, never the plaintext, and the same answer whether the character exists or not.
/// </summary>
/// <remarks>
/// <para>
/// The unit suite drives this flow with a stand-in hasher so it can count calls and order branches.
/// This file is the other half: the real <see cref="Argon2idPasswordHasher"/>, the production
/// parameters travelling with the stored PHC string, and the enumeration property that a wrong
/// password and a missing row are indistinguishable at the prompt.
/// </para>
/// <para>
/// The parameters here are <see cref="Argon2Options.Production"/> on purpose. Asserting the PHC
/// prefix is how a change of hashing scheme, a quiet downgrade of the memory cost, or a plaintext
/// column would all fail.
/// </para>
/// </remarks>
[Collection("Sqlite")]
[Trait("Suite", "Security")]
[Trait("Speed", "Slow")]
public class PasswordChangeStoreTests
{
    private static readonly TimeSpan PostedTimeout = TimeSpan.FromSeconds(10);

    private const string StoredPassword = "original-secret";
    private const string NewPassword = "a-new-secret";

    /// <summary>The PHC prefix the production profile writes.</summary>
    private const string ProductionPrefix = "$argon2id$v=19$m=65536,t=3,p=2$";

    /// <summary>
    /// A change replaces the stored verifier with a production Argon2id hash of the new password,
    /// salted afresh, and the row never holds the plaintext.
    /// </summary>
    [Fact]
    public async Task AChangeStoresAProductionVerifierAndNeverThePlaintext()
    {
        using Harness harness = new();
        string before = await harness.StoredHashAsync();

        await harness.SendAsync(StoredPassword);
        string text = await harness.SendAsync(NewPassword);

        Assert.Contains(PasswordFlow.SuccessLine, text, StringComparison.Ordinal);

        string after = await harness.StoredHashAsync();

        Assert.NotEqual(before, after);
        Assert.StartsWith(ProductionPrefix, after, StringComparison.Ordinal);
        Assert.DoesNotContain(NewPassword, after, StringComparison.Ordinal);
        Assert.DoesNotContain(StoredPassword, after, StringComparison.Ordinal);

        // Fresh salt: the two fields after the parameters differ even though both hashes were made
        // by the same hasher with the same cost.
        Assert.NotEqual(SaltOf(before), SaltOf(after));

        Assert.True(harness.Hasher.Verify(NewPassword, after));
        Assert.False(harness.Hasher.Verify(StoredPassword, after));
    }

    /// <summary>
    /// A wrong old password and a character whose row is gone answer identically, so the prompt is
    /// not a way to discover which names exist.
    /// </summary>
    [Fact]
    public async Task AWrongPasswordAndAMissingRowAnswerTheSame()
    {
        using Harness existing = new();
        string missed = await existing.SendAsync("not-the-password");

        using Harness gone = new();
        Assert.True(await gone.Repository.DeleteAsync(CharacterSaveData.NormalizeName(gone.Character.Name), TestContext.Current.CancellationToken));
        string absent = await gone.SendAsync("not-the-password");

        Assert.Contains(PasswordFlow.WrongPasswordLine, missed, StringComparison.Ordinal);
        Assert.Equal(missed, absent);
        Assert.Equal(existing.Character.Wait, gone.Character.Wait);
        Assert.Equal(PasswordFlow.WrongPasswordPulses, gone.Character.Wait);
    }

    /// <summary>
    /// Reads the salt field out of a PHC string, which is the fifth dollar-separated field.
    /// </summary>
    /// <param name="phc">Stored value.</param>
    /// <returns>The salt, or an empty string when the value is not a PHC string.</returns>
    private static string SaltOf(string phc)
    {
        string[] fields = phc.Split('$');

        return fields.Length > 4 ? fields[4] : "";
    }

    /// <summary>
    /// A world, a session attached to a stored character, and the flow wired to a real database with
    /// the production hasher.
    /// </summary>
    private sealed class Harness : IDisposable
    {
        public Harness()
        {
            Database = new TempDatabase();
            Repository = Database.CreateRepository();
            Hasher = new Argon2idPasswordHasher();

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
            Character = CommandFixtures.CreatePlayer(World, "Tester", Room);

            CharacterSaveData data = new()
            {
                Name = Character.Name,
                NameNormalized = CharacterSaveData.NormalizeName(Character.Name),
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
                new CharacterCredentialVerifier(Hasher, null),
                Writer,
                TimeProvider.System);
        }

        public TempDatabase Database { get; }

        public CharacterRepository Repository { get; }

        public Argon2idPasswordHasher Hasher { get; }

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

        /// <summary>Sends one line of the exchange and reads everything it produced.</summary>
        /// <param name="line">Line as typed.</param>
        /// <returns>The text frames the flow emitted.</returns>
        public async Task<string> SendAsync(string line)
        {
            if (Session.PasswordStep == PasswordStep.None)
            {
                Flow.Begin(Session);
                _ = Read();
            }

            Task posted = World.WaitForActionAsync();

            Session.CommandSinceLastOutput = true;
            Flow.Handle(Session, line);

            StringBuilder text = new(Read());

            if (Session.PasswordStep == PasswordStep.Busy)
            {
                await posted.WaitAsync(PostedTimeout).ConfigureAwait(false);
                World.DrainActions();
                text.Append(Read());
            }

            return text.ToString();
        }

        /// <summary>Reads the text frames written so far, skipping the binary echo frames.</summary>
        /// <returns>The game text.</returns>
        public string Read()
        {
            Writer.Flush(Session);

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

        public void Dispose()
        {
            Session.Dispose();
            Database.Dispose();
        }
    }
}
