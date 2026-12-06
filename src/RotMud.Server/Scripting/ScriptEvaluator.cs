using System.Globalization;
using RotMud.Core.Domain;

namespace RotMud.Server.Scripting;

/// <summary>The ambient names a submission can read.</summary>
/// <param name="World">The live world the session evaluates against.</param>
/// <param name="Self">The operator's character, when the session has one.</param>
/// <param name="Announce">Sink for <c>Announce</c>, or null to join the session output.</param>
public sealed record ScriptGlobals(MudWorld World, Character? Self, Action<string>? Announce);

/// <summary>The result of one evaluation.</summary>
/// <param name="Value">The last top-level expression value.</param>
/// <param name="HasValue">Whether the submission produced a value to print.</param>
public readonly record struct ScriptExecutionResult(ScriptValue Value, bool HasValue);

/// <summary>Tree-walking evaluator for the AOT admin language.</summary>
public sealed class ScriptEvaluator
{
    /// <summary>How many evaluation steps one submission may take.</summary>
    public const int MaxSteps = 1_000_000;

    private readonly MemberRegistry _registry;
    private readonly ScriptGlobals _globals;
    private readonly Dictionary<string, ScriptValue> _variables;
    private int _steps;

    /// <summary>Creates an evaluator.</summary>
    /// <param name="registry">Type and member registry.</param>
    /// <param name="globals">Ambient names.</param>
    /// <param name="variables">Session variables, mutated in place.</param>
    public ScriptEvaluator(
        MemberRegistry registry,
        ScriptGlobals globals,
        Dictionary<string, ScriptValue> variables)
    {
        _registry = registry;
        _globals = globals;
        _variables = variables;
    }

    /// <summary>Runs a parsed program.</summary>
    /// <param name="program">Parsed submission.</param>
    public ScriptExecutionResult Execute(ScriptProgram program)
    {
        ScriptValue last = ScriptValue.Null;
        bool hasValue = false;

        foreach (ScriptStatement statement in program.Statements)
        {
            Step();

            if (statement is ScriptExpressionStatement { PrintValue: true } printed)
            {
                last = Evaluate(printed.Expression);
                hasValue = true;
            }
            else
            {
                ExecuteStatement(statement);
            }
        }

        return new ScriptExecutionResult(last, hasValue);
    }

    private void ExecuteStatement(ScriptStatement statement)
    {
        Step();

        switch (statement)
        {
            case ScriptBlock block:
                foreach (ScriptStatement inner in block.Statements)
                {
                    ExecuteStatement(inner);
                }

                return;
            case ScriptExpressionStatement expression:
                _ = Evaluate(expression.Expression);
                return;
            case ScriptDeclaration declaration:
                Declaration(declaration);
                return;
            case ScriptAssignment assignment:
                Assignment(assignment);
                return;
            case ScriptIf branch:
                if (Evaluate(branch.Condition).AsBool())
                {
                    ExecuteStatement(branch.Then);
                }
                else if (branch.Else is not null)
                {
                    ExecuteStatement(branch.Else);
                }

                return;
            case ScriptForEach loop:
                ForEach(loop);
                return;
            default:
                throw new ScriptRuntimeException("Unsupported statement.");
        }
    }

    private void Declaration(ScriptDeclaration declaration)
    {
        ScriptValue value = declaration.Initializer is null
            ? ScriptValue.Null
            : Evaluate(declaration.Initializer);

        if (declaration.DeclaredType is not null)
        {
            value = Convert(value, declaration.DeclaredType);
        }

        _variables[declaration.Name] = value;
    }

    private void ForEach(ScriptForEach loop)
    {
        ScriptValue source = Evaluate(loop.Source);

        if (source.Kind == ScriptValueKind.String)
        {
            foreach (char letter in (string)source.Box!)
            {
                Step();
                ScriptValue item = ScriptValue.FromObject(letter);
                _variables[loop.Name] = loop.DeclaredType is null ? item : Convert(item, loop.DeclaredType);
                ExecuteStatement(loop.Body);
            }

            return;
        }

        IEnumerable<ScriptValue> items = source.Kind switch
        {
            ScriptValueKind.List => (ScriptList)source.Box!,
            ScriptValueKind.Set => (ScriptSet)source.Box!,
            ScriptValueKind.Dictionary => ((ScriptDictionary)source.Box!).Keys,
            _ => throw new ScriptRuntimeException("Cannot iterate over " + source.KindName + "."),
        };

        foreach (ScriptValue item in items)
        {
            Step();

            ScriptValue value = loop.DeclaredType is null ? item : Convert(item, loop.DeclaredType);
            _variables[loop.Name] = value;
            ExecuteStatement(loop.Body);
        }
    }

    private ScriptValue Evaluate(ScriptExpression expression)
    {
        Step();

        return expression switch
        {
            ScriptLiteralExpression literal => literal.Value,
            ScriptIdentifierExpression identifier => Identify(identifier),
            ScriptMemberExpression member => Member(member),
            ScriptInvocationExpression invocation => Invoke(invocation),
            ScriptIndexExpression index => Index(index),
            ScriptNewExpression created => New(created),
            ScriptUnaryExpression unary => Unary(unary),
            ScriptBinaryExpression binary => Binary(binary),
            ScriptConditionalExpression conditional => Evaluate(conditional.Condition).AsBool()
                ? Evaluate(conditional.WhenTrue)
                : Evaluate(conditional.WhenFalse),
            ScriptCastExpression cast => Convert(Evaluate(cast.Operand), cast.Target),
            ScriptIsNullExpression test => ScriptValue.FromObject(
                test.Negated ? !Evaluate(test.Operand).IsNull : Evaluate(test.Operand).IsNull),
            _ => throw new ScriptRuntimeException("Unsupported expression."),
        };
    }

    private ScriptValue Identify(ScriptIdentifierExpression identifier)
    {
        if (_variables.TryGetValue(identifier.Name, out ScriptValue value))
        {
            return value;
        }

        if (string.Equals(identifier.Name, "World", StringComparison.Ordinal))
        {
            return ScriptValue.FromObject(_globals.World);
        }

        if (string.Equals(identifier.Name, "Self", StringComparison.Ordinal))
        {
            return ScriptValue.FromObject(_globals.Self);
        }

        if (_registry.IsTypeName(identifier.Name))
        {
            throw new ScriptRuntimeException("'" + identifier.Name + "' is a type, not a value.");
        }

        throw new ScriptRuntimeException("Unknown name '" + identifier.Name + "'.");
    }

    private ScriptValue Member(ScriptMemberExpression member)
    {
        if (member.Target is ScriptIdentifierExpression identifier
            && _registry.TryResolveType(identifier.Name, out Type? staticType))
        {
            if (staticType.IsEnum && _registry.TryGetEnumValue(staticType, member.Name, out long enumValue))
            {
                return ScriptValue.FromEnum(staticType, enumValue);
            }

            if (_registry.TryGetStaticProperty(staticType, member.Name, out Func<ScriptValue>? getter, out _))
            {
                return getter();
            }

            throw new ScriptRuntimeException(
                staticType.Name + " has no static member '" + member.Name + "'.");
        }

        ScriptValue target = Evaluate(member.Target);

        if (target.IsNull)
        {
            if (member.NullConditional)
            {
                return ScriptValue.Null;
            }

            throw new ScriptRuntimeException("Cannot read '" + member.Name + "' from null.");
        }

        return ReadMember(target, member.Name);
    }

    private ScriptValue ReadMember(ScriptValue target, string name)
    {
        switch (target.Kind)
        {
            case ScriptValueKind.List:
                return name switch
                {
                    "Count" or "Length" => ScriptValue.FromObject(((ScriptList)target.Box!).Count),
                    _ => throw new ScriptRuntimeException("List has no member '" + name + "'."),
                };
            case ScriptValueKind.Dictionary:
                {
                    ScriptDictionary dictionary = (ScriptDictionary)target.Box!;
                    return name switch
                    {
                        "Count" => ScriptValue.FromObject(dictionary.Count),
                        "Keys" => ScriptValue.FromObject(dictionary.Keys),
                        "Values" => ScriptValue.FromObject(dictionary.Values),
                        _ => throw new ScriptRuntimeException("Dictionary has no member '" + name + "'."),
                    };
                }
            case ScriptValueKind.Set:
                return name switch
                {
                    "Count" => ScriptValue.FromObject(((ScriptSet)target.Box!).Count),
                    _ => throw new ScriptRuntimeException("Set has no member '" + name + "'."),
                };
            case ScriptValueKind.String:
                return name switch
                {
                    "Length" => ScriptValue.FromObject(((string)target.Box!).Length),
                    _ => throw new ScriptRuntimeException("String has no member '" + name + "'."),
                };
            case ScriptValueKind.Object:
                {
                    object boxed = target.Box!;
                    Type type = boxed.GetType();

                    for (Type? current = type; current is not null; current = current.BaseType)
                    {
                        if (_registry.TryGetProperty(current, name, out ScriptGetter? getter, out _))
                        {
                            return getter(boxed);
                        }
                    }

                    throw new ScriptRuntimeException(type.Name + " has no member '" + name + "'.");
                }
            default:
                throw new ScriptRuntimeException(target.KindName + " has no member '" + name + "'.");
        }
    }

    private ScriptValue Invoke(ScriptInvocationExpression invocation)
    {
        ScriptValue[] arguments = new ScriptValue[invocation.Arguments.Count];

        for (int index = 0; index < arguments.Length; index++)
        {
            arguments[index] = Evaluate(invocation.Arguments[index]);
        }

        if (invocation.Target is ScriptMemberExpression member)
        {
            if (member.Target is ScriptIdentifierExpression identifier
                && _registry.TryResolveType(identifier.Name, out Type? staticType))
            {
                return InvokeStatic(staticType, member.Name, arguments);
            }

            ScriptValue target = Evaluate(member.Target);

            if (target.IsNull)
            {
                if (member.NullConditional)
                {
                    return ScriptValue.Null;
                }

                throw new ScriptRuntimeException("Cannot call '" + member.Name + "' on null.");
            }

            return InvokeInstance(target, member.Name, arguments);
        }

        if (invocation.Target is ScriptIdentifierExpression name)
        {
            if (string.Equals(name.Name, "Announce", StringComparison.Ordinal))
            {
                if (arguments.Length != 1)
                {
                    throw new ScriptRuntimeException("Announce expects one string.");
                }

                _globals.Announce?.Invoke(arguments[0].AsString());
                return ScriptValue.Null;
            }

            throw new ScriptRuntimeException("Unknown function '" + name.Name + "'.");
        }

        throw new ScriptRuntimeException("The expression is not callable.");
    }

    private ScriptValue InvokeInstance(ScriptValue target, string name, ScriptValue[] arguments)
    {
        try
        {
            switch (target.Kind)
            {
                case ScriptValueKind.List:
                    return InvokeList((ScriptList)target.Box!, name, arguments);
                case ScriptValueKind.Dictionary:
                    return InvokeDictionary((ScriptDictionary)target.Box!, name, arguments);
                case ScriptValueKind.Set:
                    return InvokeSet((ScriptSet)target.Box!, name, arguments);
                case ScriptValueKind.String:
                    return InvokeString((string)target.Box!, name, arguments);
                case ScriptValueKind.Enum:
                    return InvokeEnum(target, name, arguments);
                case ScriptValueKind.Object:
                    {
                        object boxed = target.Box!;
                        Type type = boxed.GetType();

                        for (Type? current = type; current is not null; current = current.BaseType)
                        {
                            if (_registry.TryGetMethods(current, name, out IReadOnlyList<ScriptMethod> methods))
                            {
                                return InvokeMethods(methods, boxed, arguments);
                            }
                        }

                        throw new ScriptRuntimeException(type.Name + " has no method '" + name + "'.");
                    }
                default:
                    throw new ScriptRuntimeException(target.KindName + " has no method '" + name + "'.");
            }
        }
        catch (ScriptRuntimeException)
        {
            throw;
        }
        catch (Exception failure)
        {
            throw new ScriptRuntimeException(failure.GetType().Name + ": " + failure.Message);
        }
    }

    private ScriptValue InvokeStatic(Type type, string name, ScriptValue[] arguments)
    {
        try
        {
            if (_registry.TryGetStaticMethods(type, name, out IReadOnlyList<ScriptMethod> methods))
            {
                return InvokeMethods(methods, null, arguments);
            }

            throw new ScriptRuntimeException(type.Name + " has no static method '" + name + "'.");
        }
        catch (ScriptRuntimeException)
        {
            throw;
        }
        catch (Exception failure)
        {
            throw new ScriptRuntimeException(failure.GetType().Name + ": " + failure.Message);
        }
    }

    private static ScriptValue InvokeMethods(
        IReadOnlyList<ScriptMethod> methods,
        object? target,
        ScriptValue[] arguments)
    {
        ScriptRuntimeException? last = null;

        foreach (ScriptMethod method in methods)
        {
            try
            {
                return method(target, arguments);
            }
            catch (ScriptRuntimeException failure)
            {
                last = failure;
            }
        }

        throw last ?? new ScriptRuntimeException("No overload accepted the arguments.");
    }

    private static ScriptValue InvokeList(ScriptList list, string name, ScriptValue[] arguments) => name switch
    {
        "Add" when arguments.Length == 1 => Add(list, arguments[0]),
        "Remove" when arguments.Length == 1 => ScriptValue.FromObject(list.Remove(arguments[0])),
        "Contains" when arguments.Length == 1 => ScriptValue.FromObject(list.Contains(arguments[0])),
        "Clear" when arguments.Length == 0 => Clear(list),
        _ => throw new ScriptRuntimeException("List has no method '" + name + "' with " + arguments.Length + " argument(s)."),
    };

    private static ScriptValue Add(ScriptList list, ScriptValue value)
    {
        list.Add(value);
        return ScriptValue.Null;
    }

    private static ScriptValue Clear(ScriptList list)
    {
        list.Clear();
        return ScriptValue.Null;
    }

    private static ScriptValue InvokeDictionary(ScriptDictionary dictionary, string name, ScriptValue[] arguments) => name switch
    {
        "Add" when arguments.Length == 2 => Add(dictionary, arguments[0], arguments[1]),
        "Remove" when arguments.Length == 1 => ScriptValue.FromObject(dictionary.Remove(arguments[0])),
        "ContainsKey" when arguments.Length == 1 => ScriptValue.FromObject(dictionary.ContainsKey(arguments[0])),
        "Clear" when arguments.Length == 0 => Clear(dictionary),
        _ => throw new ScriptRuntimeException("Dictionary has no method '" + name + "' with " + arguments.Length + " argument(s)."),
    };

    private static ScriptValue Add(ScriptDictionary dictionary, ScriptValue key, ScriptValue value)
    {
        dictionary.Add(key, value);
        return ScriptValue.Null;
    }

    private static ScriptValue Clear(ScriptDictionary dictionary)
    {
        dictionary.Clear();
        return ScriptValue.Null;
    }

    private static ScriptValue InvokeSet(ScriptSet set, string name, ScriptValue[] arguments) => name switch
    {
        "Add" when arguments.Length == 1 => Add(set, arguments[0]),
        "Remove" when arguments.Length == 1 => ScriptValue.FromObject(set.Remove(arguments[0])),
        "Contains" when arguments.Length == 1 => ScriptValue.FromObject(set.Contains(arguments[0])),
        "Clear" when arguments.Length == 0 => Clear(set),
        _ => throw new ScriptRuntimeException("Set has no method '" + name + "' with " + arguments.Length + " argument(s)."),
    };

    private static ScriptValue Add(ScriptSet set, ScriptValue value)
    {
        set.Add(value);
        return ScriptValue.Null;
    }

    private static ScriptValue Clear(ScriptSet set)
    {
        set.Clear();
        return ScriptValue.Null;
    }

    private static ScriptValue InvokeString(string text, string name, ScriptValue[] arguments) => name switch
    {
        "Contains" when arguments.Length == 1 => ScriptValue.FromObject(text.Contains(arguments[0].AsString(), StringComparison.Ordinal)),
        "StartsWith" when arguments.Length == 1 => ScriptValue.FromObject(text.StartsWith(arguments[0].AsString(), StringComparison.Ordinal)),
        "EndsWith" when arguments.Length == 1 => ScriptValue.FromObject(text.EndsWith(arguments[0].AsString(), StringComparison.Ordinal)),
        "ToUpperInvariant" when arguments.Length == 0 => ScriptValue.FromObject(text.ToUpperInvariant()),
        "ToLowerInvariant" when arguments.Length == 0 => ScriptValue.FromObject(text.ToLowerInvariant()),
        "Trim" when arguments.Length == 0 => ScriptValue.FromObject(text.Trim()),
        "Replace" when arguments.Length == 2 => ScriptValue.FromObject(
            text.Replace(arguments[0].AsString(), arguments[1].AsString(), StringComparison.Ordinal)),
        "Substring" when arguments.Length == 1 => ScriptValue.FromObject(text[arguments[0].AsInt32()..]),
        "Substring" when arguments.Length == 2 => ScriptValue.FromObject(
            text.Substring(arguments[0].AsInt32(), arguments[1].AsInt32())),
        "ToString" when arguments.Length == 0 => ScriptValue.FromObject(text),
        _ => throw new ScriptRuntimeException("String has no method '" + name + "' with " + arguments.Length + " argument(s)."),
    };

    private static ScriptValue InvokeEnum(ScriptValue target, string name, ScriptValue[] arguments) => name switch
    {
        "HasFlag" when arguments.Length == 1 => ScriptValue.FromObject(
            (target.AsInt64() & arguments[0].AsInt64()) == arguments[0].AsInt64()),
        "ToString" when arguments.Length == 0 => ScriptValue.FromObject(
            MemberRegistry.Default.FormatEnum(target.EnumType!, target.AsInt64())),
        _ => throw new ScriptRuntimeException("Enum has no method '" + name + "'."),
    };

    private ScriptValue Index(ScriptIndexExpression index)
    {
        ScriptValue target = Evaluate(index.Target);
        ScriptValue key = Evaluate(index.Index);

        return target.Kind switch
        {
            ScriptValueKind.List => ((ScriptList)target.Box!)[key.AsInt32()],
            ScriptValueKind.Dictionary => ((ScriptDictionary)target.Box!)[key],
            ScriptValueKind.String => ScriptValue.FromObject(((string)target.Box!)[key.AsInt32()]),
            _ => throw new ScriptRuntimeException("Cannot index " + target.KindName + "."),
        };
    }

    private ScriptValue New(ScriptNewExpression created)
    {
        string typeName = created.TypeName;

        if (string.Equals(typeName, "List", StringComparison.Ordinal))
        {
            return ScriptValue.FromList(new ScriptList());
        }

        if (string.Equals(typeName, "HashSet", StringComparison.Ordinal))
        {
            return ScriptValue.FromSet(new ScriptSet());
        }

        if (string.Equals(typeName, "Dictionary", StringComparison.Ordinal))
        {
            return ScriptValue.FromDictionary(new ScriptDictionary());
        }

        if (!_registry.TryResolveType(typeName, out Type type))
        {
            throw new ScriptRuntimeException("Unknown type '" + typeName + "'.");
        }

        ScriptValue[] arguments = new ScriptValue[created.Arguments.Count];

        for (int index = 0; index < arguments.Length; index++)
        {
            arguments[index] = Evaluate(created.Arguments[index]);
        }

        object? value = null;
        ScriptRuntimeException? last = null;

        if (_registry.TryGetConstructors(type, out IReadOnlyList<ScriptConstructor> constructors))
        {
            foreach (ScriptConstructor constructor in constructors)
            {
                try
                {
                    value = constructor(arguments);
                    break;
                }
                catch (ScriptRuntimeException failure)
                {
                    last = failure;
                }
            }
        }

        if (value is null)
        {
            throw last ?? new ScriptRuntimeException("No constructor accepted the arguments for " + type.Name + ".");
        }

        foreach (ScriptInitializer initializer in created.Initializers)
        {
            SetMember(value, initializer.Name, Evaluate(initializer.Value));
        }

        return ScriptValue.FromObject(value);
    }

    private void Assignment(ScriptAssignment assignment)
    {
        ScriptValue value = Evaluate(assignment.Value);

        if (assignment.Operator != ScriptTokenKind.Assign)
        {
            ScriptValue current = ReadTarget(assignment.Target);
            ScriptTokenKind binary = assignment.Operator switch
            {
                ScriptTokenKind.PlusAssign => ScriptTokenKind.Plus,
                ScriptTokenKind.MinusAssign => ScriptTokenKind.Minus,
                ScriptTokenKind.StarAssign => ScriptTokenKind.Star,
                ScriptTokenKind.SlashAssign => ScriptTokenKind.Slash,
                ScriptTokenKind.PercentAssign => ScriptTokenKind.Percent,
                ScriptTokenKind.AmpAssign => ScriptTokenKind.Amp,
                ScriptTokenKind.PipeAssign => ScriptTokenKind.Pipe,
                ScriptTokenKind.CaretAssign => ScriptTokenKind.Caret,
                ScriptTokenKind.ShlAssign => ScriptTokenKind.Shl,
                ScriptTokenKind.ShrAssign => ScriptTokenKind.Shr,
                _ => throw new ScriptRuntimeException("Unsupported assignment operator."),
            };

            value = ApplyBinary(binary, current, value);
        }

        WriteTarget(assignment.Target, value);
    }

    private ScriptValue ReadTarget(ScriptExpression target) => target switch
    {
        ScriptIdentifierExpression identifier when _variables.TryGetValue(identifier.Name, out ScriptValue value) => value,
        ScriptMemberExpression member => ReadMember(Evaluate(member.Target), member.Name),
        ScriptIndexExpression index => Index(index),
        _ => throw new ScriptRuntimeException("The assignment target is not readable."),
    };

    private void WriteTarget(ScriptExpression target, ScriptValue value)
    {
        switch (target)
        {
            case ScriptIdentifierExpression identifier:
                if (!_variables.ContainsKey(identifier.Name))
                {
                    throw new ScriptRuntimeException("Unknown variable '" + identifier.Name + "'.");
                }

                _variables[identifier.Name] = value;
                return;
            case ScriptMemberExpression member:
                {
                    ScriptValue owner = Evaluate(member.Target);

                    if (owner.Kind != ScriptValueKind.Object)
                    {
                        throw new ScriptRuntimeException("Cannot assign to a member of " + owner.KindName + ".");
                    }

                    SetMember(owner.Box!, member.Name, value);
                    return;
                }
            case ScriptIndexExpression index:
                {
                    ScriptValue owner = Evaluate(index.Target);

                    if (owner.Kind != ScriptValueKind.List)
                    {
                        throw new ScriptRuntimeException("Cannot assign through an index on " + owner.KindName + ".");
                    }

                    ((ScriptList)owner.Box!)[Evaluate(index.Index).AsInt32()] = value;
                    return;
                }
            default:
                throw new ScriptRuntimeException("The assignment target is not writable.");
        }
    }

    private void SetMember(object target, string name, ScriptValue value)
    {
        Type type = target.GetType();

        for (Type? current = type; current is not null; current = current.BaseType)
        {
            if (!_registry.TryGetProperty(current, name, out _, out ScriptSetter? setter))
            {
                continue;
            }

            if (setter is null)
            {
                throw new ScriptRuntimeException(current.Name + "." + name + " is read-only.");
            }

            setter(target, value);
            return;
        }

        throw new ScriptRuntimeException(type.Name + " has no member '" + name + "'.");
    }

    private ScriptValue Unary(ScriptUnaryExpression unary)
    {
        ScriptValue operand = Evaluate(unary.Operand);

        return unary.Operator switch
        {
            ScriptTokenKind.Bang => ScriptValue.FromObject(!operand.AsBool()),
            ScriptTokenKind.Plus => operand,
            ScriptTokenKind.Minus => Negate(operand),
            ScriptTokenKind.Tilde => Complement(operand),
            _ => throw new ScriptRuntimeException("Unsupported unary operator."),
        };
    }

    private static ScriptValue Negate(ScriptValue value) => value.Kind switch
    {
        ScriptValueKind.Double => ScriptValue.FromObject(-value.AsDouble()),
        _ => ScriptValue.FromObject(-value.AsInt64()),
    };

    private static ScriptValue Complement(ScriptValue value) =>
        value.Kind == ScriptValueKind.Enum
            ? ScriptValue.FromEnum(value.EnumType!, ~value.AsInt64())
            : ScriptValue.FromObject(~value.AsInt64());

    private ScriptValue Binary(ScriptBinaryExpression binary)
    {
        ScriptValue left = Evaluate(binary.Left);

        if (binary.Operator == ScriptTokenKind.AndAnd)
        {
            return ScriptValue.FromObject(left.AsBool() && Evaluate(binary.Right).AsBool());
        }

        if (binary.Operator == ScriptTokenKind.OrOr)
        {
            return ScriptValue.FromObject(left.AsBool() || Evaluate(binary.Right).AsBool());
        }

        if (binary.Operator == ScriptTokenKind.QuestionQuestion)
        {
            return left.IsNull ? Evaluate(binary.Right) : left;
        }

        return ApplyBinary(binary.Operator, left, Evaluate(binary.Right));
    }

    private static ScriptValue ApplyBinary(ScriptTokenKind kind, ScriptValue left, ScriptValue right)
    {
        switch (kind)
        {
            case ScriptTokenKind.EqualEqual:
                return ScriptValue.FromObject(left.Equals(right));
            case ScriptTokenKind.NotEqual:
                return ScriptValue.FromObject(!left.Equals(right));
            case ScriptTokenKind.Plus when left.Kind == ScriptValueKind.String || right.Kind == ScriptValueKind.String:
                return ScriptValue.FromObject(
                    ScriptRenderer.RenderInline(left) + ScriptRenderer.RenderInline(right));
            case ScriptTokenKind.Less or ScriptTokenKind.LessEqual or ScriptTokenKind.Greater or ScriptTokenKind.GreaterEqual:
                {
                    int comparison = left.Kind == ScriptValueKind.String && right.Kind == ScriptValueKind.String
                        ? string.CompareOrdinal(left.AsString(), right.AsString())
                        : left.AsDouble().CompareTo(right.AsDouble());

                    return ScriptValue.FromObject(kind switch
                    {
                        ScriptTokenKind.Less => comparison < 0,
                        ScriptTokenKind.LessEqual => comparison <= 0,
                        ScriptTokenKind.Greater => comparison > 0,
                        _ => comparison >= 0,
                    });
                }
            case ScriptTokenKind.Amp or ScriptTokenKind.Pipe or ScriptTokenKind.Caret:
                {
                    long bits = kind switch
                    {
                        ScriptTokenKind.Amp => left.AsInt64() & right.AsInt64(),
                        ScriptTokenKind.Pipe => left.AsInt64() | right.AsInt64(),
                        _ => left.AsInt64() ^ right.AsInt64(),
                    };

                    if (left.Kind == ScriptValueKind.Enum && right.Kind == ScriptValueKind.Enum && left.EnumType == right.EnumType)
                    {
                        return ScriptValue.FromEnum(left.EnumType!, bits);
                    }

                    return ScriptValue.FromObject(bits);
                }
            case ScriptTokenKind.Shl:
                return ScriptValue.FromObject(left.AsInt64() << (int)right.AsInt64());
            case ScriptTokenKind.Shr:
                return ScriptValue.FromObject(left.AsInt64() >> (int)right.AsInt64());
            default:
                return Arithmetic(kind, left, right);
        }
    }

    private static ScriptValue Arithmetic(ScriptTokenKind kind, ScriptValue left, ScriptValue right)
    {
        if (left.Kind == ScriptValueKind.Double || right.Kind == ScriptValueKind.Double)
        {
            double a = left.AsDouble();
            double b = right.AsDouble();

            return ScriptValue.FromObject(kind switch
            {
                ScriptTokenKind.Plus => a + b,
                ScriptTokenKind.Minus => a - b,
                ScriptTokenKind.Star => a * b,
                ScriptTokenKind.Slash => b == 0 ? throw new ScriptRuntimeException("Division by zero.") : a / b,
                ScriptTokenKind.Percent => b == 0 ? throw new ScriptRuntimeException("Division by zero.") : a % b,
                _ => throw new ScriptRuntimeException("Unsupported operator."),
            });
        }

        long integerLeft = left.AsInt64();
        long integerRight = right.AsInt64();

        long result = kind switch
        {
            ScriptTokenKind.Plus => integerLeft + integerRight,
            ScriptTokenKind.Minus => integerLeft - integerRight,
            ScriptTokenKind.Star => integerLeft * integerRight,
            ScriptTokenKind.Slash => integerRight == 0
                ? throw new ScriptRuntimeException("Division by zero.")
                : integerLeft / integerRight,
            ScriptTokenKind.Percent => integerRight == 0
                ? throw new ScriptRuntimeException("Division by zero.")
                : integerLeft % integerRight,
            _ => throw new ScriptRuntimeException("Unsupported operator."),
        };

        return left.Kind == ScriptValueKind.Int && right.Kind == ScriptValueKind.Int
            && result is >= int.MinValue and <= int.MaxValue
            ? ScriptValue.FromObject((int)result)
            : ScriptValue.FromObject(result);
    }

    private static ScriptValue Convert(ScriptValue value, Type target)
    {
        if (value.IsNull && !target.IsValueType)
        {
            return ScriptValue.Null;
        }

        return ScriptValue.FromObject(value.ToObject(target));
    }

    private void Step()
    {
        if (++_steps > MaxSteps)
        {
            throw new ScriptRuntimeException("The submission exceeded the step budget.");
        }
    }
}
