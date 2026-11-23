using RotMud.Commands.Interp;
using RotMud.Commands.Verbs;
using RotMud.Core.Domain;
using RotMud.Core.Domain.Notes;
using RotMud.Core.Flags;
using RotMud.Server.Loop;

namespace RotMud.Tests.Unit;

/// <summary>
/// The three pieces of <c>do_count</c> and <c>update_handler</c> that hang off the clock: the
/// <c>TICK!</c> staff line, the noon rollover with the note sweep it carries, and the shape of
/// that sweep.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class TickHousekeepingTests
{
    [Fact]
    public void Tick_AnnouncesItselfOnTheTicksChannel()
    {
        (MudWorld world, Room room) = TickWorld();
        Character watcher = CommandFixtures.CreatePlayer(world, "Watcher", room, level: Levels.Immortal);
        Character other = CommandFixtures.CreatePlayer(world, "Other", room, level: Levels.Immortal);
        Character mortal = CommandFixtures.CreatePlayer(world, "Mortal", room, level: 10);

        watcher.Wiznet = WiznetFlags.On | WiznetFlags.Ticks;
        other.Wiznet = WiznetFlags.On;
        mortal.Wiznet = WiznetFlags.On | WiznetFlags.Ticks;

        RecordingSink sink = new();

        new TickHandler(world, sink, new ScriptedRandom(0)).Execute();

        Assert.Contains(TickHandler.TickLine, sink.TextFor(watcher));
        Assert.DoesNotContain(TickHandler.TickLine, sink.TextFor(other));
        Assert.DoesNotContain(TickHandler.TickLine, sink.TextFor(mortal));
    }

    [Fact]
    public void Count_RollsThePeakOverOnceWhenTheClockCrossesNoon()
    {
        (MudWorld world, Room room) = TickWorld();
        Character counter = CommandFixtures.CreatePlayer(world, "Counter", room);

        FixedClock clock = new(new DateTimeOffset(2026, 10, 31, 8, 0, 0, TimeSpan.Zero));

        world.Clock = clock;
        world.IsPm = true;
        world.PeakPlayers = 9;

        NoteEntry stale = Post(world, NoteKind.Note, clock.UtcNow.AddSeconds(-900_000), "a stale note");
        NoteEntry fresh = Post(world, NoteKind.Note, clock.UtcNow.AddSeconds(-1), "a fresh note");

        RecordingSink sink = new();

        new Interpreter().Execute(new CommandContext(counter, world, sink, new ScriptedRandom(0)), "count");

        Assert.False(world.IsPm);
        Assert.Equal(1, world.PeakPlayers);
        Assert.DoesNotContain(stale, world.Boards.Board(NoteKind.Note).Notes);
        Assert.Contains(fresh, world.Boards.Board(NoteKind.Note).Notes);
        Assert.Equal(1, sink.BoardSaves);
    }

    [Fact]
    public void Count_OnlySetsTheFlagInTheAfternoon()
    {
        (MudWorld world, Room room) = TickWorld();
        Character counter = CommandFixtures.CreatePlayer(world, "Counter", room);

        FixedClock clock = new(new DateTimeOffset(2026, 10, 31, 15, 0, 0, TimeSpan.Zero));

        world.Clock = clock;
        world.PeakPlayers = 9;

        NoteEntry stale = Post(world, NoteKind.Note, clock.UtcNow, "a stale note");

        RecordingSink sink = new();

        new Interpreter().Execute(new CommandContext(counter, world, sink, new ScriptedRandom(0)), "count");

        Assert.True(world.IsPm);
        Assert.Equal(9, world.PeakPlayers);
        Assert.Contains(stale, world.Boards.Board(NoteKind.Note).Notes);
        Assert.Equal(0, sink.BoardSaves);
    }

    [Fact]
    public void Count_RollsOverOnlyOnceWhileItStaysMorning()
    {
        (MudWorld world, Room room) = TickWorld();
        Character counter = CommandFixtures.CreatePlayer(world, "Counter", room);

        FixedClock clock = new(new DateTimeOffset(2026, 10, 31, 8, 0, 0, TimeSpan.Zero));

        world.Clock = clock;
        world.IsPm = true;

        RecordingSink sink = new();
        CommandContext context = new(counter, world, sink, new ScriptedRandom(0));

        new Interpreter().Execute(context, "count");

        // A note that is stale but posted after the rollover survives a second count, which is
        // what proves the housekeeping runs on the crossing rather than on every morning call.
        NoteEntry stale = Post(world, NoteKind.Note, clock.UtcNow.AddSeconds(-900_000), "posted later");

        new Interpreter().Execute(context, "count");

        Assert.False(world.IsPm);
        Assert.Equal(1, world.PeakPlayers);
        Assert.Contains(stale, world.Boards.Board(NoteKind.Note).Notes);
        Assert.Equal(0, sink.BoardSaves);
    }

    [Fact]
    public void Expire_TakesItsCountFromTheHeadRatherThanByAge()
    {
        (MudWorld world, _) = TickWorld();

        long now = new DateTimeOffset(2026, 10, 31, 8, 0, 0, TimeSpan.Zero).ToUnixTimeSeconds();
        NoteBoard board = world.Boards.Board(NoteKind.Note);

        NoteEntry young = Post(world, NoteKind.Note, DateTimeOffset.FromUnixTimeSeconds(now), "young");
        NoteEntry old = Post(world, NoteKind.Note, DateTimeOffset.FromUnixTimeSeconds(now - 900_000), "old");

        // One note is stale, so one note goes, and it is the one at the head: the source's bug.
        Assert.Equal(1, NoteCommands.Expire(world, now));
        Assert.DoesNotContain(young, board.Notes);
        Assert.Contains(old, board.Notes);
    }

    [Fact]
    public void Expire_LeavesTheFourStaffBoardsAlone()
    {
        (MudWorld world, _) = TickWorld();

        long now = new DateTimeOffset(2026, 10, 31, 8, 0, 0, TimeSpan.Zero).ToUnixTimeSeconds();
        DateTimeOffset ancient = DateTimeOffset.FromUnixTimeSeconds(now - 900_000);
        NoteEntry idea = Post(world, NoteKind.Idea, ancient, "an old idea");
        NoteEntry news = Post(world, NoteKind.News, ancient, "old news");
        NoteEntry penalty = Post(world, NoteKind.Penalty, ancient, "an old penalty");
        NoteEntry changes = Post(world, NoteKind.Changes, ancient, "old changes");
        NoteEntry wedding = Post(world, NoteKind.Weddings, ancient, "an old wedding");

        Assert.Equal(1, NoteCommands.Expire(world, now));

        Assert.DoesNotContain(idea, world.Boards.Board(NoteKind.Idea).Notes);
        Assert.Contains(news, world.Boards.Board(NoteKind.News).Notes);
        Assert.Contains(penalty, world.Boards.Board(NoteKind.Penalty).Notes);
        Assert.Contains(changes, world.Boards.Board(NoteKind.Changes).Notes);
        Assert.Contains(wedding, world.Boards.Board(NoteKind.Weddings).Notes);
    }

    /// <summary>A world with one room and a fixed clock, ready for the tick.</summary>
    /// <returns>The world and its only room.</returns>
    private static (MudWorld World, Room Room) TickWorld()
    {
        MudWorld world = CommandFixtures.CreateWorld(
            CommandFixtures.CreateRoomData(3001, "The Hall", "A hall.\n\r", Sectors.Inside));

        world.Clock = new FixedClock(new DateTimeOffset(2026, 10, 31, 8, 0, 0, TimeSpan.Zero));

        return (world, world.GetRoom(3001)!);
    }

    private static NoteEntry Post(MudWorld world, NoteKind kind, DateTimeOffset stamp, string subject)
    {
        NoteEntry note = new("Tester", "some day", stamp.ToUnixTimeSeconds(), "all", subject, "Body.\n\r");

        world.Boards.Board(kind).Add(note);
        return note;
    }

    /// <summary>A clock pinned to one instant, in UTC so local time is the same hour.</summary>
    /// <param name="utcNow">Instant to report.</param>
    private sealed class FixedClock(DateTimeOffset utcNow) : TimeProvider
    {
        /// <summary>Instant the clock reports.</summary>
        public DateTimeOffset UtcNow { get; } = utcNow;

        /// <inheritdoc />
        public override DateTimeOffset GetUtcNow() => UtcNow;

        /// <inheritdoc />
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }
}
