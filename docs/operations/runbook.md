# Operations Runbook

**Status:** Operator guide. Covers the server as shipped: WebSocket endpoint,
game loop, SQLite persistence, OLC, the REPL, the browser client, and the
migration ledger. Checked against the port on 2026-12-03.

## 1. Build and run

```bash
dotnet build RotMud.slnx
dotnet test --solution RotMud.slnx
dotnet run --project src/RotMud.Server/RotMud.Server.csproj
```

`dotnet run` uses the `http` launch profile from
`src/RotMud.Server/Properties/launchSettings.json`: Development, and
`http://localhost:5286`. The `https` profile adds `https://localhost:7029`;
`--no-launch-profile` falls back to Kestrel's `http://localhost:5000`, and
`ASPNETCORE_URLS` overrides either:

```bash
dotnet run --project src/RotMud.Server/RotMud.Server.csproj --launch-profile https
dotnet run --project src/RotMud.Server/RotMud.Server.csproj --no-launch-profile
ASPNETCORE_URLS=http://0.0.0.0:5000 dotnet run --project src/RotMud.Server/RotMud.Server.csproj --no-launch-profile
```

A built binary runs from the project directory, which is the content root:

```bash
dotnet build RotMud.slnx -c Release
cd src/RotMud.Server
ASPNETCORE_URLS=http://0.0.0.0:5000 dotnet bin/Release/net11.0/RotMud.Server.dll
```

Release build for deployment:

```bash
dotnet publish src/RotMud.Server/RotMud.Server.csproj -c Release -o ./publish
cd publish
ASPNETCORE_URLS=http://0.0.0.0:5000 dotnet RotMud.Server.dll
```

The published output is framework-dependent unless `--self-contained` is
passed. The pipeline target is `net11.0` and `global.json` pins SDK 11.0.100.

A publish directory has no `RotMud.slnx` above it, so every relative setting
resolves inside that directory. `wwwroot` ships with it; `rot14-src`, `content`,
and `migrations` do not. Copy them beside the DLL, or set
`RotMud:AreasDirectory`, `RotMud:AreasListPath`, `RotMud:LicensingHelpPath`,
`RotMud:ExtraHelpPath`, `RotMud:MigrationsDirectory`, and `RotMud:DatabasePath`
to absolute paths. Only the database directory is written.

In VS Code, `rotmud: run` starts Development on `http://localhost:5000` without a
launch profile, and `RotMud: Server (open browser)` (F5) runs the Debug build and
opens the URL from the boot line.

## 2. Ports and endpoints

| Port | Endpoint | Status |
| --- | --- | --- |
| 5000 by default, 5286 on the launch profiles | Kestrel HTTP root `/` | Serves the browser client from `wwwroot` |
| The same port as the root | WebSocket `/ws` | Live |
| 4040 | C# session, loopback only | Live, and off unless enabled |

The launch profile changes the port, not the endpoints. Kestrel uses the default
URL when `ASPNETCORE_URLS` is unset and no profile applies. Set it explicitly in
containers:

```bash
ASPNETCORE_URLS=http://0.0.0.0:5000
```

Never expose port 4040. It is bound to `127.0.0.1`, it refuses non-loopback peers
even if the bind address is widened, and since 7.5 it also asks for an immortal
account and password, but it evaluates C# inside the running world: reachable is
reachable, so keep it local.

### Ways to connect

| Client | Command | Notes |
| --- | --- | --- |
| Browser | `http://localhost:5286/` | The xterm.js client, which opens `/ws` on the page's own origin |
| `websocat` | `websocat --text --no-line ws://127.0.0.1:5286/ws` | Text frames are player input. `--no-line` keeps the server's `\r\n` breaks; without it websocat's line mode turns them into spaces |
| `websocat` with control frames | `websocat --text --no-line --binary-prefix='@BIN@' ws://127.0.0.1:5286/ws` | The prefix marks incoming binary frames, and a line beginning with it leaves as one |
| Any WebSocket client | Open `/ws` and send text frames | `client.hello` is optional; the server sends `server.hello` on upgrade |
| C# session | `socat - TCP:127.0.0.1:4040` | Loopback, `RotMud:Repl:Enabled=true`, and an immortal already in play |
| Health | `curl http://localhost:5286/healthz` | JSON with `status`, `areas`, `rooms`, `characters`, and `connections` |
| Original C engine | `telnet 127.0.0.1 4001` | The comparison stack, not the port |

An empty `RotMud:Web:AllowedOrigins` accepts the page's own origin only. A
non-browser client that sends no `Origin` header is always accepted. Behind a
TLS proxy, use `wss://` and list the public origin.

## 3. Configuration

Settings come from `ASPNETCORE_*` environment variables, command-line
arguments, and `appsettings.json`, in that precedence order. The application
settings are:

| Key | Default | Purpose |
| --- | --- | --- |
| `RotMud:AreasEnabled` | `true` | Load the area corpus at boot |
| `RotMud:AreasListPath` | `rot14-src/area/area.lst` | Area load order |
| `RotMud:AreasDirectory` | `rot14-src/area` | Area file directory the loader reads |
| `RotMud:StartRoomVnum` | `3001` | Room the transient `admin` character joins in, for the REPL and `AllowAnyLogin` |
| `RotMud:AllowAnyLogin` | `false` | Accept any login with a transient character; when off, logins use Argon2id and the character store |
| `RotMud:DatabasePath` | `data/rotmud.db` | SQLite file holding character documents |
| `RotMud:MigrationsDirectory` | `migrations` | Ordered schema scripts, read once at boot and never written |
| `RotMud:BoardsDirectory` | `data/boards` | Legacy board and roster files, read once as an import when the tables are empty and never written |
| `RotMud:Repl:Enabled` | `false` | Start the loopback C# session |
| `RotMud:Repl:Port` | `4040` | Port the session listens on, on `127.0.0.1` |
| `RotMud:Repl:MaxSessions` | `4` | Sessions the listener allows at once |
| `RotMud:Repl:MaxLoginAttempts` | `3` | Name and password tries per connection before it is closed |
| `RotMud:Repl:LoginTimeout` | `00:00:30` | How long a connection may sit at the login prompts |
| `RotMud:AdminPassword` | empty | Password of the development-only `admin` account; from `ADMIN_PASS` |
| `RotMud:Web:AllowedOrigins` | empty | WebSocket origin allowlist; empty means same-origin only |
| `Logging:File:Enabled` | `false` | Write the log to a file as well as the console; off so a container writes only its database |
| `Logging:File:Path` | `logs/rotmud.log` | Log file, relative to the content root unless it is rooted |
| `Logging:File:Level` | `Information` | Floor for the file sink; category rules under `Logging:LogLevel` still apply |

`RotMud:AllowAnyLogin` is off in every environment, Development included, so a local login
reads the same character store a deployment does. Set it explicitly (`RotMud__AllowAnyLogin=true`)
for a transport session that should not need credentials; the character it builds is transient and
is never written.

Autosave is fixed to `PULSE_TICK` (240 pulses, 60 s): `AutosaveHandler` snapshots
every live player on the tick and the save worker writes them. `save` and `quit`
remain the immediate triggers; there is no configurable interval yet.

The C# session is off by default and takes effect only when the key is set, so a
deployment has to ask for it. Turn it on for a maintenance window with:

```bash
RotMud__Repl__Enabled=true \
RotMud__Repl__Port=4040 \
dotnet run --project src/RotMud.Server/RotMud.Server.csproj
```

Opening the port is not the same as opening a session. The listener asks for
`Name:` and `Password:` and checks them against the same Argon2id store the game
uses, then attaches to that character only if it is already in play at
`Levels.Immortal` (102) or above. Three failures close the connection, thirty
seconds at the prompts close it too, and a refusal is always the single line
`Login refused.` Sign the character in to the game first; there is no way to
hydrate a character from the socket. Refusals are logged at warning level with
the peer, the name, and the attempt number, never with the password.

### The local `.env` file and the development `admin` account

A `.env` in the content root (`src/RotMud.Server` when started with `dotnet run`)
is read at startup, before the options bind. Each `KEY=VALUE` line sets a process
variable that is not already defined, so a real environment always wins and a
container or CI secret is never overwritten. Blank lines and `#` lines are
skipped, a leading `export ` is tolerated, one layer of quotes is stripped, and a
malformed line is warned about by line number and never by content. `.env` is
git-ignored; `.env.example` at the repository root shows the shape.

The one key it ships with is `ADMIN_PASS`, which turns on a development-only
`admin` account for the C# session:

```bash
# .env
ADMIN_PASS=a password nobody else has
```

```bash
ASPNETCORE_ENVIRONMENT=Development RotMud__Repl__Enabled=true \
dotnet run --project src/RotMud.Server/RotMud.Server.csproj

nc 127.0.0.1 4040        # Name: admin, then the password
```

It is honoured only when three things hold: `ADMIN_PASS` is set and non-empty, the
host environment is exactly `Development`, and the listener is enabled. Staging
counts as deployed, so it is refused there just as it is in Production, and a
startup warning says the value is being ignored. The password is compared with
`TokenComparer`, never written to a log, and never readable from inside a
session.

The account is not a stored character. Login builds a transient Implementor named
`admin` in `RotMud:StartRoomVnum`, joins it to the world the way a login does, and
drops it when the session ends, so no `admin` row can survive to be honoured by a
later deployment. A stored or in-play character of that name is never shadowed:
the development login is refused instead, and only one development session may be
open at a time.

The name is also reserved in the game itself, in any letter case: the name prompt
answers `That name is reserved.` and asks again, and that refusal applies whether
or not this host is a Development one, so a name taken on a developer's machine
cannot become a surprise in a deployment. Only the exact word is reserved;
`adminx` and the rest of the alphabet are ordinary names.

Relative area paths are resolved against the repository root, found by walking up
from the content root until `RotMud.slnx` is present.

Store secrets in environment variables or a secret store. The database path and
area root are not secrets; the password pepper, if one is ever added, is.

## 4. Startup sequence

1. Read configuration and validate paths.
2. Open SQLite and apply `PRAGMA journal_mode = WAL`.
3. Replay `RotMud:MigrationsDirectory` in order, recording each version in `schema_migrations`. A
   script that fails stops the boot; nothing else has read a store yet. The pass logs
   `Migrations: {Applied} applied, {Pending} pending, at version {Version}.`, so the ledger's
   movement is one line in the log ahead of the two phase lines.
4. Read the corpus in `area.lst` order. A missing corpus or a malformed area stops the boot.
5. Lay the database over the file state: stored area documents, the saved area order, the boards,
   the reports, and the roster.
6. Compile every `#MOBPROGS` block. A single failed program disables that trigger, not the server.
7. Build world indexes and apply exit fixups.
8. Seed the default areas once.
9. Start the pulse loop, then Kestrel with `/ws`, then the REPL listener if enabled.

Fail fast on steps 1 to 5. Steps 6 to 9 can report and continue where noted. The two-step shape of
steps 3 to 5 is the rule from 6.16: files first, then the database over them, with the schema applied
before either.

## 5. Shutdown sequence

1. Stop accepting new WebSocket connections.
2. `shutdown` snapshots every attached player into the save queue.
3. Stop the pulse loop after the current pulse completes.
4. Close the save and delete queues and wait for both worker loops to drain.
5. Dispose the database connection, which is also the checkpoint: SQLite folds the
   WAL back into the main file and removes `-wal` and `-shm` as the last connection
   closes.
6. Exit.

Step 4 is bounded by `HostOptions.ShutdownTimeout`, which is 30 seconds. If a stop
takes that long the host logs it and carries on, which is the signal that writes
are far slower than the project's storage implies. A SIGTERM on an idle world
exits in about a tenth of a second.

Steps 1 and 3 are the host's own job, and step 2 is `ServerControl.Halt`. Step 4
is milestone 6.6, so the drain is real rather than a token that abandons the
queue. A dropped socket is covered too, by milestone 6.7: the transport snapshots
the character before it detaches them, so a client that vanishes costs nothing.

Do not kill the process during a write transaction. WAL protects committed
data, but an unclean stop leaves `-wal` and `-shm` files that need recovery.

## 6. Health checks

| Check | Expected |
| --- | --- |
| `GET /` | HTTP 200, the browser client |
| `GET /healthz` | HTTP 200 JSON: `status`, `areas`, `rooms`, `characters`, `connections` |
| Loop pulse counter | Increases 4 times per second |
| Area count | Nonzero and equal to the entries in `area.lst` |
| Database | `SELECT 1` succeeds within the busy timeout |
| Log | No repeated reset or load failures |

A loop that stops advancing is the most serious failure. It means a handler is
blocking. Capture a stack dump before restarting if the process is still alive.

## 7. Logs

- The console provider stays on and is the only sink by default. `Logging:File:Enabled` adds a
  second provider that appends to `Logging:File:Path`, which is `logs/rotmud.log` under the content
  root unless it is rooted, so a stop leaves a record after the terminal has scrolled. The key is
  off in `appsettings.json` because that is what a container wants: the log driver already collects
  stdout, and a file would be a second copy in a directory the operator did not choose.
- A container therefore mounts exactly one writable path, the SQLite file at `RotMud:DatabasePath`
  with its `-wal` and `-shm` partners. Everything else is baked into the image and opened read
  only: the corpus at `RotMud:AreasDirectory`, the licence help at `RotMud:LicensingHelpPath`, and
  the songs beside the corpus. `ReadOnlyCorpusTests` is the regression test for that promise. A sink
  an operator does want in a container goes to a mounted volume: set `Logging:File:Enabled=true`
  and point `Logging:File:Path` at it.
- `Logging:File:Level` is a floor for the file sink alone, so a file at `Information` beside a
  console at `Warning` is a supported split. The category rules under `Logging:LogLevel`
  (`Microsoft.AspNetCore` is `Warning` by default) still narrow both sinks.
- The file is opened lazily by one background writer and each line is flushed as it is written.
  The queue is bounded and drops its oldest entry when full, so a full disk cannot stall the pulse
  loop. Rotation is the operator's job: the sink never renames a file it holds open.
- An unhandled exception is printed to standard error by the runtime, not through the logging
  pipeline, so a fatal crash reaches the terminal and not the file.
- Use structured logging with categories: `RotMud.Server.Net`,
  `RotMud.Server.Loop`, `RotMud.Server.Persistence`, `RotMud.IO.Area`,
  `RotMud.Scripting.MobProg`.
- Log connection open and close with a connection id, not the password.
- Log area load summaries: file, mobiles, objects, rooms, resets, programs.
- Log every save failure with the character id and the exception type.
- Never log passwords, password frames, hashes, or salts.
- Keep wiznet audit lines in a separate sink if the operator wants them.

## 8. Schema migrations

The database starts as an empty file, and its shape arrives from the ordered scripts under
`RotMud:MigrationsDirectory`, which boot applies before anything reads a store. Working with them
has its own page: [schema migrations](migrations.md) covers the six `--migrate` verbs, which one to
reach for, the snapshot workflow, the refusals, and how to verify a release. The script format is
`migrations/README.md`.

Two rules hold everywhere: an applied script is never edited, and boot never rolls back, so a
restart can only move a database forward.

## 9. Backup and restore

Backup:

```bash
sqlite3 rotmud.db ".backup 'backup-$(date +%F).db'"
```

Restore:

1. Stop the server.
2. Move the current `rotmud.db`, `-wal`, and `-shm` aside.
3. Copy the backup into place.
4. Verify with `PRAGMA integrity_check;`.
5. Start the server and confirm the character count.

Do not copy a live database by copying the three files individually. Use the
backup API or a checkpoint plus a stopped server.

Take a backup before any `--migrate down`. A rollback runs the `down.sql` of every version above the
target, and the baseline's is the one that drops every table; there is no undo for it beyond the copy
you took first.

The boards live in the same file as the characters. Each note is a row in `notes`, each
`bug`, `typo`, `dump`, and `shutdown` line is a row in `reports`, and the immortal roster is
rows in `wizlist`, so one backup of the database is the whole game. A legacy directory of
board files under `RotMud:BoardsDirectory` is imported once, when the tables are still empty,
and is never read or written again.

## 10. Incident procedures

| Symptom | Action |
| --- | --- |
| Loop stopped, clients frozen | Capture a dump, then restart. Inspect the last command and REPL submission |
| Area load failure | Read the file and line from the log. Fix the area or remove it from `area.lst` |
| MobProg compile failure | The trigger is disabled. Inspect the generated diagnostics in the log |
| Database locked | Confirm a single writer task. Increase `busy_timeout` only after fixing the cause |
| Slow consumer | The connection closes with code 4002. Check the client or network |
| Disk full | Stop writes, free space, verify SQLite integrity, restart |
| Suspected credential leak | Rotate the affected accounts, force resets, audit login logs. A leaked immortal password also opens the C# session, so turn `RotMud:Repl:Enabled` off until the account is reset |

## 11. Security posture

See [the security model](../architecture/security.md) and
[the persistence schema](../persistence/schema.md). The short version:

- Argon2id only, no legacy hashes.
- No world mutation outside the pulse loop.
- REPL on loopback only, behind an immortal login that is checked against the
  same password store.
- WSS in production, origin allowlist on the WebSocket.
- No secrets in logs or the JSON character document.

### Seeded accounts

The default set ships three characters, and one of them is an implementor
(`torvold`, level 110). Its password is published in the repository, so the
first step of any deployment that will be reachable is to give it a new one, or
to delete the row:

```bash
sqlite3 data/rotmud.db "SELECT name_normalized, level, updated_at FROM characters ORDER BY level DESC;"
```

Log in, run `password`, then confirm the boot stops mentioning the account. The
server logs one warning per seeded staff row whose `updated_at` has not moved
since the snapshot ran, so the warning going quiet is the proof the row is no
longer the published one. Deleting the row works too, and the snapshot only
puts it back on a database that is rolled back past it.

Do this before the port is open, not after. A seeded implementor account also
opens the C# session, so `RotMud:Repl:Enabled` should stay off until the
credential has been changed.

## 12. Licence obligations

RotMud is a derivative of RoT 1.4, ROM 2.4, Merc Diku Mud, and DikuMud. The
upstream licences are not MIT and they bind every running instance; the full
texts and a mapping of each duty are in `THIRD-PARTY-NOTICES.md`.

Checks to run before opening a public instance:

- Log in and confirm the banner still names the DikuMud authors and states that
  the game is based on RoT 1.4 and ROM 2.4. `LicensingComplianceTests` covers
  the banner text, but the live build is what players see.
- Confirm `credits` prints the DikuMud credits from `help.are`, and that
  `help merc`, `help rom`, and `help rot` all resolve at a normal player level.
- Confirm `rot14-src/` is unmodified in the deployed tree, so the original
  copyright notices and licence files ship with the build.
- Confirm the game takes no payment and is reachable from the public internet,
  per the RoT terms.
- Notify the DikuMud creators and the ROM author before opening. This is a
  human duty and cannot be automated.

Never stub out `credits`, edit the four licence help entries, or trim the banner
credits, including when rebranding the game.

## Related

- [Security model](../architecture/security.md)
- [Persistence schema](../persistence/schema.md)
- [Testing and benchmarking](../development/testing.md)
