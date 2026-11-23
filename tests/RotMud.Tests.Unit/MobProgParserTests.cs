using RotMud.Core.Domain;
using RotMud.IO.Area;
using RotMud.Scripting.MobProg;

namespace RotMud.Tests.Unit;

/// <summary>
/// Behavioral tests for <see cref="MobProgParser"/>. The grammar, the five <c>cmd_eval</c> argument
/// shapes, and every fault the source's driver logs a bug for come from
/// <c>program_flow</c> in <c>ROT1_4Src/src/mob_prog.c</c>.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class MobProgParserTests
{
    [Fact]
    public void AProgramWithNoControlLinesIsJustActions()
    {
        MobProgProgram program = Parsed("""
            say Hello there.
            mob oload 3001
            """);

        Assert.Equal(2, program.Body.Count);

        MobProgAction say = Assert.IsType<MobProgAction>(program.Body[0]);
        Assert.Equal("say Hello there.", say.Text);
        Assert.False(say.MobOnly);

        MobProgAction load = Assert.IsType<MobProgAction>(program.Body[1]);
        Assert.Equal("mob oload 3001", load.Text);
        Assert.True(load.MobOnly);
    }

    [Fact]
    public void BlankLinesAndCommentsAreSkipped()
    {
        MobProgProgram program = Parsed("""
            * a greeting program
            say hi

            * the middle line
            mob say bye
            """);

        Assert.Equal(2, program.Body.Count);
        Assert.Equal("say hi", Assert.IsType<MobProgAction>(program.Body[0]).Text);
        Assert.Equal("mob say bye", Assert.IsType<MobProgAction>(program.Body[1]).Text);
    }

    [Fact]
    public void ControlWordsAreMatchedWithoutCase()
    {
        MobProgProgram program = Parsed("""
            IF ispc $n
            say hi
            ELSE
            say bye
            EndIf
            """);

        MobProgConditional conditional = Assert.IsType<MobProgConditional>(program.Body[0]);
        Assert.Single(conditional.Then);
        Assert.Single(conditional.Else);
    }

    [Fact]
    public void AnIfKeepsItsTestAndItsBranch()
    {
        MobProgProgram program = Parsed("""
            if ispc $n
            say hi
            endif
            """);

        MobProgConditional conditional = Assert.IsType<MobProgConditional>(program.Body[0]);

        MobProgTest test = Assert.Single(conditional.Tests);
        Assert.Equal(MobProgCheck.IsPc, test.Check);
        Assert.Equal(MobProgJoin.None, test.Join);
        Assert.Equal(MobProgActor.Actor, test.Actor);
        Assert.Equal("", test.Operand);
        Assert.Equal(MobProgComparison.None, test.Comparison);
        Assert.Equal(0, test.Value);

        Assert.IsType<MobProgAction>(Assert.Single(conditional.Then));
        Assert.Empty(conditional.Else);
    }

    [Fact]
    public void TheElseBranchIsItsOwnStatementList()
    {
        MobProgProgram program = Parsed("""
            if isgood $n
            say good
            else
            say bad
            say worse
            endif
            """);

        MobProgConditional conditional = Assert.IsType<MobProgConditional>(Assert.Single(program.Body));

        Assert.Single(conditional.Then);
        Assert.Equal(2, conditional.Else.Count);
        Assert.Equal("say bad", Assert.IsType<MobProgAction>(conditional.Else[0]).Text);
    }

    [Fact]
    public void NestedBlocksKeepTheirDepth()
    {
        MobProgProgram program = Parsed("""
            if ispc $n
            say outer
            if isgood $n
            say good
            else
            say bad
            endif
            endif
            """);

        MobProgConditional outer = Assert.IsType<MobProgConditional>(Assert.Single(program.Body));
        Assert.Equal(2, outer.Then.Count);

        MobProgConditional inner = Assert.IsType<MobProgConditional>(outer.Then[1]);
        Assert.Equal(MobProgCheck.IsGood, Assert.Single(inner.Tests).Check);
        Assert.Single(inner.Else);
    }

    [Fact]
    public void AndAndOrJoinTheirTestsInSourceOrder()
    {
        MobProgProgram program = Parsed("""
            if ispc $n
            and isgood $n
            or isnpc $i
            and level $n > 5
            say hi
            endif
            """);

        MobProgConditional conditional = Assert.IsType<MobProgConditional>(Assert.Single(program.Body));

        Assert.Equal(4, conditional.Tests.Count);
        Assert.Equal(MobProgJoin.None, conditional.Tests[0].Join);
        Assert.Equal(MobProgCheck.IsPc, conditional.Tests[0].Check);
        Assert.Equal(MobProgJoin.And, conditional.Tests[1].Join);
        Assert.Equal(MobProgCheck.IsGood, conditional.Tests[1].Check);
        Assert.Equal(MobProgJoin.Or, conditional.Tests[2].Join);
        Assert.Equal(MobProgCheck.IsNpc, conditional.Tests[2].Check);
        Assert.Equal(MobProgActor.Mob, conditional.Tests[2].Actor);
        Assert.Equal(MobProgJoin.And, conditional.Tests[3].Join);
        Assert.Equal(MobProgCheck.Level, conditional.Tests[3].Check);
        Assert.Equal(MobProgComparison.Greater, conditional.Tests[3].Comparison);
        Assert.Equal(5, conditional.Tests[3].Value);
    }

    [Fact]
    public void ATestTakesTheShapeItsCheckDeclares()
    {
        MobProgTest rand = SingleTest("if rand 30");
        Assert.Equal(MobProgCheck.Rand, rand.Check);
        Assert.Equal("30", rand.Operand);
        Assert.Equal(30, rand.Value);
        Assert.Equal(MobProgActor.None, rand.Actor);

        MobProgTest mobhere = SingleTest("if mobhere fido");
        Assert.Equal(MobProgCheck.MobHere, mobhere.Check);
        Assert.Equal("fido", mobhere.Operand);

        MobProgTest objhere = SingleTest("if objhere 1233");
        Assert.Equal(MobProgCheck.ObjHere, objhere.Check);
        Assert.Equal(1233, objhere.Value);

        MobProgTest people = SingleTest("if people > 4");
        Assert.Equal(MobProgCheck.People, people.Check);
        Assert.Equal(MobProgComparison.Greater, people.Comparison);
        Assert.Equal(4, people.Value);
        Assert.Equal(MobProgActor.None, people.Actor);

        MobProgTest affected = SingleTest("if affected $n blind");
        Assert.Equal(MobProgCheck.Affected, affected.Check);
        Assert.Equal(MobProgActor.Actor, affected.Actor);
        Assert.Equal("blind", affected.Operand);

        MobProgTest carries = SingleTest("if carries $n sword");
        Assert.Equal(MobProgCheck.Carries, carries.Check);
        Assert.Equal("sword", carries.Operand);

        MobProgTest hpcnt = SingleTest("if hpcnt $i >= 30");
        Assert.Equal(MobProgCheck.HpPercent, hpcnt.Check);
        Assert.Equal(MobProgActor.Mob, hpcnt.Actor);
        Assert.Equal(MobProgComparison.AtLeast, hpcnt.Comparison);
        Assert.Equal(30, hpcnt.Value);

        MobProgTest visible = SingleTest("if isvisible $p");
        Assert.Equal(MobProgCheck.IsVisible, visible.Check);
        Assert.Equal(MobProgActor.OtherObject, visible.Actor);
    }

    [Fact]
    public void EveryActorCodeResolvesToItsOwnActor()
    {
        (string Code, MobProgActor Actor)[] codes =
        [
            ("$i", MobProgActor.Mob),
            ("$n", MobProgActor.Actor),
            ("$t", MobProgActor.Victim),
            ("$r", MobProgActor.Random),
            ("$o", MobProgActor.Object),
            ("$p", MobProgActor.OtherObject),
            ("$q", MobProgActor.Target),
        ];

        foreach ((string code, MobProgActor expected) in codes)
        {
            Assert.Equal(expected, SingleTest($"if ispc {code}").Actor);
        }
    }

    [Fact]
    public void EveryComparisonOperatorRoundTrips()
    {
        (string Text, MobProgComparison Comparison)[] operators =
        [
            ("==", MobProgComparison.Equal),
            (">=", MobProgComparison.AtLeast),
            ("<=", MobProgComparison.AtMost),
            (">", MobProgComparison.Greater),
            ("<", MobProgComparison.Less),
            ("!=", MobProgComparison.NotEqual),
        ];

        foreach ((string text, MobProgComparison expected) in operators)
        {
            Assert.Equal(expected, SingleTest($"if level $n {text} 10").Comparison);
            Assert.Equal(text, MobProgComparisons.TextOf(expected));
        }
    }

    [Fact]
    public void EveryCheckNameResolvesToItsCheckAndKeepsTheTablesOrder()
    {
        Assert.Equal(52, MobProgChecks.Count);

        for (int index = 0; index < MobProgChecks.Count; index++)
        {
            MobProgCheck check = (MobProgCheck)index;

            Assert.True(MobProgChecks.TryMatch(MobProgChecks.NameOf(check), out MobProgCheck matched));
            Assert.Equal(check, matched);
        }

        Assert.Equal("rand", MobProgChecks.NameOf(MobProgCheck.Rand));
        Assert.Equal("grpsize", MobProgChecks.NameOf(MobProgCheck.GroupSize));
    }

    [Fact]
    public void OnlyTheTwoDeadKeywordsAreUnimplemented()
    {
        for (int index = 0; index < MobProgChecks.Count; index++)
        {
            MobProgCheck check = (MobProgCheck)index;
            MobProgCheckShape shape = MobProgChecks.ShapeOf(check);

            Assert.Equal(
                check is MobProgCheck.Exists or MobProgCheck.Class,
                shape == MobProgCheckShape.Unimplemented);
        }
    }

    [Fact]
    public void BreakAndEndBothLeaveTheProgram()
    {
        MobProgProgram program = Parsed("""
            break
            end
            """);

        Assert.IsType<MobProgBreak>(program.Body[0]);
        Assert.IsType<MobProgBreak>(program.Body[1]);
    }

    [Fact]
    public void ABreakInsideABranchBelongsToThatBranch()
    {
        MobProgProgram program = Parsed("""
            if isevil $n
            break
            else
            say hello
            endif
            """);

        MobProgConditional conditional = Assert.IsType<MobProgConditional>(Assert.Single(program.Body));
        Assert.IsType<MobProgBreak>(Assert.Single(conditional.Then));
        Assert.IsType<MobProgAction>(Assert.Single(conditional.Else));
    }

    [Fact]
    public void ARealisticProgramParsesAsItWasWritten()
    {
        MobProgProgram program = Parsed("""
            * a shopkeeper who greets buyers and forgives browsers
            if ispc $n
            if isgood $n
            say Greetings, $N.
            mob say A pleasure to serve you.
            else
            say What do you want?
            endif
            endif
            if level $n < 5
            mob echo $I sniffs at $N.
            endif
            """);

        Assert.Equal(2, program.Body.Count);

        MobProgConditional greet = Assert.IsType<MobProgConditional>(program.Body[0]);
        Assert.Equal(MobProgCheck.IsPc, Assert.Single(greet.Tests).Check);

        MobProgConditional mood = Assert.IsType<MobProgConditional>(Assert.Single(greet.Then));
        Assert.Equal(MobProgCheck.IsGood, Assert.Single(mood.Tests).Check);
        Assert.Equal(2, mood.Then.Count);
        Assert.Equal("mob say A pleasure to serve you.", Assert.IsType<MobProgAction>(mood.Then[1]).Text);
        Assert.Equal(
            "say What do you want?",
            Assert.IsType<MobProgAction>(Assert.Single(mood.Else)).Text);

        MobProgConditional sniff = Assert.IsType<MobProgConditional>(program.Body[1]);
        Assert.Equal(MobProgCheck.Level, Assert.Single(sniff.Tests).Check);
        Assert.Equal(MobProgComparison.Less, sniff.Tests[0].Comparison);
    }

    [Fact]
    public void EveryMobProgRecordTheShippedCorpusCarriesParses()
    {
        // The 62 area files listed in area.lst carry 59 #MOBPROGS sections and not one program
        // between them, so this guard has nothing to prove yet. It is here because 5.6 loads these
        // blocks for real, and a program that cannot parse must be found before a mobile binds it.
        IReadOnlyList<AreaFile> areas = AreaCorpusLoader.LoadDirectory(CorpusAreaDirectory());

        Assert.Equal(62, areas.Count);

        int programs = 0;
        foreach (AreaFile area in areas)
        {
            foreach (MobProgData program in area.MobProgs)
            {
                MobProgParseResult result = MobProgParser.Parse(program.Source);

                Assert.True(
                    result.Success,
                    $"program {program.Vnum} in {Path.GetFileName(area.Header.FileName)} was rejected: "
                    + string.Join("; ", result.Diagnostics));
                programs++;
            }
        }

        Assert.Equal(0, programs);
    }

    [Theory]
    [InlineData("if nosuchcheck $n\nendif", "line 1: 'nosuchcheck' is not a MobProg check")]
    [InlineData("if exists $n\nendif", "line 1: 'exists' is in the source's keyword table but in none")]
    [InlineData("if class $n mage\nendif", "line 1: 'class' is in the source's keyword table but in none")]
    [InlineData("if\nendif", "line 1: 'if' with no check")]
    [InlineData("and isgood $n", "line 1: 'and' with no if to extend")]
    [InlineData("or isgood $n", "line 1: 'or' with no if to extend")]
    [InlineData("endif", "line 1: endif with no if to close")]
    [InlineData("else", "line 1: else with no if to invert")]
    [InlineData("if ispc $n\nsay hi", "line 1: if with no endif")]
    [InlineData("if ispc $n\nsay hi\nelse\nsay bye", "line 1: if with no endif")]
    [InlineData("if ispc\nendif", "line 1: 'ispc' needs an actor such as $n")]
    [InlineData("if ispc foo\nendif", "line 1: 'foo' is not an actor")]
    [InlineData("if ispc $z\nendif", "line 1: '$z' is not an actor")]
    [InlineData("if level $n\nendif", "line 1: 'level' needs a comparison")]
    [InlineData("if level $n <> 3\nendif", "line 1: '<>' is not a comparison")]
    [InlineData("if people 4\nendif", "line 1: '4' is not a comparison")]
    public void AFaultyProgramIsRejectedWithTheLineItIsOn(string source, string expected)
    {
        MobProgDiagnostic fault = Fault(source);

        Assert.StartsWith(expected, fault.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void AnAndAfterTheFirstCommandIsRejected()
    {
        MobProgDiagnostic fault = Fault("""
            if ispc $n
            say hi
            and isgood $n
            endif
            """);

        Assert.Equal(3, fault.Line);
        Assert.Contains("after the block's first command", fault.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ASecondElseIsRejected()
    {
        MobProgDiagnostic fault = Fault("""
            if ispc $n
            say hi
            else
            say bye
            else
            say again
            endif
            """);

        Assert.Equal(5, fault.Line);
        Assert.Equal("a second else in one block", fault.Message);
    }

    [Fact]
    public void TheLineNumberCountsTheWholeRecordIncludingCommentsAndBlanks()
    {
        MobProgDiagnostic fault = Fault("""
            * comment
            say hi

            if nosuchcheck $n
            endif
            """);

        Assert.Equal(4, fault.Line);
    }

    [Fact]
    public void NestingPastTheSourcesLimitIsRejected()
    {
        string source = string.Concat(Enumerable.Repeat("if ispc $n\n", MobProgParser.MaxNestedLevel + 1))
            + string.Concat(Enumerable.Repeat("endif\n", MobProgParser.MaxNestedLevel + 1));

        MobProgDiagnostic fault = Fault(source);

        Assert.Equal(MobProgParser.MaxNestedLevel + 1, fault.Line);
        Assert.Contains("12 levels", fault.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void NestingAtTheSourcesLimitIsAccepted()
    {
        string source = string.Concat(Enumerable.Repeat("if ispc $n\n", MobProgParser.MaxNestedLevel))
            + "say deep\n"
            + string.Concat(Enumerable.Repeat("endif\n", MobProgParser.MaxNestedLevel));

        MobProgProgram program = Parsed(source);

        MobProgStatement statement = Assert.Single(program.Body);
        int depth = 0;
        while (statement is MobProgConditional conditional)
        {
            depth++;
            statement = Assert.Single(conditional.Then);
        }

        Assert.Equal(MobProgParser.MaxNestedLevel, depth);
        Assert.IsType<MobProgAction>(statement);
    }

    [Fact]
    public void AnEmptyProgramIsEmptyRatherThanFaulty()
    {
        MobProgParseResult result = MobProgParser.Parse("");

        Assert.True(result.Success);
        Assert.Empty(result.Program!.Body);
        Assert.Empty(result.Diagnostics);
    }

    /// <summary>Parses a source that must stand, failing with the diagnostics when it does not.</summary>
    private static MobProgProgram Parsed(string source)
    {
        MobProgParseResult result = MobProgParser.Parse(source);

        Assert.True(
            result.Success,
            "the program was rejected: " + string.Join("; ", result.Diagnostics));
        Assert.Empty(result.Diagnostics);

        return result.Program!;
    }

    /// <summary>Parses a single-test conditional and returns its test.</summary>
    private static MobProgTest SingleTest(string ifLine)
    {
        MobProgProgram program = Parsed(ifLine + "\nendif");

        return Assert.Single(Assert.IsType<MobProgConditional>(Assert.Single(program.Body)).Tests);
    }

    /// <summary>Parses a source that must be rejected and returns its single fault.</summary>
    private static MobProgDiagnostic Fault(string source)
    {
        MobProgParseResult result = MobProgParser.Parse(source);

        Assert.False(result.Success);
        Assert.Null(result.Program);

        return Assert.Single(result.Diagnostics);
    }

    private static string CorpusAreaDirectory()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null)
        {
            string candidate = Path.Combine(directory.FullName, "ROT1_4Src", "area");
            if (File.Exists(Path.Combine(candidate, "area.lst")))
            {
                return candidate;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("ROT1_4Src/area was not found above the test binary");
    }
}
