namespace RotMud.Server.Scripting;

/// <summary>One statement in a submission.</summary>
public abstract class ScriptStatement
{
    /// <summary>One-based line.</summary>
    public int Line { get; init; }

    /// <summary>One-based column.</summary>
    public int Column { get; init; }
}

/// <summary>A braced sequence of statements.</summary>
public sealed class ScriptBlock : ScriptStatement
{
    /// <summary>The statements in order.</summary>
    public IReadOnlyList<ScriptStatement> Statements { get; init; } = [];
}

/// <summary>An expression used as a statement.</summary>
public sealed class ScriptExpressionStatement : ScriptStatement
{
    /// <summary>The expression.</summary>
    public ScriptExpression Expression { get; init; } = null!;

    /// <summary>Whether a top-level bare expression should print its value.</summary>
    public bool PrintValue { get; init; }
}

/// <summary>A local declaration, optionally with an initializer.</summary>
public sealed class ScriptDeclaration : ScriptStatement
{
    /// <summary>Variable name.</summary>
    public string Name { get; init; } = "";

    /// <summary>Declared type, or null for <c>var</c>.</summary>
    public Type? DeclaredType { get; init; }

    /// <summary>Initializer, or null.</summary>
    public ScriptExpression? Initializer { get; init; }
}

/// <summary>An assignment to a variable, member, or indexer.</summary>
public sealed class ScriptAssignment : ScriptStatement
{
    /// <summary>Assignment target.</summary>
    public ScriptExpression Target { get; init; } = null!;

    /// <summary>Assignment operator, including the compound forms.</summary>
    public ScriptTokenKind Operator { get; init; }

    /// <summary>Assigned value.</summary>
    public ScriptExpression Value { get; init; } = null!;
}

/// <summary>An <c>if</c> statement.</summary>
public sealed class ScriptIf : ScriptStatement
{
    /// <summary>Condition.</summary>
    public ScriptExpression Condition { get; init; } = null!;

    /// <summary>Statement run when the condition holds.</summary>
    public ScriptStatement Then { get; init; } = null!;

    /// <summary>Statement run otherwise, or null.</summary>
    public ScriptStatement? Else { get; init; }
}

/// <summary>A <c>foreach</c> statement.</summary>
public sealed class ScriptForEach : ScriptStatement
{
    /// <summary>Loop variable name.</summary>
    public string Name { get; init; } = "";

    /// <summary>Declared loop variable type, or null for <c>var</c>.</summary>
    public Type? DeclaredType { get; init; }

    /// <summary>Sequence to walk.</summary>
    public ScriptExpression Source { get; init; } = null!;

    /// <summary>Body.</summary>
    public ScriptStatement Body { get; init; } = null!;
}

/// <summary>One expression in a submission.</summary>
public abstract class ScriptExpression
{
    /// <summary>One-based line.</summary>
    public int Line { get; init; }

    /// <summary>One-based column.</summary>
    public int Column { get; init; }
}

/// <summary>A literal value.</summary>
public sealed class ScriptLiteralExpression : ScriptExpression
{
    /// <summary>The value.</summary>
    public ScriptValue Value { get; init; }
}

/// <summary>A name that resolves to a variable, global, or type.</summary>
public sealed class ScriptIdentifierExpression : ScriptExpression
{
    /// <summary>The name.</summary>
    public string Name { get; init; } = "";
}

/// <summary>A member read, optionally through <c>?.</c>.</summary>
public sealed class ScriptMemberExpression : ScriptExpression
{
    /// <summary>Target object or type name.</summary>
    public ScriptExpression Target { get; init; } = null!;

    /// <summary>Member name.</summary>
    public string Name { get; init; } = "";

    /// <summary>Whether the access is null-conditional.</summary>
    public bool NullConditional { get; init; }
}

/// <summary>A method invocation.</summary>
public sealed class ScriptInvocationExpression : ScriptExpression
{
    /// <summary>Callee.</summary>
    public ScriptExpression Target { get; init; } = null!;

    /// <summary>Arguments.</summary>
    public IReadOnlyList<ScriptExpression> Arguments { get; init; } = [];
}

/// <summary>An indexer read.</summary>
public sealed class ScriptIndexExpression : ScriptExpression
{
    /// <summary>Target collection.</summary>
    public ScriptExpression Target { get; init; } = null!;

    /// <summary>Index or key.</summary>
    public ScriptExpression Index { get; init; } = null!;
}

/// <summary>A <c>new</c> expression.</summary>
public sealed class ScriptNewExpression : ScriptExpression
{
    /// <summary>Type name.</summary>
    public string TypeName { get; init; } = "";

    /// <summary>Generic type arguments, or empty.</summary>
    public IReadOnlyList<string> TypeArguments { get; init; } = [];

    /// <summary>Constructor arguments.</summary>
    public IReadOnlyList<ScriptExpression> Arguments { get; init; } = [];

    /// <summary>Object-initializer members.</summary>
    public IReadOnlyList<ScriptInitializer> Initializers { get; init; } = [];
}

/// <summary>One <c>Name = value</c> entry in an object initializer.</summary>
/// <param name="Name">Member name.</param>
/// <param name="Value">Assigned value.</param>
public sealed record ScriptInitializer(string Name, ScriptExpression Value);

/// <summary>A unary operator application.</summary>
public sealed class ScriptUnaryExpression : ScriptExpression
{
    /// <summary>Operator.</summary>
    public ScriptTokenKind Operator { get; init; }

    /// <summary>Operand.</summary>
    public ScriptExpression Operand { get; init; } = null!;
}

/// <summary>A binary operator application.</summary>
public sealed class ScriptBinaryExpression : ScriptExpression
{
    /// <summary>Operator.</summary>
    public ScriptTokenKind Operator { get; init; }

    /// <summary>Left operand.</summary>
    public ScriptExpression Left { get; init; } = null!;

    /// <summary>Right operand.</summary>
    public ScriptExpression Right { get; init; } = null!;
}

/// <summary>A conditional expression.</summary>
public sealed class ScriptConditionalExpression : ScriptExpression
{
    /// <summary>Condition.</summary>
    public ScriptExpression Condition { get; init; } = null!;

    /// <summary>Value when true.</summary>
    public ScriptExpression WhenTrue { get; init; } = null!;

    /// <summary>Value when false.</summary>
    public ScriptExpression WhenFalse { get; init; } = null!;
}

/// <summary>A cast.</summary>
public sealed class ScriptCastExpression : ScriptExpression
{
    /// <summary>Target type.</summary>
    public Type Target { get; init; } = null!;

    /// <summary>Operand.</summary>
    public ScriptExpression Operand { get; init; } = null!;
}

/// <summary>An <c>is null</c> or <c>is not null</c> test.</summary>
public sealed class ScriptIsNullExpression : ScriptExpression
{
    /// <summary>Operand.</summary>
    public ScriptExpression Operand { get; init; } = null!;

    /// <summary>Whether the test is negated.</summary>
    public bool Negated { get; init; }
}

/// <summary>A parsed submission.</summary>
public sealed class ScriptProgram
{
    /// <summary>Top-level statements.</summary>
    public IReadOnlyList<ScriptStatement> Statements { get; init; } = [];
}
