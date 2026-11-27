using System.Diagnostics;
using RotMud.Commands.Interp;
using RotMud.Core.Domain;
using RotMud.Server.Net;

namespace RotMud.Tests.Unit.Net;

/// <summary>
/// The live connection view the staff verbs read, driven as itself: the registry behind it is real,
/// and only the socket is absent.
/// </summary>
/// <remarks>
/// <para>
/// Every staff case until now handed <c>snoop</c>, <c>switch</c>, <c>return</c>, and <c>disconnect</c> a
/// private fake directory, which is the right shape for the command half and leaves the transport half
/// unwatched: the class that decides whether a snoop loops, whether a body is free, and whether a
/// connection is closing sat at five per cent coverage. These cases are the other side of that line.
/// </para>
/// <para>
/// The split is worth stating because it decides what belongs here. The directory answers questions
/// about sessions: is there one for this character, is this body taken, does this chain close on
/// itself. The commands own the policy the C keeps in <c>do_snoop</c> and <c>do_switch</c>: the private
/// room, the trust comparison, the snoop-proof flag, mobile-only, and the level ceiling. A case here
/// must not re-test those, so none of them appears below.
/// </para>
/// <para>
/// The ground truth is <c>act_wiz.c</c>: <c>do_snoop</c> at 2658 for the chain and the loop walk,
/// <c>do_switch</c> at 2745 for the three-way pointer swap, and <c>do_return</c> at 2818 for the
/// swap back. Where this port keeps a pointer on the character instead of the descriptor, the case
/// says so, because that is where a divergence would hide.
/// </para>
/// </remarks>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public sealed class SessionDirectoryTests
{
    [Fact]
    public void Snapshot_ReportsTheOneConnectionWithItsIdCharacterStateAndHost()
    {
        using Scene scene = new();
        Character alice = scene.Character("Alice");
        DescriptorData session = scene.Connect(alice, "10.1.2.3");
        session.TrySetState(ConnectionState.Playing);

        SessionInfo info = Assert.Single(scene.Directory.Snapshot());

        Assert.Equal(session.Id, info.Id);
        Assert.Same(alice, info.Character);
        Assert.Equal((int)ConnectionState.Playing, info.State);
        Assert.Equal("10.1.2.3", info.Host);
        Assert.Equal("Alice", info.DisplayName);
    }

    [Fact]
    public void Snapshot_OfTenConnections_CopiesEveryOne()
    {
        using Scene scene = new();
        List<DescriptorData> connected = [];

        for (int index = 0; index < 10; index++)
        {
            connected.Add(scene.Connect(scene.Character($"Player{index}")));
        }

        IReadOnlyList<SessionInfo> snapshot = scene.Directory.Snapshot();

        Assert.Equal(10, snapshot.Count);
        Assert.Equal(
            connected.Select(session => session.Id).Order(),
            snapshot.Select(info => info.Id).Order());
    }

    /// <summary>
    /// Five hundred connections, which is the size a busy evening reaches, and the ceiling is a fact
    /// rather than a hope: a snapshot that walked the world for each entry would fail here.
    /// </summary>
    [Fact]
    public void Snapshot_OfFiveHundredConnections_CopiesEveryOne()
    {
        using Scene scene = new();
        HashSet<long> expected = [];

        for (int index = 0; index < 500; index++)
        {
            expected.Add(scene.Connect(scene.Character($"Player{index}")).Id);
        }

        Stopwatch elapsed = Stopwatch.StartNew();
        IReadOnlyList<SessionInfo> snapshot = scene.Directory.Snapshot();
        elapsed.Stop();

        Assert.Equal(500, snapshot.Count);
        Assert.True(expected.SetEquals(snapshot.Select(info => info.Id)), "The snapshot lost or invented a connection.");
        Assert.True(elapsed.Elapsed < TimeSpan.FromSeconds(2), $"A 500 connection snapshot took {elapsed.Elapsed}.");
    }

    [Fact]
    public void Snapshot_IsACopyThatALaterConnectionDoesNotChange()
    {
        using Scene scene = new();
        scene.Connect(scene.Character("Alice"));

        IReadOnlyList<SessionInfo> snapshot = scene.Directory.Snapshot();
        scene.Connect(scene.Character("Bob"));

        Assert.Single(snapshot);
        Assert.Equal(2, scene.Directory.Snapshot().Count);
    }

    /// <summary>
    /// A connection that has not reached a character yet, which is what the <c>sockets</c> listing has
    /// to print rather than crash on. The C's <c>d-&gt;character</c> is null for the whole login walk.
    /// </summary>
    [Fact]
    public void Snapshot_ReportsALoginInProgressAsNoCharacterAndNoneName()
    {
        using Scene scene = new();
        scene.Connect(character: null);

        SessionInfo info = Assert.Single(scene.Directory.Snapshot());

        Assert.Null(info.Character);
        Assert.Equal("(none)", info.DisplayName);
        Assert.Equal((int)ConnectionState.GetName, info.State);
    }

    [Fact]
    public void HasSession_IsTrueOnlyWhileTheCharacterIsIndexed()
    {
        using Scene scene = new();
        Character alice = scene.Character("Alice");
        Character bob = scene.Character("Bob");
        DescriptorData session = scene.Connect(alice);

        Assert.True(scene.Directory.HasSession(alice));
        Assert.False(scene.Directory.HasSession(bob));

        scene.Registry.UnbindCharacter(session);

        Assert.False(scene.Directory.HasSession(alice));
    }

    [Fact]
    public void HasSession_RefusesANullCharacter()
    {
        using Scene scene = new();

        Assert.Throws<ArgumentNullException>(() => scene.Directory.HasSession(null!));
    }

    [Fact]
    public void Disconnect_RequestsANormalCloseOnTheNamedConnection()
    {
        using Scene scene = new();
        DescriptorData session = scene.Connect(scene.Character("Alice"));
        DescriptorData other = scene.Connect(scene.Character("Bob"));

        Assert.True(scene.Directory.Disconnect(session.Id));

        Assert.Equal(WebSocketCloseCode.Normal, session.RequestedCloseCode);
        Assert.True(session.IsClosed);
        Assert.Equal(0, other.RequestedCloseCode);
    }

    [Fact]
    public void Disconnect_OfAnUnknownNumberReportsFalse()
    {
        using Scene scene = new();
        scene.Connect(scene.Character("Alice"));

        Assert.False(scene.Directory.Disconnect(9999));
    }

    /// <summary>
    /// A connection already told to close is left alone, so the close code the first request chose is
    /// the one the transport sends rather than a later overwrite.
    /// </summary>
    [Fact]
    public void Disconnect_OfAConnectionAlreadyClosingReportsFalse()
    {
        using Scene scene = new();
        DescriptorData session = scene.Connect(scene.Character("Alice"));
        session.RequestClose(WebSocketCloseCode.Replaced);

        Assert.False(scene.Directory.Disconnect(session.Id));
        Assert.Equal(WebSocketCloseCode.Replaced, session.RequestedCloseCode);
    }

    /// <summary>
    /// <c>victim-&gt;desc-&gt;snoop_by = ch-&gt;desc</c>: the victim holds the reader, not the other way
    /// round, which is why a departing reader has to be swept out of every victim.
    /// </summary>
    [Fact]
    public void Snoop_PointsTheVictimsDescriptorAtTheReader()
    {
        using Scene scene = new();
        DescriptorData reader = scene.Connect(scene.Character("Watcher"));
        DescriptorData victim = scene.Connect(scene.Character("Target"));

        Assert.Equal(SnoopResult.Started, scene.Directory.Snoop(reader.Character!, victim.Character!));

        Assert.Same(reader, victim.SnoopBy);
        Assert.Null(reader.SnoopBy);
    }

    /// <summary>
    /// Two hops, which is what the loop walk has to be able to see through. One reader may hold several
    /// victims and one victim may be read by only one, because the pointer lives on the victim.
    /// </summary>
    [Fact]
    public void Snoop_ChainsThroughTwoReaders()
    {
        using Scene scene = new();
        (DescriptorData outer, Character outerCharacter) = scene.Player("Outer");
        (DescriptorData middle, Character middleCharacter) = scene.Player("Middle");
        (DescriptorData inner, Character innerCharacter) = scene.Player("Inner");

        Assert.Equal(SnoopResult.Started, scene.Directory.Snoop(middleCharacter, innerCharacter));
        Assert.Equal(SnoopResult.Started, scene.Directory.Snoop(outerCharacter, middleCharacter));

        Assert.Same(outer, middle.SnoopBy);
        Assert.Same(middle, inner.SnoopBy);
        Assert.Null(outer.SnoopBy);
    }

    /// <summary>
    /// A chain three readers deep, walked to its end by a snoop that matches nobody in it. The walk
    /// has to terminate, so a staff member standing at the bottom of a long chain can still start a
    /// snoop of their own; a walk that stopped at the first non-match would refuse it, and one that
    /// followed a back-pointer in the wrong direction would never finish.
    /// </summary>
    [Fact]
    public void Snoop_WalksALongChainToItsEndAndStarts()
    {
        using Scene scene = new();
        (_, Character top) = scene.Player("Top");
        (_, Character middle) = scene.Player("Middle");
        (DescriptorData reader, Character readerCharacter) = scene.Player("Reader");
        (DescriptorData target, Character targetCharacter) = scene.Player("Target");

        Assert.Equal(SnoopResult.Started, scene.Directory.Snoop(middle, readerCharacter));
        Assert.Equal(SnoopResult.Started, scene.Directory.Snoop(top, middle));

        Assert.Equal(SnoopResult.Started, scene.Directory.Snoop(readerCharacter, targetCharacter));
        Assert.Same(reader, target.SnoopBy);
    }

    [Fact]
    public void Snoop_ByAReaderWithNoSessionIsNoSession()
    {
        using Scene scene = new();
        Character disconnected = scene.Character("Ghost");
        DescriptorData victim = scene.Connect(scene.Character("Target"));

        Assert.Equal(SnoopResult.NoSession, scene.Directory.Snoop(disconnected, victim.Character!));
        Assert.Null(victim.SnoopBy);
    }

    [Fact]
    public void Snoop_OfATargetWithNoSessionIsNoSession()
    {
        using Scene scene = new();
        DescriptorData reader = scene.Connect(scene.Character("Watcher"));
        Character disconnected = scene.Character("Ghost");

        Assert.Equal(SnoopResult.NoSession, scene.Directory.Snoop(reader.Character!, disconnected));
    }

    [Fact]
    public void Snoop_OfATargetSomebodyAlreadyReadsIsBusy()
    {
        using Scene scene = new();
        (_, Character firstReader) = scene.Player("First");
        (DescriptorData second, Character secondReader) = scene.Player("Second");
        (DescriptorData victim, Character target) = scene.Player("Target");

        Assert.Equal(SnoopResult.Started, scene.Directory.Snoop(firstReader, target));
        Assert.Equal(SnoopResult.Busy, scene.Directory.Snoop(secondReader, target));

        Assert.NotSame(second, victim.SnoopBy);
    }

    /// <summary>
    /// The source walks <c>ch-&gt;desc-&gt;snoop_by</c> looking for the target, so a reader who is already
    /// being read cannot start reading the one reading them. Without this the chain is a cycle.
    /// </summary>
    [Fact]
    public void Snoop_ThatWouldCloseALoopIsRefused()
    {
        using Scene scene = new();
        (DescriptorData alice, Character aliceCharacter) = scene.Player("Alice");
        (DescriptorData bob, Character bobCharacter) = scene.Player("Bob");

        Assert.Equal(SnoopResult.Started, scene.Directory.Snoop(aliceCharacter, bobCharacter));
        Assert.Equal(SnoopResult.Loop, scene.Directory.Snoop(bobCharacter, aliceCharacter));

        // Bob still reads Alice, because that snoop was the one that succeeded. The refusal is
        // that Alice was not given a pointer to Bob, which would have made the pair a cycle.
        Assert.Same(alice, bob.SnoopBy);
        Assert.Null(alice.SnoopBy);
    }

    /// <summary>
    /// The other half of the loop walk, <c>d-&gt;original == victim</c>: a puppeted body in the chain
    /// stands for its puppeteer. Set up the way a reconnect produces it, a staff member whose old body
    /// still reads somebody arriving on a new connection.
    /// </summary>
    [Fact]
    public void Snoop_LoopCheckRecognisesAPuppeteerWhoseBodyIsInTheChain()
    {
        using Scene scene = new();
        Character staff = scene.Character("Staff");
        DescriptorData staffSession = scene.Connect(staff);
        Character body = scene.Character("a goblin");

        Assert.True(scene.Directory.SwitchInto(staff, body));
        Assert.True(staffSession.IsClosed == false);

        (_, Character witness) = scene.Player("Witness");
        Assert.Equal(SnoopResult.Started, scene.Directory.Snoop(body, witness));

        scene.Connect(staff);

        Assert.Equal(SnoopResult.Loop, scene.Directory.Snoop(witness, staff));
    }

    [Fact]
    public void Snoop_RefusesNullCharacters()
    {
        using Scene scene = new();
        Character alice = scene.Character("Alice");

        Assert.Throws<ArgumentNullException>(() => scene.Directory.Snoop(null!, alice));
        Assert.Throws<ArgumentNullException>(() => scene.Directory.Snoop(alice, null!));
    }

    /// <summary>
    /// <c>do_snoop</c>'s own cancellation, the <c>snoop_by == ch-&gt;desc</c> sweep: every victim the
    /// reader holds loses its pointer, and nobody else's is touched.
    /// </summary>
    [Fact]
    public void ClearSnoops_DropsEveryBackPointerTheReaderHolds()
    {
        using Scene scene = new();
        (_, Character watcher) = scene.Player("Watcher");
        (DescriptorData first, Character firstTarget) = scene.Player("First");
        (DescriptorData second, Character secondTarget) = scene.Player("Second");

        Assert.Equal(SnoopResult.Started, scene.Directory.Snoop(watcher, firstTarget));
        Assert.Equal(SnoopResult.Started, scene.Directory.Snoop(watcher, secondTarget));

        scene.Directory.ClearSnoops(watcher);

        Assert.Null(first.SnoopBy);
        Assert.Null(second.SnoopBy);
    }

    [Fact]
    public void ClearSnoops_LeavesAnotherReadersSnoopAlone()
    {
        using Scene scene = new();
        (_, Character alice) = scene.Player("Alice");
        (_, Character bob) = scene.Player("Bob");
        (DescriptorData victim, Character target) = scene.Player("Target");

        Assert.Equal(SnoopResult.Started, scene.Directory.Snoop(bob, target));

        scene.Directory.ClearSnoops(alice);

        Assert.NotNull(victim.SnoopBy);
    }

    [Fact]
    public void ClearSnoops_ByAReaderWithNoSessionChangesNothing()
    {
        using Scene scene = new();
        Character disconnected = scene.Character("Ghost");
        (DescriptorData victim, Character target) = scene.Player("Target");

        Assert.Equal(SnoopResult.Started, scene.Directory.Snoop(victim.Character!, target));

        scene.Directory.ClearSnoops(disconnected);

        Assert.NotNull(victim.SnoopBy);
        Assert.Throws<ArgumentNullException>(() => scene.Directory.ClearSnoops(null!));
    }

    /// <summary>
    /// <c>do_switch</c>'s three-way swap: the descriptor moves to the mobile, the mobile remembers the
    /// puppeteer, and the staff member's own character is no longer indexed.
    /// </summary>
    [Fact]
    public void SwitchInto_MovesTheConnectionAndPointsTheBodyBackAtTheStaff()
    {
        using Scene scene = new();
        Character staff = scene.Character("Staff");
        DescriptorData session = scene.Connect(staff);
        Character body = scene.Character("a goblin");
        session.PromptPending = true;

        Assert.True(scene.Directory.SwitchInto(staff, body));

        Assert.Same(body, session.Character);
        Assert.Same(staff, body.Original);
        Assert.False(scene.Directory.HasSession(staff), "The staff member kept a connection while puppeting.");
        Assert.True(scene.Directory.HasSession(body));
        Assert.False(session.PromptPending, "The next prompt belonged to the new body.");
    }

    [Fact]
    public void SwitchInto_RefusesABodyAnotherConnectionDrives()
    {
        using Scene scene = new();
        Character staff = scene.Character("Staff");
        scene.Connect(staff);
        Character body = scene.Character("a goblin");
        scene.Connect(body);

        // The body is driven by its own connection, so the swap is refused before anything moves.
        Assert.False(scene.Directory.SwitchInto(staff, body));
        Assert.Null(body.Original);
        Assert.True(scene.Directory.HasSession(staff));
    }

    [Fact]
    public void SwitchInto_RefusesAStaffMemberWithNoConnection()
    {
        using Scene scene = new();
        Character staff = scene.Character("Staff");
        Character body = scene.Character("a goblin");

        Assert.False(scene.Directory.SwitchInto(staff, body));
        Assert.Null(body.Original);
    }

    /// <summary>
    /// <c>do_switch</c> refuses a speaker whose descriptor already has an <c>original</c>. The directory
    /// refuses the second swap for the same reason from the other side: a puppeteer has no character
    /// index entry of their own, so there is no session to move.
    /// </summary>
    [Fact]
    public void SwitchInto_LeavesThePuppeteerWithNoConnectionSoASecondSwitchIsRefused()
    {
        using Scene scene = new();
        Character staff = scene.Character("Staff");
        scene.Connect(staff);
        Character first = scene.Character("a goblin");
        Character second = scene.Character("an orc");

        Assert.True(scene.Directory.SwitchInto(staff, first));
        Assert.False(scene.Directory.SwitchInto(staff, second));

        Assert.Null(second.Original);
        Assert.Same(staff, first.Original);
    }

    [Fact]
    public void SwitchInto_RefusesNullCharacters()
    {
        using Scene scene = new();
        Character alice = scene.Character("Alice");

        Assert.Throws<ArgumentNullException>(() => scene.Directory.SwitchInto(null!, alice));
        Assert.Throws<ArgumentNullException>(() => scene.Directory.SwitchInto(alice, null!));
    }

    /// <summary>
    /// <c>do_return</c>'s swap back: the staff member is in their own body again, the body forgets its
    /// puppeteer, and both index entries moved.
    /// </summary>
    [Fact]
    public void ReturnToBody_PutsTheStaffBackInTheirOwnBody()
    {
        using Scene scene = new();
        Character staff = scene.Character("Staff");
        DescriptorData session = scene.Connect(staff);
        Character body = scene.Character("a goblin");
        Assert.True(scene.Directory.SwitchInto(staff, body));
        session.PromptPending = true;

        Assert.True(scene.Directory.ReturnToBody(body));

        Assert.Same(staff, session.Character);
        Assert.Null(body.Original);
        Assert.True(scene.Directory.HasSession(staff));
        Assert.False(scene.Directory.HasSession(body));
        Assert.False(session.PromptPending);
    }

    [Fact]
    public void ReturnToBody_RefusesABodyNobodyPuppets()
    {
        using Scene scene = new();
        Character body = scene.Character("a goblin");
        scene.Connect(body);

        Assert.False(scene.Directory.ReturnToBody(body));
    }

    [Fact]
    public void ReturnToBody_TwiceIsRefused()
    {
        using Scene scene = new();
        Character staff = scene.Character("Staff");
        scene.Connect(staff);
        Character body = scene.Character("a goblin");
        Assert.True(scene.Directory.SwitchInto(staff, body));

        Assert.True(scene.Directory.ReturnToBody(body));
        Assert.False(scene.Directory.ReturnToBody(body));
    }

    [Fact]
    public void ReturnToBody_RefusesAPuppetBodyWithNoConnection()
    {
        using Scene scene = new();
        Character staff = scene.Character("Staff");
        Character body = scene.Character("a goblin");
        body.Original = staff;

        Assert.False(scene.Directory.ReturnToBody(body));
        Assert.Throws<ArgumentNullException>(() => scene.Directory.ReturnToBody(null!));
    }

    /// <summary>
    /// The swap is reversible, which is what a builder does all evening: switch in, return, switch into
    /// something else. The second switch only works because the return cleared the body's puppeteer and
    /// put the staff member's own index entry back.
    /// </summary>
    [Fact]
    public void ReturnToBody_ThenSwitchingAgainWorks()
    {
        using Scene scene = new();
        Character staff = scene.Character("Staff");
        DescriptorData session = scene.Connect(staff);
        Character first = scene.Character("a goblin");
        Character second = scene.Character("an orc");

        Assert.True(scene.Directory.SwitchInto(staff, first));
        Assert.True(scene.Directory.ReturnToBody(first));
        Assert.True(scene.Directory.SwitchInto(staff, second));

        Assert.Same(second, session.Character);
        Assert.Same(staff, second.Original);
        Assert.Null(first.Original);
    }

    /// <summary>
    /// A snoop is held as the descriptor rather than the character, which is the C pointer, so a staff
    /// member who switches bodies keeps reading the victim.
    /// </summary>
    /// <remarks>
    /// <c>do_switch</c> rewrites <c>d-&gt;character</c> and <c>d-&gt;original</c> and touches no
    /// <c>snoop_by</c>, so the read survives in the source. This port reached the same claim in the
    /// <see cref="DescriptorData.SnoopBy"/> docs and then cleared the pointer on the way through, which
    /// is the fault this case pins.
    /// </remarks>
    [Fact]
    public void SwitchInto_KeepsTheSnoopTheStaffHeld()
    {
        using Scene scene = new();
        Character staff = scene.Character("Staff");
        scene.Connect(staff);
        (DescriptorData victim, Character target) = scene.Player("Target");
        Assert.Equal(SnoopResult.Started, scene.Directory.Snoop(staff, target));

        Character body = scene.Character("a goblin");
        Assert.True(scene.Directory.SwitchInto(staff, body));

        Assert.NotNull(victim.SnoopBy);
    }

    /// <summary>The same claim for <c>do_return</c>, which swaps the pointers back and leaves the read.</summary>
    [Fact]
    public void ReturnToBody_KeepsTheSnoopTheStaffHeld()
    {
        using Scene scene = new();
        Character staff = scene.Character("Staff");
        scene.Connect(staff);
        (DescriptorData victim, Character target) = scene.Player("Target");
        Assert.Equal(SnoopResult.Started, scene.Directory.Snoop(staff, target));

        Character body = scene.Character("a goblin");
        Assert.True(scene.Directory.SwitchInto(staff, body));
        Assert.True(scene.Directory.ReturnToBody(body));

        Assert.NotNull(victim.SnoopBy);
    }

    /// <summary>
    /// A registry, its directory, and the sessions a case registers, disposed together.
    /// </summary>
    /// <remarks>
    /// Characters are minted here rather than by a world, because nothing the directory reads needs
    /// one: it compares identity, reads an id, and reads a name.
    /// </remarks>
    private sealed class Scene : IDisposable
    {
        private readonly List<DescriptorData> _sessions = [];
        private long _nextSessionId;
        private long _nextCharacterId = 1000;

        public Scene() => Directory = new SessionDirectory(Registry);

        public SessionRegistry Registry { get; } = new();

        public SessionDirectory Directory { get; }

        public Character Character(string name) => new(++_nextCharacterId, name);

        public DescriptorData Connect(Character? character, string host = "127.0.0.1")
        {
            DescriptorData session = new(++_nextSessionId, new ConnectionChannel(), new OutboundBuffer(), host);

            _sessions.Add(session);
            Registry.Add(session);

            if (character is not null)
            {
                session.Character = character;
                Registry.BindCharacter(session);
            }

            return session;
        }

        public (DescriptorData Session, Character Character) Player(string name)
        {
            Character character = Character(name);

            return (Connect(character), character);
        }

        public void Dispose()
        {
            foreach (DescriptorData session in _sessions)
            {
                session.Dispose();
            }
        }
    }
}
