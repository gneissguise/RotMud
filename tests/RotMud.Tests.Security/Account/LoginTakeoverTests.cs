using System.Net.WebSockets;
using System.Text;
using RotMud.Commands.Interp;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Serialization;
using RotMud.Server.Net;
using RotMud.Server.Persistence;
using RotMud.Server.Security;

namespace RotMud.Tests.Security;

[Collection("Sqlite")]
[Trait("Suite", "Security")]
[Trait("Speed", "Fast")]
public class LoginTakeoverTests
{
    private sealed class FixedAuthenticator : ILoginAuthenticator
    {
        private readonly LoginResult _result;

        public FixedAuthenticator(LoginResult result) => _result = result;

        public ValueTask<LoginResult> AuthenticateAsync(LoginRequest request, CancellationToken cancellationToken) =>
            ValueTask.FromResult(_result);

        public ValueTask<bool> CharacterExistsAsync(string name, CancellationToken cancellationToken) =>
            ValueTask.FromResult(_result.Outcome != LoginOutcome.NewCharacter);
    }

    private sealed class RejectingRegistrar : ICharacterRegistrar
    {
        public ValueTask<LoginResult> RegisterAsync(
            CharacterSaveData save,
            string passwordHash,
            CancellationToken cancellationToken) =>
            ValueTask.FromResult(LoginResult.Rejected());

        public ValueTask<LoginResult> ReplaceAsync(
            CharacterSaveData save,
            CancellationToken cancellationToken) =>
            ValueTask.FromResult(LoginResult.Rejected());
    }

    private sealed class Harness
    {
        public Harness(LoginResult result)
            : this(result, CommandFixtures.CreateRoomData(3001))
        {
        }

        public Harness(LoginResult result, params RoomData[] rooms)
        {
            World = CommandFixtures.CreateWorld(rooms);
            Writer = new PromptWriter();
            Sessions = new SessionRegistry();
            Saver = new CharacterSaver(TimeProvider.System);
            SessionCommandSink sink = new(
                Sessions,
                Writer,
                Saver,
                new CharacterDeleter(),
                new BoardSaver(new SqliteDatabase(
                    Path.Combine(Path.GetTempPath(), "rotmud-boards-test.db"))));

            Flow = new LoginFlow(
                World,
                new FixedAuthenticator(result),
                new RejectingRegistrar(),
                new Argon2idPasswordHasher(Argon2Options.CheapForTests),
                TimeProvider.System,
                Writer,
                new LoginOptions(),
                Sessions,
                new GameCommandExecutor(World, new Interpreter(), sink),
                sink,
                new BanStore(new SqliteDatabase(
                    Path.Combine(Path.GetTempPath(), "rotmud-bans-test.db"))),
                new FakeServerControl());
        }

        public MudWorld World { get; }

        public PromptWriter Writer { get; }

        public SessionRegistry Sessions { get; }

        /// <summary>Queue behind the snapshot a takeover queues before it displaces the body.</summary>
        public CharacterSaver Saver { get; }

        public LoginFlow Flow { get; }

        public DescriptorData NewSession(long id)
        {
            DescriptorData session = new(id, new ConnectionChannel(), new OutboundBuffer(), "test");
            Sessions.Add(session);
            return session;
        }

        public bool HasControl(List<(WebSocketMessageType Type, string Payload)> frames, string fragment) =>
            frames.Any(frame => frame.Type == WebSocketMessageType.Binary
                && frame.Payload.Contains(fragment, StringComparison.Ordinal));

        public List<(WebSocketMessageType Type, string Payload)> Handle(DescriptorData session, string line)
        {
            session.CommandSinceLastOutput = true;
            Flow.Handle(session, line);
            Writer.Flush(session);
            return Drain(session);
        }

        public List<(WebSocketMessageType Type, string Payload)> Begin(DescriptorData session)
        {
            Flow.Begin(session);
            Writer.Flush(session);
            return Drain(session);
        }

        public static string Text(List<(WebSocketMessageType Type, string Payload)> frames) =>
            string.Concat(frames.Where(frame => frame.Type == WebSocketMessageType.Text).Select(frame => frame.Payload));

        private static List<(WebSocketMessageType, string)> Drain(DescriptorData session)
        {
            List<(WebSocketMessageType, string)> frames = [];

            while (session.Output.TryRead(out OutboundChunk chunk))
            {
                frames.Add((chunk.MessageType, Encoding.UTF8.GetString(chunk.Memory.Span)));
                session.Output.Release(chunk);
            }

            return frames;
        }
    }

    private static CharacterSaveData CreateSave(string name, int level, int roomVnum = 0, int alignment = 0) =>
        CharacterSaveData.FromCharacter(
            new Character(0, name)
            {
                Level = level,
                Race = RaceTable.Lookup("human")!.Index,
                Class = 3,
                Sex = 1,
                Alignment = alignment,
            },
            DateTimeOffset.UnixEpoch) with
        { RoomVnum = roomVnum };

    private static DescriptorData Login(Harness harness, string name)
    {
        DescriptorData session = harness.NewSession(1);

        harness.Begin(session);
        harness.Handle(session, name);
        harness.Handle(session, "hunter2");

        if (session.State == ConnectionState.ReadMotd)
        {
            harness.Handle(session, " ");
        }

        return session;
    }

    [Fact]
    public void SessionRegistry_FindsAPlayingCharacterByName()
    {
        Harness harness = new(LoginResult.Success(CreateSave("Tester", 1)));
        DescriptorData session = Login(harness, "tester");

        Assert.True(harness.Sessions.TryGetPlayingByCharacterName("TESTER", out DescriptorData found));
        Assert.Same(session, found);
    }

    [Fact]
    public void SessionRegistry_DoesNotMatchALoginStillCollectingAName()
    {
        Harness harness = new(LoginResult.Success(CreateSave("Tester", 1)));
        DescriptorData session = harness.NewSession(1);
        harness.Begin(session);
        harness.Handle(session, "tester");

        Assert.False(harness.Sessions.TryGetPlayingByCharacterName("tester", out _));
    }

    [Fact]
    public void SecondLogin_AsksWhetherToTakeOver()
    {
        Harness harness = new(LoginResult.Success(CreateSave("Tester", 1)));
        DescriptorData first = Login(harness, "tester");

        DescriptorData second = harness.NewSession(2);
        harness.Begin(second);
        harness.Handle(second, "tester");
        List<(WebSocketMessageType Type, string Payload)> frames = harness.Handle(second, "hunter2");

        Assert.Equal(ConnectionState.BreakConnect, second.State);
        Assert.Contains(LoginFlow.AlreadyPlayingMessage, Harness.Text(frames), StringComparison.Ordinal);
        Assert.Contains(LoginFlow.TakeOverPrompt, Harness.Text(frames), StringComparison.Ordinal);
        Assert.Null(second.Character);
        Assert.NotNull(first.Character);
    }

    [Fact]
    public void AnsweringNo_ReturnsToTheNamePromptAndLeavesTheOldSessionAlone()
    {
        Harness harness = new(LoginResult.Success(CreateSave("Tester", 1)));
        DescriptorData first = Login(harness, "tester");

        DescriptorData second = harness.NewSession(2);
        harness.Begin(second);
        harness.Handle(second, "tester");
        harness.Handle(second, "hunter2");
        List<(WebSocketMessageType Type, string Payload)> frames = harness.Handle(second, "n");

        Assert.Equal(ConnectionState.GetName, second.State);
        Assert.Contains("wish to use", Harness.Text(frames), StringComparison.Ordinal);
        Assert.False(first.IsClosed);
        Assert.NotNull(first.Character);
    }

    [Fact]
    public void AnsweringYes_MovesTheCharacterToTheNewSessionAndClosesTheOld()
    {
        Harness harness = new(LoginResult.Success(CreateSave("Tester", 1)));
        DescriptorData first = Login(harness, "tester");
        Character old = first.Character!;

        DescriptorData second = harness.NewSession(2);
        harness.Begin(second);
        harness.Handle(second, "tester");
        harness.Handle(second, "hunter2");
        harness.Handle(second, "y");

        if (second.State == ConnectionState.ReadMotd)
        {
            harness.Handle(second, " ");
        }

        Assert.Equal(ConnectionState.Playing, second.State);
        Assert.NotNull(second.Character);
        Assert.NotSame(old, second.Character);
        Assert.True(first.IsClosed);
        Assert.Equal(WebSocketCloseCode.Replaced, first.RequestedCloseCode);
        Assert.Null(first.Character);
        Assert.DoesNotContain(old, harness.World.Characters);
        Assert.Contains(second.Character!, harness.World.Characters);
    }

    [Fact]
    public void AnsweringYes_ReleasesTheOldObjectsAndAttachesTheLiveState()
    {
        Harness harness = new(LoginResult.Success(CreateSave("Tester", 1)));
        DescriptorData first = Login(harness, "tester");
        Character old = first.Character!;

        GameObject carried = new(new ObjectData
        {
            Vnum = 3110,
            Name = "sword practice",
            ShortDescription = "a practice sword",
            Description = "A notched blade.",
            ItemType = ItemTypes.Weapon,
        });

        harness.World.AddGameObject(carried);
        old.AddCarried(carried);
        old.SetLearned(0, 55);

        int queued = harness.Saver.PendingCount;

        DescriptorData second = harness.NewSession(2);
        harness.Begin(second);
        harness.Handle(second, "tester");
        harness.Handle(second, "hunter2");
        harness.Handle(second, "y");

        if (second.State == ConnectionState.ReadMotd)
        {
            harness.Handle(second, " ");
        }

        // The displaced body owes a snapshot, because its own teardown will never take one once
        // the character reference is cleared.
        Assert.Equal(queued + 1, harness.Saver.PendingCount);

        // And it owes the release of its instances, or the attach would duplicate them in the
        // world object list on every reconnect.
        Assert.DoesNotContain(carried, harness.World.GameObjects);

        // The document handed to the attach is the displaced body's live state, not the row the
        // authenticator read at login, so a skill gained since the last autosave survives.
        Assert.Equal(55, second.Character!.GetLearned(0));
    }

    [Fact]
    public void AnUnrecognisedAnswer_RepeatsTheQuestion()
    {
        Harness harness = new(LoginResult.Success(CreateSave("Tester", 1)));
        Login(harness, "tester");

        DescriptorData second = harness.NewSession(2);
        harness.Begin(second);
        harness.Handle(second, "tester");
        harness.Handle(second, "hunter2");
        List<(WebSocketMessageType Type, string Payload)> frames = harness.Handle(second, "maybe");

        Assert.Equal(ConnectionState.BreakConnect, second.State);
        Assert.Contains("Please type Y or N?", Harness.Text(frames), StringComparison.Ordinal);
    }

    [Fact]
    public void ARerolledCharacterIsRebuiltFromTheRacePrompt()
    {
        CharacterSaveData flagged = CreateSave("Reeve", level: 40) with
        {
            Act = (ulong)PlayerFlags.Reroll,
            Tier = Character.RerollTier,
        };

        Harness harness = new(LoginResult.Success(flagged));
        DescriptorData session = Login(harness, "reeve");

        // The body never reaches the world: comm.c throws it away and starts creation again.
        Assert.Null(session.Character);
        Assert.Empty(harness.World.Characters);
        Assert.Equal(ConnectionState.GetNewRace, session.State);

        CharacterSaveData draft = Assert.IsType<CharacterSaveData>(session.PendingSave);

        Assert.Equal(Character.RerollTier, draft.Tier);
        Assert.Equal(0UL, draft.Act & (ulong)PlayerFlags.Reroll);
        Assert.Equal("Reeve", draft.Name);
    }

    [Fact]
    public void ARerolledCreationOffersTheSecondTier()
    {
        CharacterSaveData flagged = CreateSave("Reeve", level: 100) with
        {
            Act = (ulong)PlayerFlags.Reroll,
            Tier = Character.RerollTier,
        };

        Harness harness = new(LoginResult.Success(flagged));
        DescriptorData session = Login(harness, "reeve");

        harness.Handle(session, RaceTable.Playable[0].Name);
        List<(WebSocketMessageType Type, string Payload)> frames = harness.Handle(session, "m");
        string text = Harness.Text(frames);

        // MAX_CLASS/2 is the boundary comm.c switches on.
        int half = ClassTable.Count / 2;

        Assert.Contains(ClassTable.NameOf(half).ToString(), text, StringComparison.Ordinal);
        Assert.DoesNotContain(ClassTable.NameOf(0).ToString(), text, StringComparison.Ordinal);
    }

    /// <summary>
    /// A world holding every room the landing ladder can name, plus a decoy.
    /// </summary>
    /// <returns>
    /// Room prototypes in an order that makes the decoy the first the world holds, so a test that
    /// expected <c>Rooms[0]</c> could not pass by accident.
    /// </returns>
    private static RoomData[] LadderRooms() =>
    [
        CommandFixtures.CreateRoomData(3999),
        CommandFixtures.CreateRoomData(RoomVnums.Temple),
        CommandFixtures.CreateRoomData(RoomVnums.TempleEvil),
        CommandFixtures.CreateRoomData(RoomVnums.Chat),
    ];

    private static int LandsIn(Harness harness, string name)
    {
        DescriptorData session = Login(harness, name);

        Assert.Equal(ConnectionState.Playing, session.State);
        Room room = Assert.IsType<Room>(session.Character!.InRoom);
        return room.Vnum;
    }

    [Fact]
    public void AnImmortalWithNoSavedRoom_LandsInTheChatRoom()
    {
        Harness harness = new(
            LoginResult.Success(CreateSave("Tester", Levels.Immortal)),
            LadderRooms());

        Assert.Equal(RoomVnums.Chat, LandsIn(harness, "tester"));
    }

    [Fact]
    public void AnEvilCharacterWithNoSavedRoom_LandsInTheEvilTemple()
    {
        Harness harness = new(
            LoginResult.Success(CreateSave("Tester", 20, alignment: -350)),
            LadderRooms());

        Assert.Equal(RoomVnums.TempleEvil, LandsIn(harness, "tester"));
    }

    [Fact]
    public void AGoodCharacterWithNoSavedRoom_LandsInTheTemple()
    {
        Harness harness = new(
            LoginResult.Success(CreateSave("Tester", 20, alignment: 350)),
            LadderRooms());

        Assert.Equal(RoomVnums.Temple, LandsIn(harness, "tester"));
    }

    [Fact]
    public void ASavedRoomTheWorldStillHolds_IsWhereTheCharacterLands()
    {
        Harness harness = new(
            LoginResult.Success(CreateSave("Tester", Levels.Immortal, roomVnum: 3999)),
            LadderRooms());

        // The saved room wins over the ladder, so an immortal is not dragged to the chat room.
        Assert.Equal(3999, LandsIn(harness, "tester"));
    }

    [Fact]
    public void ASavedRoomTheWorldDropped_FallsToTheLadder()
    {
        Harness harness = new(
            LoginResult.Success(CreateSave("Tester", Levels.Immortal, roomVnum: 4100)),
            LadderRooms());

        // 4100 is an area that no longer loads: comm.c leaves in_room null and the ladder runs.
        Assert.Equal(RoomVnums.Chat, LandsIn(harness, "tester"));
    }

    [Fact]
    public void ASavedRoomTheWorldDropped_SendsAMortalToTheTemple()
    {
        Harness harness = new(
            LoginResult.Success(CreateSave("Tester", 20, roomVnum: 4100, alignment: -350)),
            LadderRooms());

        Assert.Equal(RoomVnums.TempleEvil, LandsIn(harness, "tester"));
    }
}
