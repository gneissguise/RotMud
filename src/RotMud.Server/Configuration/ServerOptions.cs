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
    /// Directory the builder commands write an edited area into. It is never the corpus: the
    /// loader reads <see cref="AreasDirectory"/> and <c>asave</c> writes here.
    /// </summary>
    public string AreasWriteDirectory { get; set; } = "data/areas";

    /// <summary>
    /// Path the builder commands write the startup listing to. Relative paths resolve against
    /// the repository root, like every other path in this section.
    /// </summary>
    public string AreasWriteListPath { get; set; } = "data/areas/area.lst";

    /// <summary>
    /// Origins allowed to open <c>/ws</c>, bound from <c>RotMud:Web:AllowedOrigins</c>.
    /// An empty list allows same-origin only. Behind a TLS proxy, list the public
    /// origin explicitly.
    /// </summary>
    public string[] AllowedOrigins { get; set; } = [];

    /// <summary>
    /// Accepts every login with a transient character. Development only: when it
    /// is off, logins go through Argon2id and the character repository.
    /// </summary>
    public bool AllowAnyLogin { get; set; }

    /// <summary>
    /// Path to the SQLite file holding character documents. Relative paths resolve
    /// against the repository root.
    /// </summary>
    public string DatabasePath { get; set; } = "data/rotmud.db";

    /// <summary>
    /// Directory holding the note board files and the bug and typo reports.
    /// Relative paths resolve against the repository root.
    /// </summary>
    public string BoardsDirectory { get; set; } = "data/boards";

    /// <summary>Room a newly attached character starts in.</summary>
    public int StartRoomVnum { get; set; } = 3001;

    /// <summary>
    /// Password of the development-only <c>admin</c> REPL account, from <c>ADMIN_PASS</c>.
    /// </summary>
    /// <remarks>
    /// Empty means the account does not exist. It is honoured only when the host environment is
    /// Development, so a deployment that sets it anyway is refused and told so at startup.
    /// <c>docs/operations/runbook.md</c> records the rule.
    /// </remarks>
    public string AdminPassword { get; set; } = "";

    /// <summary>
    /// The loopback C# session, bound from <c>RotMud:Repl</c>. Off unless an operator asks for it,
    /// because the listener evaluates code inside the running world.
    /// </summary>
    public Repl.ReplOptions Repl { get; set; } = new();
}
