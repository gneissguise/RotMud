namespace RotMud.Server.Scripting;

/// <summary>Registers the primitive and collection type names the parser accepts.</summary>
internal static class PrimitiveRegistry
{
    public static void Register(MemberRegistry registry)
    {
        registry.RegisterType(typeof(int), "int");
        registry.RegisterType(typeof(long), "long");
        registry.RegisterType(typeof(short), "short");
        registry.RegisterType(typeof(byte), "byte");
        registry.RegisterType(typeof(ushort), "ushort");
        registry.RegisterType(typeof(uint), "uint");
        registry.RegisterType(typeof(ulong), "ulong");
        registry.RegisterType(typeof(double), "double");
        registry.RegisterType(typeof(float), "float");
        registry.RegisterType(typeof(decimal), "decimal");
        registry.RegisterType(typeof(string), "string");
        registry.RegisterType(typeof(bool), "bool");
        registry.RegisterType(typeof(char), "char");
        registry.RegisterType(typeof(object), "object");
        registry.RegisterType(typeof(ScriptList), "List");
        registry.RegisterType(typeof(ScriptDictionary), "Dictionary");
        registry.RegisterType(typeof(ScriptSet), "HashSet");
    }
}
