using RotMud.Core.Domain;
using RotMud.Scripting.Repl;

namespace RotMud.Tests.Unit;

/// <summary>
/// Behavioral tests for the REPL's session host: the ambient globals, the state chain, the fault
/// paths, and the session commands.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Slow")]
public class ScriptHostTests
{
    [Fact]
    public void AnExpressionReturnsItsValue()
    {
        ScriptHost host = Build();

        ScriptResult result = host.Submit("1 + 1");

        Assert.True(result.Success);
        Assert.Empty(result.Diagnostics);
        Assert.Equal("2", result.Value);
    }

    [Fact]
    public void ADefinitionAloneReturnsNothing()
    {
        ScriptHost host = Build();

        ScriptResult result = host.Submit("int x = 5;");

        Assert.True(result.Success);
        Assert.Null(result.Value);
        Assert.True(host.HasState);
    }

    [Fact]
    public void StatePersistsAcrossSubmissions()
    {
        ScriptHost host = Build();

        Assert.True(host.Submit("var x = 41;").Success);

        ScriptResult result = host.Submit("x + 1");

        Assert.True(result.Success);
        Assert.Equal("42", result.Value);
    }

    [Fact]
    public void ResetForgetsTheSessionState()
    {
        ScriptHost host = Build();

        host.Submit("var x = 41;");
        ScriptResult reset = host.Submit(":reset");
        ScriptResult result = host.Submit("x + 1");

        Assert.True(reset.Success);
        Assert.False(result.Success);
        Assert.Contains(result.Diagnostics, static line => line.Contains("CS0103", StringComparison.Ordinal));
    }

    [Fact]
    public void ACompileErrorIsReportedAndNothingRuns()
    {
        ScriptHost host = Build();

        ScriptResult result = host.Submit("nope()");

        Assert.False(result.Success);
        Assert.Contains(result.Diagnostics, static line => line.Contains("CS0103", StringComparison.Ordinal));
        Assert.False(host.HasState);
        Assert.Equal(0, host.Submissions);
    }

    [Fact]
    public void ACompileErrorLeavesThePreviousStateAlone()
    {
        ScriptHost host = Build();

        host.Submit("var x = 7;");
        ScriptResult refused = host.Submit("x +");
        ScriptResult result = host.Submit("x");

        Assert.False(refused.Success);
        Assert.True(result.Success);
        Assert.Equal("7", result.Value);
    }

    [Fact]
    public void AnExceptionIsReportedRatherThanThrown()
    {
        ScriptHost host = Build();

        ScriptResult result = host.Submit("throw new InvalidOperationException(\"boom\");");

        Assert.False(result.Success);
        Assert.Contains(result.Diagnostics, static line => line.Contains("boom", StringComparison.Ordinal));
    }

    [Fact]
    public void ASubmissionReachesTheLiveCharacter()
    {
        (MudWorld world, Character self) = BuildWorld();
        ScriptHost host = new(world, self);

        Assert.True(host.Submit("Self.Level = 42;").Success);
        ScriptResult result = host.Submit("Self.Level");

        Assert.Equal("42", result.Value);
        Assert.Equal(42, self.Level);
    }

    [Fact]
    public void SelfIsNullWithoutAnOperator()
    {
        (MudWorld world, _) = BuildWorld();
        ScriptHost host = new(world);

        ScriptResult result = host.Submit("Self == null");

        Assert.Equal("true", result.Value);
    }

    [Fact]
    public void AnnounceReachesTheSink()
    {
        ScriptHost host = Build();
        List<string> announced = [];
        host.Announce = announced.Add;

        Assert.True(host.Submit("Announce(\"the world is on fire\");").Success);
        Assert.Equal(["the world is on fire"], announced);
    }

    [Fact]
    public void AnnounceWithoutASinkJoinsTheOutput()
    {
        ScriptHost host = Build();

        ScriptResult result = host.Submit("Announce(\"nobody is listening\");");

        Assert.Contains("nobody is listening", result.Output);
    }

    [Fact]
    public void DumpQuotesAString()
    {
        ScriptHost host = Build();

        ScriptResult result = host.Submit("Dump(\"hello\");");

        Assert.Equal(["\"hello\""], result.Output);
    }

    [Fact]
    public void DumpWalksARecord()
    {
        ScriptHost host = Build();

        ScriptResult result = host.Submit("Dump(Self.Vitals);");

        Assert.Contains("Vitals", result.Output);
        Assert.Contains(result.Output, static line => line.StartsWith("  Hit: ", StringComparison.Ordinal));
    }

    [Fact]
    public void DumpOfTheWorldIsBounded()
    {
        ScriptHost host = Build();

        ScriptResult result = host.Submit("Dump(World);");

        Assert.True(result.Success);
        Assert.InRange(result.Output.Count, 10, 200);
        Assert.Equal("MudWorld", result.Output[0]);
    }

    [Fact]
    public void ADumpThatRunsLongSaysSo()
    {
        ScriptHost host = Build();

        ScriptResult result = host.Submit("Dump(World.Rooms);");

        Assert.Equal(
            "... stopped at 200 lines; dump something smaller.",
            result.Output[^1]);
    }

    [Fact]
    public void AnUnbalancedBlockAsksForMore()
    {
        ScriptHost host = Build();

        ScriptResult result = host.Submit("if (true) {");

        Assert.True(result.Incomplete);
        Assert.False(result.Success);
        Assert.Empty(result.Diagnostics);
        Assert.False(host.HasState);
    }

    [Fact]
    public void ACompletedBlockRuns()
    {
        ScriptHost host = Build();

        ScriptResult result = host.Submit("if (true)\n{\n    Dump(7);\n}");

        Assert.True(result.Success);
        Assert.Equal(["7"], result.Output);
    }

    [Theory]
    [InlineData("1 + 1", true)]
    [InlineData("{ }", true)]
    [InlineData("if (x) {", false)]
    [InlineData("void f() { f(); }", true)]
    [InlineData("\"abc", true)]
    [InlineData("@\"abc", false)]
    [InlineData("/* abc", false)]
    [InlineData("// abc", true)]
    [InlineData("$\"a{x}b\"", true)]
    [InlineData("x = ')';", true)]
    [InlineData("}", true)]
    public void TheCompletenessScanMatchesTheLineKinds(string code, bool complete) =>
        Assert.Equal(complete, ScriptHost.IsComplete(code));

    [Fact]
    public void TheHelpDirectiveListsEverySessionCommand()
    {
        ScriptHost host = Build();

        ScriptResult result = host.Submit(":help");
        string text = string.Join('\n', result.Output);

        Assert.True(result.Success);
        Assert.Contains(":help", text, StringComparison.Ordinal);
        Assert.Contains(":reset", text, StringComparison.Ordinal);
        Assert.Contains(":globals", text, StringComparison.Ordinal);
        Assert.Contains(":quit", text, StringComparison.Ordinal);
    }

    [Fact]
    public void TheGlobalsDirectiveNamesEveryGlobal()
    {
        ScriptHost host = Build();

        string text = string.Join('\n', host.Submit(":globals").Output);

        Assert.All(ScriptHost.Globals, name => Assert.Contains(name, text, StringComparison.Ordinal));
    }

    [Fact]
    public void AnUnknownDirectiveIsRefused()
    {
        ScriptHost host = Build();

        ScriptResult result = host.Submit(":nope");

        Assert.False(result.Success);
        Assert.Contains(result.Diagnostics, static line => line.Contains(":nope", StringComparison.Ordinal));
    }

    [Fact]
    public void TheQuitDirectiveAsksTheSessionToClose()
    {
        ScriptHost host = Build();

        ScriptResult result = host.Submit(":quit");

        Assert.True(result.Success);
        Assert.True(result.Exits);
    }

    [Fact]
    public void AnEmptyLineDoesNothing()
    {
        ScriptHost host = Build();

        ScriptResult result = host.Submit("   ");

        Assert.True(result.Success);
        Assert.Null(result.Value);
        Assert.Empty(result.Output);
        Assert.Equal(0, host.Submissions);
    }

    [Fact]
    public void ADirectiveIsNotCountedAsASubmission()
    {
        ScriptHost host = Build();

        host.Submit(":help");
        host.Submit("int y = 1;");

        Assert.Equal(1, host.Submissions);
    }

    [Fact]
    public async Task SubmitOnPulseAsyncAnswersOnceThePulseHasRunTheLine()
    {
        ScriptHost host = Build();

        ValueTask<ScriptResult> pending = host.SubmitOnPulseAsync("2 * 3", TestContext.Current.CancellationToken);

        Assert.False(pending.IsCompleted);

        host.World.DrainActions();

        ScriptResult result = await pending;

        Assert.True(result.Success);
        Assert.Equal("6", result.Value);
    }

    [Fact]
    public async Task ASubmissionCancelledBeforeThePulseNeverRuns()
    {
        ScriptHost host = Build();
        using CancellationTokenSource abandoned = new();

        await abandoned.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => host.SubmitOnPulseAsync("1 + 1", abandoned.Token).AsTask());

        host.World.DrainActions();

        Assert.Equal(0, host.Submissions);
    }

    [Fact]
    public void LinesJoinsTheOutputTheDiagnosticsAndTheValue()
    {
        ScriptHost host = Build();

        ScriptResult result = host.Submit("Dump(1);\nDump(2);\n\"last\"");

        Assert.Equal(["1", "2", "\"last\""], result.Lines());
    }

    [Fact]
    public void ASubmissionPastTheCapIsRefused()
    {
        (MudWorld world, Character self) = BuildWorld();
        ScriptHost host = new(world, self, maximumSubmissions: 1);

        ScriptResult first = host.Submit("1 + 1");
        ScriptResult second = host.Submit("2 + 2");

        Assert.True(first.Success);
        Assert.False(second.Success);
        Assert.Contains(
            "which is the limit",
            Assert.Single(second.Diagnostics),
            StringComparison.Ordinal);
        Assert.Equal(1, host.Submissions);
    }

    private static ScriptHost Build()
    {
        (MudWorld world, Character self) = BuildWorld();

        return new ScriptHost(world, self);
    }

    private static (MudWorld World, Character Self) BuildWorld()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Character self = CommandFixtures.CreatePlayer(world, "tester", world.GetRoom(3001)!);

        return (world, self);
    }
}
