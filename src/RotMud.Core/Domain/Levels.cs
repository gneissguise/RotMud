namespace RotMud.Core.Domain;

/// <summary>Level thresholds from <c>ROT1_4Src/src/merc.h</c>.</summary>
public static class Levels
{
    /// <summary>Highest attainable level.</summary>
    public const int MaxLevel = 110;

    /// <summary>First hero level.</summary>
    public const int Hero = 101;

    /// <summary>First immortal level, which gates immortal-only output.</summary>
    public const int Immortal = 102;

    /// <summary><c>KNIGHT</c>: the trust a portal lets through a closed gate.</summary>
    public const int Knight = MaxLevel - 7;

    /// <summary>
    /// <c>CREATOR</c>: the rank that may lower an object more than five levels.
    /// </summary>
    public const int Creator = MaxLevel - 1;

    /// <summary><c>IMPLEMENTOR</c>: the top of the trust ladder.</summary>
    public const int Implementor = MaxLevel;

    /// <summary><c>MAX_CLASS</c>: number of playable classes.</summary>
    public const int MaxClass = 14;

    /// <summary>
    /// <c>MAX_CLASS / 2</c>: the class value that unlocks a command whose
    /// <c>tier</c> is not 1 (<c>interp.c:534</c>).
    /// </summary>
    public const int TierClassMinimum = MaxClass / 2;
}
