using RotMud.Core.Domain;
using RotMud.Core.Progression;
using RotMud.Core.Serialization;

namespace RotMud.Tests.Unit;

/// <summary>
/// Covers the player clock: <c>GET_AGE</c>, the banked played total, the level stamp, and
/// the two save keys.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public sealed class PlayerClockTests
{
    private const long FixedNow = 1_800_000_000;

    [Fact]
    public void Age_StartsAtSeventeen()
    {
        Character character = Spawn();

        Assert.Equal(17, PlayerClock.Age(character, FixedNow));
    }

    [Theory]
    [InlineData(0, 17)]
    [InlineData(71_999, 17)]
    [InlineData(72_000, 18)]
    [InlineData(143_999, 18)]
    [InlineData(144_000, 19)]
    public void Age_CountsTwentyHoursOfPlayAsAYear(long played, int expected)
    {
        Character character = Spawn();
        character.Played = played;

        Assert.Equal(expected, PlayerClock.Age(character, FixedNow));
    }

    [Fact]
    public void Age_AddsTheSessionOnTopOfTheBank()
    {
        Character character = Spawn();
        character.Played = 36_000;
        character.Logon = FixedNow - 36_000;

        // 10 banked hours plus 10 hours this session is 20 hours, which is one year.
        Assert.Equal(18, PlayerClock.Age(character, FixedNow));
    }

    [Fact]
    public void Elapsed_IgnoresTheSessionWhenNoLogonWasStamped()
    {
        Character character = Spawn();
        character.Played = 4_000;

        Assert.Equal(4_000, PlayerClock.ElapsedSeconds(character, FixedNow));
        Assert.Equal(1, PlayerClock.HoursPlayed(character, FixedNow));
    }

    [Fact]
    public void Elapsed_ClampsASessionThatRunsBackwards()
    {
        Character character = Spawn();
        character.Played = 4_000;
        character.Logon = FixedNow + 600;

        Assert.Equal(4_000, PlayerClock.ElapsedSeconds(character, FixedNow));
    }

    [Fact]
    public void HoursPlayed_TruncatesThePartialHour()
    {
        Character character = Spawn();
        character.Logon = FixedNow - 3_599;

        Assert.Equal(0, PlayerClock.HoursPlayed(character, FixedNow));

        character.Logon = FixedNow - 3_600;

        Assert.Equal(1, PlayerClock.HoursPlayed(character, FixedNow));
    }

    [Fact]
    public void StampSession_RecordsTheClockAndLeavesTheBankAlone()
    {
        Character character = Spawn();
        character.Played = 12_345;

        PlayerClock.StampSession(character, FixedNow);

        Assert.Equal(FixedNow, character.Logon);
        Assert.Equal(12_345, character.Played);
    }

    [Fact]
    public void StampLastLevel_UsesTheWholeTotalNotTheBank()
    {
        Character character = Spawn();
        character.Played = 3_600;
        character.Logon = FixedNow - 7_200;

        PlayerClock.StampLastLevel(character, FixedNow);

        // One banked hour plus two this session is three played hours.
        Assert.Equal(3, character.LastLevel);
    }

    [Fact]
    public void LevelUp_StampsTheHoursPlayed()
    {
        Character character = Spawn();
        character.Logon = FixedNow - 10_800;
        character.Level = 4;

        LevelUp.Apply(character, new Random(7), FixedNow);

        Assert.Equal(3, character.LastLevel);
    }

    [Fact]
    public void LevelUp_LeavesTheStampAloneWithoutAClock()
    {
        Character character = Spawn();
        character.LastLevel = 9;

        LevelUp.Apply(character, new Random(7));

        Assert.Equal(9, character.LastLevel);
    }

    [Fact]
    public void Save_BanksTheSessionInTheDocument()
    {
        Character character = Spawn();
        character.Played = 1_000;
        character.Logon = FixedNow - 500;

        CharacterSaveData save = CharacterSaveData.FromCharacter(character, At(FixedNow));

        Assert.Equal(1_500, save.Played);
        Assert.Equal(1_000, character.Played);
        Assert.Equal(FixedNow - 500, character.Logon);
    }

    [Fact]
    public void Save_WritesTheSameTotalTwiceInOneSession()
    {
        Character character = Spawn();
        character.Played = 1_000;
        character.Logon = FixedNow - 500;

        CharacterSaveData first = CharacterSaveData.FromCharacter(character, At(FixedNow));
        CharacterSaveData second = CharacterSaveData.FromCharacter(character, At(FixedNow));

        Assert.Equal(first.Played, second.Played);
    }

    [Fact]
    public void Save_LeavesAMobileOnZero()
    {
        Character mobile = SpawnMobile();

        CharacterSaveData save = CharacterSaveData.FromCharacter(mobile, At(FixedNow));

        Assert.Equal(0, save.Played);
        Assert.Equal(0, save.LastLevel);
    }

    [Fact]
    public void Save_RoundTripsTheBankAndTheLastLevel()
    {
        Character character = Spawn();
        character.Played = 90_000;
        character.LastLevel = 25;

        CharacterSaveData save = CharacterSaveData.FromCharacter(character, At(FixedNow));
        Character restored = Spawn();

        save.ApplyTo(restored);

        Assert.Equal(90_000, restored.Played);
        Assert.Equal(25, restored.LastLevel);
        Assert.Equal(0, restored.Logon);

        // A fresh session starts a new stamp, so the restored total is all that is banked.
        PlayerClock.StampSession(restored, FixedNow + 60);

        Assert.Equal(18, PlayerClock.Age(restored, FixedNow + 60));
    }

    private static DateTimeOffset At(long unixSeconds) =>
        DateTimeOffset.FromUnixTimeSeconds(unixSeconds);

    private static Character Spawn()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));

        return CommandFixtures.CreatePlayer(world, "Tester", world.GetRoom(3001)!);
    }

    private static Character SpawnMobile()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));

        return CommandFixtures.CreateMobile(world, "guard", "the guard", world.GetRoom(3001)!);
    }
}
