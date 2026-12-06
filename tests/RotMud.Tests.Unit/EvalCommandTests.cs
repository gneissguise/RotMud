using RotMud.Commands.Interp;
using RotMud.Commands.Verbs;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Server.Scripting;

namespace RotMud.Tests.Unit;

/// <summary>
/// Behavioral tests for the immortal <c>eval</c>: the pulse hop, the session that outlives one
/// command, the refusals, and the row that gates it.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Slow")]
public class EvalCommandTests
{
    [Fact]
    public void NothingRunsUntilThePulseDrains()
    {
        Fixture f = Setup();

        f.Eval("1 + 1");

        Assert.Empty(f.Sink.Writes);
        Assert.Equal(1, f.World.PendingActionCount);
    }

    [Fact]
    public void AnExpressionPrintsItsValueOnTheNextPulse()
    {
        Fixture f = Setup();

        f.Eval("1 + 1");

        Assert.Equal("2", f.Pulse().Trim());
    }

    [Fact]
    public void ADefinitionPrintsNothing()
    {
        Fixture f = Setup();

        f.Eval("int x = 5;");
        f.Pulse();

        Assert.Equal("", f.Sink.TextFor(f.Actor).Trim());
    }

    [Fact]
    public void StateSurvivesFromOneEvalToTheNext()
    {
        Fixture f = Setup();

        f.Eval("var x = 41;");
        f.Pulse();
        f.Eval("x + 1");

        Assert.Equal("42", f.Pulse().Trim());
    }

    [Fact]
    public void AParseErrorIsReportedAndTheSessionSurvives()
    {
        Fixture f = Setup();

        f.Eval("nope()");

        Assert.Contains("Unknown function 'nope'", f.Pulse(), StringComparison.Ordinal);

        f.Eval("1 + 1");

        Assert.Equal("2", f.Pulse().Trim());
    }

    [Fact]
    public void AFaultingLineIsReported()
    {
        Fixture f = Setup();

        f.Eval("1 / 0");

        Assert.Contains("Division by zero", f.Pulse(), StringComparison.Ordinal);
    }

    [Fact]
    public void AnUnfinishedLineIsRefusedAndNothingIsQueued()
    {
        Fixture f = Setup();

        f.Eval("if (true) {");

        Assert.Contains(EvalCommand.UnfinishedLine, f.Sink.TextFor(f.Actor), StringComparison.Ordinal);
        Assert.Equal(0, f.World.PendingActionCount);
    }

    [Fact]
    public void NoArgumentPrintsTheSyntaxAndTheAmbientNames()
    {
        Fixture f = Setup();

        f.Eval("");

        string text = f.Sink.TextFor(f.Actor);

        Assert.Contains(EvalCommand.Usage, text, StringComparison.Ordinal);
        Assert.Contains(EvalCommand.Hint, text, StringComparison.Ordinal);
        Assert.Equal(0, f.World.PendingActionCount);
    }

    [Fact]
    public void NoSessionBehindTheContextIsRefusedRatherThanRun()
    {
        Fixture f = Setup();
        CommandContext context = new(f.Actor, f.World, f.Sink);

        EvalCommand.Eval(context, "1 + 1");

        Assert.Equal(EvalCommand.NoSessionLine, f.Sink.TextFor(f.Actor).Trim());
        Assert.Equal(0, f.World.PendingActionCount);
    }

    [Fact]
    public void SelfIsTheActingCharacter()
    {
        Fixture f = Setup();

        f.Eval("Self!.Name");

        Assert.Equal("\"" + f.Actor.Name + "\"", f.Pulse().Trim());
    }

    [Fact]
    public void AVitalsAssignmentReachesTheLiveCharacter()
    {
        Fixture f = Setup();

        f.Eval("Self!.Vitals.Hit = 37;");
        f.Pulse();

        Assert.Equal(37, f.Actor.Vitals.Hit);
    }

    [Fact]
    public void AnnounceWritesThroughTheSink()
    {
        Fixture f = Setup();
        f.Actor.Wiznet |= WiznetFlags.On;

        f.Eval("Announce(\"the world is on fire\");");
        string text = f.Pulse();

        Assert.Contains("the world is on fire", text, StringComparison.Ordinal);
    }

    [Fact]
    public void EachCharacterGetsItsOwnSession()
    {
        Fixture f = Setup();
        Character other = f.Other("other");

        f.Eval("var x = 41;");
        f.Pulse();
        f.EvalAs(other, "x + 1");

        Assert.Contains("Unknown name 'x'", f.Pulse(), StringComparison.Ordinal);
    }

    [Fact]
    public void ASecondCharacterDoesNotDisturbTheFirstSession()
    {
        Fixture f = Setup();
        Character other = f.Other("other");

        f.Eval("var x = 41;");
        f.Pulse();
        f.EvalAs(other, "1 + 1");
        f.Pulse();
        f.Eval("x + 1");

        Assert.Equal("42", f.Pulse().Trim());
    }

    [Fact]
    public void TheInterpreterPassesTheRestOfTheLineThrough()
    {
        Fixture f = Setup();

        string text = f.Run("eval 6 * 7");

        Assert.Equal("", text.Trim());
        Assert.Equal("42", f.Pulse().Trim());
    }

    [Fact]
    public void TheTableGatesTheRowAtHighImmortal()
    {
        Assert.False(CommandTable.TryResolve("eval", Levels.HighImmortal - 1, 7, 110, out _));
        Assert.True(CommandTable.TryResolve("eval", Levels.HighImmortal, 7, 110, out CommandDef entry));
        Assert.Equal("eval", entry.Name);
    }

    [Fact]
    public void TheRowReachesADeadOrSleepingImmortal()
    {
        Fixture f = Setup();
        f.Actor.Position = Positions.Sleeping;

        f.Run("eval 1 + 1");

        Assert.Equal("2", f.Pulse().Trim());
    }

    // ---------------------------------------------------------------- fixture

    private static Fixture Setup()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Character actor = CommandFixtures.CreatePlayer(
            world,
            "tester",
            world.GetRoom(3001)!,
            level: Levels.HighImmortal);

        return new Fixture(world, actor);
    }

    /// <summary>
    /// One world and one evaluator, so a session made by one call is the session the next call sees.
    /// </summary>
    private sealed class Fixture
    {
        public Fixture(MudWorld world, Character actor)
        {
            World = world;
            Actor = actor;
            Console = new InProcessScriptEvaluator(world, Sink);
        }

        public MudWorld World { get; }

        public Character Actor { get; }

        public RecordingSink Sink { get; } = new();

        public InProcessScriptEvaluator Console { get; }

        public Character Other(string name) =>
            CommandFixtures.CreatePlayer(World, name, World.GetRoom(3001)!, level: Levels.HighImmortal);

        public void Eval(string code) => EvalAs(Actor, code);

        public void EvalAs(Character ch, string code)
        {
            CommandContext context = new(ch, World, Sink, random: null, scripts: Console);
            EvalCommand.Eval(context, code);
        }

        /// <summary>Runs one pulse's worth of queued work and answers everything written since.</summary>
        public string Pulse()
        {
            Sink.Reset();
            World.DrainActions();

            return Sink.Text;
        }

        public string Run(string line)
        {
            CommandContext context = new(Actor, World, Sink, random: null, scripts: Console);
            new Interpreter().Execute(context, line);

            return Sink.TextFor(Actor);
        }
    }
}
