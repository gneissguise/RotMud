using System.Buffers;
using System.Net.WebSockets;
using System.Text;
using RotMud.Commands.Interp;
using RotMud.Core.Domain;
using RotMud.Server.Net;
using RotMud.Server.Persistence;
using RotMud.Server.Security;
using RotMud.Core.Serialization;

namespace RotMud.Tests.Integration;

[Trait("Suite", "Integration")]
[Trait("Speed", "Fast")]
public class LoginFlowTests
{
    private sealed class FixedAuthenticator : ILoginAuthenticator
    {
        private readonly LoginResult _result;

        public FixedAuthenticator(LoginResult result)
        {
            _result = result;
        }

        public ValueTask<LoginResult> AuthenticateAsync(LoginRequest request, CancellationToken cancellationToken) =>
            ValueTask.FromResult(_result);

        public ValueTask<bool> CharacterExistsAsync(string name, CancellationToken cancellationToken) =>
            ValueTask.FromResult(_result.Outcome != LoginOutcome.NewCharacter);
    }

    private sealed class DeferredAuthenticator : ILoginAuthenticator
    {
        private readonly TaskCompletionSource<LoginResult> _result = new();

        public void Complete(LoginResult result) => _result.TrySetResult(result);

        public ValueTask<LoginResult> AuthenticateAsync(LoginRequest request, CancellationToken cancellationToken) =>
            new(_result.Task);

        public ValueTask<bool> CharacterExistsAsync(string name, CancellationToken cancellationToken) =>
            ValueTask.FromResult(true);
    }

    /// <summary>
    /// An <see cref="ArrayPool{T}"/> that counts rents and returns without touching the shared
    /// pool, so a double return fails the assertion instead of poisoning a later test.
    /// </summary>
    private sealed class TrackingPool : ArrayPool<char>
    {
        private readonly object _gate = new();
        private readonly List<(int Target, TaskCompletionSource Signal)> _returnWaiters = [];

        public int RentCount { get; private set; }

        public int ReturnCount { get; private set; }

        public override char[] Rent(int minimumLength)
        {
            RentCount++;
            return new char[minimumLength];
        }

        public override void Return(char[] array, bool clearArray = false)
        {
            lock (_gate)
            {
                ReturnCount++;

                for (int index = _returnWaiters.Count - 1; index >= 0; index--)
                {
                    if (_returnWaiters[index].Target > ReturnCount)
                    {
                        continue;
                    }

                    _returnWaiters[index].Signal.TrySetResult();
                    _returnWaiters.RemoveAt(index);
                }
            }
        }

        /// <summary>Completes once the pool has been handed at least <paramref name="count"/> arrays.</summary>
        public Task WaitForReturnsAsync(int count)
        {
            lock (_gate)
            {
                if (ReturnCount >= count)
                {
                    return Task.CompletedTask;
                }

                TaskCompletionSource signal = new(TaskCreationOptions.RunContinuationsAsynchronously);
                _returnWaiters.Add((count, signal));

                return signal.Task;
            }
        }
    }

    private sealed class Harness
    {
        public Harness(ILoginAuthenticator authenticator, ArrayPool<char>? passwordPool = null)
        {
            World = new MudWorld();
            Writer = new PromptWriter();
            Sessions = new SessionRegistry();
            Session = new DescriptorData(1, new ConnectionChannel(), new OutboundBuffer(), "test");
            Control = new FakeServerControl();
            SessionCommandSink sink = new(
                Sessions,
                Writer,
                new CharacterSaver(TimeProvider.System),
                new CharacterDeleter(),
                new BoardSaver(new SqliteDatabase(
                    Path.Combine(Path.GetTempPath(), "rotmud-boards-test.db"))));

            Flow = new LoginFlow(
                World,
                authenticator,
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
                Control,
                passwordPool);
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

        public MudWorld World { get; }

        public FakeServerControl Control { get; }

        public PromptWriter Writer { get; }

        public SessionRegistry Sessions { get; }

        public DescriptorData Session { get; }

        public LoginFlow Flow { get; }

        public List<(WebSocketMessageType Type, string Payload)> Begin()
        {
            Flow.Begin(Session);
            Writer.Flush(Session);
            return Drain();
        }

        public List<(WebSocketMessageType Type, string Payload)> Handle(string line)
        {
            Session.CommandSinceLastOutput = true;
            Flow.Handle(Session, line);
            Writer.Flush(Session);
            return Drain();
        }

        public string Text(List<(WebSocketMessageType Type, string Payload)> frames) =>
            string.Concat(frames.Where(frame => frame.Type == WebSocketMessageType.Text).Select(frame => frame.Payload));

        public bool HasControl(List<(WebSocketMessageType Type, string Payload)> frames, string fragment) =>
            frames.Any(frame => frame.Type == WebSocketMessageType.Binary
                && frame.Payload.Contains(fragment, StringComparison.Ordinal));

        private List<(WebSocketMessageType, string)> Drain()
        {
            List<(WebSocketMessageType, string)> frames = [];

            while (Session.Output.TryRead(out OutboundChunk chunk))
            {
                frames.Add((chunk.MessageType, Encoding.UTF8.GetString(chunk.Memory.Span)));
                Session.Output.Release(chunk);
            }

            return frames;
        }
    }

    [Fact]
    public void BeginGreetsAndAsksForAName()
    {
        Harness harness = new(new FixedAuthenticator(LoginResult.Rejected()));

        List<(WebSocketMessageType Type, string Payload)> frames = harness.Begin();

        Assert.True(harness.HasControl(frames, "server.hello"));
        Assert.Contains("wish to use", harness.Text(frames), StringComparison.Ordinal);
        Assert.Equal(ConnectionState.GetName, harness.Session.State);
    }

    [Fact]
    public void NameAdvancesToTheMaskedPasswordPrompt()
    {
        Harness harness = new(new FixedAuthenticator(LoginResult.Rejected()));
        harness.Begin();

        List<(WebSocketMessageType Type, string Payload)> frames = harness.Handle("probe");

        Assert.Equal(ConnectionState.GetOldPassword, harness.Session.State);
        Assert.True(harness.Session.IsMasking);
        Assert.True(harness.HasControl(frames, "\"server.echo\""));
        Assert.True(harness.HasControl(frames, "\"mask\":true"));
        Assert.Equal("Probe", harness.Session.PendingName);
        Assert.Contains("Password:", harness.Text(frames), StringComparison.Ordinal);
    }

    [Fact]
    public void OverlongNameIsRejectedRatherThanTruncated()
    {
        Harness harness = new(new FixedAuthenticator(LoginResult.Rejected()));
        harness.Begin();

        List<(WebSocketMessageType Type, string Payload)> frames = harness.Handle(new string('a', LoginFlow.MaxNameLength + 1));

        Assert.Equal(ConnectionState.GetName, harness.Session.State);
        Assert.Equal("", harness.Session.PendingName);
        Assert.Contains(LoginFlow.IllegalNameMessage, harness.Text(frames), StringComparison.Ordinal);
        Assert.Contains("wish to use", harness.Text(frames), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("admin")]
    [InlineData("Admin")]
    [InlineData("ADMIN")]
    [InlineData("aDmIn")]
    public void TheDevelopmentAccountsNameIsNeverAvailableToAPlayer(string name)
    {
        Harness harness = new(new FixedAuthenticator(LoginResult.Rejected()));
        harness.Begin();

        List<(WebSocketMessageType Type, string Payload)> frames = harness.Handle(name);

        Assert.Equal(ConnectionState.GetName, harness.Session.State);
        Assert.Equal("", harness.Session.PendingName);
        Assert.Contains(LoginFlow.ReservedNameMessage, harness.Text(frames), StringComparison.Ordinal);
        Assert.Contains("wish to use", harness.Text(frames), StringComparison.Ordinal);
    }

    [Fact]
    public void ANameThatOnlyStartsWithTheReservedOneIsStillAllowed()
    {
        // The rule is exact, so the reservation costs a player nothing else.
        Harness harness = new(new FixedAuthenticator(LoginResult.Rejected()));
        harness.Begin();

        harness.Handle("adminx");

        Assert.Equal(ConnectionState.GetOldPassword, harness.Session.State);
        Assert.Equal("Adminx", harness.Session.PendingName);
    }

    [Fact]
    public async Task ACancelledPasswordStepReturnsTheRentedBufferOnce()
    {
        TrackingPool pool = new();
        Harness harness = new(new FixedAuthenticator(LoginResult.NewCharacter("Aria")), pool);
        harness.Begin();
        harness.Handle("Aria");
        harness.Handle("Y");
        harness.Handle("hunter2");

        Assert.Equal(ConnectionState.GetNewPassword, harness.Session.State);

        // The socket goes away while the hash is queued. Cancelling makes the hash task complete
        // as cancelled, and the finally block is the only owner of the buffer; a catch clause
        // that also returned it handed the same array back to the pool twice.
        harness.Session.RequestClose(WebSocketCloseCode.Normal);

        int rents = pool.RentCount;
        int returns = pool.ReturnCount;

        harness.Flow.Handle(harness.Session, "hunter2");

        // The continuation settles on a pool thread, so wait for the second hand-back rather than
        // sampling the counter.
        await pool.WaitForReturnsAsync(returns + 1).WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.Equal(rents + 1, pool.RentCount);
        Assert.Equal(returns + 1, pool.ReturnCount);
    }

    [Theory]
    [InlineData("Al")]        // a prefix of "all" is reserved as readily as the word
    [InlineData("Alanderx")]  // everybody called Alan but Alander loses
    [InlineData("Lonerx")]    // a clan name is a prefix of it
    [InlineData("Bob2")]      // names are letters only
    [InlineData("Illill")]    // thin letters only
    [InlineData("AB")]        // adjacent capitals
    public void ANameTheSourceRulesRefuseGetsTheWholeBlockAndThePrompt(string name)
    {
        Harness harness = new(new FixedAuthenticator(LoginResult.Rejected()));
        harness.Begin();

        List<(WebSocketMessageType Type, string Payload)> frames = harness.Handle(name);
        string text = harness.Text(frames);

        Assert.Equal(ConnectionState.GetName, harness.Session.State);
        Assert.Equal("", harness.Session.PendingName);

        foreach (string line in LoginFlow.IllegalNameLines)
        {
            Assert.Contains(line, text, StringComparison.Ordinal);
        }

        Assert.Contains("wish to use", text, StringComparison.Ordinal);
    }

    [Fact]
    public void ANameAMobileAlreadyAnswersToIsRefused()
    {
        Harness harness = new(new FixedAuthenticator(LoginResult.Rejected()));
        Area area = new(new AreaHeader
        {
            FileName = "mobiles.are",
            Name = "Mobiles",
            MinVnum = 4000,
            MaxVnum = 4999,
        });

        area.Mobiles.Add(new MobileData
        {
            Vnum = 4001,
            PlayerName = "guardsman cityguard",
            ShortDescription = "the guardsman",
            LongDescription = "A guardsman stands here.",
            Description = "",
        });
        harness.World.AddArea(area);
        harness.Begin();

        List<(WebSocketMessageType Type, string Payload)> frames = harness.Handle("guar");

        Assert.Equal(ConnectionState.GetName, harness.Session.State);
        Assert.Contains(LoginFlow.IllegalNameMessage, harness.Text(frames), StringComparison.Ordinal);
    }

    [Fact]
    public void AMobileNamedAnotherWayDoesNotBlockTheName()
    {
        Harness harness = new(new FixedAuthenticator(LoginResult.Rejected()));
        Area area = new(new AreaHeader
        {
            FileName = "mobiles.are",
            Name = "Mobiles",
            MinVnum = 4000,
            MaxVnum = 4999,
        });

        area.Mobiles.Add(new MobileData
        {
            Vnum = 4001,
            PlayerName = "guardsman cityguard",
            ShortDescription = "the guardsman",
            LongDescription = "A guardsman stands here.",
            Description = "",
        });
        harness.World.AddArea(area);
        harness.Begin();

        harness.Handle("guardi");

        Assert.Equal(ConnectionState.GetOldPassword, harness.Session.State);
        Assert.Equal("Guardi", harness.Session.PendingName);
    }

    [Fact]
    public void BlankNameClosesTheConnection()
    {
        Harness harness = new(new FixedAuthenticator(LoginResult.Rejected()));
        harness.Begin();

        harness.Handle(" ");

        Assert.True(harness.Session.IsClosed);
        Assert.Equal(WebSocketCloseCode.Normal, harness.Session.RequestedCloseCode);
    }

    [Fact]
    public void WizardLockRefusesANewName()
    {
        Harness harness = new(new FixedAuthenticator(LoginResult.NewCharacter("Aria")));
        harness.Control.SetWizardLock(true);
        harness.Begin();

        string text = harness.Text(harness.Handle("Aria"));

        Assert.Contains("The game is wizlocked.", text, StringComparison.Ordinal);
        Assert.Equal(WebSocketCloseCode.PolicyViolation, harness.Session.RequestedCloseCode);
    }

    [Fact]
    public void NewPlayerLockRefusesANewName()
    {
        Harness harness = new(new FixedAuthenticator(LoginResult.NewCharacter("Aria")));
        harness.Control.SetNewPlayerLock(true);
        harness.Begin();

        string text = harness.Text(harness.Handle("Aria"));

        Assert.Contains("The game is newlocked.", text, StringComparison.Ordinal);
        Assert.Equal(WebSocketCloseCode.PolicyViolation, harness.Session.RequestedCloseCode);
    }

    [Fact]
    public void NewNameAsksForConfirmationBeforeAPassword()
    {
        Harness harness = new(new FixedAuthenticator(LoginResult.NewCharacter("Aria")));
        harness.Begin();

        string text = harness.Text(harness.Handle("Aria"));

        Assert.Contains("Did I get that right, Aria (Y/N)? ", text, StringComparison.Ordinal);
        Assert.Equal(ConnectionState.ConfirmNewName, harness.Session.State);
        Assert.False(harness.Session.IsMasking);
    }

    [Fact]
    public void ConfirmingNewNameStartsCreation()
    {
        Harness harness = new(new FixedAuthenticator(LoginResult.NewCharacter("Aria")));
        harness.Begin();
        harness.Handle("Aria");

        string text = harness.Text(harness.Handle("Y"));

        Assert.Contains("New character.", text, StringComparison.Ordinal);
        Assert.Contains("Give me a password for Aria:", text, StringComparison.Ordinal);
        Assert.Equal(ConnectionState.GetNewPassword, harness.Session.State);
        Assert.True(harness.Session.IsMasking);
    }

    [Fact]
    public void DecliningNewNameReturnsToTheNamePrompt()
    {
        Harness harness = new(new FixedAuthenticator(LoginResult.NewCharacter("Aria")));
        harness.Begin();
        harness.Handle("Aria");

        string text = harness.Text(harness.Handle("N"));

        Assert.Contains("Ok, what IS it, then?", text, StringComparison.Ordinal);
        Assert.Equal(ConnectionState.GetName, harness.Session.State);
    }

    [Fact]
    public void InvalidNewNameConfirmationAsksAgain()
    {
        Harness harness = new(new FixedAuthenticator(LoginResult.NewCharacter("Aria")));
        harness.Begin();
        harness.Handle("Aria");

        string text = harness.Text(harness.Handle("maybe"));

        Assert.Contains("Please type Yes or No?", text, StringComparison.Ordinal);
        Assert.Equal(ConnectionState.ConfirmNewName, harness.Session.State);
    }

    [Fact]
    public void RejectedPasswordUnmasksAndRepromptsForTheName()
    {
        Harness harness = new(new FixedAuthenticator(LoginResult.Rejected()));
        harness.Begin();
        harness.Handle("probe");

        List<(WebSocketMessageType Type, string Payload)> frames = harness.Handle("hunter2");

        Assert.Equal(ConnectionState.GetName, harness.Session.State);
        Assert.False(harness.Session.IsMasking);
        Assert.True(harness.HasControl(frames, "\"mask\":false"));
        Assert.Contains("Wrong name or password.", harness.Text(frames), StringComparison.Ordinal);
        Assert.Null(harness.Session.Character);
    }

    [Fact]
    public async Task DeferredResultAppliesOnTheNextPulse()
    {
        DeferredAuthenticator authenticator = new();
        Harness harness = new(authenticator);
        harness.Begin();
        harness.Handle("probe");

        harness.Handle("hunter2");

        // Nothing is attached until the check finishes.
        Assert.Null(harness.Session.Character);
        Assert.Equal(ConnectionState.GetOldPassword, harness.Session.State);

        CharacterSaveData save = CharacterSaveData.FromCharacter(new Character(0, "Probe"), DateTimeOffset.UnixEpoch);
        authenticator.Complete(LoginResult.Success(save));

        // The continuation of a deferred authenticator runs on a pool thread, so wait for it to
        // queue the attach rather than sampling the queue.
        await harness.World.WaitForActionAsync(TestContext.Current.CancellationToken).WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        harness.World.DrainActions();

        Assert.Equal(ConnectionState.ReadMotd, harness.Session.State);

        harness.Handle("");

        Assert.NotNull(harness.Session.Character);
        Assert.Equal("Probe", harness.Session.Character.Name);
        Assert.Equal(ConnectionState.Playing, harness.Session.State);
        Assert.Single(harness.World.Characters);
    }

    [Fact]
    public async Task DeferredResultIsDiscardedWhenTheConnectionEnded()
    {
        DeferredAuthenticator authenticator = new();
        Harness harness = new(authenticator);
        harness.Begin();
        harness.Handle("probe");
        harness.Handle("hunter2");

        harness.Session.RequestClose(WebSocketCloseCode.GoingAway);

        CharacterSaveData save = CharacterSaveData.FromCharacter(new Character(0, "Probe"), DateTimeOffset.UnixEpoch);
        authenticator.Complete(LoginResult.Success(save));

        // The continuation of a deferred authenticator runs on a pool thread, so wait for it to
        // queue its teardown rather than sampling the queue.
        await harness.World.WaitForActionAsync(TestContext.Current.CancellationToken).WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        harness.World.DrainActions();

        Assert.Null(harness.Session.Character);
        Assert.Empty(harness.World.Characters);
    }

    [Fact]
    public void ADefaultPasswordLoginIsToldToSetAnOwnPassword()
    {
        CharacterSaveData save = CharacterSaveData.FromCharacter(new Character(0, "Aria"), DateTimeOffset.UnixEpoch);
        Harness harness = new(new FixedAuthenticator(LoginResult.Success(save, usedDefaultPassword: true)));
        harness.Begin();
        harness.Handle("Aria");
        harness.Handle("hunter2");

        string text = harness.Text(harness.Handle(""));

        Assert.Equal(ConnectionState.Playing, harness.Session.State);
        Assert.True(harness.Session.MustChangePassword);
        Assert.Contains("had no password of its own", text, StringComparison.Ordinal);
        Assert.Contains("`password`", text, StringComparison.Ordinal);
    }

    [Fact]
    public void AnOrdinaryLoginSaysNothingAboutTheDefaultPassword()
    {
        CharacterSaveData save = CharacterSaveData.FromCharacter(new Character(0, "Aria"), DateTimeOffset.UnixEpoch);
        Harness harness = new(new FixedAuthenticator(LoginResult.Success(save)));
        harness.Begin();
        harness.Handle("Aria");
        harness.Handle("hunter2");

        string text = harness.Text(harness.Handle(""));

        Assert.Equal(ConnectionState.Playing, harness.Session.State);
        Assert.False(harness.Session.MustChangePassword);
        Assert.DoesNotContain("had no password of its own", text, StringComparison.Ordinal);
    }
}
