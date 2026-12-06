using RotMud.Core.Domain;

namespace RotMud.Server.Security;

/// <summary>
/// The development account name the game reserves for an operator.
/// </summary>
/// <remarks>
/// The JIT REPL that used to open a transient Implementor under this name is gone. The name stays
/// reserved because a deployment may still have an operator who expects it to exist, and a player
/// must never be able to take it.
/// </remarks>
public static class DevelopmentAdmin
{
    /// <summary>The name the account answers to.</summary>
    public const string Name = "admin";

    /// <summary>The rank the account would hold.</summary>
    public const int Level = Levels.Implementor;
}
