namespace RotMud.Core.Domain;

/// <summary>
/// The <c>CONT_*</c> bits that live in a container's <c>value[1]</c>
/// (<c>merc.h:1236-1240</c>).
/// </summary>
/// <remarks>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>. The area loader reads the same word as a flag vector, so
/// these values describe how a builder wrote it, not a new encoding.
/// </remarks>
public static class ContainerFlags
{
    /// <summary><c>CONT_CLOSEABLE</c>: the container has a lid.</summary>
    public const int Closeable = 1;

    /// <summary><c>CONT_PICKPROOF</c>: the lock cannot be picked.</summary>
    public const int Pickproof = 2;

    /// <summary><c>CONT_CLOSED</c>: the lid is shut.</summary>
    public const int Closed = 4;

    /// <summary><c>CONT_LOCKED</c>: the lid is locked as well as shut.</summary>
    public const int Locked = 8;

    /// <summary><c>CONT_PUT_ON</c>: contents are worn when put in.</summary>
    public const int PutOn = 16;
}
