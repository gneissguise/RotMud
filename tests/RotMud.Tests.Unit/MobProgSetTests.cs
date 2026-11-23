using RotMud.Core.Domain;
using RotMud.IO.Area;
using RotMud.Scripting.MobProg;

namespace RotMud.Tests.Unit;

/// <summary>
/// Behavioral tests for <see cref="MobProgSet"/>: an area's <c>#MOBPROGS</c> records come out of the
/// loader as invokable programs, and a program that cannot be built costs only itself.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Slow")]
public class MobProgSetTests
{
    [Fact]
    public void ProgramsFromAnAreaFileCompileAndRun()
    {
        const string text = """
            #AREADATA
            Name Progs~
            VNUMs 1 10
            End
            #MOBPROGS
            #500
            if ispc $n
            say hello
            endif~
            #0
            #$
            """;

        AreaFile area = AreaLoader.Load(text, "progs.are");
        using MobProgSet programs = MobProgSet.Compile(area.Header.FileName, area.MobProgs);

        Assert.Equal(1, programs.Count);
        Assert.Empty(programs.Failures);
        Assert.True(programs.Contains(500));

        MobProgRuntimeRecorder player = new();
        Assert.True(programs.Invoke(500, Context(player)));
        Assert.Equal(["say hello"], player.Commands);

        MobProgRuntimeRecorder mobile = new(answer: check => check != (int)MobProgCheck.IsPc);
        Assert.True(programs.Invoke(500, Context(mobile)));
        Assert.Empty(mobile.Commands);
    }

    [Fact]
    public void AProgramTheParserRejectsIsDisabledAndTheRestStillRun()
    {
        using MobProgSet programs = MobProgSet.Compile("progs.are",
        [
            new MobProgData { Vnum = 500, Source = "say hello" },
            new MobProgData { Vnum = 501, Source = "if nosuchcheck $n\nendif" },
            new MobProgData { Vnum = 502, Source = "mob oload 3001" },
        ]);

        Assert.Equal(2, programs.Count);

        MobProgFailure failure = Assert.Single(programs.Failures);
        Assert.Equal(501, failure.Vnum);
        Assert.Contains("not a MobProg check", failure.Message, StringComparison.Ordinal);
        Assert.Contains("program 501", failure.ToString(), StringComparison.Ordinal);

        MobProgRuntimeRecorder runtime = new();
        Assert.True(programs.Invoke(500, Context(runtime)));
        Assert.True(programs.Invoke(502, Context(runtime)));
        Assert.False(programs.Invoke(501, Context(runtime)));
        Assert.False(programs.Contains(501));

        Assert.Equal(["say hello"], runtime.Commands);
        Assert.Equal(["oload 3001"], runtime.MobCommands);
    }

    [Fact]
    public void InvokingAProgramTheSetDoesNotHoldAnswersFalse()
    {
        using MobProgSet programs = MobProgSet.Compile("progs.are", [new MobProgData { Vnum = 500, Source = "say hello" }]);

        Assert.False(programs.Invoke(999, Context(new MobProgRuntimeRecorder())));
        Assert.False(programs.Contains(999));
    }

    [Fact]
    public void AnAreaWithNoProgramsIsAnEmptySet()
    {
        using MobProgSet programs = MobProgSet.Compile("progs.are", []);

        Assert.Equal(0, programs.Count);
        Assert.Empty(programs.Failures);
        Assert.False(programs.Invoke(500, Context(new MobProgRuntimeRecorder())));
    }

    [Fact]
    public void EveryProgramKeepsItsOwnBody()
    {
        using MobProgSet programs = MobProgSet.Compile("progs.are",
        [
            new MobProgData { Vnum = 500, Source = "say one" },
            new MobProgData { Vnum = 501, Source = "say two" },
        ]);

        MobProgRuntimeRecorder runtime = new();
        programs.Invoke(501, Context(runtime));
        programs.Invoke(500, Context(runtime));

        Assert.Equal(["say two", "say one"], runtime.Commands);
    }

    [Fact]
    public void AVnumTheAreaListsTwiceKeepsTheLastProgram()
    {
        using MobProgSet programs = MobProgSet.Compile("progs.are",
        [
            new MobProgData { Vnum = 500, Source = "say first" },
            new MobProgData { Vnum = 500, Source = "say last" },
        ]);

        MobProgRuntimeRecorder runtime = new();
        programs.Invoke(500, Context(runtime));

        Assert.Equal(1, programs.Count);
        Assert.Equal(["say last"], runtime.Commands);
    }

    [Fact]
    public void ADisposedSetRefusesToRun()
    {
        MobProgSet programs = MobProgSet.Compile("progs.are", [new MobProgData { Vnum = 500, Source = "say hello" }]);
        programs.Dispose();

        Assert.Throws<ObjectDisposedException>(() => programs.Invoke(500, Context(new MobProgRuntimeRecorder())));
    }

    [Fact]
    public void DisposingTwiceIsHarmless()
    {
        MobProgSet programs = MobProgSet.Compile("progs.are", [new MobProgData { Vnum = 500, Source = "say hello" }]);

        programs.Dispose();
        programs.Dispose();

        Assert.Equal(0, programs.Count);
    }

    private static ProgContext Context(MobProgRuntimeRecorder runtime) =>
        new() { Character = new Character(1, "guard"), Runtime = runtime };
}
