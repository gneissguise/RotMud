# Admin REPL and Debugging Guide

**Status:** Operator guide for the C# REPL. The main Native AOT app does not host
the loopback listener. The JIT-only `RotMud.Server.Repl` library and the optional
`RotMud.Scripting.Sidecar` provide the session. The sidecar has a local
`--interactive` prompt over its own corpus world and a token-authenticated TCP
evaluator for the main app's `eval`. Checked against the port on 2026-12-03.
Nothing in `rot14-src/` answers this: RoT 1.4 has no evaluator, so the REPL is a
port addition rather than a port, and the contract below is the design rather
than a citation.

Read it in two parts. Sections 1 to 4 are the contract. Section 5 points at the two
companion pages: [the API reference](repl-api.md), which is where to look when a
submission will not compile, and [the cookbook](repl-cookbook.md), which is a set
of recipes for the problems an operator actually meets. Sections 6 to 9 cover
`eval`, the safety rules, troubleshooting, and the test that pins all of it.

## 1. What the REPL is for

The REPL evaluates C# against the world the host loaded. In the main AOT app it
runs in the optional sidecar, over the sidecar's own corpus world. A JIT host
that references `RotMud.Server.Repl` can still evaluate against the live world,
and the in-game `eval` command uses whatever evaluator the host registered.

It is not a scripting surface for untrusted users. The sidecar binds loopback
only, requires a shared token in TCP mode, and its interactive mode is a local
console process. The JIT listener, when a host registers it, asks for an immortal
account password before it answers anything.

There are three ways in:

- Local sidecar prompt: `dotnet run --project src/RotMud.Scripting.Sidecar -- --interactive` (section 2).
- Sidecar TCP evaluator for `eval`: `--port 4041 --token change-me`.
- JIT loopback listener and in-game `eval`, when a host references
  `RotMud.Server.Repl` and registers it (sections 2.1 and 6).

A developer with no immortal character uses the development `admin` account
instead (section 2.1.1) when a JIT host registers the listener. Every recipe in
[the cookbook](repl-cookbook.md) works there unchanged, because the account's
character is an ordinary `Character` at `Levels.Implementor`, sitting in the
world like any other.

## 2. Connecting

The entry points that hand out a session:

| Entry point | How | Gate |
| --- | --- | --- |
| Sidecar interactive | `dotnet run --project src/RotMud.Scripting.Sidecar -- --interactive` | Local console process, no login |
| Sidecar TCP evaluator | `--port 4041 --token change-me` | Shared token, loopback only |
| JIT loopback listener | `nc 127.0.0.1 4040`, then a name and password | An immortal account (`Levels.Immortal`, 102) whose character is already in play |
| In-game command | `eval <expression>` | `Levels.HighImmortal` (105) |

The JIT listener and the in-game command are built by
`RotMud.Server.Repl.ScriptSessions`; the sidecar uses `ScriptHost` directly. All
of them share the same `World`, `Self`, `Dump`, and `Announce` vocabulary. What
differs is ownership: a socket session belongs to the connection, an `eval`
session belongs to the character, and the sidecar session belongs to the sidecar
process.

Both the JIT listener and the sidecar bind `127.0.0.1` explicitly. Never bind
`0.0.0.0`; the bind address is the first boundary, and the JIT listener checks
every accepted peer against `IPAddress.IsLoopback` again so a widened bind
address still refuses strangers. `ReplLogin` is the second boundary for the JIT
listener, and section 2.1 is what it asks for. The sidecar's second boundary is
the shared token.

The sidecar is **off unless started**. For the main app's `eval` path:

```bash
dotnet run --project src/RotMud.Scripting.Sidecar -- --port 4041 --token change-me
RotMud__Scripting__Mode=Sidecar \
RotMud__Scripting__Sidecar__Port=4041 \
RotMud__Scripting__Sidecar__Token=change-me \
dotnet run --project src/RotMud.Server/RotMud.Server.csproj
```

For a local prompt:

```bash
dotnet run --project src/RotMud.Scripting.Sidecar -- --interactive
```

The JIT listener still caps sessions with `RotMud:Repl:MaxSessions` when a host
registers it. The main app has no such listener.

## 2.1 Signing in

This section applies to the JIT-only loopback listener. The sidecar interactive
mode has no login gate because it is a local console, and the TCP evaluator
checks the shared token before it creates a session.

The listener asks for the same credentials the game checks, before it writes
anything else. What the transcript looks like depends on the client, and the
difference matters:

```
# the server writes, for any client
Name: Password: RotMud C# session over the live world. :help lists the session commands, :quit closes it.
> 

# what a person at a terminal sees, because their own terminal echoes the typing
Name: tester
Password: correct horse
RotMud C# session over the live world. :help lists the session commands, :quit closes it.
> 
```

Both prompts are written without a line terminator, so a client sees them as they
arrive rather than after a newline. The listener never writes the password back
and never echoes it, and `ThePasswordIsNeverWrittenBack` pins that half: the
server's output holds only the two prompts and the banner.

What the server cannot do is hide what the operator types. There is no echo to
switch off, because a raw socket is not a terminal, and masking in this project is
a WebSocket control frame the game sends its browser; a REPL client over TCP has
nothing equivalent. So a terminal client's own line discipline echoes every
character, which means the password is on the screen and in anything recording it:
a `script` typescript, a terminal scrollback, a shared screen. Treat the REPL
credential as one chosen for that exposure rather than as a secret that stays
hidden, and sign in with a development account or a staff password used nowhere
else. `tests/repl/journey.steps` records a real session for exactly this reason,
and its transcript shows the password in the clear.

Rules the gate keeps:

1. **Nothing is written and no `ScriptHost` exists until the credentials are
   accepted.** The banner is the first line of an open session, not of a
   connection.
2. **The check is the game's own.** `ReplLogin` calls `ILoginAuthenticator`, which
   is `PersistentAuthenticator` (Argon2id over the `characters` table) in a
   normal deployment, on the session's own task rather than the pulse.
3. **Only staff get a session.** The character behind the name must hold
   `Levels.Immortal` (102) or more. `admin` is `Levels.Implementor` (110); there
   is no separate operator bit.
4. **A refusal says nothing.** A wrong password, an unused name, a document this
   build cannot read, a mortal, and a staff character who is not in play are all
   answered with the same `Login refused.` line. The prompt cannot be used to
   learn who is online or who is staff.
5. **Attempts are bounded.** Three failures close the connection, and a login
   that has not completed in thirty seconds is closed with `The login timed out.
   Session closed.` A blank name or password counts as an attempt. Both limits are
   `RotMud:Repl:MaxLoginAttempts` and `RotMud:Repl:LoginTimeout`.
6. **The session attaches to a character already in play**, rather than hydrating
   one: the port has no way to attach a character outside the login flow, and a
   submission that names `Self` needs a body the loop is already driving. Sign in
   to the game first, then open the session as that character.
7. **The session ends when the character leaves the world.** A character who
   quits or is taken out of their room leaves `Self` pointing at a detached body,
   so the session answers `Your character has left the world, so the session is
   closed.` and stops.

An operator with `RotMud:AllowAnyLogin` set is a special case worth knowing: the
password is no longer the boundary there, because that authenticator accepts any
password and returns a transient character. The rank gate and the in-play rule
still apply, so a development session can only attach to a staff character who is
already logged in.

### 2.1.1 The development `admin` account

A developer usually has no immortal character, so one environment gets an
exception. With `ADMIN_PASS` set (in a `.env` beside the content root, or in the
environment) **and** the host environment exactly `Development`, the name `admin`
opens a session with that password and nothing else:

- The character is a transient `Levels.Implementor` (110) built in
  `RotMud:StartRoomVnum`, joined to the world the way a login joins one, and
  released when the session ends. It is never saved, so no `admin` row can survive
  to be honoured by a deployment that would accept it.
- A stored or in-play character named `admin` is never shadowed; the development
  login is refused instead. One development session at a time, and the name is
  reserved in the game as well, in any letter case, so no player can create a
  character that the account would have to sit on top of.
- Staging counts as deployed: any environment name other than `Development`
  refuses the account exactly as it refuses an unknown name, and the startup log
  says the value is being ignored.
- The password is compared with `TokenComparer`, so a guess costs the same however
  wrong it is, and it never reaches a log line or anything `ScriptGlobals` can
  read.

Everything else about the session is unchanged: same gate, same attempts, same
timeout, same pulse-bound submissions. The point is to exercise the production
path, not to take a shortcut around it.

## 2.2 The wire protocol

One line per write, once the session is open:

```
Name: tester
Password: <the account password, which the server never writes back>
RotMud C# session over the live world. :help lists the session commands, :quit closes it.
> 1 + 1
2
> if (true) {
... Dump(7);
... }
7
> :quit
Session closed.
```

The prompt is a line of its own rather than a bare marker, because a socket is
not a terminal: a client can read the stream without guessing where a write
ended. `> ` means ready for a line, `... ` means the submission is still open.
Input is UTF-8 with `\r` trimmed; output is UTF-8 with `\n` terminators. A
buffered submission is capped at 8 KiB, and one that grows past it is discarded
with a line saying so.

### 2.2.1 One line is one submission, unless something is still open

The session decides with a bracket scan. A line that leaves a `{`, `(`, `[`, a
verbatim string, or a block comment open asks for `... ` and buffers; anything
else is compiled exactly as it stands. Two habits follow, and both are worth
learning once:

- **An `if`, `foreach`, or `for` carries its brace on the same line.**
  `if (mob is not null) {` asks for more. `if (mob is not null)` on its own is a
  complete line, so it is compiled alone and the compiler rejects it with
  `Expected expression`.
- **A fluent chain stays on one line.** `World.Characters` on its own is a
  complete expression, so it runs before `.Where(...)` ever arrives. Keep the
  whole `.Where().Select().ToList()` on one line, however long that looks.
- **A block holds statements, so it has no value.** `if (true) { x + 1; }` is
  `CS0201`, because a bare expression is not a statement inside a block. Print
  from inside with `Dump(x + 1);`, or bind a variable in the block and read it
  after the `}`.

The recipes in [the cookbook](repl-cookbook.md) are written to those three rules, so a block can be
pasted line by line without editing.

Level gate note: `.github/copilot-instructions.md` allows `LEVEL_IMMORTAL` or a
higher gate as a deliberate port choice, and this row takes the higher one.
`eval` requires `Levels.HighImmortal`, which is the source's own `IMMORTAL`
macro (`MAX_LEVEL - 5`), not the first immortal level. The source has no `eval`
row to copy, so the gate is chosen for the work: a submission compiles and runs
C# on the pulse loop, and that is not something to hand to every rank that can
read staff output.

## 3. Session model

- Each connection owns a `ScriptHost`, and each host owns one Roslyn
  `ScriptState<object>`. Definitions and `using` directives persist for that
  session.
- **Compilation and execution cannot be split.** Roslyn's public scripting API
  carries state forward only through `ScriptState<object>.ContinueWithAsync`,
  which compiles and runs in one step; a `Script` built with `ContinueWith` and
  then run re-executes every earlier submission in its chain. The caller
  therefore picks the thread: `Submit` runs a line inline, and
  `SubmitOnPulseAsync` queues the whole submission on the world's action queue.
- **Both entry points reach the loop the same way.** `eval` queues through
  `MudWorld.EnqueueAction` and delivers the result as game lines on a later
  pulse; the loopback session calls `SubmitOnPulseAsync`, which queues the same
  way and awaits the answer on its own task. Section 3.1 has the detail.
- A compile therefore runs on the pulse whichever entry point asked for it. A
  single expression is a few milliseconds, but it is a real cost and it is the
  reason both paths are gated.
- `eval` keeps one session per character rather than one per command, so a
  definition survives into the next `eval` and dies when the character quits. The
  sessions are held in a table keyed on the character weakly, so a logout drops
  the session and every variable in it with the character.
- One submission runs at a time per host. A second caller that arrives mid-run
  is refused with `A submission is already running in this session.` rather
  than queued, because two lines sharing one `ScriptState` would interleave
  their variables.
- A submission that fails to compile leaves the state untouched, so a typo never
  costs the operator the session. A submission that compiles and then throws
  keeps the variables it defined before the fault, which is what an interactive
  prompt does, and reports the exception as a diagnostic line.
- An unfinished line comes back with `Incomplete` set instead of a compile
  error. `ScriptHost.IsComplete` answers the same question on its own, so a
  listener can decide whether to keep buffering before it calls the host.
- Output is written back to the originating connection, framed as normal text.
  `ScriptResult.Lines()` gives the caller the exact order: `Dump` output, then
  diagnostics, then the value.

Session commands, matched case-insensitively against the whole line:

| Command | Effect |
| --- | --- |
| `:help` | Lists the four commands and says anything else is C# |
| `:reset` | Discards the state, so the next submission starts fresh |
| `:globals` | Describes the ambient names |
| `:quit` | Returns `Exits`, which asks the session's owner to close |

Anything else that begins with `:` is refused by name. A directive is not a
submission and does not count towards `ScriptHost.Submissions`.

### 3.1 What runs where

The pulse loop has no thread of its own. `GameLoop` is a hosted service over a
`PeriodicTimer`, so the drain lands on a thread-pool thread and can move from one
pulse to the next; "on the loop" means "inside `DrainActions`", not "on one
particular thread". Every submission from either entry point therefore runs
inside the drain, and the two paths differ only in who waits for it.

| Entry point | How it reaches the drain | Who waits |
| --- | --- | --- |
| `eval` | `EvalConsole.Submit` queues the line and returns | Nobody; the result arrives as game lines on a later pulse |
| Loopback socket | `ScriptHost.SubmitOnPulseAsync` queues the line and awaits it | The session's own task, which holds no world state while it waits |

Compiling is the expensive part of a submission, and both paths now pay for it
inside a pulse. That is a deliberate trade. A socket session is bound to a live
character, so running its C# beside the loop rather than inside it produced two
sets of mutations with no defined order between them: the operator could not tell
whether a repair landed before or after the pulse that overwrote it. A
submission that blocks now costs a pulse on either path, which is the rule in
section 7 and not a property of the entry point.

Three things keep the model from leaking:

- `Announce` is queued by `ScriptSessions`, whichever entry point called it, so
the broadcast itself always happens inside the drain.
- One submission runs at a time per host, behind an interlocked flag, so two
lines can never interleave their variables in one `ScriptState`.
- The two entry points never share a host: a socket session belongs to its
connection and an `eval` session belongs to its character, so neither can
interleave the other's state.

## 4. Ambient globals

Four names are bound to every submission, and nothing else is in scope by name:

| Global | Type | Purpose |
| --- | --- | --- |
| `World` | `MudWorld` | Rooms, characters, objects, area list, clock, and weather |
| `Self` | `Character?` | The operator's character. Never null on a socket session, because a session is opened as one |
| `Dump(object?)` | `void` | Pretty-print an object graph to the session's output |
| `Announce(string)` | `void` | Send a line to the staff channel |

`Self` is a live reference, not a copy, so a submission reads the character as it
is rather than a snapshot of it. It is read from the host on every call, so an
owner that attaches a character later changes what the next submission sees. A
socket session is attached at login, which is why every recipe in
[the cookbook](repl-cookbook.md) can start from `Self`, and an `eval` session has
the character who typed it.

`Dump` stops at three levels of nesting, twenty-four items per collection, two
hundred lines, and two hundred and forty characters per line, and it prints
`cycle` for a reference it has already walked. When the line cap is reached the
last line says so, because the world is one large cyclic graph and dumping it
whole is otherwise a way to flood a terminal. A property whose getter throws is
printed as an exception line rather than failing the submission.

`Announce` needs a sink, which the session's owner supplies. With no sink
attached the line joins the session's own output instead of disappearing, so a
diagnostic that announced itself never goes silent.

## 5. Where the rest of the surface is

The two long sections live on their own pages now, so this one stays a contract
rather than a catalogue:

| Page | Holds |
| --- | --- |
| [REPL API reference](repl-api.md) | The imports already there, every member of `MudWorld`, `Character`, `Room`, `Exit`, `GameObject`, `Area`, `MobileData`, and `ObjectData`, the eleven flag vectors, the constant tables, the helpers, and what a session cannot reach |
| [REPL cookbook](repl-cookbook.md) | The recipes, from finding your bearings through character, mobile, room, and area repairs to the audits that should return nothing |

## 6. The in-game `eval` command

```
eval Self!.Vitals.Hit
eval Self!.Vitals.Hit = 1000
eval World.Characters.Count
```

Rules:

1. The row requires `Levels.HighImmortal` (105). Below that the interpreter does
   not resolve the word at all and answers `Huh?`, which is the table gate rather
   than a message from the handler.
2. `eval` with no argument prints the syntax and the four ambient names instead
   of evaluating nothing.
3. One line at a time. A line that is still waiting for the rest of a block is
   refused with a message and nothing is queued; the loopback session is where
   blocks are buffered.
4. The submission is enqueued, so its result is delivered on the next pulse, not
   inline in the command handler. Every line it printed arrives as its own game
   line, in order.
5. A definition prints nothing, which is also what the loopback session does. A
   compile error arrives as the compiler's own line, and the session survives it.
6. The compile runs on the pulse as part of that submission. There is no separate
   compile budget because there is no way to compile a continuation ahead of
   running it; see section 3.
7. `:reset` and `:globals` work here because a directive is a line like any
   other. `:quit` has nothing to close from inside the game, so its `Exits`
   result is dropped and nothing prints.

## 7. Safety rules

- **Never block the loop.** Both entry points run their submission inside the
  pulse step, so a submission that calls `Thread.Sleep`, makes a synchronous
  network call, or loops for long stalls the entire world. Keep a measurement on
  a scratch object and out of the world.
- **Mutate only what you own.** The world is single-threaded by design and a
  submission now runs inside that single thread, so a change made from either
  path is the loop's own. It is still ordered against one pulse, not against the
  game design: a repair that fights a reset handler will lose on the next tick.
- **Restrict references, not capabilities.** The compilation references exactly
  the core library, `System.Linq`, `RotMud.Core`, `RotMud.IO`, and
  `RotMud.Scripting`. That is a list of assemblies rather than a list of things a
  session cannot do: `System.IO` is defined in the core library, so a session
  reads and writes files with the server's permissions, and `RotMud.IO` is
  included on purpose so `AreaWriter` can rebuild an area file from the live
  records. `System.Diagnostics.Process` really is absent, and reflection is not
  excluded because the core library defines it. The gate is the loopback bind and
  the authenticated immortal, not the compiler.
- **No process exit, within reason.** The reference allow-list cannot take
  `Environment.Exit` away, because `Environment` is defined in the core library
  that every compilation must reference. The gate is therefore the loopback bind
  and the authenticated immortal, not the compiler, and this guide will not
  pretend otherwise.
- **Loopback only.** The listener must reject non-loopback peers even if the bind
  address is misconfigured.
- **Credentials before code.** No `ScriptHost` exists until `ReplLogin` has
  accepted a name and password and found that character in play at
  `Levels.Immortal` or above. A refusal is one generic line, and three of them
  close the connection.
- **Session isolation.** A fault in one submission must not tear down another
  session. Each host catches its own compile errors and exceptions and reports
  them as lines.
- **Audit.** Log the remote address, the operator character name, the attempt
  number, and the outcome at warning level for refusals. Never log the password.

## 8. Troubleshooting

| Symptom | Likely cause | Fix |
| --- | --- | --- |
| `nc` connects but nothing prints | Server not built with the REPL listener, or listener bound to a different port | Check the startup log for `REPL listening on 127.0.0.1:4040` |
| `Name: ` appears and nothing else | That is the gate, not a hang: type the account name and press Enter | Nothing to fix; the banner follows the password |
| `Login refused.` for a name you know | Wrong password, a character below `Levels.Immortal` (102), or the character is not in play | Sign the character in to the game first, or raise the rank |
| `Too many attempts. Session closed.` | Three failures on one connection | Reconnect; the counter is per connection |
| `The login timed out. Session closed.` | Thirty seconds passed at the prompts | Set `RotMud:Repl:LoginTimeout` higher if a person needs longer |
| A session closes right after a command | The operator's character left the world | Sign the character back in and open a new session |
| Nothing listens on 4040 at all | `RotMud:Repl:Enabled` is unset, which is the default | Set it and restart, or check for `The REPL could not bind` in the log if the port was taken |
| The fifth connection is closed at once | `RotMud:Repl:MaxSessions` is reached | Close a stale session and reconnect |
| Submission accepted but no effect | The action was enqueued while the loop is paused, so it has not drained yet | Check that `GameLoop` is running; the queue drains at the start of each pulse |
| State from the previous line is gone | Session was reset, or the connection reconnected | Re-run the definition in the same session |
| `eval` says unknown command | Trust below `Levels.HighImmortal` (105) | Raise trust, or use the TCP listener locally |
| Compile succeeds but types are ambiguous | Missing `using` for the namespace | Add `using RotMud.Core.Domain;` at the top of the session |
| REPL hangs other players | Submission performs blocking work | Restart the server if needed, then rewrite the submission to be non-blocking |

## 9. Testing the REPL

- `ScriptHostTests` (36 cases, milestone 7.1): an expression returns its value,
  a definition returns nothing, state persists across submissions, `:reset`
  clears it, a compile error is reported and leaves the previous state usable, an
  exception is reported rather than thrown, `Self` reaches the live character,
  `Announce` reaches its sink and falls back to the output without one, `Dump`
  quotes strings and bounds the world, an unbalanced block asks for more, the
  completeness scan's truth table, each of the four session commands, and the
  empty, unknown, and line-order cases.
- `ReplServerTests` (14 cases, 7.2 and 7.5): the banner waits for the login, the
  session belongs to the character that signed in, three failures close the
  connection, a character who leaves the world ends the session, an expression is
  evaluated, the banner greets the operator, state carries across lines in one
  connection while two connections keep separate state, an unfinished block asks
  for more, a compile error is reported and the session survives, a session
  command is answered, `:quit` closes the connection, stopping the server closes
  an open session, and the listener reports the port it bound. Each case runs a
  pulse of its own, because a session queues its submissions on the world's
  action queue rather than compiling them on the socket's thread.
- `ReplLoginTests` (20 cases, 7.5 and 7.6): the right password and an immortal name open
  the session, nothing but the prompts is written before a credential is
  accepted, an unused name and a wrong password are indistinguishable, a mortal
  with the right password is refused, a credential that verifies but is not in
  play is refused, the third failure closes the connection, a blank name is an
  attempt and never reaches the authenticator, the password is never written
  back, a failure can be followed by a success, a login that sits at the prompt
  times out, a shutdown during the login closes without blaming the clock, and
  the development account's cases: a transient Implementor in the start room,
  nothing when the password is unset or empty, only the Development environment
  name, a near miss refused, the character released and the slot freed, a second
  development session refused, and a staff `admin` never shadowed.
- `DotEnvTests` (6 cases, 7.6): a pair is read into the environment, comments and
  blanks and `export` and quotes are understood, an absent file changes nothing, a
  malformed line is reported by number without its content, a variable the
  environment already defines wins, and an empty value is still a pair.
- `EvalCommandTests` (16 cases, 7.3): nothing runs until the pulse drains, an
  expression prints its value on the next pulse, a definition prints nothing,
  state survives from one `eval` to the next, a compile error and a faulting line
  are reported with the session surviving, an unfinished line is refused without
  queueing, a bare `eval` prints the syntax, a context with no session refuses
  politely, `Self` is the acting character, `Dump` reaches the sink, two
  characters keep separate sessions, the interpreter passes the rest of the line
  through, the row is gated at 105, and it reaches a sleeping immortal.
- `ScriptThreadingTests` (8 cases, 7.4 and revised in 7.5): `eval` runs its
  submission on the thread that drains the queue and not on the caller's; `eval`
  queues rather than runs at the command; the socket path queues its submission
  onto the pulse and answers only once the pulse has run it; `Announce` from the
  socket reaches the staff only through the pulse; `Announce` from `eval` does not
  run at the command either; a second submission is refused while one is running;
  the socket and `eval` sessions do not share state; and one character's `eval`
  session is not another's. The affinity cases read the thread id on the thread
  itself and compare against a dedicated thread, which is never a pool thread, so
  they do not depend on how the runner schedules its work.
- Live probe (7.5 and 7.6): a loopback connection is answered with `Name: ` and nothing
  else, an unknown name and a wrong password get the same single refusal, and the
  third attempt gets `Too many attempts. Session closed.` before the socket
  closes. The positive half came with 7.6's development account: `admin` opened a
  session whose `Self!.Level` answered 110, joined the world for the length of
  that session and left it on `:quit` with `storedCharacters` still zero; the
  file's `ADMIN_PASS` worked once the environment's copy was removed; and the same
  build under `ASPNETCORE_ENVIRONMENT=Production` refused the account and warned
  that the value was ignored.
- Integration probe: with the corpus loaded, a level-110 listener subscribed to
  `wiznet`, a loopback session that captured the pulse drain's thread id, and the
  same id read back through `eval`. The announcement made from the socket reached
  the listener, which is the queued broadcast working; the id comparison itself
  proved nothing, because the live loop is pool-hosted and migrates between
  pulses, which is why the affinity claims live in the unit tests.
- `tools/repl-journey.sh`: the sidecar session as a person has it, over a pty and a separate JIT
  process, with the transcript kept. It starts `RotMud.Scripting.Sidecar --interactive`, evaluates
  `2 + 2`, `Self!.Name`, and `World.Rooms.Count` (checked against the room total in
  `docs/items/areas.csv`), completes a submission that opened a brace on its own line, survives a
  compile error, reads `:help`, and leaves with `:quit`. The steps are
  `tests/repl/journey.steps` and `docs/development/testing.md` describes the format. The in-process
  loopback protocol remains covered by `ReplServerTests` against `RotMud.Server.Repl`.
- Guide sweep (2026-11-02): every `csharp` block in this file, fifty-three of
  them, was pasted into a session on a server holding the full corpus, one line at
  a time, and checked for a compile error, a thrown exception, or a missing
  prompt. Sixteen failed the first time and the fixes are in the document, not in
  a note: `Act` is typed `ActFlags`, so a player bit has to be cast before
  `HasFlag` or `|=` and `HasFlag` throws at runtime on a different enum; there is
  no `AffectedBy.Invisible`, because invisibility is a shield in ROT 1.4; an
  anonymous type cannot repeat a member name; and nine blocks opened a brace or a
  method chain on its own line, which the session compiles one line at a time.
  That last finding became the rule in section 2.2.1.

## Related

- [Security model](../architecture/security.md)
- [MobProgs and the Roslyn pipeline](mobprogs-and-roslyn.md)
