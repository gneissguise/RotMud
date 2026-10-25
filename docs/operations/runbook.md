# Operations Runbook

**Status:** operator guide with planned configuration. The scaffold serves only
`GET /` today; the WebSocket endpoint, persistence, REPL, and game loop arrive
in Phases 2 to 8.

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
| 4040 | REPL, loopback only | Phase 7 |

Kestrel uses the default URL when `ASPNETCORE_URLS` is unset. Set it explicitly
in containers:

```bash
ASPNETCORE_URLS=http://0.0.0.0:5000
```

Never expose port 4040. It has no authentication and is intended for local
operators.

## 3. Configuration

Current configuration is framework-standard (`ASPNETCORE_*` environment
variables and command-line arguments). The planned application settings are:

| Key | Default | Purpose |
| --- | --- | --- |
| `RotMud:AreasEnabled` | `true` | Load the area corpus at boot |
| `RotMud:Areas:ListPath` | `ROT1_4Src/area/area.lst` | Area load order |
| `RotMud:AreasDirectory` | `ROT1_4Src/area` | Area file directory |
| `RotMud:StartRoomVnum` | `3001` | Room a new character enters |
| `RotMud:AllowAnyLogin` | `false`, `true` in Development | Accept any login with a transient character |
| `RotMud:Database:Path` | `rotmud.db` | SQLite file |
| `RotMud:Database:BusyTimeoutMs` | `5000` | SQLite busy timeout |
| `RotMud:Autosave:PulseInterval` | `240` | Autosave every N pulses |
| `RotMud:Repl:Enabled` | `true` in Development | Loopback REPL |
| `RotMud:Repl:Port` | `4040` | REPL port |
| `RotMud:Web:AllowedOrigins` | empty | WebSocket origin allowlist; empty means same-origin only |

Relative area paths are resolved against the repository root, found by walking up
from the content root until `RotMud.slnx` is present.

Store secrets in environment variables or a secret store. The database path and
area root are not secrets; the password pepper, if one is ever added, is.

## 4. Startup sequence

1. Read configuration and validate paths.
2. Open SQLite, apply `PRAGMA journal_mode = WAL`, and run migrations.
3. Load `area.lst` in order. Abort on a malformed area, with the file and line.
4. Compile every `#MOBPROGS` block. A single failed program disables that
   trigger, not the server.
5. Build world indexes and apply exit fixups.
6. Seed the default areas once.
7. Start the pulse loop.
8. Start Kestrel and map `/ws`.
9. Start the REPL listener if enabled.

Fail fast on steps 1 to 3. Steps 4 to 9 can report and continue where noted.

## 5. Shutdown sequence

1. Stop accepting new WebSocket connections.
2. Stop the pulse loop after the current pulse completes.
3. Drain the persistence writer queue with a timeout.
4. Run `PRAGMA wal_checkpoint(TRUNCATE)`.
5. Close the database and exit.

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

- Use structured logging with categories: `RotMud.Server.Net`,
  `RotMud.Server.Loop`, `RotMud.Server.Persistence`, `RotMud.IO.Area`,
  `RotMud.Scripting.MobProg`.
- Log connection open and close with a connection id, not the password.
- Log area load summaries: file, mobiles, objects, rooms, resets, programs.
- Log every save failure with the character id and the exception type.
- Never log passwords, password frames, hashes, or salts.
- Keep wiznet audit lines in a separate sink if the operator wants them.

## 8. Backup and restore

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

## 9. Incident procedures

| Symptom | Action |
| --- | --- |
| Loop stopped, clients frozen | Capture a dump, then restart. Inspect the last command and REPL submission |
| Area load failure | Read the file and line from the log. Fix the area or remove it from `area.lst` |
| MobProg compile failure | The trigger is disabled. Inspect the generated diagnostics in the log |
| Database locked | Confirm a single writer task. Increase `busy_timeout` only after fixing the cause |
| Slow consumer | The connection closes with code 4002. Check the client or network |
| Disk full | Stop writes, free space, verify SQLite integrity, restart |
| Suspected credential leak | Rotate the affected accounts, force resets, audit login logs |

## 10. Security posture

See [the security model](../architecture/security.md) and
[the persistence schema](../persistence/schema.md). The short version:

- Argon2id only, no legacy hashes.
- No world mutation outside the pulse loop.
- REPL on loopback only.
- WSS in production, origin allowlist on the WebSocket.
- No secrets in logs or the JSON character document.

## Related

- [Security model](../architecture/security.md)
- [Persistence schema](../persistence/schema.md)
- [Testing and benchmarking](../development/testing.md)
