// Ported from RoT 1.4 (rot14-src/src/mob_prog.c, program_flow).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using RotMud.Core.Domain;

namespace RotMud.Scripting.MobProg;

/// <summary>
/// Turns a <see cref="MobProgProgram"/> into the C# syntax tree of one static class with one
/// <c>Run</c> method.
/// </summary>
/// <remarks>
/// <para>
/// The generated method is the program. An <c>if</c> block becomes a C# <c>if</c>, a <c>break</c>
/// becomes <c>return</c>, and a statement line becomes a call on the invocation:
/// <c>ctx.Command("say hi")</c> for a game command, <c>ctx.MobCommand("say hi")</c> for one behind
/// the <c>mob</c> prefix. Nothing is inlined. Every check and every command is a call, so no
/// expansion, no lookup, and no world read happens at compile time.
/// </para>
/// <para>
/// The tree is built with <c>SyntaxFactory</c> rather than from a string, so a keyword, a
/// description, or a quote in a program's text can never become code.
/// </para>
/// <para>
/// A condition with more than one test is written left to right and fully parenthesised, because
/// the legacy fold has no operator precedence: <c>a or b and c</c> is <c>(a | b) &amp; c</c>. The
/// parentheses are part of the tree and not a formatting choice, since a reader, a printer, or a
/// test that re-parses the text would otherwise read <c>a | b &amp; c</c> the way C# does.
/// </para>
/// <para>
/// The <c>|</c> and <c>&amp;</c> operators are deliberate too: the legacy driver evaluates every
/// test of an open condition even after the answer is settled, so a <c>rand</c> or a <c>$r</c>
/// draw on the right-hand side still happens. The short-circuiting <c>||</c> and <c>&amp;&amp;</c>
/// would skip it.
/// </para>
/// </remarks>
public static class MobProgTranspiler
{
    /// <summary>The prefix of every generated class name, completed by the program's vnum.</summary>
    public const string ClassPrefix = "MobProg_";

    /// <summary>The name of the entry point, which is what 5.4 resolves a delegate from.</summary>
    public const string MethodName = "Run";

    /// <summary>The parameter name of the invocation, which the generated body refers to.</summary>
    public const string ContextName = "ctx";

    /// <summary>Transpiles one program.</summary>
    /// <param name="vnum">The program's vnum, which names the class.</param>
    /// <param name="program">The tree 5.2 parsed.</param>
    /// <returns>A syntax tree holding one type, ready for 5.4's compilation.</returns>
    public static SyntaxTree Transpile(int vnum, MobProgProgram program)
    {
        ArgumentNullException.ThrowIfNull(program);

        CompilationUnitSyntax unit = SyntaxFactory.CompilationUnit()
            .WithUsings(SyntaxFactory.List(
            [
                SyntaxFactory.UsingDirective(SyntaxFactory.ParseName("RotMud.Core.Domain")),
                SyntaxFactory.UsingDirective(SyntaxFactory.ParseName("RotMud.Scripting.MobProg")),
            ]))
            .WithMembers(SyntaxFactory.SingletonList<MemberDeclarationSyntax>(
                SyntaxFactory.ClassDeclaration(ClassPrefix + vnum.ToString())
                    .WithModifiers(SyntaxFactory.TokenList(
                        SyntaxFactory.Token(SyntaxKind.PublicKeyword),
                        SyntaxFactory.Token(SyntaxKind.StaticKeyword)))
                    .WithMembers(SyntaxFactory.SingletonList<MemberDeclarationSyntax>(RunMethod(program.Body)))));

        return CSharpSyntaxTree.Create(unit.NormalizeWhitespace());
    }

    /// <summary>Builds <c>public static void Run(ProgContext ctx)</c> with the program's body.</summary>
    private static MethodDeclarationSyntax RunMethod(IReadOnlyList<MobProgStatement> body) =>
        SyntaxFactory.MethodDeclaration(
                SyntaxFactory.PredefinedType(SyntaxFactory.Token(SyntaxKind.VoidKeyword)),
                MethodName)
            .WithModifiers(SyntaxFactory.TokenList(
                SyntaxFactory.Token(SyntaxKind.PublicKeyword),
                SyntaxFactory.Token(SyntaxKind.StaticKeyword)))
            .WithParameterList(SyntaxFactory.ParameterList(SyntaxFactory.SingletonSeparatedList(
                SyntaxFactory.Parameter(SyntaxFactory.Identifier(ContextName))
                    .WithType(SyntaxFactory.IdentifierName(nameof(ProgContext))))))
            .WithBody(Block(body));

    /// <summary>Builds the brace block for a statement list.</summary>
    private static BlockSyntax Block(IReadOnlyList<MobProgStatement> statements)
    {
        List<StatementSyntax> lines = new(statements.Count);
        foreach (MobProgStatement statement in statements)
        {
            lines.Add(Line(statement));
        }

        return SyntaxFactory.Block(lines);
    }

    /// <summary>Builds one statement.</summary>
    private static StatementSyntax Line(MobProgStatement statement) => statement switch
    {
        MobProgBreak => SyntaxFactory.ReturnStatement(),
        MobProgAction action => SyntaxFactory.ExpressionStatement(Call(
            action.MobOnly ? "MobCommand" : "Command",
            SyntaxFactory.Argument(StringLiteral(
                action.MobOnly ? WithoutPrefix(action.Text) : action.Text)))),
        MobProgConditional conditional => Conditional(conditional),
        _ => throw new ArgumentOutOfRangeException(
            nameof(statement),
            statement,
            "a MobProg statement the transpiler does not know"),
    };

    /// <summary>Builds an <c>if</c> from a conditional block.</summary>
    private static IfStatementSyntax Conditional(MobProgConditional conditional) =>
        SyntaxFactory.IfStatement(
            Condition(conditional.Tests),
            Block(conditional.Then),
            conditional.Else.Count == 0
                ? null
                : SyntaxFactory.ElseClause(Block(conditional.Else)));

    /// <summary>
    /// Folds the tests left to right, parenthesising each step, so the generated expression has the
    /// same shape as the driver's running boolean.
    /// </summary>
    private static ExpressionSyntax Condition(IReadOnlyList<MobProgTest> tests)
    {
        ExpressionSyntax condition = TestCall(tests[0]);

        for (int index = 1; index < tests.Count; index++)
        {
            condition = SyntaxFactory.ParenthesizedExpression(SyntaxFactory.BinaryExpression(
                tests[index].Join == MobProgJoin.And
                    ? SyntaxKind.BitwiseAndExpression
                    : SyntaxKind.BitwiseOrExpression,
                condition,
                TestCall(tests[index])));
        }

        return condition;
    }

    /// <summary>
    /// Builds <c>ctx.Test((int)MobProgCheck.IsPc, (int)MobProgActor.Actor, "", (int)MobProgComparison.None, 0)</c>.
    /// </summary>
    private static InvocationExpressionSyntax TestCall(MobProgTest test) =>
        Call(
            "Test",
            SyntaxFactory.Argument(Cast(nameof(MobProgCheck), test.Check.ToString())),
            SyntaxFactory.Argument(Cast(nameof(MobProgActor), test.Actor.ToString())),
            SyntaxFactory.Argument(StringLiteral(test.Operand)),
            SyntaxFactory.Argument(Cast(nameof(MobProgComparison), test.Comparison.ToString())),
            SyntaxFactory.Argument(SyntaxFactory.LiteralExpression(
                SyntaxKind.NumericLiteralExpression,
                SyntaxFactory.Literal(test.Value))));

    /// <summary>Builds <c>ctx.&lt;name&gt;(arguments)</c>.</summary>
    private static InvocationExpressionSyntax Call(string name, params ArgumentSyntax[] arguments) =>
        SyntaxFactory.InvocationExpression(
            SyntaxFactory.MemberAccessExpression(
                SyntaxKind.SimpleMemberAccessExpression,
                SyntaxFactory.IdentifierName(ContextName),
                SyntaxFactory.IdentifierName(name)),
            SyntaxFactory.ArgumentList(SyntaxFactory.SeparatedList(arguments)));

    /// <summary>Builds <c>(int)Type.Member</c>, the cast that carries an enum value into Core.</summary>
    private static ExpressionSyntax Cast(string type, string member) =>
        SyntaxFactory.CastExpression(
            SyntaxFactory.PredefinedType(SyntaxFactory.Token(SyntaxKind.IntKeyword)),
            SyntaxFactory.MemberAccessExpression(
                SyntaxKind.SimpleMemberAccessExpression,
                SyntaxFactory.IdentifierName(type),
                SyntaxFactory.IdentifierName(member)));

    /// <summary>Builds a C# string literal, escaping whatever the program's text contains.</summary>
    private static LiteralExpressionSyntax StringLiteral(string text) =>
        SyntaxFactory.LiteralExpression(
            SyntaxKind.StringLiteralExpression,
            SyntaxFactory.Literal(text));

    /// <summary>Drops the <c>mob</c> control word, which <c>mob_interpret</c> would strip itself.</summary>
    private static string WithoutPrefix(string text)
    {
        ReadOnlySpan<char> rest = text.AsSpan();
        if (rest.StartsWith("mob", StringComparison.OrdinalIgnoreCase))
        {
            rest = rest[3..];
        }

        return rest.TrimStart().ToString();
    }
}
