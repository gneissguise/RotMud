namespace RotMud.Server.Configuration;

/// <summary>Options bound from the <c>RotMud</c> configuration section.</summary>
public sealed class ServerOptions
{
    /// <summary>Configuration section name.</summary>
    public const string SectionName = "RotMud";

    /// <summary>Whether boot loads the area corpus. Disable to start an empty world.</summary>
    public bool AreasEnabled { get; set; } = true;

    /// <summary>Directory holding <c>area.lst</c> and the area files.</summary>
    public string AreasDirectory { get; set; } = "rot14-src/area";

    /// <summary>Path to <c>area.lst</c>.</summary>
    public string AreasListPath { get; set; } = "rot14-src/area/area.lst";

    /// <summary>
    /// Path of the licence help file, which supplies the <c>merc</c>, <c>rom</c>, and <c>rot</c>
    /// entries the upstream licences require. Read only, and read in boot phase one. Relative
    /// paths resolve against the repository root.
    /// </summary>
    public string LicensingHelpPath { get; set; } = "content/licensing.are";

    /// <summary>
    /// Path of the help file that carries entries the corpus does not list. Read once, in boot
    /// phase one, and appended after the corpus and the licence file, so it can never shadow a
    /// help topic the corpus already owns. Relative paths resolve against the repository root.
    /// </summary>
    /// <remarks>
    /// The shipped file holds the <c>story</c> and <c>surrender</c> topics and the three clan
    /// pages from <c>rot14-src/area/helpclan.are</c>, which is not listed in <c>area.lst</c>.
    /// An empty value disables the load.
    /// </remarks>
    public string ExtraHelpPath { get; set; } = "content/game-help.are";

    /// <summary>
    /// Origins allowed to open <c>/ws</c>, bound from <c>RotMud:Web:AllowedOrigins</c>.
    /// An empty list allows same-origin only. Behind a TLS proxy, list the public
    /// origin explicitly.
    /// </summary>
    public string[] AllowedOrigins { get; set; } = [];

    /// <summary>
    /// Seed for the deterministic parity generator, from <c>MUD_PARITY_SEED</c> or
    /// <c>RotMud:ParitySeed</c>. Null keeps the normal gameplay generator.
    /// </summary>
    /// <remarks>
    /// The parity harness sets this together with the C container's <c>LD_PRELOAD</c> shim so
    /// both engines draw from the same stream. It is never a production setting.
    /// </remarks>
    public int? ParitySeed { get; set; }

    /// <summary>
    /// Path that receives every deterministic parity draw, from
    /// <c>RotMud__ParityTrace</c>. Null writes no trace.
    /// </summary>
    public string? ParityTracePath { get; set; }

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
    /// Directory holding the ordered migration scripts, read once at boot to bring the database up to
    /// the version this build ships. Read only: the process never writes a script. Relative paths
    /// resolve against the repository root.
    /// </summary>
    public string MigrationsDirectory { get; set; } = "migrations";

    /// <summary>
    /// Directory the legacy board and roster files are read from, once, when their tables are
    /// still empty. Nothing writes there: the boards live in the database. Relative paths resolve
    /// against the repository root.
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
