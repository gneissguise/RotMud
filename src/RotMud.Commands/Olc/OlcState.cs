// Ported from RoT 1.4 (ROT1_4Src/src/olc.h and ROT1_4Src/src/olc.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

namespace RotMud.Commands.Olc;

/// <summary>
/// The editor a descriptor has open, the source's <c>ED_*</c> constants
/// (<c>olc.h:57-61</c>).
/// </summary>
/// <remarks>
/// The numbering is the source's, because <c>d-&gt;editor</c> is a plain int there and
/// the editor tables switch on it. <see cref="None"/> is the source's zero.
/// </remarks>
public enum OlcState
{
    /// <summary>No editor; <c>d-&gt;editor</c> is zero.</summary>
    None = 0,

    /// <summary><c>ED_AREA</c>, the area header editor.</summary>
    Area = 1,

    /// <summary><c>ED_ROOM</c>, the room editor.</summary>
    Room = 2,

    /// <summary><c>ED_OBJECT</c>, the object prototype editor.</summary>
    Object = 3,

    /// <summary><c>ED_MOBILE</c>, the mobile prototype editor.</summary>
    Mobile = 4,

    /// <summary><c>ED_MPCODE</c>, the MobProg code editor.</summary>
    MpCode = 5,
}

/// <summary>
/// The names and messages that belong to each editor, the switch bodies of
/// <c>olc_ed_name</c> and the five interpreter heads in <c>olc.c</c>.
/// </summary>
public static class OlcNames
{
    /// <summary>What a descriptor with no editor open reports, the source's <c>" "</c>.</summary>
    public const string None = " ";

    /// <summary>The editor name behind <c>olc_ed_name</c> (<c>olc.c:65</c>).</summary>
    /// <param name="state">Editor a descriptor has open.</param>
    /// <returns>The short name the prompt's <c>%O</c> token prints, or a space.</returns>
    public static string Of(OlcState state) => state switch
    {
        OlcState.Area => "AEdit",
        OlcState.Room => "REdit",
        OlcState.Object => "OEdit",
        OlcState.Mobile => "MEdit",
        OlcState.MpCode => "MPEdit",
        _ => None,
    };

    /// <summary>
    /// The refusal an editor gives a character who may not build in its area.
    /// </summary>
    /// <param name="state">Editor that is open.</param>
    /// <returns>
    /// The source's own line for that editor, including the doubled space in the
    /// <c>OEdit</c> and <c>MEdit</c> heads.
    /// </returns>
    public static string InsufficientSecurity(OlcState state) => state switch
    {
        OlcState.Area => "AEdit:  Insufficient security to modify area.",
        OlcState.Room => "REdit:  Insufficient security to modify room.",
        OlcState.Object => "OEdit: Insufficient security to modify area.",
        OlcState.Mobile => "MEdit: Insufficient security to modify area.",
        OlcState.MpCode => "MPEdit: Insufficient security to modify area.",
        _ => "Insufficient security.",
    };
}
