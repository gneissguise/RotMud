namespace RotMud.Server.Configuration;

/// <summary>Options bound from the <c>RotMud</c> configuration section.</summary>
public sealed class ServerOptions
{
    /// <summary>Configuration section name.</summary>
    public const string SectionName = "RotMud";

    /// <summary>Whether boot loads the area corpus. Disable to start an empty world.</summary>
    public bool AreasEnabled { get; set; } = true;

    /// <summary>Directory holding <c>area.lst</c> and the area files.</summary>
    public string AreasDirectory { get; set; } = "ROT1_4Src/area";

    /// <summary>Path to <c>area.lst</c>.</summary>
    public string AreasListPath { get; set; } = "ROT1_4Src/area/area.lst";

    /// <summary>
    /// Origins allowed to open <c>/ws</c>, bound from <c>RotMud:Web:AllowedOrigins</c>.
    /// An empty list allows same-origin only. Behind a TLS proxy, list the public
    /// origin explicitly.
    /// </summary>
    public string[] AllowedOrigins { get; set; } = [];

    /// <summary>
    /// Accepts every login with a transient character. Development only; Phase 6
    /// replaces it with Argon2id plus the character repository.
    /// </summary>
    public bool AllowAnyLogin { get; set; }

    /// <summary>Room a newly attached character starts in.</summary>
    public int StartRoomVnum { get; set; } = 3001;
}
