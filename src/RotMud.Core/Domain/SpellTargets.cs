// Ported from RoT 1.4 (rot14-src/src/merc.h).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

namespace RotMud.Core.Domain;

/// <summary>
/// The <c>TAR_*</c> constants from <c>merc.h:1989</c>: what a spell expects as its target,
/// which is the <c>target</c> column of <c>skill_table</c>.
/// </summary>
/// <remarks>
/// The value tells <c>cast</c> how to read the second word of the command: a character, an
/// object in the inventory, an object in the room, or nothing at all.
/// </remarks>
public static class SpellTargets
{
    /// <summary><c>TAR_IGNORE</c>: no target.</summary>
    public const int Ignore = 0;

    /// <summary><c>TAR_CHAR_OFFENSIVE</c>: someone to hurt.</summary>
    public const int CharOffensive = 1;

    /// <summary><c>TAR_CHAR_DEFENSIVE</c>: someone to help, the caster by default.</summary>
    public const int CharDefensive = 2;

    /// <summary><c>TAR_CHAR_SELF</c>: the caster only.</summary>
    public const int CharSelf = 3;

    /// <summary><c>TAR_OBJ_INV</c>: an object the caster carries.</summary>
    public const int ObjectInventory = 4;

    /// <summary><c>TAR_OBJ_CHAR_DEF</c>: someone or something to help.</summary>
    public const int ObjectOrCharDefensive = 5;

    /// <summary><c>TAR_OBJ_CHAR_OFF</c>: someone or something to hurt.</summary>
    public const int ObjectOrCharOffensive = 6;

    /// <summary><c>TAR_OBJ_TRAN</c>: transport an object to a player.</summary>
    public const int ObjectTransport = 7;
}

/// <summary>
/// What a resolved cast ended up pointing at, the <c>TARGET_*</c> constants.
/// </summary>
public static class SpellTargetKind
{
    /// <summary><c>TARGET_CHAR</c>: a character.</summary>
    public const int Character = 0;

    /// <summary><c>TARGET_OBJ</c>: an object.</summary>
    public const int Object = 1;

    /// <summary><c>TARGET_NONE</c>: nothing.</summary>
    public const int None = 3;
}
