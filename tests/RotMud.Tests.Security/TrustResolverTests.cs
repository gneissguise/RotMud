using RotMud.Commands.Interp;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Tests.Security;

[Trait("Suite", "Security")]
[Trait("Speed", "Fast")]
public class TrustResolverTests
{
    [Fact]
    public void PlayerUsesItsLevelByDefault()
    {
        Character character = new(1, "tester") { Level = 42 };

        Assert.Equal(42, TrustResolver.Resolve(character));
    }

    [Fact]
    public void TrueTrustOverridesTheLevel()
    {
        Character character = new(1, "tester")
        {
            Level = 10,
            Trust = 108,
            Comm = CommFlags.TrueTrust,
        };

        Assert.Equal(108, TrustResolver.Resolve(character));
    }

    [Fact]
    public void TrustWithoutTheCommBitIsIgnored()
    {
        Character character = new(1, "tester") { Level = 10, Trust = 108 };

        Assert.Equal(10, TrustResolver.Resolve(character));
    }

    [Fact]
    public void MobileLevelIsClampedBelowHero()
    {
        Character mobile = new(1, "guard") { Act = ActFlags.IsNpc, Level = 110 };

        Assert.Equal(Levels.Hero - 1, TrustResolver.Resolve(mobile));
    }
}
