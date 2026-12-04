using Microsoft.CodeAnalysis;
using RotMud.MobProg;
using RotMud.Scripting.MobProg;

namespace RotMud.Tests.Unit;

/// <summary>
/// Behavioral tests for <see cref="MobProgTranspiler"/>: a parsed program becomes one static class
/// whose <c>Run</c> method is the program, with every check and every command left as a call.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class MobProgTranspilerTests
{
    [Fact]
    public void AProgramBecomesOneStaticClassWithARunMethod()
    {
        string generated = Generated(1001, """
            if ispc $n
            and isgood $n
            or carries $n sword
            say one "quoted"
            mob echo back\slash
            else
            if rand 30
            break
            endif
            endif
            """);

        Assert.Equal("""
            using RotMud.Core.Domain;
            using RotMud.MobProg;

            public static class MobProg_1001
            {
                public static void Run(ProgContext ctx)
                {
                    if (((ctx.Test((int)MobProgCheck.IsPc, (int)MobProgActor.Actor, "", (int)MobProgComparison.None, 0) & ctx.Test((int)MobProgCheck.IsGood, (int)MobProgActor.Actor, "", (int)MobProgComparison.None, 0)) | ctx.Test((int)MobProgCheck.Carries, (int)MobProgActor.Actor, "sword", (int)MobProgComparison.None, 0)))
                    {
                        ctx.Command("say one \"quoted\"");
                        ctx.MobCommand("echo back\\slash");
                    }
                    else
                    {
                        if (ctx.Test((int)MobProgCheck.Rand, (int)MobProgActor.None, "30", (int)MobProgComparison.None, 30))
                        {
                            return;
                        }
                    }
                }
            }
            """, generated);
    }

    [Fact]
    public void AnEmptyProgramStillHasARunMethod()
    {
        string generated = Generated(7, "* nothing at all");

        Assert.Equal("""
            using RotMud.Core.Domain;
            using RotMud.MobProg;

            public static class MobProg_7
            {
                public static void Run(ProgContext ctx)
                {
                }
            }
            """, generated);
    }

    [Fact]
    public void APlainLineBecomesACommandCallAndAMobLineLosesItsPrefix()
    {
        string generated = Generated(1, """
            say hello
            mob say hello
            MOB   mload 3001
            """);

        Assert.Contains("ctx.Command(\"say hello\");", generated, StringComparison.Ordinal);
        Assert.Contains("ctx.MobCommand(\"say hello\");", generated, StringComparison.Ordinal);
        Assert.Contains("ctx.MobCommand(\"mload 3001\");", generated, StringComparison.Ordinal);
    }

    [Fact]
    public void AComparisonAndItsValueAreCarriedIntoTheCall()
    {
        string generated = Generated(1, """
            if level $n < 10
            say low
            endif
            """);

        Assert.Contains(
            "ctx.Test((int)MobProgCheck.Level, (int)MobProgActor.Actor, \"\", (int)MobProgComparison.Less, 10)",
            generated,
            StringComparison.Ordinal);
    }

    [Fact]
    public void ASingleTestIsNotParenthesised()
    {
        string generated = Generated(1, """
            if isimmort $i
            say hi
            endif
            """);

        Assert.Contains(
            "if (ctx.Test((int)MobProgCheck.IsImmortal, (int)MobProgActor.Mob, \"\",",
            generated,
            StringComparison.Ordinal);
        Assert.DoesNotContain("if ((ctx.Test", generated, StringComparison.Ordinal);
    }

    [Fact]
    public void JoinsAreBitwiseAndParenthesisedSoPrecedenceCannotReorderThem()
    {
        string generated = Generated(1, """
            if ispc $n
            or isgood $n
            and isevil $n
            say hi
            endif
            """);

        Assert.Contains(
            "if (((ctx.Test((int)MobProgCheck.IsPc, (int)MobProgActor.Actor, \"\","
            + " (int)MobProgComparison.None, 0) | ctx.Test((int)MobProgCheck.IsGood, (int)MobProgActor.Actor,"
            + " \"\", (int)MobProgComparison.None, 0)) & ctx.Test((int)MobProgCheck.IsEvil,"
            + " (int)MobProgActor.Actor, \"\", (int)MobProgComparison.None, 0)))",
            generated,
            StringComparison.Ordinal);

        Assert.DoesNotContain("&&", generated, StringComparison.Ordinal);
        Assert.DoesNotContain("||", generated, StringComparison.Ordinal);
    }

    [Fact]
    public void ABreakBecomesAReturnOutOfTheMethod()
    {
        string generated = Generated(1, """
            say hi
            break
            """);

        Assert.Contains("return;", generated, StringComparison.Ordinal);
    }

    [Fact]
    public void NestedBlocksNestTheirBraces()
    {
        string generated = Generated(1, """
            if ispc $n
            if isgood $n
            say good
            else
            say bad
            endif
            endif
            """);

        Assert.Contains(
            """
                        if (ctx.Test((int)MobProgCheck.IsGood, (int)MobProgActor.Actor, "", (int)MobProgComparison.None, 0))
                        {
                            ctx.Command("say good");
                        }
                        else
                        {
                            ctx.Command("say bad");
                        }
            """,
            generated,
            StringComparison.Ordinal);
    }

    [Fact]
    public void AQuoteOrABackslashInTheProgramCannotEscapeItsLiteral()
    {
        string generated = Generated(1, """
            mob say "hi" and \
            """);

        Assert.Contains("ctx.MobCommand(\"say \\\"hi\\\" and \\\\\");", generated, StringComparison.Ordinal);
    }

    [Fact]
    public void TheClassCarriesTheVnumInItsName()
    {
        Assert.Equal("MobProg_3120", TypeName(3120));
        Assert.Equal("MobProg_0", TypeName(0));
        Assert.Equal("MobProg_1001", MobProgTranspiler.ClassPrefix + 1001.ToString());
        Assert.Equal("Run", MobProgTranspiler.MethodName);
    }

    [Fact]
    public void TheGeneratedTreeHasNoSyntaxDiagnostics()
    {
        SyntaxTree tree = Tree(1, """
            if ispc $n
            and isgood $n
            say hi
            mob echo $I
            else
            break
            endif
            """);

        Assert.Empty(tree.GetDiagnostics(TestContext.Current.CancellationToken));
    }

    [Fact]
    public void TheShippedProgramsFromTheDesignNotesTranspile()
    {
        SyntaxTree tree = Tree(1001, """
            * a shopkeeper who greets buyers
            if ispc $n
            if isgood $n
            say Greetings, $N.
            else
            say What do you want?
            endif
            endif
            if hpcnt $i < 20
            mob say Help!  I am badly hurt.
            break
            endif
            """);

        Assert.Empty(tree.GetDiagnostics(TestContext.Current.CancellationToken));

        string generated = Normalised(tree);

        Assert.Contains("ctx.MobCommand(\"say Help!  I am badly hurt.\");", generated, StringComparison.Ordinal);
        Assert.Contains("(int)MobProgCheck.HpPercent, (int)MobProgActor.Mob, \"\", (int)MobProgComparison.Less, 20",
            generated,
            StringComparison.Ordinal);
    }

    /// <summary>Transpiles a parsed program and returns the generated source with Unix line endings.</summary>
    private static string Generated(int vnum, string program) => Normalised(Tree(vnum, program));

    private static string Normalised(SyntaxTree tree) =>
        tree.GetText().ToString().ReplaceLineEndings("\n");

    private static SyntaxTree Tree(int vnum, string program)
    {
        MobProgParseResult parsed = MobProgParser.Parse(program);

        Assert.True(parsed.Success, "the program was rejected: " + string.Join("; ", parsed.Diagnostics));

        return MobProgTranspiler.Transpile(vnum, parsed.Program!);
    }

    private static string TypeName(int vnum)
    {
        SyntaxTree tree = MobProgTranspiler.Transpile(vnum, MobProgParser.Parse("").Program!);

        return tree.GetRoot().DescendantNodes().OfType<Microsoft.CodeAnalysis.CSharp.Syntax.ClassDeclarationSyntax>()
            .Single()
            .Identifier.ValueText;
    }
}
