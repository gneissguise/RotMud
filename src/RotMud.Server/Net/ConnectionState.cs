namespace RotMud.Server.Net;

/// <summary>
/// Login and play states of a descriptor, numbered exactly as the <c>CON_*</c>
/// constants in <c>ROT1_4Src/src/merc.h:318-335</c>.
/// </summary>
/// <remarks>
/// Phase 3 only reaches <see cref="GetName"/>, <see cref="GetOldPassword"/>, and
/// <see cref="Playing"/>. The remaining states are declared so
/// <see cref="ConnectionStates.ToWireName"/> and <c>server.state</c> can round
/// trip, and so the later login and link-dead work in Phases 4 and 6 has the
/// full table.
/// </remarks>
public enum ConnectionState : byte
{
    /// <summary>In the game world, dispatching commands.</summary>
    Playing = 0,

    /// <summary>Prompting for a player name.</summary>
    GetName = 1,

    /// <summary>Prompting for an existing player's password.</summary>
    GetOldPassword = 2,

    /// <summary>Confirming a new character's name.</summary>
    ConfirmNewName = 3,

    /// <summary>Prompting for a new password.</summary>
    GetNewPassword = 4,

    /// <summary>Confirming a new password.</summary>
    ConfirmNewPassword = 5,

    /// <summary>Choosing a race.</summary>
    GetNewRace = 6,

    /// <summary>Choosing a sex.</summary>
    GetNewSex = 7,

    /// <summary>Choosing a class.</summary>
    GetNewClass = 8,

    /// <summary>Choosing an alignment.</summary>
    GetAlignment = 9,

    /// <summary>Answering the default-weapon menu.</summary>
    DefaultChoice = 10,

    /// <summary>Generating weapon groups.</summary>
    GenGroups = 11,

    /// <summary>Picking a starting weapon.</summary>
    PickWeapon = 12,

    /// <summary>Reading the immortal message of the day.</summary>
    ReadImotd = 13,

    /// <summary>Reading the message of the day.</summary>
    ReadMotd = 14,

    /// <summary>Offered a link-dead character takeover.</summary>
    BreakConnect = 15,
}

/// <summary>Helpers for <see cref="ConnectionState"/>.</summary>
public static class ConnectionStates
{
    /// <summary>Number of values in the <c>CON_*</c> table.</summary>
    public const int Count = 16;

    /// <summary>Wire spelling of a state, used by <c>server.state</c>.</summary>
    /// <param name="state">State to name.</param>
    /// <returns>The kebab-case name, or <c>unknown</c> for an unhandled value.</returns>
    public static ReadOnlySpan<char> ToWireName(ConnectionState state) => state switch
    {
        ConnectionState.Playing => "playing",
        ConnectionState.GetName => "get-name",
        ConnectionState.GetOldPassword => "get-old-password",
        ConnectionState.ConfirmNewName => "confirm-new-name",
        ConnectionState.GetNewPassword => "get-new-password",
        ConnectionState.ConfirmNewPassword => "confirm-new-password",
        ConnectionState.GetNewRace => "get-new-race",
        ConnectionState.GetNewSex => "get-new-sex",
        ConnectionState.GetNewClass => "get-new-class",
        ConnectionState.GetAlignment => "get-alignment",
        ConnectionState.DefaultChoice => "default-choice",
        ConnectionState.GenGroups => "gen-groups",
        ConnectionState.PickWeapon => "pick-weapon",
        ConnectionState.ReadImotd => "read-imotd",
        ConnectionState.ReadMotd => "read-motd",
        ConnectionState.BreakConnect => "break-connect",
        _ => "unknown",
    };

    /// <summary>Parses a wire name produced by <see cref="ToWireName"/>.</summary>
    /// <param name="wireName">Candidate name.</param>
    /// <param name="state">Parsed state.</param>
    /// <returns>Whether the name matched a state.</returns>
    public static bool TryParseWireName(ReadOnlySpan<char> wireName, out ConnectionState state)
    {
        for (int value = 0; value < Count; value++)
        {
            ConnectionState candidate = (ConnectionState)value;
            if (ToWireName(candidate).Equals(wireName, StringComparison.OrdinalIgnoreCase))
            {
                state = candidate;
                return true;
            }
        }

        state = default;
        return false;
    }

    /// <summary>Whether a state collects a password, so the client must mask input.</summary>
    /// <param name="state">State to test.</param>
    /// <returns>Whether the state is masked.</returns>
    public static bool IsPasswordState(ConnectionState state) => state
        is ConnectionState.GetOldPassword
        or ConnectionState.GetNewPassword
        or ConnectionState.ConfirmNewPassword;
}
