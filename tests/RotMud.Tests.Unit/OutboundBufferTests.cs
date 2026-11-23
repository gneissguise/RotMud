using System.Net.WebSockets;
using System.Text;
using RotMud.Server.Net;

namespace RotMud.Tests.Unit;

[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class OutboundBufferTests
{
    [Fact]
    public void CommittedPayloadIsReadBackInOrder()
    {
        using OutboundBuffer buffer = new();

        buffer.TryCommitText("/first/"u8);
        buffer.TryCommitText("/second/"u8);

        Assert.True(buffer.TryRead(out OutboundChunk first));
        Assert.Equal("/first/", Encoding.UTF8.GetString(first.Memory.Span));
        buffer.Release(first);

        Assert.True(buffer.TryRead(out OutboundChunk second));
        Assert.Equal("/second/", Encoding.UTF8.GetString(second.Memory.Span));
        buffer.Release(second);

        Assert.False(buffer.TryRead(out _));
    }

    [Fact]
    public void MessageTypeIsPreserved()
    {
        using OutboundBuffer buffer = new();

        buffer.TryCommitBinary("/json/"u8);

        Assert.True(buffer.TryRead(out OutboundChunk chunk));
        Assert.Equal(WebSocketMessageType.Binary, chunk.MessageType);
        buffer.Release(chunk);
    }

    [Fact]
    public void PendingBytesTrackCommitAndRelease()
    {
        using OutboundBuffer buffer = new();

        Assert.Equal(0, buffer.PendingBytes);
        Assert.False(buffer.HasPendingData);

        buffer.TryCommitText("/abcd/"u8);
        Assert.Equal(6, buffer.PendingBytes);
        Assert.True(buffer.HasPendingData);

        Assert.True(buffer.TryRead(out OutboundChunk chunk));
        Assert.Equal(6, buffer.PendingBytes);

        buffer.Release(chunk);
        Assert.Equal(0, buffer.PendingBytes);
    }

    [Fact]
    public void BacklogOverOneMebibyteIsOverBudget()
    {
        using OutboundBuffer buffer = new();

        Assert.False(buffer.OverBudget);

        buffer.TryCommitText(new byte[WebConstants.MaxOutboundBacklogBytes + 1]);

        Assert.True(buffer.OverBudget);
    }

    [Fact]
    public void CompletedBufferRefusesFurtherCommits()
    {
        using OutboundBuffer buffer = new();

        buffer.Complete();

        Assert.False(buffer.TryCommitText("/late/"u8));
        Assert.Equal(0, buffer.PendingBytes);
    }

    [Fact]
    public void EmptyCommitIsIgnored()
    {
        using OutboundBuffer buffer = new();

        Assert.True(buffer.TryCommitText([]));
        Assert.False(buffer.TryRead(out _));
    }

    [Fact]
    public void DisposeReleasesQueuedPayloads()
    {
        OutboundBuffer buffer = new();
        buffer.TryCommitText("/first/"u8);
        buffer.TryCommitText("/second/"u8);

        buffer.Dispose();

        Assert.Equal(0, buffer.PendingBytes);
        Assert.False(buffer.TryRead(out _));
    }
}
