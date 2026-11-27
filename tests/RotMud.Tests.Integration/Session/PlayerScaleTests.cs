using System.Diagnostics;
using RotMud.Commands.Combat;
using RotMud.Core.Combat;
using RotMud.Core.Domain;
using RotMud.Core.Progression;
using RotMud.TestKit;

namespace RotMud.Tests.Integration.Session;

/// <summary>
/// Two hundred players in one process, which is the crowd a listing, a fan-out, and a group split
/// change shape at.
/// </summary>
/// <remarks>
/// <para>
/// Everything here is about the number of recipients rather than about the text. The verbs
/// themselves are pinned by <c>WhoCommandTests</c>, <c>SocketsCommandTests</c>, <c>SayCommandTests</c>,
/// <c>TellCommandTests</c>, and <c>GroupTests</c> on two characters apiece; what none of them can say
/// is whether the loop that walks a room of two hundred reaches all of it, whether a listing counts
/// what it printed, or whether a group's award is divided by the group. A per-recipient loop is
/// exactly where an off-by-one lives, and it lives harmlessly at two.
/// </para>
/// <para>
/// Each case asserts a wall-clock ceiling as well as a count, so a regression that turned a linear
/// walk into a per-recipient world scan fails with a number rather than a timeout.
/// </para>
/// </remarks>
[Trait("Suite", "Integration")]
[Trait("Speed", "Slow")]
public sealed class PlayerScaleTests
{
    private const int Crowd = 200;

    private static readonly TimeSpan Ceiling = TimeSpan.FromSeconds(5);

    [Fact]
    public void Who_ListsEveryPlayerAndCountsThem()
    {
        using SessionFleet fleet = new();
        IReadOnlyList<Character> players = fleet.AddPlayers(Crowd);
        Character viewer = players[0];

        Stopwatch elapsed = Stopwatch.StartNew();
        fleet.Run(viewer, "who");
        elapsed.Stop();

        string listing = ColourText.Plain(fleet.TextFor(viewer));

        Assert.Contains("Players found: 200", listing, StringComparison.Ordinal);
        Assert.Contains("Most on today: 200", listing, StringComparison.Ordinal);

        foreach (Character player in players)
        {
            Assert.Contains(player.Name, listing, StringComparison.Ordinal);
        }

        Assert.True(elapsed.Elapsed < Ceiling, $"A who listing over 200 players took {elapsed.Elapsed}.");
    }

    /// <summary>
    /// The listing is written whole rather than paged, so a large crowd is one message. The count
    /// line is what a player reads to know how many they are looking at, and it is computed from the
    /// same walk that printed the rows.
    /// </summary>
    [Fact]
    public void Who_OnACrowd_PrintsOneLinePerPlayer()
    {
        using SessionFleet fleet = new();
        IReadOnlyList<Character> players = fleet.AddPlayers(Crowd);
        Character viewer = players[0];

        fleet.Run(viewer, "who");

        int lines = fleet.TextFor(viewer)
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Count(line => players.Any(player => line.Contains(player.Name, StringComparison.Ordinal)));

        Assert.Equal(Crowd, lines);
    }

    [Fact]
    public void Sockets_ListsEveryConnectionForAnImplementor()
    {
        using SessionFleet fleet = new();
        fleet.AddPlayers(Crowd);
        Character staff = fleet.Add("Oversee", Levels.MaxLevel);

        Stopwatch elapsed = Stopwatch.StartNew();
        fleet.Run(staff, "sockets");
        elapsed.Stop();

        string listing = ColourText.Plain(fleet.TextFor(staff));

        // Every connection is reported, the staff member's own included, and the count agrees.
        Assert.Contains($"{Crowd + 1} users", listing, StringComparison.Ordinal);
        Assert.Contains("Oversee@127.0.0.1", listing, StringComparison.Ordinal);
        Assert.True(elapsed.Elapsed < Ceiling, $"A sockets listing over {Crowd + 1} connections took {elapsed.Elapsed}.");
    }

    /// <summary>
    /// The fan-out the room line is for: everyone but the speaker, and nobody twice. The counter
    /// pins the off-by-one, because a loop that stopped one short would still print a plausible
    /// listing.
    /// </summary>
    [Fact]
    public void Say_ReachesEveryOtherOccupantExactlyOnce()
    {
        using SessionFleet fleet = new();
        IReadOnlyList<Character> players = fleet.AddPlayers(Crowd);
        Character speaker = players[0];

        Stopwatch elapsed = Stopwatch.StartNew();
        fleet.Run(speaker, "say hello there");
        elapsed.Stop();

        // The room line is the source's "(sary) $n '$t'" and the speaker's is "You sary '$t'",
        // so the spoken words are the needle and the speaker is counted out by name.
        Assert.Equal(Crowd - 1, fleet.RecipientsOf("hello there") - 1);
        Assert.Contains("You say 'hello there'", ColourText.Plain(fleet.TextFor(speaker)), StringComparison.Ordinal);

        foreach (Character player in players.Skip(1))
        {
            Assert.Contains("'hello there'", ColourText.Plain(fleet.TextFor(player)), StringComparison.Ordinal);
        }

        Assert.True(elapsed.Elapsed < Ceiling, $"A say to {Crowd} occupants took {elapsed.Elapsed}.");
    }

    /// <summary>
    /// A tell is the opposite shape: one recipient out of two hundred, which is where a fan-out
    /// copied from the room line would show up as noise in everybody's buffer.
    /// </summary>
    [Fact]
    public void Tell_ReachesOnlyTheNamedPlayer()
    {
        using SessionFleet fleet = new();
        IReadOnlyList<Character> players = fleet.AddPlayers(Crowd);
        Character speaker = players[0];
        Character recipient = players[Crowd / 2];

        fleet.Run(speaker, "tell " + recipient.Name + " meet me at the fountain");

        Assert.Contains("meet me at the fountain", fleet.TextFor(recipient), StringComparison.Ordinal);
        Assert.Equal(2, fleet.RecipientsOf("meet me at the fountain"));

        foreach (Character player in players.Where(player => !ReferenceEquals(player, speaker) && !ReferenceEquals(player, recipient)))
        {
            Assert.DoesNotContain("meet me at the fountain", fleet.TextFor(player), StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// Forty players on one kill, which is the largest group the award has to divide by. The division
    /// is <c>experience * level / (groupLevels - 1)</c>, so a member of forty takes home a fortieth
    /// of what the same member would take alone.
    /// </summary>
    /// <remarks>
    /// The group is built by setting <see cref="Character.Leader"/> rather than by typing
    /// <c>group</c>, because that command refuses a follower who is not following and
    /// <c>follow</c> refuses a player following a player. The pointer is what
    /// <c>is_same_group</c> reads, so this is the state the server reaches when a charmed follower
    /// joins, and it is the state the split is computed from.
    /// </remarks>
    [Fact]
    public void GroupGain_SplitsAKillAcrossFortyMembers()
    {
        using SessionFleet fleet = new();
        IReadOnlyList<Character> members = fleet.AddPlayers(40, "Member", level: 10);
        Character leader = members[0];

        foreach (Character member in members.Skip(1))
        {
            member.Leader = leader;
        }

        Room room = fleet.Room;
        Character victim = CommandFixtures.CreateMobile(fleet.World, "troll", "a grey troll", room);
        victim.Level = 20;
        victim.Vitals.MaxHit = 1;
        victim.Vitals.Hit = 1;

        // Nineteen is the generator that lands: a zero is dodged by the first parry roll, which is
        // what the combat cases record, so a kill case has to use the other end of the range.
        Fight fight = new(fleet.World, fleet.Sink, new ScriptedRandom(19));

        Stopwatch elapsed = Stopwatch.StartNew();
        fight.Damage(leader, victim, 100, AttackTable.TypeHit, DamageClass.Slash, true);
        elapsed.Stop();

        Assert.Equal(Positions.Dead, victim.Position);

        int[] awards = [.. members.Select(member => Award(fleet, member))];

        int alone = KillReward.Compute(leader, victim, leader.Level, new ScriptedRandom(19));

        Assert.True(
            awards.Max() < alone,
            $"A member of forty took up to {awards.Max()} against {alone} alone, so the award was not divided. Awards: {string.Join(",", awards)}.");

        Assert.True(elapsed.Elapsed < Ceiling, $"A forty member group kill took {elapsed.Elapsed}.");
    }

    /// <summary>
    /// Reads the number out of the experience line one member received.
    /// </summary>
    /// <remarks>
    /// The line is <c>{BYou receive {W}n{B experience points.{x</c>, so the digits are what sits
    /// between the two colour tokens rather than at a fixed offset: a shorter or longer number moves
    /// everything after it.
    /// </remarks>
    private static int Award(SessionFleet fleet, Character member)
    {
        string text = ColourText.Plain(fleet.TextFor(member));
        int start = text.IndexOf("receive ", StringComparison.Ordinal);

        Assert.True(start >= 0, $"{member.Name} was never told about the award: '{text}'");

        int digits = start + "receive ".Length;

        while (digits < text.Length && !char.IsAsciiDigit(text[digits]))
        {
            digits++;
        }

        int end = digits;

        while (end < text.Length && char.IsAsciiDigit(text[end]))
        {
            end++;
        }

        Assert.True(end > digits, $"{member.Name}'s award line carried no number: '{text}'");

        return int.Parse(text[digits..end], System.Globalization.CultureInfo.InvariantCulture);
    }
}
