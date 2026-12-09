using RotMud.Server.Scripting;

namespace RotMud.Server.Configuration;

/// <summary>Options bound from the <c>RotMud</c> configuration section.</summary>
public sealed class ServerOptions
{
    /// <summary>Configuration section name.</summary>
    public const string SectionName = "RotMud";

    /// <summary>Whether boot loads the area corpus. Disable to start an empty world.</summary>
    public bool AreasEnabled { get; set; } = true;

    /// <summary>
    /// Directory holding <c>area.lst</c> and the area files. The shipped copy lives under
    /// <c>content/</c> and is what an operator edits; <c>rot14-src/</c> stays read-only ground
    /// truth and <c>tools/export-content.sh</c> is what repopulates this directory.
    /// </summary>
    public string AreasDirectory { get; set; } = "content/area";

    /// <summary>Path to <c>area.lst</c>, which lists the files the loader reads.</summary>
    public string AreasListPath { get; set; } = "content/area/area.lst";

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
    /// Password a character with no stored hash accepts on its next login, bound from
    /// <c>RotMud:DefaultPassword</c> (<c>RotMud__DefaultPassword</c> in <c>.env</c>). Empty
    /// disables the fallback.
    /// </summary>
    /// <remarks>
    /// This is a bootstrap credential, not a shared login: it is checked only when the row's
    /// <c>password_hash</c> is empty, and the session is told to set its own password. A value
    /// that is set logs a warning at boot so a deployment does not keep it by accident.
    /// </remarks>
    public string DefaultPassword { get; set; } = "";

    /// <summary>
    /// With <see cref="AllowAnyLogin"/>, reports every name as an existing character so the
    /// k6 harness can skip creation and the Argon2id work it would otherwise pay per session.
    /// </summary>
    /// <remarks>
    /// Development only. No password is verified on this path because
    /// <see cref="AllowAnyLogin"/> already accepts any login; the flag only changes which
    /// login flow is exercised.
    /// </remarks>
    public bool ReuseDevelopmentCharacters { get; set; }

    /// <summary>
    /// Whether the Prometheus scraping endpoint is mapped. On by default in every environment,
    /// because it exposes counters and gauges only; set <c>RotMud:MetricsEnabled=false</c> to
    /// remove the route.
    /// </summary>
    public bool MetricsEnabled { get; set; } = true;

    /// <summary>
    /// Path to the SQLite file holding character documents. Relative paths resolve
    /// against the repository root.
    /// </summary>
    /// <remarks>
    /// This is the one path the process writes, and it sits under <c>content/data/</c> so a
    /// deployment can mount the rest of the shipped tree read only.
    /// </remarks>
    public string DatabasePath { get; set; } = "content/data/rotmud.db";

    /// <summary>
    /// Directory holding the ordered migration scripts, read once at boot to bring the database up to
    /// the version this build ships. Read only: the process never writes a script. Relative paths
    /// resolve against the repository root.
    /// </summary>
    public string MigrationsDirectory { get; set; } = "content/migrations";

    /// <summary>
    /// Scheduled backup settings, bound from <c>RotMud:Backup</c>. The defaults write one backup a
    /// day at 09:00 UTC beside the database and keep the newest fourteen.
    /// </summary>
    public Backups.BackupOptions Backup { get; set; } = new();

    /// <summary>
    /// Directory the legacy board and roster files are read from, once, when their tables are
    /// still empty. Nothing writes there: the boards live in the database. Relative paths resolve
    /// against the repository root.
    /// </summary>
    public string BoardsDirectory { get; set; } = "content/data/boards";

    /// <summary>Room a newly attached character starts in.</summary>
    public int StartRoomVnum { get; set; } = 3001;

    /// <summary>
    /// The k6 test-control surface. Off by default; a host that enables it also has to be
    /// Development, receive the request from loopback, and present the configured bearer token.
    /// </summary>
    public ServerTestControlOptions TestControl { get; set; } = new();

    /// <summary>
    /// The loopback admin REPL, bound from <c>RotMud:Repl</c>. Off unless enabled, and never
    /// starts without a token.
    /// </summary>
    public ServerReplOptions Repl { get; set; } = new();

    /// <summary>
    /// The evaluator the <c>eval</c> command uses, bound from <c>RotMud:Scripting</c>. The app
    /// defaults to disabled; <see cref="ScriptingMode.InProcess"/> runs the interpreter over
    /// the live world on the pulse loop.
    /// </summary>
    public ServerScriptingOptions Scripting { get; set; } = new();
}

/// <summary>The <c>RotMud:TestControl</c> settings, bound beside the server options.</summary>
public sealed class ServerTestControlOptions
{
    /// <summary>Whether <c>/test</c> routes are mapped at all. Off by default.</summary>
    public bool Enabled { get; set; }

    /// <summary>Bearer token the test-control filter requires. Empty refuses every request.</summary>
    public string Token { get; set; } = "";
}
