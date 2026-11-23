using System.Net.WebSockets;
using System.Text;
using Microsoft.Extensions.Hosting;
using RotMud.Commands.Interp;
using RotMud.Core.Domain;
using RotMud.Server.Net;
using RotMud.Server.Persistence;

namespace RotMud.Tests.Unit;

/// <summary>
/// Covers the host switches the staff commands will drive: the two lock globals and
/// the halt that saves every player, closes every session, and stops the process.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class ServerControlTests
{
    private sealed class FakeLifetime : IHostApplicationLifetime
    {
        private readonly CancellationTokenSource _stopping = new();

        public int StopCount { get; private set; }

        public CancellationToken ApplicationStarted => CancellationToken.None;

        public CancellationToken ApplicationStopping => _stopping.Token;

        public CancellationToken ApplicationStopped => _stopping.Token;

        public void StopApplication()
        {
            StopCount++;
            _stopping.Cancel();
        }
    }

    private sealed class Fixture : IDisposable
    {
        public Fixture()
        {
            Sessions = new SessionRegistry();
            Writer = new PromptWriter();
            Saver = new CharacterSaver(TimeProvider.System);
            Lifetime = new FakeLifetime();
            Control = new ServerControl(Sessions, Writer, Saver, Lifetime);

            Session = new DescriptorData(1, new ConnectionChannel(), new OutboundBuffer(), "one");
            Other = new DescriptorData(2, new ConnectionChannel(), new OutboundBuffer(), "two");

            Sessions.Add(Session);
            Sessions.Add(Other);
        }

        public SessionRegistry Sessions { get; }

        public PromptWriter Writer { get; }

        public CharacterSaver Saver { get; }

        public FakeLifetime Lifetime { get; }

        public ServerControl Control { get; }

        public DescriptorData Session { get; }

        public DescriptorData Other { get; }

        /// <summary>Reads whatever a session's outbound buffer currently holds.</summary>
        /// <param name="session">Session to drain.</param>
        /// <returns>The text frames, concatenated.</returns>
        public static string Drain(DescriptorData session)
        {
            StringBuilder text = new();

            while (session.Output.TryRead(out OutboundChunk chunk))
            {
                if (chunk.MessageType == WebSocketMessageType.Text)
                {
                    text.Append(Encoding.UTF8.GetString(chunk.Memory.Span));
                }

                session.Output.Release(chunk);
            }

            return text.ToString();
        }

        public void Dispose()
        {
            Session.Output.Dispose();
            Other.Output.Dispose();
        }
    }

    [Fact]
    public void TheLockFlagsAreRememberedInBothDirections()
    {
        using Fixture f = new();

        Assert.False(f.Control.WizardLock);
        Assert.False(f.Control.NewPlayerLock);

        f.Control.SetWizardLock(true);
        f.Control.SetNewPlayerLock(true);

        Assert.True(f.Control.WizardLock);
        Assert.True(f.Control.NewPlayerLock);

        f.Control.SetWizardLock(false);

        Assert.False(f.Control.WizardLock);
        Assert.True(f.Control.NewPlayerLock);
    }

    [Fact]
    public void HaltAnnouncesSavesEveryPlayerAndClosesEverySession()
    {
        using Fixture f = new();
        f.Session.Character = new Character(7, "Ameroth");

        f.Control.Halt(ServerHalt.Shutdown, "Shutdown by Ameroth.");

        Assert.True(f.Session.IsClosed);
        Assert.True(f.Other.IsClosed);
        Assert.Equal(1, f.Lifetime.StopCount);
        Assert.Equal(1, f.Saver.PendingCount);
        Assert.Contains("Shutdown by Ameroth.", Fixture.Drain(f.Session), StringComparison.Ordinal);
        Assert.Contains("Shutdown by Ameroth.", Fixture.Drain(f.Other), StringComparison.Ordinal);
    }

    [Fact]
    public void HaltSkipsASessionThatAlreadyAskedToClose()
    {
        using Fixture f = new();
        f.Session.Character = new Character(7, "Ameroth");
        f.Other.RequestClose(WebSocketCloseCode.Normal);

        f.Control.Halt(ServerHalt.Reboot, "");

        Assert.Equal(1, f.Lifetime.StopCount);
        Assert.Equal(1, f.Saver.PendingCount);
        Assert.DoesNotContain("Reboot", Fixture.Drain(f.Other), StringComparison.Ordinal);
    }

    [Fact]
    public void HaltDoesNotSaveAMobile()
    {
        using Fixture f = new();
        f.Session.Character = new Character(7, "guard city") { Act = Core.Flags.ActFlags.IsNpc };

        f.Control.Halt(ServerHalt.Shutdown, "");

        Assert.Equal(0, f.Saver.PendingCount);
        Assert.Equal(1, f.Lifetime.StopCount);
    }
}
