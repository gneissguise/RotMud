using System.Globalization;
using System.Text;

namespace RotMud.Server.Scripting;

/// <summary>Reads one property from a domain object.</summary>
/// <param name="target">Object to read.</param>
public delegate ScriptValue ScriptGetter(object target);

/// <summary>Writes one property on a domain object.</summary>
/// <param name="target">Object to write.</param>
/// <param name="value">New value.</param>
public delegate void ScriptSetter(object target, ScriptValue value);

/// <summary>Calls one method on a domain object or type.</summary>
/// <param name="target">Instance, or null for a static method.</param>
/// <param name="arguments">Converted arguments.</param>
public delegate ScriptValue ScriptMethod(object? target, ScriptValue[] arguments);

/// <summary>Creates one domain object.</summary>
/// <param name="arguments">Converted arguments.</param>
public delegate object? ScriptConstructor(ScriptValue[] arguments);

/// <summary>
/// The reflection-free member surface the interpreter can reach.
/// </summary>
/// <remarks>
/// The generated half of this registry is produced at build time from the compiled domain
/// assemblies. The runtime never asks the CLR for a property or method by name, so the linker
/// preserves a static reference to every member the language may call.
/// </remarks>
public sealed partial class MemberRegistry
{
    private readonly Dictionary<string, Type> _typeNames = new(StringComparer.Ordinal);
    private readonly Dictionary<Type, TypeEntry> _entries = [];

    /// <summary>The registry every session uses.</summary>
    public static MemberRegistry Default { get; } = CreateDefault();

    private static MemberRegistry CreateDefault()
    {
        MemberRegistry registry = new();
        PrimitiveRegistry.Register(registry);
        DomainViews.Register(registry);
        GeneratedRegistry.Register(registry);
        return registry;
    }

    /// <summary>Whether a name resolves to a registered type.</summary>
    public bool IsTypeName(string name) => _typeNames.ContainsKey(name);

    /// <summary>Resolves a type name.</summary>
    public bool TryResolveType(string name, out Type type) => _typeNames.TryGetValue(name, out type!);

    /// <summary>Registers a type name.</summary>
    public void RegisterType(Type type, string name)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        _typeNames[name] = type;
        _ = Entry(type);
    }

    /// <summary>Registers an instance property.</summary>
    public void RegisterProperty(Type type, string name, ScriptGetter getter, ScriptSetter? setter = null)
    {
        Entry(type).Properties[name] = (getter, setter);
    }

    /// <summary>Registers an instance method.</summary>
    public void RegisterMethod(Type type, string name, ScriptMethod method)
    {
        TypeEntry entry = Entry(type);

        if (!entry.Methods.TryGetValue(name, out List<ScriptMethod>? methods))
        {
            methods = [];
            entry.Methods[name] = methods;
        }

        methods.Add(method);
    }

    /// <summary>Registers a static property or field.</summary>
    public void RegisterStaticProperty(Type type, string name, Func<ScriptValue> getter, Action<ScriptValue>? setter = null)
    {
        Entry(type).StaticProperties[name] = (getter, setter);
    }

    /// <summary>Registers a static method.</summary>
    public void RegisterStaticMethod(Type type, string name, ScriptMethod method)
    {
        TypeEntry entry = Entry(type);

        if (!entry.StaticMethods.TryGetValue(name, out List<ScriptMethod>? methods))
        {
            methods = [];
            entry.StaticMethods[name] = methods;
        }

        methods.Add(method);
    }

    /// <summary>Registers a constructor.</summary>
    public void RegisterConstructor(Type type, ScriptConstructor constructor) =>
        Entry(type).Constructors.Add(constructor);

    /// <summary>Registers an enum and its members.</summary>
    public void RegisterEnum(Type type, bool isFlags, IReadOnlyList<(string Name, long Value)> members)
    {
        TypeEntry entry = Entry(type);
        entry.IsEnum = true;
        entry.IsFlags = isFlags;

        foreach ((string name, long value) in members)
        {
            entry.EnumValues[name] = value;
            entry.EnumNames[value] = name;
        }
    }

    /// <summary>Looks up an instance property.</summary>
    public bool TryGetProperty(Type type, string name, out ScriptGetter getter, out ScriptSetter? setter)
    {
        getter = null!;
        setter = null;

        if (_entries.TryGetValue(type, out TypeEntry? entry)
            && entry.Properties.TryGetValue(name, out (ScriptGetter Getter, ScriptSetter? Setter) accessor))
        {
            getter = accessor.Getter;
            setter = accessor.Setter;
            return true;
        }

        return false;
    }

    /// <summary>Looks up instance methods by name.</summary>
    public bool TryGetMethods(Type type, string name, out IReadOnlyList<ScriptMethod> methods)
    {
        methods = [];

        if (_entries.TryGetValue(type, out TypeEntry? entry)
            && entry.Methods.TryGetValue(name, out List<ScriptMethod>? found))
        {
            methods = found;
            return true;
        }

        return false;
    }

    /// <summary>Looks up a static property or field.</summary>
    public bool TryGetStaticProperty(
        Type type,
        string name,
        out Func<ScriptValue> getter,
        out Action<ScriptValue>? setter)
    {
        getter = null!;
        setter = null;

        if (_entries.TryGetValue(type, out TypeEntry? entry)
            && entry.StaticProperties.TryGetValue(name, out (Func<ScriptValue> Getter, Action<ScriptValue>? Setter) accessor))
        {
            getter = accessor.Getter;
            setter = accessor.Setter;
            return true;
        }

        return false;
    }

    /// <summary>Looks up static methods by name.</summary>
    public bool TryGetStaticMethods(Type type, string name, out IReadOnlyList<ScriptMethod> methods)
    {
        methods = [];

        if (_entries.TryGetValue(type, out TypeEntry? entry)
            && entry.StaticMethods.TryGetValue(name, out List<ScriptMethod>? found))
        {
            methods = found;
            return true;
        }

        return false;
    }

    /// <summary>Looks up constructors.</summary>
    public bool TryGetConstructors(Type type, out IReadOnlyList<ScriptConstructor> constructors)
    {
        constructors = [];

        if (_entries.TryGetValue(type, out TypeEntry? entry))
        {
            constructors = entry.Constructors;
            return constructors.Count > 0;
        }

        return false;
    }

    /// <summary>Looks up an enum member.</summary>
    public bool TryGetEnumValue(Type type, string name, out long value)
    {
        value = 0;

        return _entries.TryGetValue(type, out TypeEntry? entry)
            && entry.EnumValues.TryGetValue(name, out value);
    }

    /// <summary>Formats an enum value, including combinations of flags.</summary>
    public string FormatEnum(Type type, long value)
    {
        if (!_entries.TryGetValue(type, out TypeEntry? entry) || !entry.IsEnum)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }

        if (entry.EnumNames.TryGetValue(value, out string? exact))
        {
            return exact;
        }

        if (!entry.IsFlags)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }

        long remaining = value;
        StringBuilder text = new();

        foreach ((string name, long member) in entry.EnumValues)
        {
            if (member == 0 || (remaining & member) != member)
            {
                continue;
            }

            if (text.Length > 0)
            {
                text.Append(", ");
            }

            text.Append(name);
            remaining &= ~member;
        }

        if (remaining != 0)
        {
            if (text.Length > 0)
            {
                text.Append(", ");
            }

            text.Append(remaining.ToString(CultureInfo.InvariantCulture));
        }

        return text.Length == 0 ? "0" : text.ToString();
    }

    private TypeEntry Entry(Type type)
    {
        if (!_entries.TryGetValue(type, out TypeEntry? entry))
        {
            entry = new TypeEntry();
            _entries[type] = entry;
        }

        return entry;
    }

    private sealed class TypeEntry
    {
        public Dictionary<string, (ScriptGetter Getter, ScriptSetter? Setter)> Properties { get; } =
            new(StringComparer.Ordinal);

        public Dictionary<string, List<ScriptMethod>> Methods { get; } = new(StringComparer.Ordinal);

        public Dictionary<string, (Func<ScriptValue> Getter, Action<ScriptValue>? Setter)> StaticProperties { get; } =
            new(StringComparer.Ordinal);

        public Dictionary<string, List<ScriptMethod>> StaticMethods { get; } = new(StringComparer.Ordinal);

        public List<ScriptConstructor> Constructors { get; } = [];

        public Dictionary<string, long> EnumValues { get; } = new(StringComparer.Ordinal);

        public Dictionary<long, string> EnumNames { get; } = [];

        public bool IsEnum { get; set; }

        public bool IsFlags { get; set; }
    }
}
