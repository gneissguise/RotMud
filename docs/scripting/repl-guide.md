# Admin REPL and Debugging Guide

**Status:** operator guide for the live C# REPL. `RotMud.Scripting.Repl.ScriptHost`
and its globals (7.1), the loopback listener (7.2), and the in-game `eval`
command (7.3) are in; the thread-safety review (7.4) is not. Nothing in
`ROT1_4Src/` answers this: RoT 1.4 has no evaluator, so the REPL is a port
addition rather than a port, and the contract below is the design rather than a
citation.

## 1. What the REPL is for

The REPL evaluates C# against the live world. It exists for operators who need
to inspect or repair state without restarting the server: finding a stuck
mobile, repairing a room, checking a player's flags, or measuring a figure the
combat pipeline just produced.

It is not a scripting surface for untrusted users. The socket binds to loopback
only, and the in-game entry point additionally requires immortal access.

## 2. Connecting

Two entry points hand out the same kind of session:

| Entry point | How | Gate |
| --- | --- | --- |
| Loopback TCP | `nc 127.0.0.1 4040` | Local process access only |
| In-game command | `eval <expression>` | `Levels.HighImmortal` (105) |

Both are built by `RotMud.Server.Repl.ScriptSessions`, so neither can drift from
the other in what `World`, `Self`, `Dump`, and `Announce` mean. What differs is
ownership: a socket session belongs to the connection and is thrown away when it
closes, while an `eval` session belongs to the character and outlives one
command.

The listener binds `127.0.0.1` explicitly. Never bind `0.0.0.0`; there is no
authentication on the socket, and every accepted peer is checked against
`IPAddress.IsLoopback` again so a widened bind address still refuses strangers.

It is also **off by default**. The socket evaluates C# inside the running world,
so an operator turns it on rather than inheriting it:

```bash
RotMud__Repl__Enabled=true RotMud__Repl__Port=4040 \
dotnet run --project src/RotMud.Server/RotMud.Server.csproj
```

`RotMud:Repl:MaxSessions` caps how many sessions may be open at once (four by
default); the fifth connection is answered with a refusal and closed. A port
already in use is logged and the game starts anyway, because a taken port must
not cost an outage.

## 2.1 The wire protocol

One line per write, in both directions:

```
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
  therefore picks the thread: `SubmitAsync` moves the whole submission to the
  thread pool, and `Submit` runs it inline on the calling thread.
- **The two entry points pick differently, which is what section 3.1 is about.**
  `eval` queues the whole submission through `MudWorld.EnqueueAction`, so it runs
  inside the pulse drain. The loopback session calls `SubmitAsync`, so its
  submission compiles and runs on the thread pool, beside the loop.
- `eval`'s compile therefore runs on the pulse. A single expression is a few
  milliseconds, but it is a real cost and it is the reason `eval` is gated rather
  than offered to every immortal.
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
particular thread". Two consequences follow, and they are the whole of this
section.

| Entry point | Where the submission runs | What that means |
| --- | --- | --- |
| `eval` | Inside `DrainActions`, queued by `EnqueueAction` | Its mutations are the loop's own, and it cannot run beside a pulse |
| Loopback socket | On the thread pool, through `SubmitAsync` | It runs beside the loop, so reading the world is best effort and changing it is unsupported |

So `eval` is the path that changes state, and the socket is the path that reads
it. The socket is also the one to reach for when a submission might be slow: a
slow submission there costs a prompt, while the same submission under `eval`
costs a pulse for every player. A repair made from the socket is racing the loop
even when it appears to have worked, because the order of the two sets of
mutations is not defined.

Three things keep that model from leaking:

- `Announce` is queued by `ScriptSessions`, whichever entry point called it, so
the broadcast itself always happens inside the drain. Without that, a socket
submission would walk the character list and stage text into other players'
outbound buffers while the loop was flushing those same buffers.
- One submission runs at a time per host, behind an interlocked flag, so two
lines can never interleave their variables in one `ScriptState`.
- The two entry points never share a host: a socket session belongs to its
connection and an `eval` session belongs to its character, so neither can
interleave the other's state.

## 4. Ambient globals

| Global | Type | Purpose |
| --- | --- | --- |
| `World` | `MudWorld` | Rooms, characters, objects, area list, clock, and weather |
| `Self` | `Character?` | The operator's character when the session has one; null otherwise |
| `Dump(object?)` | `void` | Pretty-print an object graph to the session's output |
| `Announce(string)` | `void` | Send a line to the staff channel |

`Self` is a live reference, not a copy, so a submission reads the character as it
is rather than a snapshot of it. It is read from the host on every call, so an
owner that attaches a character later changes what the next submission sees; a
TCP session starts with null and keeps it unless its owner attaches one. Writing
through it is a mutation, and section 3.1 says which entry point makes that safe.

`Dump` stops at three levels of nesting, twenty-four items per collection, two
hundred lines, and two hundred and forty characters per line, and it prints
`cycle` for a reference it has already walked. When the line cap is reached the
last line says so, because the world is one large cyclic graph and dumping it
whole is otherwise a way to flood a terminal. A property whose getter throws is
printed as an exception line rather than failing the submission.

`Announce` needs a sink, which the session's owner supplies. With no sink
attached the line joins the session's own output instead of disappearing, so a
diagnostic that announced itself never goes silent.

## 5. Diagnostic one-liners

Player and world inspection:

```csharp
World.Characters.Count
World.Characters.Select(p => new { p.Name, p.Level, Room = p.InRoom?.Name }).ToList()
Self!.InRoom!.Name
Dump(Self)
Dump(Self!.Vitals)
```

Repair and hot-edit:

```csharp
Self!.Vitals.Hit = Self.Vitals.MaxHit
Self!.Vitals.Mana = Self.Vitals.MaxMana
Self!.Vitals.Stun = 0
Self!.Level
```

Finding problems:

```csharp
World.Characters.Where(c => c.Fighting is not null && c.InRoom is null).ToList()
World.Rooms.Where(r => r.Vnum == 3001).ToList()
Dump(World.GetRoom(3001))
World.Characters.Where(c => c.Name == "guard").ToList()
```

World state:

```csharp
World.Time.Hour
World.Weather.Sky
World.Sunlight
World.PeakPlayers
```

The member names above are the ones `MudWorld`, `Room`, and `Character` carry
today. `World.Characters` is every character, players and mobiles alike; there is
no separate player list, so filter on `c.Act.HasFlag(ActFlags.IsNpc)` to tell
them apart. `Room.People` is the head of a linked list rather than a collection,
which is why the examples read `InRoom.Name` rather than walking occupants, and
there is no pulse counter on the world: the scheduler lives in the game loop.
When a name here is stale, `Dump(World)` is the source of truth in a live session.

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

- **Never block the loop.** A submission that runs inside the pulse step stalls
  the entire world if it calls `Thread.Sleep`, makes a synchronous network call,
  or loops for long, and `eval` is that path. The loopback session compiles and
  runs on the thread pool and cannot stall a pulse, which is why a long
  measurement belongs there.
- **Mutate from `eval`.** The world is single-threaded by design, so a change
  written from a socket submission runs beside the pulse instead of inside it.
  Read from the socket, write from `eval`; section 3.1 has the table and the
  reason.
- **Restrict references.** The compilation references exactly the core library,
  `System.Linq`, `RotMud.Core`, `RotMud.IO`, and `RotMud.Scripting`, so
  `System.IO` and `System.Diagnostics.Process` cannot be named. `RotMud.IO` is
  included on purpose: an operator can read and rewrite an area file from the
  prompt, which is also why the surface is gated. Reflection is not excluded,
  because the core library defines it and no allow-list can take it away.
- **No process exit, within reason.** The reference allow-list cannot take
  `Environment.Exit` away, because `Environment` is defined in the core library
  that every compilation must reference. The gate is therefore the loopback bind
  and the immortal level, not the compiler, and this guide will not pretend
  otherwise.
- **Loopback only.** The listener must reject non-loopback peers even if the
  bind address is misconfigured.
- **Session isolation.** A fault in one submission must not tear down another
  session. Each host catches its own compile errors and exceptions and reports
  them as lines.
- **Audit.** Log the remote address, the operator character name (for `eval`),
  the submission text, and the outcome at wiznet level.

## 8. Troubleshooting

| Symptom | Likely cause | Fix |
| --- | --- | --- |
| `nc` connects but nothing prints | Server not built with the REPL listener, or listener bound to a different port | Check the startup log for `REPL listening on 127.0.0.1:4040` |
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
- `ReplServerTests` (10 cases, 7.2): an expression is evaluated, the banner greets
  the operator, state carries across lines in one connection while two connections
  keep separate state, an unfinished block asks for more, a compile error is
  reported and the session survives, a session command is answered, `:quit`
  closes the connection, stopping the server closes an open session, and the
  listener reports the port it bound.
- `EvalCommandTests` (16 cases, 7.3): nothing runs until the pulse drains, an
  expression prints its value on the next pulse, a definition prints nothing,
  state survives from one `eval` to the next, a compile error and a faulting line
  are reported with the session surviving, an unfinished line is refused without
  queueing, a bare `eval` prints the syntax, a context with no session refuses
  politely, `Self` is the acting character, `Dump` reaches the sink, two
  characters keep separate sessions, the interpreter passes the rest of the line
  through, the row is gated at 105, and it reaches a sleeping immortal.
- `ScriptThreadingTests` (8 cases, 7.4): `eval` runs its submission on the thread
  that drains the queue and not on the caller's; `eval` queues rather than runs
  at the command; the socket path compiles off the pulse thread; `Announce` from
  the socket is queued and reaches the staff only after a drain; `Announce` from
  `eval` does not run at the command either; a second submission is refused while
  one is running; the socket and `eval` sessions do not share state; and one
  character's `eval` session is not another's. The affinity cases read the thread
  id on the thread itself and compare against a dedicated thread, which is never
  a pool thread, so they do not depend on how the runner schedules its work.
- Integration probe: with the corpus loaded, a level-110 listener subscribed to
  `wiznet`, a loopback session that captured the pulse drain's thread id, and the
  same id read back through `eval`. The announcement made from the socket reached
  the listener, which is the queued broadcast working; the id comparison itself
  proved nothing, because the live loop is pool-hosted and migrates between
  pulses, which is why the affinity claims live in the unit tests.

## Related

- [Security model](../architecture/security.md)
- [MobProgs and the Roslyn pipeline](mobprogs-and-roslyn.md)
