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
}
