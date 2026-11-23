using RotMud.Core.Domain;

namespace RotMud.Tests.Unit;

/// <summary>
/// Behavioral tests for <see cref="Vitals"/>. Defaults come from
/// <c>new_char</c> in <c>ROT1_4Src/src/recycle.c</c>, regeneration clamping from
/// <c>UMIN(gain, max - current)</c> in <c>update.c</c>, and the stun decrement
/// from <c>multi_hit</c> in <c>fight.c</c>.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class VitalsTests
{
    [Fact]
    public void CreateDefault_MatchesNewCharacterDefaults()
    {
        Vitals vitals = Vitals.CreateDefault();

        Assert.Equal(100, vitals.Hit);
        Assert.Equal(100, vitals.MaxHit);
        Assert.Equal(100, vitals.Mana);
        Assert.Equal(100, vitals.MaxMana);
        Assert.Equal(100, vitals.Move);
        Assert.Equal(100, vitals.MaxMove);
        Assert.Equal(0, vitals.Stun);
        Assert.False(vitals.IsStunned);
    }

    [Fact]
    public void Default_IsAllZerosAndNotALiveState()
    {
        Vitals vitals = default;

        Assert.Equal(0, vitals.Hit);
        Assert.Equal(0, vitals.MaxHit);
        Assert.Equal(0, vitals.Stun);
    }

    [Fact]
    public void MaxValue_IsSignedSixteenBit()
    {
        Assert.Equal(short.MaxValue, Vitals.MaxValue);
        Assert.Equal(short.MinValue, Vitals.MinValue);
        Assert.Equal(32_767, Vitals.MaxValue);

        Vitals vitals = Vitals.CreateDefault();
        vitals.MaxHit = Vitals.MaxValue;
        vitals.Hit = Vitals.MaxValue;

        Assert.Equal(32_767, vitals.Hit);
    }

    [Fact]
    public void AddHit_AppliesOnlyTheRoomLeft()
    {
        Vitals vitals = Vitals.CreateDefault();
        vitals.Hit = 90;
        vitals.MaxHit = 100;

        Assert.Equal(10, vitals.AddHit(50));
        Assert.Equal(100, vitals.Hit);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void AddHit_IgnoresNonPositiveGains(int gain)
    {
        Vitals vitals = Vitals.CreateDefault();
        vitals.Hit = 80;

        Assert.Equal(0, vitals.AddHit(gain));
        Assert.Equal(80, vitals.Hit);
    }

    [Fact]
    public void AddHit_ReturnsZeroWhenAlreadyFull()
    {
        Vitals vitals = Vitals.CreateDefault();

        Assert.Equal(0, vitals.AddHit(10));
        Assert.Equal(100, vitals.Hit);
    }

    [Fact]
    public void AddManaAndAddMove_ClampAtTheirOwnMaxima()
    {
        Vitals vitals = Vitals.CreateDefault();
        vitals.Mana = 10;
        vitals.MaxMana = 20;
        vitals.Move = 5;
        vitals.MaxMove = 6;

        Assert.Equal(10, vitals.AddMana(25));
        Assert.Equal(1, vitals.AddMove(25));
        Assert.Equal(20, vitals.Mana);
        Assert.Equal(6, vitals.Move);
    }

    [Fact]
    public void DecrementStun_ReportsEquilibriumOnTheLastRound()
    {
        Vitals vitals = Vitals.CreateDefault();
        vitals.Stun = 2;

        Assert.True(vitals.IsStunned);
        Assert.False(vitals.DecrementStun());

        Assert.Equal(1, vitals.Stun);
        Assert.True(vitals.DecrementStun());
        Assert.Equal(0, vitals.Stun);
        Assert.False(vitals.IsStunned);
    }

    [Fact]
    public void DecrementStun_DoesNothingWhenNotStunned()
    {
        Vitals vitals = Vitals.CreateDefault();

        Assert.False(vitals.DecrementStun());
        Assert.Equal(0, vitals.Stun);
    }

    [Fact]
    public void Clamp_ReducesCurrentValuesToTheirMaxima()
    {
        Vitals vitals = Vitals.CreateDefault();
        vitals.Hit = 200;
        vitals.Mana = 150;
        vitals.Move = 300;

        vitals.Clamp();

        Assert.Equal(100, vitals.Hit);
        Assert.Equal(100, vitals.Mana);
        Assert.Equal(100, vitals.Move);
    }

    [Fact]
    public void Clamp_RaisesNegativeMaximaToZeroWithoutTouchingCurrentValues()
    {
        Vitals vitals = Vitals.CreateDefault();
        vitals.MaxHit = -5;
        vitals.Hit = -9;

        vitals.Clamp();

        Assert.Equal(0, vitals.MaxHit);
        Assert.Equal(-9, vitals.Hit);
    }

    [Fact]
    public void Clamp_KeepsNegativeHitPoints()
    {
        Vitals vitals = Vitals.CreateDefault();
        vitals.Hit = -7;

        vitals.Clamp();

        Assert.Equal(-7, vitals.Hit);
    }
}
