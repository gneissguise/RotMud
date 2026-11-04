# Operations Runbook

**Status:** operator guide. The scaffold now serves the WebSocket endpoint, the
game loop, and SQLite character persistence; the REPL and the browser client
arrive in Phases 7 and 8.

## 1. Build and run

```bash
dotnet build RotMud.slnx
dotnet test tests/RotMud.Tests/RotMud.Tests.csproj
dotnet run --project src/RotMud.Server/RotMud.Server.csproj
```

Release build for deployment:

```bash
dotnet publish src/RotMud.Server/RotMud.Server.csproj -c Release -o ./publish
```

The published output is framework-dependent unless `--self-contained` is
passed. The pipeline target is `net10.0` and `global.json` pins SDK 10.0.302.

## 2. Ports and endpoints

| Port | Endpoint | Status |
| --- | --- | --- |
| 5000 | Kestrel HTTP root `/` | Serves the placeholder page from `wwwroot` |
| 5000 | WebSocket `/ws` | Live since Phase 3 |
| 4040 | C# session, loopback only | Live since 7.2, and off unless enabled |

Kestrel uses the default URL when `ASPNETCORE_URLS` is unset. Set it explicitly
in containers:

```bash
ASPNETCORE_URLS=http://0.0.0.0:5000
```

Never expose port 4040. It is bound to `127.0.0.1`, it refuses non-loopback peers
even if the bind address is widened, and since 7.5 it also asks for an immortal
account and password, but it evaluates C# inside the running world: reachable is
reachable, so keep it local.

## 3. Configuration

Current configuration is framework-standard (`ASPNETCORE_*` environment
variables and command-line arguments). The planned application settings are:

| Key | Default | Purpose |
| --- | --- | --- |
| `RotMud:AreasEnabled` | `true` | Load the area corpus at boot |
| `RotMud:AreasListPath` | `ROT1_4Src/area/area.lst` | Area load order |
| `RotMud:AreasDirectory` | `ROT1_4Src/area` | Area file directory the loader reads |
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
| `GET /` | HTTP 200, placeholder page until the client lands in Phase 8 |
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

The database starts as an empty file. Its shape comes from the ordered scripts under
`RotMud:MigrationsDirectory`, which boot applies before anything reads a store, recording each
version in `schema_migrations(version, name, checksum, applied_at)` and mirroring the newest one into
`PRAGMA user_version`. `migrations/README.md` is the format; this section is the operator's half.

Six verbs, all of which exit without serving:

```bash
dotnet RotMud.Server.dll --migrate status
dotnet RotMud.Server.dll --migrate up [--to N] [--dry-run]
dotnet RotMud.Server.dll --migrate down [--to N] [--dry-run] [--force]
dotnet RotMud.Server.dll --migrate dump --table T
dotnet RotMud.Server.dll --migrate snapshot --table T
dotnet RotMud.Server.dll --migrate verify [--dry-run]
```

Put host arguments, such as `--urls`, before `--migrate`; everything after the switch belongs to the
verb. Settings resolve exactly as they do for a normal run, so `RotMud__DatabasePath` and a `.env`
file both apply.

| Situation | What to do |
| --- | --- |
| A release adds versions | Nothing. Start the server; the boot applies them and logs one line per version |
| You want to see where a file stands | `--migrate status`, which prints every version with its `applied_at` or `pending` |
| A release must be rolled back | `--migrate down --to N --dry-run`, then the same without `--dry-run`, after a backup |
| You want to undo the newest version only | `--migrate down`, with no target |
| You are about to ship new versions | `--migrate verify`, which applies and reverts them on a throwaway replay of the history |
| A development file must be emptied | `--migrate down --to 0 --force`. This runs the baseline's `down.sql`, so every table goes |
| You want a table as a committed snapshot | `--migrate snapshot --table T`, which writes and proves the version |
| The file was seeded by a snapshot | Rotate or delete the seeded accounts before the server is reachable. See [Security posture](#11-security-posture) |

### Taking a content snapshot

The rows a fresh world needs are migrations too, so a deployment gets its content from the same
review as its code. One verb writes the version:

```bash
# See what is actually in the table before you export it.
sqlite3 data/rotmud.db "SELECT COUNT(*) FROM wizlist;"

# Write the next free version, with a guarded up script and a matching down, and prove it.
dotnet RotMud.Server.dll --migrate snapshot --table wizlist

# Read both files, then commit them.
cat migrations/0003_seed_wizlist/up.sql migrations/0003_seed_wizlist/down.sql
```

The verb makes every decision that a hand-written snapshot gets wrong. It writes the exported rowid
down rather than shipping it, because a surrogate id belongs to one file and not to a row; it guards
each row on the table's natural key, so the version fills gaps in a database that already holds those
rows instead of failing on a `UNIQUE` constraint; and its down script deletes a row only while every
column still holds the seeded value, so a rollback can only remove what rolling forward puts back. It
then proves both halves on a fresh file that replays the earlier versions: the rows appear, the down
script removes exactly them, and applying again restores them. A version that cannot prove itself is
deleted rather than left behind, and the refusals name what to do instead.

Two rules remain. An applied snapshot is never edited, even by one byte: the checksum refuses it, and
the fix is a new version that changes the same thing. And one table gets one seed version, because
content in migrations is append only: a second snapshot of the same table would ship the union of
both, and its down script could not tell the rows the earlier version wrote from its own. The verb
refuses that case and says so.

`--migrate dump --table T` is still there for a table the verb will not snapshot, or when you want
the raw `INSERT` statements to shape by hand. It writes nothing at all: redirect it into
the next free version yourself, and write a `down.sql` that deletes the same keys.

When a snapshot was taken by hand, the ledger stops a version running twice, but that is not enough
on its own: the file it was exported from is already migrated and already holds those rows.
`migrations/0002_seed_characters` is the worked example of the guards the verb now generates.

Refusals, and why they are refusals:

- **A checksum mismatch, in either file.** An applied script was edited. History cannot be
  rewritten, because a database that ran the old statement has a different shape, and the way out
  of a version is history too: the ledger keeps a hash of `down.sql` beside the one for `up.sql`,
  so editing either is refused the same way. Add a new version that changes the same thing.
- **A ledger and a `user_version` stamp that disagree.** `PRAGMA user_version` is written with every
  apply and revert so an outside tool can read the level with one query, and it is checked against
  the ledger on every run. Two records of one fact that drifted apart means the file was written by
  something that did not keep them in step, and neither can be trusted.

`status` asks those two questions before it prints anything, and exits non-zero when the answer is a
refusal: a health check that reported `applied` for a file the next boot will reject would be worse
than no check at all.
- **A ledger this build does not know.** The file was migrated by a newer build. Use the release
  that wrote it, or restore a backup.
- **A target below the baseline without `--force`.** That is every table gone. The command says so
  before it asks.
- **A failing statement.** Each version runs in one transaction, so the file stays at the version
  before it and the boot or the verb stops with the script and the error named.

`dump` writes to standard output and never to a file. `snapshot` is the one verb that writes: the two
scripts it generates go into the migrations directory, and the temporary file it proves them on is
deleted before the command returns. That is a checkout-and-commit workflow, not something that runs
inside the serving image, which is why the one-writable-path rule still describes the process that
plays the game.

Boot never rolls back. A restart can only move a database forward, so an unplanned restart can never
delete a row.

Back up before a downgrade. A `down.sql` is destructive by definition: a schema revert drops columns
and the data in them, and a content revert deletes rows. The rule for writing one is that it removes
only what its own `up.sql` put there, which is what `0002_seed_characters` demonstrates by comparing
the row before it deletes it, but a backup is what makes a mistake recoverable.

### Verifying a release

`--migrate verify` answers the question a `down.sql` cannot answer about itself: has it ever run?
It replays the shipped history into a throwaway file up to the version the live database has
installed, captures the shape and the row count of every table, applies everything newer, captures
again, reverts to the installed version, and compares. Then it applies once more and compares
again.

```bash
dotnet RotMud.Server.dll --migrate verify --dry-run   # what it would exercise
dotnet RotMud.Server.dll --migrate verify             # do it
```

It never writes to the live file, so it is safe to run against production before a release. When
nothing is pending it takes the newest applied version and proves its round trip instead, which is
what an operator wants to know before a downgrade. A failure names the version and what did not come
back, and there are two things to look for: a shape that did not return, and a table whose row count
did not, which means a down script did not remove what its up script inserted.

### In a container

`migrations/` is an image input, like the corpus: baked into the image, opened read only, and never
written by the process. That is what keeps the running container to one writable path, the SQLite
file. `status`, `up`, `down`, and `dump` only read the scripts, so none of them needs write access to
them, and `ReadOnlyCorpusTests` boots a fresh database from a scripts directory with every write
permission removed, which is the proof that a container can migrate at all. `snapshot` is the
exception: it writes the scripts it generates, so it belongs on a machine with a checkout. The image
never needs it, because a version has to be reviewed and committed either way.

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
- Confirm `ROT1_4Src/` is unmodified in the deployed tree, so the original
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
