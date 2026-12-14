using System.Net.WebSockets;
using System.Text;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Money;
using RotMud.Core.Serialization;
using RotMud.Server.Net;

namespace RotMud.Tests.Unit;

/// <summary>
/// The prompt and the paging lines as bytes rather than as text: what the socket receives, in order,
/// for every token a player can write.
/// </summary>
/// <remarks>
/// The comparison is exact on purpose. The prompt is the one line the server sends without a
/// trailing break, so a byte of drift changes whether a client shows it on the active line, and a
/// normalising assertion would not notice.
/// </remarks>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class PromptByteTests
{
    private static (DescriptorData Session, Character Character) CreatePlayingSession()
    {
        DescriptorData session = new(1, new ConnectionChannel(), new OutboundBuffer(), "test");
        session.TrySetState(ConnectionState.Playing);

        Character character = new(1, "Tester")
        {
            Level = 1,
            Comm = CommFlags.Prompt | CommFlags.Compact
        };
        session.Character = character;

        return (session, character);
    }

    private static string Text(DescriptorData session)
    {
        StringBuilder builder = new();

        while (session.Output.TryRead(out OutboundChunk chunk))
        {
            if (chunk.MessageType == WebSocketMessageType.Text)
            {
                builder.Append(Encoding.UTF8.GetString(chunk.Memory.Span));
            }

            session.Output.Release(chunk);
        }

        return builder.ToString();
    }

    private static string FlushPrompt(DescriptorData session)
    {
        session.PromptPending = true;
        new PromptWriter().Flush(session);
        return Text(session);
    }

    [Fact]
    public void LoadedDefaultPromptRendersHitManaAndMove()
    {
        (DescriptorData session, Character character) = CreatePlayingSession();
        character.Prompt = Character.DefaultPrompt;

        Assert.Equal("<100hp 100m 100mv>", FlushPrompt(session));
    }

    [Fact]
    public void LoadedDefaultPromptUsesColoursWhenColourIsEnabled()
    {
        (DescriptorData session, Character character) = CreatePlayingSession();
        character.Act = (ActFlags)(ulong)PlayerFlags.Colour;
        character.Prompt = Character.DefaultPrompt;

        Assert.Equal(
            "<\u001b[1;31m100hp \u001b[1;35m100m \u001b[1;32m100mv\u001b[0m>",
            FlushPrompt(session));
    }

    [Fact]
    public void EmptyPromptUsesTheBustAPromptFallback()
    {
        (DescriptorData session, _) = CreatePlayingSession();

        Assert.Equal("<100hp 100m 100mv> ", FlushPrompt(session));
    }

    [Fact]
    public void NewPlayerStartsWithTheLoadedDefaultPrompt()
    {
        CharacterSaveData save = NewPlayer.Create("Fresh", DateTimeOffset.UnixEpoch);

        Assert.Equal(Character.DefaultPrompt, save.Prompt);
    }

    [Fact]
    public void PromptHasNoTrailingNewline()
    {
        (DescriptorData session, _) = CreatePlayingSession();

        string output = FlushPrompt(session);

        Assert.False(output.EndsWith("\r\n", StringComparison.Ordinal));
        Assert.False(output.EndsWith('\n'));
    }

    [Fact]
    public void ClosingSessionDoesNotAppendAPromptAfterCommittedFarewell()
    {
        (DescriptorData session, _) = CreatePlayingSession();
        PromptWriter writer = new();
        writer.WriteText(session, "farewell");
        writer.Commit(session);
        session.RequestClose(WebSocketCloseCode.Normal);
        session.PromptPending = true;

        writer.Flush(session);

        Assert.Equal("\r\nfarewell", Text(session));
    }

    [Fact]
    public void NonCompactPromptIsPrefixedWithALineBreak()
    {
        (DescriptorData session, Character character) = CreatePlayingSession();
        character.Comm = CommFlags.Prompt;

        Assert.Equal("\r\n<100hp 100m 100mv> ", FlushPrompt(session));
    }

    [Fact]
    public void PrefixIsAppendedAfterThePrompt()
    {
        (DescriptorData session, Character character) = CreatePlayingSession();
        character.Prefix = "[AFK]";

        Assert.Equal("<100hp 100m 100mv> [AFK]", FlushPrompt(session));
    }

    [Fact]
    public void CustomPromptExpandsEveryVital()
    {
        (DescriptorData session, Character character) = CreatePlayingSession();
        character.Prompt = "%h/%H %m/%M %v/%V";

        Assert.Equal("100/100 100/100 100/100", FlushPrompt(session));
    }

    [Fact]
    public void CurrencyTokensRenderTheThreeTiers()
    {
        (DescriptorData session, Character character) = CreatePlayingSession();
        character.Prompt = "%p/%g/%s";
        character.Currency = new Currency(3, 21, 500);

        Assert.Equal("3/21/500", FlushPrompt(session));
    }

    [Fact]
    public void AfkReplacesACustomPromptAndSkipsThePrefix()
    {
        (DescriptorData session, Character character) = CreatePlayingSession();
        character.Prompt = "%h";
        character.Prefix = "!";
        character.Comm |= CommFlags.Afk;

        Assert.Equal("<AFK> ", FlushPrompt(session));
    }

    [Fact]
    public void AfkReplacesTheLoadedDefaultPrompt()
    {
        (DescriptorData session, Character character) = CreatePlayingSession();
        character.Prompt = Character.DefaultPrompt;
        character.Comm |= CommFlags.Afk;

        Assert.Equal("<AFK> ", FlushPrompt(session));
    }

    [Fact]
    public void EmptyPromptIgnoresAfkLikeTheCServer()
    {
        (DescriptorData session, Character character) = CreatePlayingSession();
        character.Comm |= CommFlags.Afk;

        Assert.Equal("<100hp 100m 100mv> ", FlushPrompt(session));
    }

    [Fact]
    public void AlignmentUsesWordsBelowLevelTen()
    {
        (DescriptorData session, Character character) = CreatePlayingSession();
        character.Prompt = "%a";
        character.Alignment = 500;

        Assert.Equal("good", FlushPrompt(session));

        character.Alignment = -500;
        Assert.Equal("evil", FlushPrompt(session));

        character.Alignment = 0;
        Assert.Equal("neutral", FlushPrompt(session));
    }

    [Fact]
    public void AlignmentUsesNumbersAboveLevelNine()
    {
        (DescriptorData session, Character character) = CreatePlayingSession();
        character.Prompt = "%a";
        character.Level = 10;
        character.Alignment = 500;

        Assert.Equal("500", FlushPrompt(session));
    }

    [Fact]
    public void NewlineTokenEmitsACarriageReturnLineFeedPair()
    {
        (DescriptorData session, Character character) = CreatePlayingSession();
        character.Prompt = "a%cb";

        Assert.Equal("a\r\nb", FlushPrompt(session));
    }

    [Fact]
    public void ColourDisabledRecipientsLoseBraceTokens()
    {
        (DescriptorData session, Character character) = CreatePlayingSession();
        character.Prompt = "{Rred{x";

        Assert.Equal("red", FlushPrompt(session));
    }

    [Fact]
    public void ColourEnabledRecipientsReceiveSgr()
    {
        (DescriptorData session, Character character) = CreatePlayingSession();
        character.Act = (ActFlags)(ulong)PlayerFlags.Colour;
        character.Prompt = "{Rred{x";

        Assert.Equal("\u001b[1;31mred\u001b[0m", FlushPrompt(session));
    }

    [Fact]
    public void NpcRecipientsAreNeverTransformed()
    {
        DescriptorData session = new(1, new ConnectionChannel(), new OutboundBuffer(), "test");
        session.TrySetState(ConnectionState.Playing);

        Character npc = new(1, "guard")
        {
            Level = 5,
            Act = (ActFlags)(ulong)PlayerFlags.Colour | ActFlags.IsNpc,
            Comm = CommFlags.Prompt | CommFlags.Compact,
            Prompt = "{Rred{x"
        };
        session.Character = npc;

        Assert.Equal("red", FlushPrompt(session));
    }

    [Fact]
    public void WriteLineNormalizesRotLineEndings()
    {
        (DescriptorData session, _) = CreatePlayingSession();
        session.TrySetState(ConnectionState.GetName);
        session.CommandSinceLastOutput = true;

        PromptWriter writer = new();
        writer.WriteLine(session, "say hullo\n\ryou say 'hullo'");
        writer.Flush(session);

        Assert.Equal("say hullo\r\nyou say 'hullo'\r\n", Text(session));
    }

    [Fact]
    public void WriteLineAddsALeadingBreakWhenTheConnectionIsIdle()
    {
        (DescriptorData session, _) = CreatePlayingSession();
        session.TrySetState(ConnectionState.GetName);

        PromptWriter writer = new();
        writer.WriteLine(session, "hello");
        writer.Flush(session);

        Assert.Equal("\r\nhello\r\n", Text(session));
    }

    [Fact]
    public void IdleFlushProducesNothing()
    {
        (DescriptorData session, _) = CreatePlayingSession();

        new PromptWriter().Flush(session);

        Assert.Equal("", Text(session));
    }

    [Fact]
    public void BattleBlockShowsBothHealthMeters()
    {
        (DescriptorData session, Character character) = CreatePlayingSession();
        RoomData prototype = new() { Vnum = 1, Name = "Arena", Description = "Sand." };
        Room room = new(prototype);

        Character victim = new(2, "orc")
        {
            Level = 3,
            ShortDescription = "an orc"
        };
        victim.MoveToRoom(room);
        character.MoveToRoom(room);
        character.Fighting = victim;

        string output = FlushPrompt(session);

        Assert.Contains("Orc: [**********]\r\n", output, StringComparison.Ordinal);
        Assert.Contains("You: [**********]\r\n", output, StringComparison.Ordinal);
        Assert.EndsWith("<100hp 100m 100mv> ", output, StringComparison.Ordinal);
    }

    [Fact]
    public void BattleBlockReportsStun()
    {
        (DescriptorData session, Character character) = CreatePlayingSession();
        RoomData prototype = new() { Vnum = 1, Name = "Arena", Description = "Sand." };
        Room room = new(prototype);

        Character victim = new(2, "orc") { Level = 3 };
        victim.MoveToRoom(room);
        character.MoveToRoom(room);
        character.Fighting = victim;
        victim.Vitals.Stun = 2;

        Assert.Contains("is stunned.", FlushPrompt(session), StringComparison.Ordinal);
    }

    [Fact]
    public void BattleBlockShowsMetersInADarkRoomWithInfravision()
    {
        (DescriptorData session, Character character) = CreatePlayingSession();
        Room room = new(new RoomData { Vnum = 1, Name = "Dark Street", Description = "" });
        room.Flags = RoomFlags.Dark;

        Character victim = new(2, "orc")
        {
            Level = 3,
            ShortDescription = "an orc"
        };
        victim.MoveToRoom(room);
        character.MoveToRoom(room);
        character.AffectedBy |= AffectedBy.Infrared;
        character.Fighting = victim;

        string output = FlushPrompt(session);

        Assert.Contains("Orc: [**********]\r\n", output, StringComparison.Ordinal);
        Assert.Contains("You: [**********]\r\n", output, StringComparison.Ordinal);
    }

    [Fact]
    public void BattleBlockShowsMetersWhenALitRoomOverridesDarkness()
    {
        (DescriptorData session, Character character) = CreatePlayingSession();
        Room room = new(new RoomData { Vnum = 1, Name = "Dark Street", Description = "" });
        room.Flags = RoomFlags.Dark;
        room.Light = 1;

        Character victim = new(2, "orc")
        {
            Level = 3,
            ShortDescription = "an orc"
        };
        victim.MoveToRoom(room);
        character.MoveToRoom(room);
        character.Fighting = victim;

        string output = FlushPrompt(session);

        Assert.Contains("Orc: [**********]\r\n", output, StringComparison.Ordinal);
        Assert.Contains("You: [**********]\r\n", output, StringComparison.Ordinal);
    }

    [Fact]
    public void BattleBlockStaysHiddenWhenTheVictimIsUnseenInTheDark()
    {
        (DescriptorData session, Character character) = CreatePlayingSession();
        Room room = new(new RoomData { Vnum = 1, Name = "Dark Street", Description = "" });
        room.Flags = RoomFlags.Dark;

        Character victim = new(2, "orc")
        {
            Level = 3,
            ShortDescription = "an orc"
        };
        victim.MoveToRoom(room);
        character.MoveToRoom(room);
        character.Fighting = victim;

        Assert.Equal("<100hp 100m 100mv> ", FlushPrompt(session));
    }

    [Fact]
    public void ExperienceToNextLevelUsesTheLevelCost()
    {
        (DescriptorData session, Character character) = CreatePlayingSession();
        character.Prompt = "%X";
        character.Level = 4;
        character.Experience = 0;

        Assert.Equal("5000", FlushPrompt(session));

        character.Level = Levels.Hero;
        Assert.Equal("102000", FlushPrompt(session));
    }

    [Fact]
    public void ExperienceToNextLevelIsNoneForAnNpc()
    {
        (DescriptorData session, Character character) = CreatePlayingSession();
        character.Prompt = "%X";
        character.Level = 4;
        character.Act |= ActFlags.IsNpc;

        Assert.Equal("none", FlushPrompt(session));
    }

    [Fact]
    public void ExitsTokenListsTheOpenDirections()
    {
        RoomFixture f = CreateRoomSession();
        f.Character.Prompt = "%e";
        f.Here.Exits[Directions.East]!.Flags = ExitFlags.IsDoor | ExitFlags.Closed;

        Assert.Equal("N", FlushPrompt(f.Session));
    }

    [Fact]
    public void ExitsTokenSaysNoneWithoutAnExit()
    {
        RoomFixture f = CreateRoomSession();
        f.Character.Prompt = "%e";
        f.Here.Exits[Directions.North] = null;
        f.Here.Exits[Directions.East] = null;

        Assert.Equal("none", FlushPrompt(f.Session));
    }

    [Fact]
    public void ExitsTokenCountsAGateStandingInForAClosedDoor()
    {
        RoomFixture f = CreateRoomSession();
        f.Character.Prompt = "%e";
        f.Here.Exits[Directions.North]!.Flags = ExitFlags.IsDoor | ExitFlags.Closed;
        f.Here.Exits[Directions.East] = null;
        f.PlaceGate(Directions.North);

        Assert.Equal("N", FlushPrompt(f.Session));
    }

    [Fact]
    public void ExitsTokenIgnoresAGateForABlindCharacter()
    {
        RoomFixture f = CreateRoomSession();
        f.Character.Prompt = "%e";
        f.Here.Exits[Directions.North]!.Flags = ExitFlags.IsDoor | ExitFlags.Closed;
        f.Here.Exits[Directions.East] = null;
        f.PlaceGate(Directions.North);
        f.Character.AffectedBy |= AffectedBy.Blind;

        Assert.Equal("none", FlushPrompt(f.Session));
    }

    [Fact]
    public void ExitsTokenLetsInfravisionReachARoomTheFlagsRefuse()
    {
        RoomFixture f = CreateRoomSession();
        f.Character.Prompt = "%e";
        f.Here.Exits[Directions.East] = null;
        f.Here.Exits[Directions.North]!.ToRoom!.Flags = RoomFlags.ImpOnly;

        Assert.Equal("none", FlushPrompt(f.Session));

        f.Character.AffectedBy |= AffectedBy.Infrared;
        Assert.Equal("N", FlushPrompt(f.Session));
    }

    [Fact]
    public void RoomTokenShowsTheNameInALitRoom()
    {
        RoomFixture f = CreateRoomSession();
        f.Character.Prompt = "%r";

        Assert.Equal("The Test Room", FlushPrompt(f.Session));
    }

    [Fact]
    public void RoomTokenSaysDarknessInADarkRoom()
    {
        RoomFixture f = CreateRoomSession();
        f.Character.Prompt = "%r";
        f.Here.Flags = RoomFlags.Dark;

        Assert.Equal("darkness", FlushPrompt(f.Session));
    }

    [Fact]
    public void RoomTokenHonoursHolyLight()
    {
        RoomFixture f = CreateRoomSession();
        f.Character.Prompt = "%r";
        f.Here.Flags = RoomFlags.Dark;
        f.Character.Act = (ActFlags)(ulong)PlayerFlags.HolyLight;

        Assert.Equal("The Test Room", FlushPrompt(f.Session));
    }

    [Fact]
    public void RoomTokenSaysDarknessToABlindCharacter()
    {
        RoomFixture f = CreateRoomSession();
        f.Character.Prompt = "%r";
        f.Character.AffectedBy |= AffectedBy.Blind;

        Assert.Equal("darkness", FlushPrompt(f.Session));
    }

    [Fact]
    public void RoomTokenIsASpaceOutsideARoom()
    {
        (DescriptorData session, Character character) = CreatePlayingSession();
        character.Prompt = "%r";

        Assert.Equal(" ", FlushPrompt(session));
    }

    [Fact]
    public void RoomVnumTokenIsASpaceForAMortal()
    {
        RoomFixture f = CreateRoomSession();
        f.Character.Prompt = "%o";

        Assert.Equal(" ", FlushPrompt(f.Session));
    }

    [Fact]
    public void RoomVnumTokenShowsTheVnumForAnImmortal()
    {
        RoomFixture f = CreateRoomSession(Levels.Immortal);
        f.Character.Prompt = "%o";

        Assert.Equal("3001", FlushPrompt(f.Session));
    }

    [Fact]
    public void AreaTokenIsASpaceForAMortal()
    {
        RoomFixture f = CreateRoomSession();
        f.Character.Prompt = "%z";

        Assert.Equal(" ", FlushPrompt(f.Session));
    }

    [Fact]
    public void AreaTokenShowsTheAreaNameForAnImmortal()
    {
        RoomFixture f = CreateRoomSession(Levels.Immortal);
        f.Character.Prompt = "%z";

        Assert.Equal("Test", FlushPrompt(f.Session));
    }

    [Fact]
    public void EditorTokensAreSpacesForAMortal()
    {
        RoomFixture f = CreateRoomSession();
        f.Character.Prompt = "[%O/%R]";

        Assert.Equal("[ / ]", FlushPrompt(f.Session));
    }

    [Fact]
    public void EditorTokensAreSpacesForAnImmortalOutsideAnEditor()
    {
        RoomFixture f = CreateRoomSession(Levels.Immortal);
        f.Character.Prompt = "[%O/%R]";

        Assert.Equal("[ / ]", FlushPrompt(f.Session));
    }

    private static RoomFixture CreateRoomSession(int level = 1)
    {
        MudWorld world = CommandFixtures.CreateWorld(
            CommandFixtures.CreateRoomData(3001, "The Test Room"),
            CommandFixtures.CreateRoomData(3002, "The Far Room"),
            CommandFixtures.CreateRoomData(3003, "The Side Room"));

        Room here = world.GetRoom(3001)!;

        CommandFixtures.Link(here, Directions.North, world.GetRoom(3002)!);
        CommandFixtures.Link(here, Directions.East, world.GetRoom(3003)!);

        (DescriptorData session, Character character) = CreatePlayingSession();
        character.Level = level;
        character.MoveToRoom(here);

        return new RoomFixture(world, session, character, here);
    }

    private sealed class RoomFixture
    {
        private readonly MudWorld _world;

        public RoomFixture(MudWorld world, DescriptorData session, Character character, Room here)
        {
            _world = world;
            Session = session;
            Character = character;
            Here = here;
        }

        public DescriptorData Session { get; }

        public Character Character { get; }

        public Room Here { get; }

        public void PlaceGate(int direction)
        {
            GameObject gate = new(new ObjectData
            {
                Vnum = 5601,
                Name = Directions.Name(direction),
                ShortDescription = "a shimmering gate",
                Description = "",
                ItemType = ItemTypes.Exit,
                Value = [3002, 0, 0, 0, 0],
            });

            _world.AddGameObject(gate);
            Here.AddObject(gate);
        }
    }

    [Fact]
    public void SteadyStatePromptDoesNotAllocate()
    {
        (DescriptorData session, _) = CreatePlayingSession();
        PromptWriter writer = new();

        // Warm the pooled buffers before measuring.
        session.PromptPending = true;
        writer.Flush(session);
        Text(session);

        long allocated = 0;

        for (int index = 0; index < 100; index++)
        {
            session.PromptPending = true;
            long beforeFlush = GC.GetAllocatedBytesForCurrentThread();
            writer.Flush(session);
            allocated += GC.GetAllocatedBytesForCurrentThread() - beforeFlush;
            Text(session);
        }

        Assert.Equal(0, allocated);
    }
}
