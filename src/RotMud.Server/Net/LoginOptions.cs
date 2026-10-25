namespace RotMud.Server.Net;

/// <summary>Tunables for the login flow.</summary>
public sealed class LoginOptions
{
    /// <summary>Text shown immediately after <c>server.hello</c>.</summary>
    public string Banner { get; set; } =
        "Welcome to RotMud.\r\nA C# port of the ROT 1.4 codebase.\r\n";

    /// <summary>Room a newly attached character starts in. Falls back to the first room in the world.</summary>
    public int StartRoomVnum { get; set; } = 3001;

    /// <summary>Message shown for any rejected credential.</summary>
    /// <remarks>
    /// A missing name and a wrong password must be indistinguishable, matching
    /// the rule in <c>docs/protocol/websocket.md</c> section 6.
    /// </remarks>
    public string FailureMessage { get; set; } = "Wrong name or password.";
}
