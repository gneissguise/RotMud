namespace RotMud.Server.Net;

/// <summary>Tunables for the login flow.</summary>
public sealed class LoginOptions
{
    /// <summary>
    /// Text shown immediately after <c>server.hello</c>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The banner is licence-bearing and must not be trimmed. The DikuMud licence
    /// requires the original authors' names to appear in the login sequence, and
    /// the RoT and ROM licences require a notice naming their authors and the
    /// base code. Keep those lines even when rebranding the game itself.
    /// </para>
    /// <para>
    /// See <c>THIRD-PARTY-NOTICES.md</c> for the full terms.
    /// </para>
    /// </remarks>
    public string Banner { get; set; } =
        "Welcome to RotMud, a C# port of the RoT 1.4 codebase.\r\n"
        + "Based on RoT 1.4, copyright 1996-1997 Russ Walsh, which builds on\r\n"
        + "ROM 2.4 beta, copyright 1993-1994 Russ Taylor, on Merc Diku Mud,\r\n"
        + "and on Diku Mud.\r\n"
        + "Diku Mud is copyright (C) 1990, 1991 by Sebastian Hammer,\r\n"
        + "Michael Seifert, Hans Henrik Staerfeldt, Tom Madsen, and Katja Nyboe.\r\n"
        + "Type 'credits' or 'help diku' for the full credits.\r\n";

    /// <summary>Room a newly attached character starts in. Falls back to the first room in the world.</summary>
    public int StartRoomVnum { get; set; } = 3001;

    /// <summary>Message shown for any rejected credential.</summary>
    /// <remarks>
    /// A missing name and a wrong password must be indistinguishable, matching
    /// the rule in <c>docs/protocol/websocket.md</c> section 6.
    /// </remarks>
    public string FailureMessage { get; set; } = "Wrong name or password.";
}
