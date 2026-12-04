using RotMud.Core.Domain;
using RotMud.Server.Security;

namespace RotMud.Server.Security;

/// <summary>
/// The development-only <c>admin</c> operator: a transient Implementor that lives for one session
/// and is never written to the character store.
/// </summary>
/// <remarks>
/// <para>
/// A developer usually wants the loop before they have an immortal character, and the store they
/// are working against has none. This account exists only when a password is configured and the host
/// is in Development, so a deployment cannot inherit it: the password is refused everywhere else,
/// and nothing here is reachable when it is.
/// </para>
/// <para>
/// It is deliberately not a row. The character is built, joined to the world the way a login joins
/// one, and released when the session ends, so no <c>admin</c> document can survive to be honoured
/// by a later deployment and a stored character of that name is neither read nor overwritten. One
/// development session at a time, because two would be two characters sharing a name.
/// </para>
/// </remarks>
public sealed class DevelopmentAdmin
{
    /// <summary>The name the account answers to.</summary>
    public const string Name = "admin";

    /// <summary>The rank it is given, which is the top of the ladder.</summary>
    public const int Level = Levels.Implementor;

    private readonly MudWorld _world;
    private readonly int _startRoomVnum;
    private readonly string _password;
    private int _open;

    /// <summary>Creates the account.</summary>
    /// <param name="world">The world the transient character joins.</param>
    /// <param name="startRoomVnum">Room the character is placed in.</param>
    /// <param name="password">Password from configuration, or null or empty to disable the account.</param>
    /// <param name="isDevelopment">Whether the host is running in the Development environment.</param>
    public DevelopmentAdmin(MudWorld world, int startRoomVnum, string? password, bool isDevelopment)
    {
        ArgumentNullException.ThrowIfNull(world);

        _world = world;
        _startRoomVnum = startRoomVnum;

        // Staging and Production both land here with isDevelopment false, which is the point: only
        // one environment name may ever open this account.
        _password = isDevelopment ? password ?? "" : "";
    }

    /// <summary>True when a password was configured for a Development host.</summary>
    public bool IsEnabled => _password.Length > 0;

    /// <summary>Whether a name and password are the development account's.</summary>
    /// <param name="name">Name as typed.</param>
    /// <param name="password">Password as typed.</param>
    /// <returns>True when the account is enabled and both match.</returns>
    public bool Matches(ReadOnlySpan<char> name, ReadOnlySpan<char> password) =>
        IsEnabled
        && name.Equals(Name, StringComparison.OrdinalIgnoreCase)
        && TokenComparer.Equals(_password, password);

    /// <summary>Builds the transient character on the pulse loop.</summary>
    /// <param name="cancellationToken">Abandons the wait, and the queued attach with it.</param>
    /// <returns>The character, or null when a session is already open or no start room is loaded.</returns>
    public async ValueTask<Character?> OpenAsync(CancellationToken cancellationToken)
    {
        if (Interlocked.CompareExchange(ref _open, 1, 0) != 0)
        {
            return null;
        }

        TaskCompletionSource<Character?> completion = new(TaskCreationOptions.RunContinuationsAsynchronously);

        using CancellationTokenRegistration registration = cancellationToken.Register(
            static state => ((TaskCompletionSource<Character?>)state!).TrySetCanceled(),
            completion);

        _world.EnqueueAction(() =>
        {
            if (!completion.Task.IsCompleted)
            {
                completion.TrySetResult(Attach());
            }
        });

        Character? character;

        try
        {
            character = await completion.Task.ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // The wait was abandoned, by the login timeout or by host shutdown, and nothing else
            // will release the slot: without this the next attempt is refused until restart.
            Volatile.Write(ref _open, 0);
            throw;
        }

        if (character is null)
        {
            Volatile.Write(ref _open, 0);
        }

        return character;
    }

    /// <summary>Releases the transient character and the session slot.</summary>
    /// <param name="character">The character <see cref="OpenAsync"/> returned.</param>
    public void Release(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);

        Interlocked.Exchange(ref _open, 0);

        _world.EnqueueAction(() =>
        {
            character.InRoom?.RemoveCharacter(character);
            _world.RemoveCharacter(character);
        });
    }

    /// <summary>Builds and places the character. Pulse loop only.</summary>
    private Character? Attach()
    {
        if (_world.GetRoom(_startRoomVnum) is not Room room)
        {
            return null;
        }

        Character character = new(_world.NewCharacterId(), Name)
        {
            Level = Level,
            Position = Positions.Standing,
            DefaultPosition = Positions.Standing,
        };

        _world.AddCharacter(character);
        room.AddCharacter(character);

        return character;
    }
}
