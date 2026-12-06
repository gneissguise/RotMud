using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Server.Configuration;
using RotMud.Server.Scripting;

namespace RotMud.Tests.Unit;

/// <summary>
/// Behavioral tests for the AOT scripting session: expressions, state, control flow, the domain
/// registry, and the session commands.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class AotScriptHostTests
{
    [Fact]
    public void AnExpressionReturnsItsValue()
    {
        AotScriptHost host = Build();

        ScriptResult result = host.Submit("1 + 1");

        Assert.True(result.Success);
        Assert.Empty(result.Diagnostics);
        Assert.Equal("2", result.Value);
    }

    [Fact]
    public void PrecedenceMatchesCSharp()
    {
        AotScriptHost host = Build();

        Assert.Equal("14", host.Submit("2 + 3 * 4").Value);
        Assert.Equal("20", host.Submit("(2 + 3) * 4").Value);
        Assert.Equal("true", host.Submit("1 < 2 && 3 > 2").Value);
    }

    [Fact]
    public void AStringIsQuoted()
    {
        AotScriptHost host = Build();

        Assert.Equal("\"hello\"", host.Submit("\"hello\"").Value);
    }

    [Fact]
    public void StatePersistsAcrossSubmissions()
    {
        AotScriptHost host = Build();

        Assert.True(host.Submit("var x = 41;").Success);
        Assert.Equal("42", host.Submit("x + 1").Value);
    }

    [Fact]
    public void ResetForgetsTheSessionState()
    {
        AotScriptHost host = Build();

        host.Submit("var x = 41;");
        Assert.True(host.Submit(":reset").Success);
        ScriptResult result = host.Submit("x + 1");

        Assert.False(result.Success);
        Assert.Contains(result.Diagnostics, static line => line.Contains("Unknown name 'x'", StringComparison.Ordinal));
    }

    [Fact]
    public void AParseErrorLeavesThePreviousStateAlone()
    {
        AotScriptHost host = Build();

        host.Submit("var x = 7;");
        ScriptResult refused = host.Submit("x +");
        ScriptResult result = host.Submit("x");

        Assert.False(refused.Success);
        Assert.True(result.Success);
        Assert.Equal("7", result.Value);
    }

    [Fact]
    public void IfElseRunsOneBranch()
    {
        AotScriptHost host = Build();

        host.Submit("int x = 1;");
        host.Submit("if (x == 1) { x = 2; } else { x = 3; }");

        Assert.Equal("2", host.Submit("x").Value);
    }

    [Fact]
    public void ForeachWalksACollection()
    {
        AotScriptHost host = Build();

        host.Submit("int total = 0;");
        Assert.True(host.Submit("foreach (var room in World.Rooms) { total = total + 1; }").Success);

        Assert.Equal("1", host.Submit("total").Value);
    }

    [Fact]
    public void ANewListHoldsValues()
    {
        AotScriptHost host = Build();

        Assert.True(host.Submit("var items = new List<Character>();").Success);
        Assert.True(host.Submit("items.Add(Self!);").Success);

        Assert.Equal("1", host.Submit("items.Count").Value);
    }

    [Fact]
    public void AnObjectInitializerSetsAProperty()
    {
        AotScriptHost host = Build();

        Assert.Equal("5", host.Submit("var probe = new Character(1, \"probe\") { Level = 5 };\nprobe.Level").Value);
    }

    [Fact]
    public void EnumFlagsRoundTrip()
    {
        AotScriptHost host = Build();

        host.Submit("Self!.AffectedBy |= AffectedBy.Hide;");

        Assert.Equal("true", host.Submit("Self!.AffectedBy.HasFlag(AffectedBy.Hide)").Value);
        Assert.Equal("true", host.Submit("(Self!.AffectedBy & AffectedBy.Sneak) == AffectedBy.None").Value);
    }

    [Fact]
    public void AVitalsWriteReachesTheLiveCharacter()
    {
        (MudWorld world, Character self) = BuildWorld();
        AotScriptHost host = new(world, self);

        Assert.True(host.Submit("Self!.Vitals.Hit = 37;").Success);

        Assert.Equal(37, self.Vitals.Hit);
        Assert.Equal("37", host.Submit("Self!.Vitals.Hit").Value);
    }

    [Fact]
    public void AnnounceJoinsTheOutputWithoutASink()
    {
        AotScriptHost host = Build();

        ScriptResult result = host.Submit("Announce(\"the world is on fire\");");

        Assert.Contains("the world is on fire", result.Output);
    }

    [Fact]
    public void AnIncompleteLineIsReported()
    {
        AotScriptHost host = Build();

        Assert.True(host.Submit("if (true) {").Incomplete);
    }

    [Fact]
    public void TheSessionCommandsAnswer()
    {
        AotScriptHost host = Build();

        Assert.Contains(host.Submit(":help").Output, static line => line.Contains(":reset", StringComparison.Ordinal));
        Assert.Contains(host.Submit(":globals").Output, static line => line.Contains("World", StringComparison.Ordinal));
        Assert.True(host.Submit(":quit").Exits);
    }

    [Fact]
    public void EveryAllowedTypeIsRegistered()
    {
        string root = ContentPaths.LocateRepositoryRoot(AppContext.BaseDirectory);
        string path = Path.Combine(root, "src", "RotMud.Server", "Scripting", "MemberRegistry.Types.txt");

        foreach (string raw in File.ReadLines(path))
        {
            string name = raw.Trim();

            if (name.Length == 0 || name.StartsWith('#'))
            {
                continue;
            }

            string shortName = name[(name.LastIndexOf('.') + 1)..];
            Assert.True(
                MemberRegistry.Default.TryResolveType(shortName, out _),
                $"{name} was not registered as {shortName}.");
        }
    }

    private static AotScriptHost Build()
    {
        (MudWorld world, Character self) = BuildWorld();
        return new AotScriptHost(world, self);
    }

    private static (MudWorld World, Character Self) BuildWorld()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Character self = CommandFixtures.CreatePlayer(
            world,
            "tester",
            world.GetRoom(3001)!,
            level: Levels.Immortal);

        return (world, self);
    }
}
