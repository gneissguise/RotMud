using Microsoft.Extensions.Logging.Abstractions;
using RotMud.Core.Domain;
using RotMud.Core.Serialization;
using RotMud.Server.Net;
using RotMud.Server.Repl;

namespace RotMud.Tests;

/// <summary>
/// A world with characters already in play, which is what a REPL login has to find: the session
/// attaches to a live character rather than hydrating one.
/// </summary>
/// <remarks>
/// The fixture drains the world's action queue on a background task, because the development account
/// is built on the pulse loop and a session queues its submissions there too. Without it, a login
/// that queues and awaits would wait forever.
/// </remarks>
internal sealed class ReplFixtures : IDisposable
{
    /// <summary>The account name the fixture's immortal signs in with.</summary>
    public const string AccountName = "tester";

    /// <summary>The password every account in the fixture accepts.</summary>
    public const string Password = "correct horse";

    private readonly List<DescriptorData> _descriptors = [];
    private readonly CancellationTokenSource _pulseStopping = new();
    private readonly Task _pulse;

    public ReplFixtures()
    {
        World = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Room = World.GetRoom(3001)!;
        Immortal = Play(AccountName, Levels.Implementor);
        Mortal = Play("mortal", Levels.Hero);

        // In the world and holding a password, but with no connection: the login verifies the
        // credentials and still has nobody to attach.
        Offline = CommandFixtures.CreatePlayer(World, "offline", Room, level: Levels.Implementor);

        Authenticator.Add(AccountName, Password);
        Authenticator.Add("mortal", Password);
        Authenticator.Add("offline", Password);

        _pulse = Task.Run(PumpAsync);
    }

    public MudWorld World { get; }

    public Room Room { get; }

    /// <summary>The staff character a successful login resolves to.</summary>
    public Character Immortal { get; }

    /// <summary>A player below the rank gate, with a correct password.</summary>
    public Character Mortal { get; }

    /// <summary>A staff character with a correct password and no session in play.</summary>
    public Character Offline { get; }

    public SessionRegistry Sessions { get; } = new();

    public FakeAuthenticator Authenticator { get; } = new();

    /// <summary>Builds the gate a listener would use, with the development account inert.</summary>
    /// <param name="timeout">Login timeout, defaulted to the shipped one.</param>
    public ReplLogin CreateLogin(TimeSpan? timeout = null) =>
        CreateLogin(DevelopmentAccount(password: null), timeout);

    /// <summary>Builds the gate around a given development account.</summary>
    /// <param name="admin">The development account the gate consults.</param>
    /// <param name="timeout">Login timeout, defaulted to the shipped one.</param>
    public ReplLogin CreateLogin(DevelopmentAdmin admin, TimeSpan? timeout = null) => new(
        Authenticator,
        World,
        Sessions,
        admin,
        new ReplOptions { LoginTimeout = timeout ?? TimeSpan.FromSeconds(30) },
        NullLogger<ReplLogin>.Instance);

    /// <summary>Builds the development account, disabled unless a password is given.</summary>
    /// <param name="password">Configured password, or null to leave the account off.</param>
    /// <param name="isDevelopment">Whether the host environment is Development.</param>
    public DevelopmentAdmin DevelopmentAccount(string? password, bool isDevelopment = true) =>
        new(World, Room.Vnum, password, isDevelopment);

    /// <summary>Puts a staff character named <c>admin</c> in play, for the shadowing case.</summary>
    public Character PlayAdmin() => Play(DevelopmentAdmin.Name, Levels.Implementor);

    /// <summary>Runs the queued work the way a pulse would.</summary>
    public int Drain() => World.DrainActions();

    public void Dispose()
    {
        _pulseStopping.Cancel();

        try
        {
            _pulse.GetAwaiter().GetResult();
        }
        catch (OperationCanceledException)
        {
            // The pulse was asked to stop, which is what disposing means.
        }

        _pulseStopping.Dispose();
    }

    private async Task PumpAsync()
    {
        try
        {
            while (!_pulseStopping.IsCancellationRequested)
            {
                if (World.DrainActions() == 0)
                {
                    await Task.Delay(2, _pulseStopping.Token).ConfigureAwait(false);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Disposal, as above.
        }
    }

    /// <summary>Places a character, gives it a connection, and puts both in play.</summary>
    private Character Play(string name, int level)
    {
        Character character = CommandFixtures.CreatePlayer(World, name, Room, level);
        DescriptorData descriptor = new(
            _descriptors.Count + 1,
            new ConnectionChannel(),
            new OutboundBuffer(),
            "127.0.0.1:1")
        {
            Character = character,
        };

        Sessions.Add(descriptor);
        Sessions.BindCharacter(descriptor);
        _descriptors.Add(descriptor);

        return character;
    }
}

/// <summary>An authenticator that answers from a dictionary, so no database is needed.</summary>
internal sealed class FakeAuthenticator : ILoginAuthenticator
{
    private readonly Dictionary<string, string> _accounts = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>How many attempts it has been asked to check.</summary>
    public int Attempts { get; private set; }

    /// <summary>Registers an account.</summary>
    public void Add(string name, string password) => _accounts.Add(name, password);

    /// <inheritdoc/>
    public ValueTask<LoginResult> AuthenticateAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        Attempts++;

        // The REPL reads the outcome only, so an empty document is enough here: the login flow is
        // the caller that turns a save into a character.
        return ValueTask.FromResult(
            _accounts.TryGetValue(request.Name, out string? password)
                && request.Password.Span.SequenceEqual(password)
                ? LoginResult.Success(new CharacterSaveData())
                : LoginResult.Rejected());
    }
}
