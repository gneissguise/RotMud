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

    /// <summary><c>DEMI</c>: the rank <c>pack</c> measures a builder against.</summary>
    public const int Demi = MaxLevel - 6;

    /// <summary>
    /// <c>IMMORTAL</c>: MAX_LEVEL - 5. Not to be confused with <see cref="Immortal"/>, which is
    /// the source's <c>LEVEL_IMMORTAL</c> and sits four ranks lower.
    /// </summary>
    public const int HighImmortal = MaxLevel - 5;

    /// <summary><c>GOD</c>: the rank <c>obj_check</c> and the mobile clone ladder start at.</summary>
    public const int God = MaxLevel - 4;

    /// <summary><c>DEITY</c>: the rank above which <c>purge</c> will kill a player.</summary>
    public const int Deity = MaxLevel - 3;

    /// <summary><c>SUPREME</c>: the rank <c>restore all</c> needs.</summary>
    public const int Supreme = MaxLevel - 2;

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
