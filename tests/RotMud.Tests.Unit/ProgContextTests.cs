using RotMud.Core.Domain;

namespace RotMud.Tests.Unit;

/// <summary>
/// Behavioral tests for <see cref="ProgContext"/>, the ambient state one MobProg invocation
/// runs against. The field set mirrors <c>program_flow</c>'s parameters in
/// <c>ROT1_4Src/src/mob_prog.c</c> plus the room and generator the C reached through globals.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class ProgContextTests
{
    [Fact]
    public void AContextWithOnlyAMobileLeavesTheOptionalStateEmpty()
    {
        Character mobile = new(1, "guard");

        ProgContext context = new() { Character = mobile };

        Assert.Same(mobile, context.Character);
        Assert.Null(context.Victim);
        Assert.Null(context.Room);
        Assert.Equal("", context.Argument);
        Assert.Same(Random.Shared, context.Generator);
    }
}
