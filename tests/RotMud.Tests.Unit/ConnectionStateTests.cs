using RotMud.Server.Net;

namespace RotMud.Tests.Unit;

[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class ConnectionStateTests
{
    [Theory]
    [InlineData(ConnectionState.Playing, 0)]
    [InlineData(ConnectionState.GetName, 1)]
    [InlineData(ConnectionState.GetOldPassword, 2)]
    [InlineData(ConnectionState.ConfirmNewName, 3)]
    [InlineData(ConnectionState.GetNewPassword, 4)]
    [InlineData(ConnectionState.ConfirmNewPassword, 5)]
    [InlineData(ConnectionState.GetNewRace, 6)]
    [InlineData(ConnectionState.GetNewSex, 7)]
    [InlineData(ConnectionState.GetNewClass, 8)]
    [InlineData(ConnectionState.GetAlignment, 9)]
    [InlineData(ConnectionState.DefaultChoice, 10)]
    [InlineData(ConnectionState.GenGroups, 11)]
    [InlineData(ConnectionState.PickWeapon, 12)]
    [InlineData(ConnectionState.ReadImotd, 13)]
    [InlineData(ConnectionState.ReadMotd, 14)]
    [InlineData(ConnectionState.BreakConnect, 15)]
    public void ValuesMatchTheCConTable(ConnectionState state, int value)
    {
        Assert.Equal(value, (int)state);
    }

    [Fact]
    public void TableHasSixteenStates()
    {
        Assert.Equal(ConnectionStates.Count, Enum.GetValues<ConnectionState>().Length);
    }

    [Theory]
    [InlineData(ConnectionState.Playing, "playing")]
    [InlineData(ConnectionState.GetName, "get-name")]
    [InlineData(ConnectionState.GetOldPassword, "get-old-password")]
    [InlineData(ConnectionState.ConfirmNewPassword, "confirm-new-password")]
    [InlineData(ConnectionState.BreakConnect, "break-connect")]
    public void WireNamesAreKebabCase(ConnectionState state, string expected)
    {
        Assert.Equal(expected, ConnectionStates.ToWireName(state).ToString());
    }

    [Fact]
    public void WireNamesRoundTrip()
    {
        for (int value = 0; value < ConnectionStates.Count; value++)
        {
            ConnectionState state = (ConnectionState)value;

            Assert.True(ConnectionStates.TryParseWireName(ConnectionStates.ToWireName(state), out ConnectionState parsed));
            Assert.Equal(state, parsed);
        }
    }

    [Fact]
    public void UnknownWireNameIsRejected()
    {
        Assert.False(ConnectionStates.TryParseWireName("not-a-state", out _));
    }

    [Theory]
    [InlineData(ConnectionState.GetOldPassword, true)]
    [InlineData(ConnectionState.GetNewPassword, true)]
    [InlineData(ConnectionState.ConfirmNewPassword, true)]
    [InlineData(ConnectionState.GetName, false)]
    [InlineData(ConnectionState.Playing, false)]
    public void PasswordStatesAreMasked(ConnectionState state, bool expected)
    {
        Assert.Equal(expected, ConnectionStates.IsPasswordState(state));
    }
}
