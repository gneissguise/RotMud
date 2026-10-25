using System.Net.WebSockets;
using System.Text;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Money;
using RotMud.Server.Net;

namespace RotMud.Tests;

public class PromptWriterTests
{
    private static (DescriptorData Session, Character Character) CreatePlayingSession()
    {
        DescriptorData session = new(1, new ConnectionChannel(), new OutboundBuffer(), "test");
        session.TrySetState(ConnectionState.Playing);

        Character character = new(1, "Tester") { Level = 1 };
        character.Comm = CommFlags.Prompt | CommFlags.Compact;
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
    public void DefaultPromptRendersHitManaAndMove()
    {
        (DescriptorData session, Character character) = CreatePlayingSession();
        character.Level = 1;

        Assert.Equal("<100hp 100m 100mv> ", FlushPrompt(session));
    }

    [Fact]
    public void PromptHasNoTrailingNewline()
    {
        (DescriptorData session, _) = CreatePlayingSession();

        string output = FlushPrompt(session);

        Assert.False(output.EndsWith("\r\n", StringComparison.Ordinal));
        Assert.False(output.EndsWith("\n", StringComparison.Ordinal));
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
    public void ColourDisabledRecipientsKeepBraceTokens()
    {
        (DescriptorData session, Character character) = CreatePlayingSession();
        character.Prompt = "{Rred{x";

        Assert.Equal("{Rred{x", FlushPrompt(session));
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

        Character npc = new(1, "guard") { Level = 5 };
        npc.Act = (ActFlags)(ulong)PlayerFlags.Colour | ActFlags.IsNpc;
        npc.Comm = CommFlags.Prompt | CommFlags.Compact;
        npc.Prompt = "{Rred{x";
        session.Character = npc;

        Assert.Equal("{Rred{x", FlushPrompt(session));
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

        Character victim = new(2, "orc") { Level = 3 };
        victim.ShortDescription = "an orc";
        victim.MoveToRoom(room);
        character.MoveToRoom(room);
        character.Fighting = victim;

        string output = FlushPrompt(session);

        Assert.Contains("Orc{x: [{C**********{x]{x\r\n", output, StringComparison.Ordinal);
        Assert.Contains("You: [{C**********{x]\r\n", output, StringComparison.Ordinal);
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
