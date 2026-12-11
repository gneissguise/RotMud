using System.Numerics;
using System.Reflection;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Tests.Unit;

/// <summary>
/// Structural checks for every flag vector plus spot checks against
/// <c>rot14-src/src/merc.h</c>. Structural checks catch shift typos and
/// accidental multi-bit members; spot checks pin the bits that are easy to get
/// wrong, such as the <c>aa</c> to <c>gg</c> range and the sanctuary gap.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class FlagVectorTests
{
    public static TheoryData<Type> Vectors => new()
    {
        typeof(ActFlags),
        typeof(PlayerFlags),
        typeof(AffectedBy),
        typeof(ShieldFlags),
        typeof(WearFlags),
        typeof(RoomFlags),
        typeof(ExtraFlags),
        typeof(ExitFlags),
        typeof(OffenseFlags),
        typeof(ImmunityFlags),
        typeof(ResistanceFlags),
        typeof(VulnerabilityFlags),
        typeof(FormFlags),
        typeof(PartFlags),
        typeof(CommFlags),
        typeof(WiznetFlags),
        typeof(MobProgTrigger),
    };

    [Theory]
    [MemberData(nameof(Vectors))]
    public void EveryMemberIsASingleBitAtOrBelow51(Type vector)
    {
        Assert.True(vector.IsEnum);

        foreach (FieldInfo field in Members(vector))
        {
            ulong value = (ulong)field.GetValue(null)!;

            if (field.Name == nameof(ActFlags.None))
            {
                Assert.Equal(0UL, value);
                continue;
            }

            Assert.True(value != 0, $"{vector.Name}.{field.Name} has no bits set");
            Assert.True((value & (value - 1)) == 0, $"{vector.Name}.{field.Name} is not a single bit");
            Assert.True(BitOperations.Log2(value) <= 51, $"{vector.Name}.{field.Name} is above bit 51");
        }
    }

    [Theory]
    [MemberData(nameof(Vectors))]
    public void EveryMemberRoundTripsThroughItsLetterToken(Type vector)
    {
        foreach (FieldInfo field in Members(vector))
        {
            ulong value = (ulong)field.GetValue(null)!;
            if (value == 0)
            {
                continue;
            }

            int bit = BitOperations.Log2(value);
            char token = bit < 26 ? (char)('A' + bit) : (char)('a' + (bit - 26));
            ReadOnlySpan<char> text = [token];

            Assert.True(FlagParser.TryParse(text, out ulong parsed), $"{vector.Name}.{field.Name} token {token}");
            Assert.Equal(value, parsed);
        }
    }

    [Fact]
    public void KeyBitsMatchTheCHeader()
    {
        Assert.Equal(1UL << 0, (ulong)ActFlags.IsNpc);
        Assert.Equal(1UL << 26, (ulong)ActFlags.IsHealer);
        Assert.Equal(1UL << 29, (ulong)ActFlags.IsChanger);

        Assert.Equal(1UL << 27, (ulong)PlayerFlags.Key);
        Assert.Equal(1UL << 32, (ulong)PlayerFlags.Loner);

        Assert.Equal(1UL << 7, (ulong)ShieldFlags.Sanctuary);
        Assert.Equal(1UL << 13, (ulong)ShieldFlags.ProtectEvil);
        Assert.Equal(1UL << 25, (ulong)AffectedBy.DarkVision);

        Assert.Equal(1UL << 0, (ulong)WearFlags.Take);
        Assert.Equal(1UL << 17, (ulong)WearFlags.WearFace);
        Assert.Equal(1UL << 23, (ulong)RoomFlags.Locked);
        Assert.Equal(1UL << 0, (ulong)ExitFlags.IsDoor);
        Assert.Equal(1UL << 11, (ulong)ExitFlags.NoLock);
        Assert.Equal(1UL << 28, (ulong)ExtraFlags.QuestPoint);
        Assert.Equal(1UL << 21, (ulong)OffenseFlags.Feed);
        Assert.Equal(1UL << 25, (ulong)ImmunityFlags.Iron);
        Assert.Equal(1UL << 28, (ulong)FormFlags.ColdBlood);
        Assert.Equal(1UL << 24, (ulong)PartFlags.Tusks);
        Assert.Equal(1UL << 30, (ulong)CommFlags.NoAnnounce);
        Assert.Equal(1UL << 19, (ulong)WiznetFlags.Spam);
        Assert.Equal(1UL << 15, (ulong)MobProgTrigger.Surr);
    }

    [Fact]
    public void AffectedByHasNoSanctuaryBit()
    {
        foreach (FieldInfo field in Members(typeof(AffectedBy)))
        {
            Assert.NotEqual(1UL << 7, (ulong)field.GetValue(null)!);
        }
    }

    private static FieldInfo[] Members(Type vector)
        => vector.GetFields(BindingFlags.Public | BindingFlags.Static);
}
