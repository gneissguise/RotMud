# Security Model

**Status:** Reference. The transport, login flow, SQLite persistence, and the
optional JIT scripting sidecar are implemented. The main AOT app does not host a
loopback C# session; the JIT-only `RotMud.Server.Repl` library and the sidecar
carry that feature. Constants are from `rot14-src/src/merc.h`, and the password
and token rules in section 4 are live code in `RotMud.Server/Security`. Checked
against the port on 2026-12-03.

## 1. Boundaries

| Boundary | Threat | Control |
| --- | --- | --- |
| Browser to Kestrel | Untrusted commands, floods, spoofed origins | WSS, origin allowlist, size and rate limits |
| Kestrel to pulse loop | Concurrent mutation, reordering | Per-connection channels, single-threaded authority |
| Application to SQLite | Injection, corruption | Parameterized SQL, single writer, WAL |
| Operator to REPL | Arbitrary code execution | Loopback bind, account password, immortal gate, reference allowlist |
| Area files to runtime | Malicious or malformed content | Treat as trusted input, but validate and size-limit |
| Logs | Leaking credentials | Never log passwords, hashes, or salts |

The first three are the production attack surface. The REPL is a local operator
tool, not a remote feature, so it is off by default and admits only a staff
character that is already in play.

## 2. Authentication

Login follows the ROT state machine: name, old password, then optional new
character creation. The password verifier is Argon2id with the parameters in
[the persistence schema](../persistence/schema.md):

- Salt: at least 16 bytes from `RandomNumberGenerator`.
- Memory: at least 64 MiB.
- Iterations: at least 3.
- Parallelism: at least 2.
- Output: 32 bytes.
- Comparison: `CryptographicOperations.FixedTimeEquals`.

Rules:

- Name reuse is deliberate and visible: an unused name starts character creation
  and answers `New character.`. Never leak anything else about an account. A
  wrong password answers exactly as ROT does, with no hint that the name exists
  and the password was merely wrong.
- Rate-limit attempts per account and per source address, with backoff.
- Never migrate a DES `crypt` hash as the active verifier. Force a reset.
- Rehash on successful login when the stored parameters are below policy.
- Clear the password buffer after use. Do not put it in a `string` that lives
  until GC if a `Span<char>` will do.

### The C# session

The loopback session asks for a name and password before it writes anything, and
it checks them with `ILoginAuthenticator`, which is the same Argon2id store the
game uses. Because a socket line reader hands back a `string`, `ReplLogin` copies
the password into a pooled `char` buffer for the check and clears it afterwards;
the string the reader built is the one copy that cannot be zeroed, and the buffer
exists to keep that from being the copy an authenticator might hold.

Rules the gate keeps:

- The character behind the name must be in play and hold `LEVEL_IMMORTAL` (102)
  or more. A mobile never authenticates.
- A wrong password, an unused name, an unreadable document, a mortal, and a staff
  character who is not in play all answer with one line, so the prompt cannot
  enumerate accounts or reveal who is staff.
- Three failures close the connection and a login that has not finished in thirty
  seconds is closed. A blank name or password counts as an attempt.
- Refusals are logged with the peer, the name, and the attempt number. The
  password is never logged, echoed, or written back by the listener; a terminal
  client echoes what the operator types, so the credential is visible on their
  screen and in any recording, and
  [the REPL guide](../scripting/repl-guide.md#21-signing-in) says to choose one
  that can stand that.

One exception exists in the JIT-only REPL library, and it is narrow on purpose:
when a JIT host supplies a development password and
`IHostEnvironment.IsDevelopment()` is true, the name `admin` opens a session and
gets a transient Implementor that is built at login and released when the session
ends. The main AOT app does not register that account or read `ADMIN_PASS`.
Staging and Production refuse it, the value is never stored, and a stored or
in-play character of that name is never shadowed.

## 3. Authorization

### Trust and levels

`get_trust` decides the effective level:

- An impersonating immortal is evaluated as the original character.
- `trust` is used only when nonzero and `COMM_TRUE_TRUST` is set.
- A non-player character (NPC) at or above `LEVEL_HERO` is capped at `LEVEL_HERO - 1`.
- Otherwise the character level is used.

Constants:

| Name | Value |
| --- | --- |
| `LEVEL_HERO` | 101 |
| `LEVEL_IMMORTAL` | 102 |
| `MAX_LEVEL` | 110 |
| `MAX_CLASS` | 14 |

Command gating uses the entry's `level` and `tier` fields. A `tier != 1`
command requires `class >= MAX_CLASS / 2` (7) or `level >= LEVEL_HERO`.

### Player restrictions

| Flag | Effect |
| --- | --- |
| `PLR_DENY` | Refuse login |
| `PLR_FREEZE` | Reject every command with a frozen message |
| `PLR_LOG` | Log every command through wiznet |
| `PLR_PERMIT` | Bypasses a permit-only site ban (`BAN_PERMIT`) |
| `PLR_NOSUMMON` | Cannot be summoned |
| `PLR_NOFOLLOW` | Cannot be followed |

### OLC

Editor commands sit in the command table at level 0, so the table does not gate
them. `IS_BUILDER` does:

```c
( !IS_SWITCHED(ch)
  && ( ch->pcdata->security >= Area->security
    || strstr(Area->builders, ch->name)
    || strstr(Area->builders, "All") ) )
```

Creating an area additionally requires `pcdata->security >= 9`. The port should
keep the builder check and add an explicit immortal gate, because exposing OLC
to a mortal through a security misconfiguration is worse than the legacy
behavior.

### REPL

- Loopback bind only, and every peer is re-checked with `IPAddress.IsLoopback`
  so a widened bind address still refuses strangers.
- Authenticated before a `ScriptHost` exists: an account password plus a
  character at `LEVEL_IMMORTAL` (102) or above that is already in play. Section 2
  has the rules.
- In-game `eval` is gated at `Levels.HighImmortal` (105), which is the source's
  own `IMMORTAL` macro (`MAX_LEVEL - 5`). The socket session takes the lower
  `LEVEL_IMMORTAL` (102) because it asks for a password first.
- Reference allowlist: `RotMud.Core`, `RotMud.IO`, and a small BCL subset.
  `System.IO` arrives with the core library, so a session reads and writes files
  with the server's permissions, and reflection is defined there too. Only
  process APIs are genuinely absent. Containment is the credential and the
  loopback bind, not the reference list.
- Reject submissions that can terminate the process. The allowlist cannot remove
  `Environment.Exit`, so the gate is the credential and the loopback bind.
- Run submissions on the pulse loop, one at a time per session, and catch every
  exception per submission. A blocking submission stalls the world, which is why
  the gate exists at all.

## 4. Transport

- Terminate TLS at Kestrel or a trusted proxy. Never serve plaintext WebSocket
  on a public interface.
- Validate the `Origin` header against `RotMud:Web:AllowedOrigins`. Reject with
  close code 4003.
- Cap text frames at 8 KiB, input lines at 254 characters, and lines per frame
  at 64.
- Reject invalid UTF-8 and NUL bytes with close code 1007.
- Heartbeat every 30 seconds; close idle connections after 90 seconds.
- Bound outbound backlog at 1 MiB and close slow consumers with 4002.

See [the WebSocket protocol](../protocol/websocket.md).

## 5. Input handling

- `smash_tilde` replaces `~` before any text can reach a save file.
- Command and argument buffers are bounded at `MAX_INPUT_LENGTH` (256), and a
  raw input line is rejected once it passes 254 characters.
- Area files are trusted, but the loader still validates vnums, section names,
  record terminators, and field counts. A malformed area aborts the load with a
  file and line number.
- MobProg source is compiled, not interpreted. Compilation references are
  explicit. Generated code runs on the pulse loop and cannot spawn tasks.
- Never pass player text to `eval`, `exec`, a shell, or a format string.

## 6. Link-dead and takeover

There is no link-dead window. A socket that closes detaches its character from the
world immediately, after queueing a snapshot of the character as it stood, so a
dropped client costs nothing but the pulse it was on. A reconnect is therefore an
ordinary login. `CON_BREAK_CONNECT` appears only while the old socket is still
open, and the player must re-enter the password before taking over the existing
character. Do not transfer control on the name alone.

## 7. Secrets and configuration

- Password hashes and salts live only in the relational shell.
- Connection strings may include credentials in production. Keep them in
  environment variables or a secret store, never in `appsettings.json` that is
  committed.
- Do not log environment variables or configuration dumps.
- Treat area files and MobProg code as code. Review changes to them like code.

### Seeded accounts are development credentials

The default migration set includes a character snapshot (`0002_seed_characters`),
because the operator asked for the three existing accounts to ship with a fresh
database. One of them is an implementor at level 110, and its password is in the
repository, so that snapshot is a development fixture and not a default to
deploy as it stands.

The rule for anyone operating this server:

- Rotate or delete every seeded account before the instance is reachable. The
  runbook's [seeded accounts](../operations/runbook.md#seeded-accounts) section
  is the procedure.
- Treat a boot warning that names a seeded staff account as an open finding, not
  as noise. It is logged for each staff row whose `updated_at` has not moved
  since the snapshot ran, so it clears itself once the credential changes.
- Rotate the sidecar token if it leaked, and keep the sidecar on loopback. The
  main AOT app does not host the old loopback session, so an immortal login no
  longer opens one.
- Adding more content snapshots is fine, on the same terms: a snapshot that
  carries credentials is a development fixture, and it says so in its own header.

Removing the fixture later is a new version, never an edit to an applied script.

## 8. Audit and monitoring

Log, at minimum:

- Connection open and close with a connection id and source address.
- Authentication success and failure by normalized name, without the password.
- Trust changes and `PLR_LOG` actions.
- OLC sessions: builder, area vnum, editor, save operation.
- REPL sessions: source address, operator name, submission outcome.
- Persistence failures and schema migrations.

Alert on repeated login failures, repeated close code 4002, area load failures,
and a stalled pulse counter.

## 9. Checklist for new features

- Does the feature accept input from a player? Bound it and validate it.
- Does it mutate the world? It must run on the pulse loop.
- Does it touch credentials? Use the hasher and constant-time comparison.
- Does it expose an admin surface? Gate it by trust and bind it locally.
- Does it write to disk or the network? Do it off-loop, with a timeout.
- Does it log? Ensure no secret or password can reach the line.

Each answer has a case in `tests/RotMud.Tests.Security`, filed by the boundary it guards, and the map
from question to class is in [testing](../development/testing.md#6-security-tests). Two of them are
worth knowing before adding a staff command or a dependency: `StaffMatrixTests` fails when a new row
changes what a rank can reach, because the count of reachable rows is written down for each of the
four bands, and `PackageAuditTests` fails when a reference stops naming an exact version.

## Related

- [WebSocket protocol](../protocol/websocket.md)
- [Persistence schema](../persistence/schema.md)
- [Operations runbook](../operations/runbook.md)
