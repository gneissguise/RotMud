using System.Reflection;
using Microsoft.CodeAnalysis.CSharp;
using RotMud.Core.Domain;
using RotMud.MobProg;
using RotMud.Scripting.MobProg;

namespace RotMud.Tests.Unit;

/// <summary>
/// Behavioral tests for <see cref="MobProgCompiler"/>: a parsed program goes through the transpiler,
/// out as an in-memory assembly image, and back as an <see cref="Action{T}"/> that runs against a
/// <see cref="ProgContext"/>.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class MobProgCompilerTests
{
    private static int _assemblies;

    [Fact]
    public void AProgramCompilesBindsAndRuns()
    {
        RecordingRuntime runtime = new();
        Action<ProgContext> program = Compiled(1001, """
            if ispc $n
            say hello
            endif
            """);

        program(Context(runtime));

        Assert.Equal(["say hello"], runtime.Commands);
    }

    [Fact]
    public void AFailingTestSkipsItsBranch()
    {
        RecordingRuntime runtime = new(answer: _ => false);
        Action<ProgContext> program = Compiled(1001, """
            if ispc $n
            say hello
            else
            say goodbye
            endif
            """);

        program(Context(runtime));

        Assert.Equal(["say goodbye"], runtime.Commands);
    }

    [Fact]
    public void TheTestReachesTheRuntimeWithEveryArgumentItCarries()
    {
        RecordingRuntime runtime = new();
        Action<ProgContext> program = Compiled(1001, """
            if carries $n sword
            say armed
            endif
            """);

        program(Context(runtime));

        MobProgTestRecord test = Assert.Single(runtime.Tests);
        Assert.Equal((int)MobProgCheck.Carries, test.Check);
        Assert.Equal((int)MobProgActor.Actor, test.Actor);
        Assert.Equal("sword", test.Operand);
        Assert.Equal((int)MobProgComparison.None, test.Comparison);
        Assert.Equal(0, test.Value);
    }

    [Fact]
    public void AComparisonTestCarriesItsOperatorAndNumber()
    {
        RecordingRuntime runtime = new();
        Action<ProgContext> program = Compiled(1001, """
            if level $n < 10
            say low
            endif
            """);

        program(Context(runtime));

        MobProgTestRecord test = Assert.Single(runtime.Tests);
        Assert.Equal((int)MobProgCheck.Level, test.Check);
        Assert.Equal((int)MobProgComparison.Less, test.Comparison);
        Assert.Equal(10, test.Value);
    }

    [Fact]
    public void AMobPrefixGoesToTheMobCommandAndAPlainLineDoesNot()
    {
        RecordingRuntime runtime = new();
        Action<ProgContext> program = Compiled(1001, """
            mob oload 3001
            say hello
            """);

        program(Context(runtime));

        Assert.Equal(["oload 3001"], runtime.MobCommands);
        Assert.Equal(["say hello"], runtime.Commands);
    }

    [Fact]
    public void ABreakLeavesTheProgramBeforeTheLinesAfterIt()
    {
        RecordingRuntime runtime = new();
        Action<ProgContext> program = Compiled(1001, """
            say one
            break
            say two
            """);

        program(Context(runtime));

        Assert.Equal(["say one"], runtime.Commands);
    }

    [Fact]
    public void ABreakInsideAFailingBranchDoesNotStopTheProgram()
    {
        RecordingRuntime runtime = new(answer: _ => false);
        Action<ProgContext> program = Compiled(1001, """
            if ispc $n
            break
            endif
            say after
            """);

        program(Context(runtime));

        Assert.Equal(["say after"], runtime.Commands);
    }

    [Fact]
    public void NestedBranchesRunOnlyWhenEveryTestHolds()
    {
        RecordingRuntime onlyPlayers = new(answer: check => check == (int)MobProgCheck.IsPc);
        Action<ProgContext> program = Compiled(1001, """
            if ispc $n
            if isgood $n
            say good
            else
            say other
            endif
            endif
            """);

        program(Context(onlyPlayers));

        Assert.Equal(["say other"], onlyPlayers.Commands);
    }

    [Fact]
    public void AnEmptyProgramRunsAndSaysNothing()
    {
        RecordingRuntime runtime = new();
        Action<ProgContext> program = Compiled(1001, "* nothing at all");

        program(Context(runtime));

        Assert.Empty(runtime.Commands);
        Assert.Empty(runtime.MobCommands);
        Assert.Empty(runtime.Tests);
    }

    [Fact]
    public void TwoProgramsComeOutOfOneImageAndEachKeepsItsOwnBody()
    {
        RecordingRuntime runtime = new();
        MobProgCompileResult result = MobProgCompiler.Compile(NextAssemblyName(),
        [
            new MobProgSource(1, Parsed("say one")),
            new MobProgSource(2, Parsed("say two")),
        ]);

        Assert.True(result.Success, string.Join("; ", result.Errors));

        Assembly image = Assembly.Load(result.Image!);
        MobProgCompiler.Bind(image, 1)(Context(runtime));
        MobProgCompiler.Bind(image, 2)(Context(runtime));

        Assert.Equal(["say one", "say two"], runtime.Commands);
    }

    [Fact]
    public void TheImageIsARealAssembly()
    {
        MobProgCompileResult result = MobProgCompiler.Compile(
            NextAssemblyName(),
            [new MobProgSource(1001, Parsed("say hello"))]);

        Assert.True(result.Success, string.Join("; ", result.Errors));
        Assert.Empty(result.Errors);
        Assert.Equal((byte)'M', result.Image![0]);
        Assert.Equal((byte)'Z', result.Image[1]);
    }

    [Fact]
    public void ABrokenTreeIsReportedRatherThanThrown()
    {
        MobProgCompileResult result = MobProgCompiler.CompileTrees(
            NextAssemblyName(),
            [CSharpSyntaxTree.ParseText("public static class MobProg_1 { public static void Run( }", cancellationToken: TestContext.Current.CancellationToken)]);

        Assert.False(result.Success);
        Assert.Null(result.Image);
        Assert.NotEmpty(result.Errors);
        Assert.StartsWith("CS", result.Errors[0].Id, StringComparison.Ordinal);
    }

    [Fact]
    public void BindingAProgramTheImageDoesNotHoldThrows()
    {
        MobProgCompileResult result = MobProgCompiler.Compile(
            NextAssemblyName(),
            [new MobProgSource(1001, Parsed("say hello"))]);

        Assembly image = Assembly.Load(result.Image!);

        Assert.Throws<InvalidOperationException>(() => MobProgCompiler.Bind(image, 2002));
    }

    [Fact]
    public void TwoCompilesNeverShareACompilation()
    {
        MobProgCompileResult first = MobProgCompiler.Compile(
            NextAssemblyName(),
            [new MobProgSource(1, Parsed("say first"))]);
        MobProgCompileResult second = MobProgCompiler.Compile(
            NextAssemblyName(),
            [new MobProgSource(1, Parsed("say second"))]);

        RecordingRuntime runtime = new();
        MobProgCompiler.Bind(Assembly.Load(first.Image!), 1)(Context(runtime));
        MobProgCompiler.Bind(Assembly.Load(second.Image!), 1)(Context(runtime));

        Assert.Equal(["say first", "say second"], runtime.Commands);
    }

    /// <summary>Compiles one program, loads the image, and hands back its entry point.</summary>
    private static Action<ProgContext> Compiled(int vnum, string source)
    {
        MobProgCompileResult result = MobProgCompiler.Compile(
            NextAssemblyName(),
            [new MobProgSource(vnum, Parsed(source))]);

        Assert.True(result.Success, "the program did not compile: " + string.Join("; ", result.Errors));

        return MobProgCompiler.Bind(Assembly.Load(result.Image!), vnum);
    }

    private static MobProgProgram Parsed(string source)
    {
        MobProgParseResult parsed = MobProgParser.Parse(source);

        Assert.True(parsed.Success, "the program was rejected: " + string.Join("; ", parsed.Diagnostics));

        return parsed.Program!;
    }

    private static ProgContext Context(RecordingRuntime runtime) =>
        new() { Character = new Character(1, "guard"), Runtime = runtime };

    private static string NextAssemblyName()
    {
        int next = Interlocked.Increment(ref _assemblies);

        return MobProgCompiler.AssemblyNamePrefix + "Test" + next.ToString(
            System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>One recorded if-check, in the five values the generated call carries.</summary>
    private readonly record struct MobProgTestRecord(
        int Check,
        int Actor,
        string Operand,
        int Comparison,
        int Value);

    /// <summary>A runtime that records what a program asks of it and answers from a predicate.</summary>
    private sealed class RecordingRuntime(Func<int, bool>? answer = null) : IProgRuntime
    {
        public List<string> Commands { get; } = [];

        public List<string> MobCommands { get; } = [];

        public List<MobProgTestRecord> Tests { get; } = [];

        public bool Test(
            in ProgContext context,
            int check,
            int actor,
            string operand,
            int comparison,
            int value)
        {
            Tests.Add(new MobProgTestRecord(check, actor, operand, comparison, value));

            return answer is null || answer(check);
        }

        public void Command(in ProgContext context, string line) => Commands.Add(line);

        public void MobCommand(in ProgContext context, string line) => MobCommands.Add(line);
    }
}
