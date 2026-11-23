using RotMud.Server.Net;

namespace RotMud.Tests.Integration;

/// <summary>
/// Behavioral tests for <see cref="ConnectionChannel"/>. The one-command-per-pulse
/// hold and the flood cutoff mirror <c>incomm</c> and the input-overflow handling
/// in <c>ROT1_4Src/src/comm.c</c>.
/// </summary>
[Trait("Suite", "Integration")]
[Trait("Speed", "Fast")]
public class ConnectionChannelTests
{
    [Fact]
    public void TryEnqueue_QueuesLinesForThePulseLoop()
    {
        using ConnectionChannel channel = new();

        Assert.True(channel.TryEnqueue("look"));
        Assert.True(channel.HasPendingCommand);
        Assert.Equal(1, channel.PendingCount);
        Assert.False(channel.Overloaded);
    }

    [Fact]
    public void TryDequeueCommand_TakesOneLineAtATime()
    {
        using ConnectionChannel channel = new();
        channel.TryEnqueue("look");
        channel.TryEnqueue("score");

        Assert.True(channel.TryDequeueCommand(out string first));
        Assert.Equal("look", first);
        Assert.Equal(1, channel.PendingCount);

        Assert.True(channel.TryDequeueCommand(out string second));
        Assert.Equal("score", second);

        Assert.False(channel.TryDequeueCommand(out _));
    }

    [Fact]
    public void TryEnqueue_DropsInputBeyondCapacityAndCountsIt()
    {
        using ConnectionChannel channel = new(capacity: 2);

        Assert.True(channel.TryEnqueue("one"));
        Assert.True(channel.TryEnqueue("two"));
        Assert.False(channel.TryEnqueue("three"));

        Assert.Equal(1, channel.DroppedInput);
        Assert.True(channel.Overloaded);
        Assert.Equal(2, channel.PendingCount);
    }

    [Fact]
    public void Complete_StopsAcceptingButKeepsQueuedLinesReadable()
    {
        ConnectionChannel channel = new();
        channel.TryEnqueue("look");
        channel.Complete();

        Assert.False(channel.TryEnqueue("score"));
        Assert.True(channel.TryDequeueCommand(out string command));
        Assert.Equal("look", command);
    }

    [Fact]
    public void TryEnqueue_RejectsNulls()
    {
        using ConnectionChannel channel = new();

        Assert.Throws<ArgumentNullException>(() => channel.TryEnqueue(null!));
    }

    [Fact]
    public void Constructor_RejectsNonPositiveCapacity()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ConnectionChannel(0));
    }
}
