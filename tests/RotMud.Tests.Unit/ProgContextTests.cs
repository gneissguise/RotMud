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

    [Fact]
    public void CopyingAContextKeepsTheMobileAndReplacesOnlyTheArgument()
    {
        Character mobile = new(1, "guard");
        Character actor = new(2, "tester");
        ProgContext outer = new()
        {
            Character = mobile,
            Victim = actor,
            Argument = "the first line",
        };

        ProgContext inner = outer with { Argument = "the second line" };

        Assert.Same(mobile, inner.Character);
        Assert.Same(actor, inner.Victim);
        Assert.Equal("the second line", inner.Argument);
        Assert.Equal("the first line", outer.Argument);
    }

    [Fact]
    public void ASeededGeneratorIsTheOneTheProgramDrawsFrom()
    {
        Character mobile = new(1, "guard");
        Random seeded = new(1234);
        ProgContext context = new() { Character = mobile, Generator = seeded };

        int expected = new Random(1234).Next(100);

        Assert.Same(seeded, context.Generator);
        Assert.Equal(expected, context.Generator.Next(100));
    }
}
