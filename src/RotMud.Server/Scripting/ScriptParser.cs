namespace RotMud.Server.Scripting;

/// <summary>Recursive-descent parser for the AOT admin language.</summary>
/// <remarks>
/// The grammar is deliberately small. It covers the shapes staff actually use: literals, member
/// access, calls, arithmetic, comparisons, assignments, declarations, <c>if</c>, and
/// <c>foreach</c>. It has no lambdas, LINQ, anonymous types, or user-defined functions.
/// </remarks>
public sealed class ScriptParser
{
    private readonly List<ScriptToken> _tokens;
    private readonly MemberRegistry _registry;
    private int _index;

    private ScriptParser(List<ScriptToken> tokens, MemberRegistry registry)
    {
        _tokens = tokens;
        _registry = registry;
    }

    /// <summary>Parses one submission.</summary>
    /// <param name="text">Submission text.</param>
    /// <param name="registry">Type and member registry.</param>
    public static ScriptProgram Parse(string text, MemberRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(registry);

        ScriptParser parser = new(ScriptLexer.Tokenize(text), registry);
        return parser.ParseProgram();
    }

    private ScriptToken Current => _tokens[_index];

    private ScriptToken Peek(int offset) =>
        _index + offset < _tokens.Count ? _tokens[_index + offset] : _tokens[^1];

    private ScriptToken Advance() => _tokens[_index++];

    private bool Check(ScriptTokenKind kind) => Current.Kind == kind;

    private bool Match(ScriptTokenKind kind)
    {
        if (!Check(kind))
        {
            return false;
        }

        Advance();
        return true;
    }

    private ScriptToken Expect(ScriptTokenKind kind, string message)
    {
        if (!Check(kind))
        {
            throw Error(Current, message);
        }

        return Advance();
    }

    private bool IsWord(string word) =>
        Current.Kind == ScriptTokenKind.Identifier && string.Equals(Current.Text, word, StringComparison.Ordinal);

    private bool MatchWord(string word)
    {
        if (!IsWord(word))
        {
            return false;
        }

        Advance();
        return true;
    }

    private ScriptProgram ParseProgram()
    {
        List<ScriptStatement> statements = [];

        while (!Check(ScriptTokenKind.End))
        {
            if (Match(ScriptTokenKind.Semicolon))
            {
                continue;
            }

            statements.Add(ParseStatement(topLevel: true));
        }

        return new ScriptProgram { Statements = statements };
    }

    private ScriptStatement ParseStatement(bool topLevel)
    {
        if (Check(ScriptTokenKind.OpenBrace))
        {
            return ParseBlock();
        }

        if (IsWord("if"))
        {
            return ParseIf();
        }

        if (IsWord("foreach"))
        {
            return ParseForEach();
        }

        if (TryParseDeclaration(out ScriptDeclaration? declaration))
        {
            return declaration!;
        }

        return ParseExpressionStatement(topLevel);
    }

    private ScriptBlock ParseBlock()
    {
        ScriptToken open = Expect(ScriptTokenKind.OpenBrace, "expected '{'");
        List<ScriptStatement> statements = [];

        while (!Check(ScriptTokenKind.CloseBrace) && !Check(ScriptTokenKind.End))
        {
            if (Match(ScriptTokenKind.Semicolon))
            {
                continue;
            }

            statements.Add(ParseStatement(topLevel: false));
        }

        Expect(ScriptTokenKind.CloseBrace, "expected '}'");
        return new ScriptBlock { Statements = statements, Line = open.Line, Column = open.Column };
    }

    private ScriptIf ParseIf()
    {
        ScriptToken keyword = Advance();
        Expect(ScriptTokenKind.OpenParen, "expected '(' after if");
        ScriptExpression condition = ParseExpression();
        Expect(ScriptTokenKind.CloseParen, "expected ')' after the if condition");
        ScriptStatement then = ParseStatement(topLevel: false);
        ScriptStatement? otherwise = null;

        if (MatchWord("else"))
        {
            otherwise = ParseStatement(topLevel: false);
        }

        return new ScriptIf
        {
            Condition = condition,
            Then = then,
            Else = otherwise,
            Line = keyword.Line,
            Column = keyword.Column,
        };
    }

    private ScriptForEach ParseForEach()
    {
        ScriptToken keyword = Advance();
        Expect(ScriptTokenKind.OpenParen, "expected '(' after foreach");

        Type? declaredType = null;
        string name;

        if (MatchWord("var"))
        {
            name = Expect(ScriptTokenKind.Identifier, "expected a loop variable name").Text;
        }
        else
        {
            declaredType = ParseTypeName();
            name = Expect(ScriptTokenKind.Identifier, "expected a loop variable name").Text;
        }

        if (!MatchWord("in"))
        {
            throw Error(Current, "expected 'in'");
        }

        ScriptExpression source = ParseExpression();
        Expect(ScriptTokenKind.CloseParen, "expected ')' after the foreach source");
        ScriptStatement body = ParseStatement(topLevel: false);

        return new ScriptForEach
        {
            Name = name,
            DeclaredType = declaredType,
            Source = source,
            Body = body,
            Line = keyword.Line,
            Column = keyword.Column,
        };
    }

    private bool TryParseDeclaration(out ScriptDeclaration? declaration)
    {
        declaration = null;
        ScriptToken first = Current;

        if (first.Kind != ScriptTokenKind.Identifier)
        {
            return false;
        }

        if (string.Equals(first.Text, "var", StringComparison.Ordinal))
        {
            if (Peek(1).Kind != ScriptTokenKind.Identifier)
            {
                return false;
            }

            Advance();
            string name = Expect(ScriptTokenKind.Identifier, "expected a variable name").Text;
            declaration = FinishDeclaration(name, null, first);
            return true;
        }

        if (!_registry.IsTypeName(first.Text))
        {
            return false;
        }

        int offset = 1;

        if (Peek(offset).Kind == ScriptTokenKind.Less)
        {
            offset = SkipGenericArguments(offset);

            if (offset < 0)
            {
                return false;
            }
        }

        if (Peek(offset).Kind == ScriptTokenKind.Question)
        {
            offset++;
        }

        if (Peek(offset).Kind != ScriptTokenKind.Identifier)
        {
            return false;
        }

        Type? type = ParseTypeName();
        string variableName = Expect(ScriptTokenKind.Identifier, "expected a variable name").Text;
        declaration = FinishDeclaration(variableName, type, first);
        return true;
    }

    private ScriptDeclaration FinishDeclaration(string name, Type? type, ScriptToken start)
    {
        ScriptExpression? initializer = null;

        if (Match(ScriptTokenKind.Assign))
        {
            initializer = ParseExpression();
        }

        Expect(ScriptTokenKind.Semicolon, "expected ';' after the declaration");

        return new ScriptDeclaration
        {
            Name = name,
            DeclaredType = type,
            Initializer = initializer,
            Line = start.Line,
            Column = start.Column,
        };
    }

    private int SkipGenericArguments(int offset)
    {
        int depth = 0;

        for (int position = offset; position < _tokens.Count; position++)
        {
            switch (_tokens[position].Kind)
            {
                case ScriptTokenKind.Less:
                    depth++;
                    break;
                case ScriptTokenKind.Greater:
                    depth--;

                    if (depth == 0)
                    {
                        return position + 1;
                    }

                    break;
                case ScriptTokenKind.End:
                    return -1;
            }
        }

        return -1;
    }

    private Type ParseTypeName()
    {
        ScriptToken name = Expect(ScriptTokenKind.Identifier, "expected a type name");
        int offset = 0;

        if (Check(ScriptTokenKind.Less))
        {
            offset = SkipGenericArguments(0);

            if (offset < 0)
            {
                throw Error(Current, "unterminated generic type");
            }

            for (int count = 0; count < offset; count++)
            {
                Advance();
            }
        }

        bool nullable = Match(ScriptTokenKind.Question);

        if (nullable && name.Text is "int" or "long" or "double" or "bool" or "char")
        {
            return name.Text switch
            {
                "int" => typeof(int?),
                "long" => typeof(long?),
                "double" => typeof(double?),
                "bool" => typeof(bool?),
                "char" => typeof(char?),
                _ => throw Error(name, "unsupported nullable type"),
            };
        }

        if (offset > 0)
        {
            // A generic declaration is informational: the runtime value is a ScriptList,
            // ScriptDictionary, or ScriptSet, so no closed generic type is required.
            return name.Text switch
            {
                "List" or "HashSet" => typeof(ScriptList),
                "Dictionary" => typeof(ScriptDictionary),
                _ => throw Error(name, "unknown generic type '" + name.Text + "'"),
            };
        }

        if (!_registry.TryResolveType(name.Text, out Type resolved))
        {
            throw Error(name, "unknown type '" + name.Text + "'");
        }

        return resolved;
    }

    private ScriptStatement ParseExpressionStatement(bool topLevel)
    {
        ScriptToken start = Current;
        ScriptExpression expression = ParseExpression();

        if (TryReadAssignmentOperator(out ScriptTokenKind assignment))
        {
            Advance();
            ScriptExpression value = ParseExpression();
            Expect(ScriptTokenKind.Semicolon, "expected ';' after the assignment");

            return new ScriptAssignment
            {
                Target = expression,
                Operator = assignment,
                Value = value,
                Line = start.Line,
                Column = start.Column,
            };
        }

        if (Match(ScriptTokenKind.Semicolon))
        {
            return new ScriptExpressionStatement
            {
                Expression = expression,
                PrintValue = false,
                Line = start.Line,
                Column = start.Column,
            };
        }

        if (topLevel && Check(ScriptTokenKind.End))
        {
            return new ScriptExpressionStatement
            {
                Expression = expression,
                PrintValue = true,
                Line = start.Line,
                Column = start.Column,
            };
        }

        throw Error(Current, "expected ';'");
    }

    private bool TryReadAssignmentOperator(out ScriptTokenKind kind)
    {
        kind = Current.Kind;

        return kind is ScriptTokenKind.Assign
            or ScriptTokenKind.PlusAssign
            or ScriptTokenKind.MinusAssign
            or ScriptTokenKind.StarAssign
            or ScriptTokenKind.SlashAssign
            or ScriptTokenKind.PercentAssign
            or ScriptTokenKind.AmpAssign
            or ScriptTokenKind.PipeAssign
            or ScriptTokenKind.CaretAssign
            or ScriptTokenKind.ShlAssign
            or ScriptTokenKind.ShrAssign;
    }

    private ScriptExpression ParseExpression() => ParseConditional();

    private ScriptExpression ParseConditional()
    {
        ScriptExpression condition = ParseCoalesce();

        if (!Match(ScriptTokenKind.Question))
        {
            return condition;
        }

        ScriptExpression whenTrue = ParseExpression();
        Expect(ScriptTokenKind.Colon, "expected ':' in the conditional expression");
        ScriptExpression whenFalse = ParseConditional();

        return new ScriptConditionalExpression
        {
            Condition = condition,
            WhenTrue = whenTrue,
            WhenFalse = whenFalse,
            Line = condition.Line,
            Column = condition.Column,
        };
    }

    private ScriptExpression ParseCoalesce()
    {
        ScriptExpression left = ParseOr();

        while (Match(ScriptTokenKind.QuestionQuestion))
        {
            left = Binary(left, ScriptTokenKind.QuestionQuestion, ParseOr());
        }

        return left;
    }

    private ScriptExpression ParseOr()
    {
        ScriptExpression left = ParseAnd();

        while (Match(ScriptTokenKind.OrOr))
        {
            left = Binary(left, ScriptTokenKind.OrOr, ParseAnd());
        }

        return left;
    }

    private ScriptExpression ParseAnd()
    {
        ScriptExpression left = ParseBitOr();

        while (Match(ScriptTokenKind.AndAnd))
        {
            left = Binary(left, ScriptTokenKind.AndAnd, ParseBitOr());
        }

        return left;
    }

    private ScriptExpression ParseBitOr()
    {
        ScriptExpression left = ParseBitXor();

        while (Match(ScriptTokenKind.Pipe))
        {
            left = Binary(left, ScriptTokenKind.Pipe, ParseBitXor());
        }

        return left;
    }

    private ScriptExpression ParseBitXor()
    {
        ScriptExpression left = ParseBitAnd();

        while (Match(ScriptTokenKind.Caret))
        {
            left = Binary(left, ScriptTokenKind.Caret, ParseBitAnd());
        }

        return left;
    }

    private ScriptExpression ParseBitAnd()
    {
        ScriptExpression left = ParseEquality();

        while (Match(ScriptTokenKind.Amp))
        {
            left = Binary(left, ScriptTokenKind.Amp, ParseEquality());
        }

        return left;
    }

    private ScriptExpression ParseEquality()
    {
        ScriptExpression left = ParseRelational();

        while (true)
        {
            if (Match(ScriptTokenKind.EqualEqual))
            {
                left = Binary(left, ScriptTokenKind.EqualEqual, ParseRelational());
            }
            else if (Match(ScriptTokenKind.NotEqual))
            {
                left = Binary(left, ScriptTokenKind.NotEqual, ParseRelational());
            }
            else
            {
                return left;
            }
        }
    }

    private ScriptExpression ParseRelational()
    {
        ScriptExpression left = ParseShift();

        while (true)
        {
            if (Match(ScriptTokenKind.Less))
            {
                left = Binary(left, ScriptTokenKind.Less, ParseShift());
            }
            else if (Match(ScriptTokenKind.LessEqual))
            {
                left = Binary(left, ScriptTokenKind.LessEqual, ParseShift());
            }
            else if (Match(ScriptTokenKind.Greater))
            {
                left = Binary(left, ScriptTokenKind.Greater, ParseShift());
            }
            else if (Match(ScriptTokenKind.GreaterEqual))
            {
                left = Binary(left, ScriptTokenKind.GreaterEqual, ParseShift());
            }
            else if (MatchWord("is"))
            {
                bool negated = MatchWord("not");

                if (!MatchWord("null"))
                {
                    throw Error(Current, "expected 'null' after 'is'");
                }

                left = new ScriptIsNullExpression
                {
                    Operand = left,
                    Negated = negated,
                    Line = left.Line,
                    Column = left.Column,
                };
            }
            else
            {
                return left;
            }
        }
    }

    private ScriptExpression ParseShift()
    {
        ScriptExpression left = ParseAdditive();

        while (true)
        {
            if (Match(ScriptTokenKind.Shl))
            {
                left = Binary(left, ScriptTokenKind.Shl, ParseAdditive());
            }
            else if (Match(ScriptTokenKind.Shr))
            {
                left = Binary(left, ScriptTokenKind.Shr, ParseAdditive());
            }
            else
            {
                return left;
            }
        }
    }

    private ScriptExpression ParseAdditive()
    {
        ScriptExpression left = ParseMultiplicative();

        while (true)
        {
            if (Match(ScriptTokenKind.Plus))
            {
                left = Binary(left, ScriptTokenKind.Plus, ParseMultiplicative());
            }
            else if (Match(ScriptTokenKind.Minus))
            {
                left = Binary(left, ScriptTokenKind.Minus, ParseMultiplicative());
            }
            else
            {
                return left;
            }
        }
    }

    private ScriptExpression ParseMultiplicative()
    {
        ScriptExpression left = ParseUnary();

        while (true)
        {
            if (Match(ScriptTokenKind.Star))
            {
                left = Binary(left, ScriptTokenKind.Star, ParseUnary());
            }
            else if (Match(ScriptTokenKind.Slash))
            {
                left = Binary(left, ScriptTokenKind.Slash, ParseUnary());
            }
            else if (Match(ScriptTokenKind.Percent))
            {
                left = Binary(left, ScriptTokenKind.Percent, ParseUnary());
            }
            else
            {
                return left;
            }
        }
    }

    private ScriptExpression ParseUnary()
    {
        if (Match(ScriptTokenKind.Bang))
        {
            return Unary(ScriptTokenKind.Bang, ParseUnary());
        }

        if (Match(ScriptTokenKind.Minus))
        {
            return Unary(ScriptTokenKind.Minus, ParseUnary());
        }

        if (Match(ScriptTokenKind.Plus))
        {
            return Unary(ScriptTokenKind.Plus, ParseUnary());
        }

        if (Match(ScriptTokenKind.Tilde))
        {
            return Unary(ScriptTokenKind.Tilde, ParseUnary());
        }

        if (Check(ScriptTokenKind.OpenParen) && IsCastStart())
        {
            ScriptToken open = Advance();
            Type target = ParseTypeName();
            Expect(ScriptTokenKind.CloseParen, "expected ')' after the cast type");
            return new ScriptCastExpression
            {
                Target = target,
                Operand = ParseUnary(),
                Line = open.Line,
                Column = open.Column,
            };
        }

        return ParsePostfix();
    }

    private bool IsCastStart()
    {
        ScriptToken next = Peek(1);

        if (next.Kind != ScriptTokenKind.Identifier)
        {
            return false;
        }

        if (!_registry.IsTypeName(next.Text))
        {
            return false;
        }

        ScriptToken close = Peek(2);

        if (close.Kind != ScriptTokenKind.CloseParen)
        {
            return false;
        }

        ScriptTokenKind after = Peek(3).Kind;
        return after is ScriptTokenKind.Identifier
            or ScriptTokenKind.Integer
            or ScriptTokenKind.Long
            or ScriptTokenKind.Double
            or ScriptTokenKind.String
            or ScriptTokenKind.Char
            or ScriptTokenKind.Bang
            or ScriptTokenKind.Minus
            or ScriptTokenKind.OpenParen;
    }

    private ScriptExpression ParsePostfix()
    {
        ScriptExpression expression = ParsePrimary();

        while (true)
        {
            if (Match(ScriptTokenKind.Dot))
            {
                string name = Expect(ScriptTokenKind.Identifier, "expected a member name").Text;
                expression = new ScriptMemberExpression
                {
                    Target = expression,
                    Name = name,
                    NullConditional = false,
                    Line = expression.Line,
                    Column = expression.Column,
                };
            }
            else if (Match(ScriptTokenKind.QuestionDot))
            {
                string name = Expect(ScriptTokenKind.Identifier, "expected a member name").Text;
                expression = new ScriptMemberExpression
                {
                    Target = expression,
                    Name = name,
                    NullConditional = true,
                    Line = expression.Line,
                    Column = expression.Column,
                };
            }
            else if (Match(ScriptTokenKind.OpenParen))
            {
                expression = new ScriptInvocationExpression
                {
                    Target = expression,
                    Arguments = ParseArguments(),
                    Line = expression.Line,
                    Column = expression.Column,
                };
            }
            else if (Match(ScriptTokenKind.OpenBracket))
            {
                ScriptExpression index = ParseExpression();
                Expect(ScriptTokenKind.CloseBracket, "expected ']'");
                expression = new ScriptIndexExpression
                {
                    Target = expression,
                    Index = index,
                    Line = expression.Line,
                    Column = expression.Column,
                };
            }
            else if (Match(ScriptTokenKind.Bang))
            {
                // Null-forgiving is a no-op in the interpreter.
            }
            else
            {
                return expression;
            }
        }
    }

    private IReadOnlyList<ScriptExpression> ParseArguments()
    {
        List<ScriptExpression> arguments = [];

        if (Match(ScriptTokenKind.CloseParen))
        {
            return arguments;
        }

        while (true)
        {
            arguments.Add(ParseExpression());

            if (Match(ScriptTokenKind.CloseParen))
            {
                return arguments;
            }

            Expect(ScriptTokenKind.Comma, "expected ',' between arguments");
        }
    }

    private ScriptExpression ParsePrimary()
    {
        ScriptToken token = Current;

        switch (token.Kind)
        {
            case ScriptTokenKind.Integer:
                Advance();
                return new ScriptLiteralExpression
                {
                    Value = ScriptValue.FromObject((int)token.Integer),
                    Line = token.Line,
                    Column = token.Column,
                };
            case ScriptTokenKind.Long:
                Advance();
                return new ScriptLiteralExpression
                {
                    Value = ScriptValue.FromObject(token.Integer),
                    Line = token.Line,
                    Column = token.Column,
                };
            case ScriptTokenKind.Double:
                Advance();
                return new ScriptLiteralExpression
                {
                    Value = ScriptValue.FromObject(token.Double),
                    Line = token.Line,
                    Column = token.Column,
                };
            case ScriptTokenKind.String:
                Advance();
                return new ScriptLiteralExpression
                {
                    Value = ScriptValue.FromObject(token.Text),
                    Line = token.Line,
                    Column = token.Column,
                };
            case ScriptTokenKind.Char:
                Advance();
                return new ScriptLiteralExpression
                {
                    Value = ScriptValue.FromObject(token.Character),
                    Line = token.Line,
                    Column = token.Column,
                };
            case ScriptTokenKind.OpenParen:
                {
                    Advance();
                    ScriptExpression inner = ParseExpression();
                    Expect(ScriptTokenKind.CloseParen, "expected ')'");
                    return inner;
                }
            case ScriptTokenKind.Identifier:
                if (string.Equals(token.Text, "new", StringComparison.Ordinal))
                {
                    return ParseNew();
                }

                Advance();

                if (string.Equals(token.Text, "true", StringComparison.Ordinal))
                {
                    return new ScriptLiteralExpression
                    {
                        Value = ScriptValue.FromObject(true),
                        Line = token.Line,
                        Column = token.Column,
                    };
                }

                if (string.Equals(token.Text, "false", StringComparison.Ordinal))
                {
                    return new ScriptLiteralExpression
                    {
                        Value = ScriptValue.FromObject(false),
                        Line = token.Line,
                        Column = token.Column,
                    };
                }

                if (string.Equals(token.Text, "null", StringComparison.Ordinal))
                {
                    return new ScriptLiteralExpression
                    {
                        Value = ScriptValue.Null,
                        Line = token.Line,
                        Column = token.Column,
                    };
                }

                return new ScriptIdentifierExpression
                {
                    Name = token.Text,
                    Line = token.Line,
                    Column = token.Column,
                };
            default:
                throw Error(token, "expected an expression");
        }
    }

    private ScriptExpression ParseNew()
    {
        ScriptToken keyword = Advance();
        ScriptToken name = Expect(ScriptTokenKind.Identifier, "expected a type after 'new'");
        List<string> typeArguments = [];

        if (Match(ScriptTokenKind.Less))
        {
            while (true)
            {
                typeArguments.Add(Expect(ScriptTokenKind.Identifier, "expected a type argument").Text);

                if (Match(ScriptTokenKind.Greater))
                {
                    break;
                }

                Expect(ScriptTokenKind.Comma, "expected ',' between type arguments");
            }
        }

        List<ScriptExpression> arguments = [];

        if (Match(ScriptTokenKind.OpenParen))
        {
            arguments = [.. ParseArguments()];
        }

        List<ScriptInitializer> initializers = [];

        if (Match(ScriptTokenKind.OpenBrace))
        {
            while (!Check(ScriptTokenKind.CloseBrace))
            {
                string member = Expect(ScriptTokenKind.Identifier, "expected an initializer member").Text;
                Expect(ScriptTokenKind.Assign, "expected '=' in the object initializer");
                initializers.Add(new ScriptInitializer(member, ParseExpression()));

                if (!Match(ScriptTokenKind.Comma))
                {
                    break;
                }
            }

            Expect(ScriptTokenKind.CloseBrace, "expected '}' after the object initializer");
        }

        return new ScriptNewExpression
        {
            TypeName = name.Text,
            TypeArguments = typeArguments,
            Arguments = arguments,
            Initializers = initializers,
            Line = keyword.Line,
            Column = keyword.Column,
        };
    }

    private static ScriptBinaryExpression Binary(ScriptExpression left, ScriptTokenKind kind, ScriptExpression right) =>
        new()
        {
            Operator = kind,
            Left = left,
            Right = right,
            Line = left.Line,
            Column = left.Column,
        };

    private static ScriptUnaryExpression Unary(ScriptTokenKind kind, ScriptExpression operand) =>
        new()
        {
            Operator = kind,
            Operand = operand,
            Line = operand.Line,
            Column = operand.Column,
        };

    private static ScriptParseException Error(ScriptToken token, string message) =>
        new(token.Line, token.Column, message);
}
