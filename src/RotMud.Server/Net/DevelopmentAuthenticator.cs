using System.Runtime.CompilerServices;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Server.Net;

/// <summary>
/// Accepts every login and creates a transient, in-memory character. This exists
/// so the transport can be exercised end to end before persistence and Argon2id
/// land in Phase 6, and it must never be enabled in production.
/// </summary>
public sealed class DevelopmentAuthenticator : ILoginAuthenticator
{
    private readonly MudWorld _world;
    private readonly LoginOptions _options;
    private long _nextCharacterId = 1;

    /// <summary>Creates the authenticator.</summary>
    /// <param name="world">World the transient character joins.</param>
    /// <param name="options">Login options supplying the start room.</param>
    public DevelopmentAuthenticator(MudWorld world, LoginOptions options)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(options);

        _world = world;
        _options = options;
    }

    /// <inheritdoc/>
    public ValueTask<LoginResult> AuthenticateAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        Character character = CreateCharacter(request.Name);
        Room? start = _world.GetRoom(_options.StartRoomVnum);

        if (start is null)
        {
            start = _world.Rooms.Count > 0 ? _world.Rooms[0] : null;
        }

        if (start is not null)
        {
            character.MoveToRoom(start);
        }

        return ValueTask.FromResult(LoginResult.Success(character));
    }

    private Character CreateCharacter(string name)
    {
        Character character = new(Interlocked.Increment(ref _nextCharacterId), name)
        {
            Level = 1,
            Position = Positions.Standing,
            DefaultPosition = Positions.Standing,
        };

        character.Comm = CommFlags.Compact | CommFlags.Prompt;
        character.Act = (ActFlags)(ulong)PlayerFlags.Colour;

        _world.AddCharacter(character);
        return character;
    }
}
