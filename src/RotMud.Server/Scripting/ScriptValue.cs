using System.Collections;
using System.Globalization;

namespace RotMud.Server.Scripting;

/// <summary>The kind of value a scripting submission produced.</summary>
public enum ScriptValueKind
{
    /// <summary>No value.</summary>
    Null,

    /// <summary>A boolean.</summary>
    Bool,

    /// <summary>A 32-bit signed integer.</summary>
    Int,

    /// <summary>A 64-bit signed integer.</summary>
    Long,

    /// <summary>A floating-point number.</summary>
    Double,

    /// <summary>A string.</summary>
    String,

    /// <summary>A character.</summary>
    Char,

    /// <summary>An enum member or a combination of flags.</summary>
    Enum,

    /// <summary>A reference to a domain object.</summary>
    Object,

    /// <summary>A mutable list.</summary>
    List,

    /// <summary>A mutable dictionary.</summary>
    Dictionary,

    /// <summary>A mutable set.</summary>
    Set,
}

/// <summary>One value on the interpreter stack.</summary>
/// <remarks>
/// The interpreter runs on the operator path, not the game hot path, so a small value type that
/// boxes scalars is the right trade: it keeps the evaluator readable without reflection or
/// dynamic dispatch.
/// </remarks>
public readonly struct ScriptValue : IEquatable<ScriptValue>
{
    private readonly object? _box;

    private ScriptValue(ScriptValueKind kind, object? box, Type? enumType = null)
    {
        Kind = kind;
        _box = box;
        EnumType = enumType;
    }

    /// <summary>The kind of value.</summary>
    public ScriptValueKind Kind { get; }

    /// <summary>The enum type, when <see cref="Kind"/> is <see cref="ScriptValueKind.Enum"/>.</summary>
    public Type? EnumType { get; }

    /// <summary>No value.</summary>
    public static ScriptValue Null => default;

    /// <summary>True when the value is null.</summary>
    public bool IsNull => Kind == ScriptValueKind.Null;

    /// <summary>The boxed value, or null.</summary>
    public object? Box => _box;

    /// <summary>Creates a value from a runtime object.</summary>
    /// <param name="value">Object to wrap.</param>
    public static ScriptValue FromObject(object? value)
    {
        switch (value)
        {
            case null:
                return Null;
            case ScriptValue scripted:
                return scripted;
            case bool flag:
                return new ScriptValue(ScriptValueKind.Bool, flag);
            case string text:
                return new ScriptValue(ScriptValueKind.String, text);
            case char letter:
                return new ScriptValue(ScriptValueKind.Char, letter);
            case Enum member:
                {
                    Type enumType = member.GetType();
                    Type underlying = Enum.GetUnderlyingType(enumType);
                    long bits = underlying == typeof(ulong)
                        ? unchecked((long)Convert.ToUInt64(member, CultureInfo.InvariantCulture))
                        : Convert.ToInt64(member, CultureInfo.InvariantCulture);

                    return new ScriptValue(ScriptValueKind.Enum, bits, enumType);
                }
            case int number:
                return new ScriptValue(ScriptValueKind.Int, number);
            case long number:
                return new ScriptValue(ScriptValueKind.Long, number);
            case short or byte or sbyte or ushort or uint:
                return new ScriptValue(ScriptValueKind.Int, Convert.ToInt32(value, CultureInfo.InvariantCulture));
            case float or double or decimal:
                return new ScriptValue(ScriptValueKind.Double, Convert.ToDouble(value, CultureInfo.InvariantCulture));
            case ScriptList list:
                return new ScriptValue(ScriptValueKind.List, list);
            case ScriptDictionary dictionary:
                return new ScriptValue(ScriptValueKind.Dictionary, dictionary);
            case ScriptSet set:
                return new ScriptValue(ScriptValueKind.Set, set);
            case IDictionary dictionary:
                {
                    ScriptDictionary wrapped = new();

                    foreach (DictionaryEntry entry in dictionary)
                    {
                        wrapped.Add(FromObject(entry.Key), FromObject(entry.Value));
                    }

                    return new ScriptValue(ScriptValueKind.Dictionary, wrapped);
                }
            case IEnumerable sequence:
                {
                    ScriptList wrapped = new();

                    foreach (object? item in sequence)
                    {
                        wrapped.Add(FromObject(item));
                    }

                    return new ScriptValue(ScriptValueKind.List, wrapped);
                }
            default:
                return new ScriptValue(ScriptValueKind.Object, value);
        }
    }

    /// <summary>Creates an enum value from a numeric value.</summary>
    /// <param name="type">Enum type.</param>
    /// <param name="value">Numeric value.</param>
    public static ScriptValue FromEnum(Type type, long value) =>
        new(ScriptValueKind.Enum, value, type);

    /// <summary>Creates a list value.</summary>
    public static ScriptValue FromList(ScriptList list) => new(ScriptValueKind.List, list);

    /// <summary>Creates a dictionary value.</summary>
    public static ScriptValue FromDictionary(ScriptDictionary dictionary) =>
        new(ScriptValueKind.Dictionary, dictionary);

    /// <summary>Creates a set value.</summary>
    public static ScriptValue FromSet(ScriptSet set) => new(ScriptValueKind.Set, set);

    /// <summary>Reads the value as a boolean.</summary>
    public bool AsBool() => Kind switch
    {
        ScriptValueKind.Bool => (bool)_box!,
        _ => throw new ScriptRuntimeException("Expected a boolean, found " + KindName + "."),
    };

    /// <summary>Reads the value as a 64-bit integer.</summary>
    public long AsInt64() => Kind switch
    {
        ScriptValueKind.Int => (int)_box!,
        ScriptValueKind.Long => (long)_box!,
        ScriptValueKind.Enum => (long)_box!,
        ScriptValueKind.Char => (char)_box!,
        _ => throw new ScriptRuntimeException("Expected an integer, found " + KindName + "."),
    };

    /// <summary>Reads the value as a 32-bit integer.</summary>
    public int AsInt32() => checked((int)AsInt64());

    /// <summary>Reads the value as a double.</summary>
    public double AsDouble() => Kind switch
    {
        ScriptValueKind.Int => (int)_box!,
        ScriptValueKind.Long => (long)_box!,
        ScriptValueKind.Double => (double)_box!,
        ScriptValueKind.Char => (char)_box!,
        _ => throw new ScriptRuntimeException("Expected a number, found " + KindName + "."),
    };

    /// <summary>Reads the value as a string.</summary>
    public string AsString() => Kind switch
    {
        ScriptValueKind.String => (string)_box!,
        ScriptValueKind.Char => ((char)_box!).ToString(),
        _ => throw new ScriptRuntimeException("Expected a string, found " + KindName + "."),
    };

    /// <summary>Reads the value as a character.</summary>
    public char AsChar() => Kind switch
    {
        ScriptValueKind.Char => (char)_box!,
        ScriptValueKind.String when ((string)_box!).Length == 1 => ((string)_box!)[0],
        _ => throw new ScriptRuntimeException("Expected a character, found " + KindName + "."),
    };

    /// <summary>Reads the value as an object of the requested type.</summary>
    /// <typeparam name="T">Requested type.</typeparam>
    public T To<T>() => (T)ToObject(typeof(T))!;

    /// <summary>Converts the value to a target type.</summary>
    /// <param name="target">Target type.</param>
    public object? ToObject(Type target)
    {
        Type effective = Nullable.GetUnderlyingType(target) ?? target;

        if (effective == typeof(object))
        {
            return _box;
        }

        if (IsNull)
        {
            if (!effective.IsValueType)
            {
                return null;
            }

            throw new ScriptRuntimeException("Cannot convert null to " + effective.Name + ".");
        }

        if (effective == typeof(string))
        {
            return AsString();
        }

        if (effective == typeof(bool))
        {
            return AsBool();
        }

        if (effective == typeof(char))
        {
            return AsChar();
        }

        if (effective == typeof(int))
        {
            return AsInt32();
        }

        if (effective == typeof(long))
        {
            return AsInt64();
        }

        if (effective == typeof(short))
        {
            return checked((short)AsInt64());
        }

        if (effective == typeof(byte))
        {
            return checked((byte)AsInt64());
        }

        if (effective == typeof(sbyte))
        {
            return checked((sbyte)AsInt64());
        }

        if (effective == typeof(ushort))
        {
            return checked((ushort)AsInt64());
        }

        if (effective == typeof(uint))
        {
            return checked((uint)AsInt64());
        }

        if (effective == typeof(ulong))
        {
            return checked((ulong)AsInt64());
        }

        if (effective == typeof(double))
        {
            return AsDouble();
        }

        if (effective == typeof(float))
        {
            return checked((float)AsDouble());
        }

        if (effective == typeof(decimal))
        {
            return checked((decimal)AsDouble());
        }

        if (effective.IsEnum)
        {
            long numeric = Kind == ScriptValueKind.Enum
                ? (long)_box!
                : AsInt64();
            Type underlying = Enum.GetUnderlyingType(effective);

            return underlying == typeof(ulong)
                ? Enum.ToObject(effective, unchecked((ulong)numeric))
                : Enum.ToObject(effective, numeric);
        }

        if (_box is not null && effective.IsInstanceOfType(_box))
        {
            return _box;
        }

        throw new ScriptRuntimeException(
            "Cannot convert " + KindName + " to " + effective.Name + ".");
    }

    /// <summary>Compares two values with the scripting equality rules.</summary>
    public bool Equals(ScriptValue other)
    {
        if (IsNull || other.IsNull)
        {
            return IsNull && other.IsNull;
        }

        if (IsNumeric(this) && IsNumeric(other))
        {
            return AsDouble().Equals(other.AsDouble());
        }

        if (Kind == ScriptValueKind.String || other.Kind == ScriptValueKind.String)
        {
            return Kind == other.Kind && AsString() == other.AsString();
        }

        if (Kind == ScriptValueKind.Enum || other.Kind == ScriptValueKind.Enum)
        {
            return Kind == other.Kind
                && EnumType == other.EnumType
                && AsInt64() == other.AsInt64();
        }

        return Equals(_box, other._box);
    }

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is ScriptValue other && Equals(other);

    /// <summary>Compares two values with the same rule as <see cref="Equals(ScriptValue)"/>.</summary>
    public static bool operator ==(ScriptValue left, ScriptValue right) => left.Equals(right);

    /// <summary>Compares two values with the same rule as <see cref="Equals(ScriptValue)"/>.</summary>
    public static bool operator !=(ScriptValue left, ScriptValue right) => !left.Equals(right);

    /// <inheritdoc/>
    public override int GetHashCode() => _box?.GetHashCode() ?? 0;

    /// <summary>The kind's display name.</summary>
    public string KindName => Kind switch
    {
        ScriptValueKind.Null => "null",
        ScriptValueKind.Bool => "bool",
        ScriptValueKind.Int => "int",
        ScriptValueKind.Long => "long",
        ScriptValueKind.Double => "double",
        ScriptValueKind.String => "string",
        ScriptValueKind.Char => "char",
        ScriptValueKind.Enum => EnumType?.Name ?? "enum",
        ScriptValueKind.Object => _box?.GetType().Name ?? "object",
        ScriptValueKind.List => "list",
        ScriptValueKind.Dictionary => "dictionary",
        ScriptValueKind.Set => "set",
        _ => "value",
    };

    private static bool IsNumeric(ScriptValue value) =>
        value.Kind is ScriptValueKind.Int or ScriptValueKind.Long or ScriptValueKind.Double;
}
