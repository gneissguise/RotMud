# System Topology

**Status:** Reference. The domain model, world assembly, pulse loop, mailbox,
transport, command table, persistence, scripting, REPL, and browser client are
all implemented; checked against the port on 2026-11-04.

## The core constraint

The world is one cyclic, mutable object graph: `Character.Fighting` points at a
victim whose `Fighting` points back, `Room.People` is an intrusive list of
characters that hold `InRoom`, and `Leader`/`Followers` form a two-way chain.
Only one thread may touch that graph. Concurrency exists at the edges, never in
the middle.

Determinism follows from that rule. Given the same command sequence and the
same dice rolls, the world reaches the same state. Any work that could reorder
or interleave with the pulse step is moved off-loop and re-entered through a
queue.

## Topology

```mermaid
flowchart LR
    B["Browser (xterm.js)"] -->|"WebSocket frames"| K["Kestrel endpoint /ws"]
    K --> R["Per-connection frame reader"]
    R -->|"UTF-8 lines"| M[("Channel&lt;string&gt; (bounded, per connection)")]
    M --> L["GameLoop.Step, 250 ms"]
    Q[("ConcurrentQueue&lt;Action&gt;")] --> L
    L --> I["Interpreter and command dispatch"]
    I --> W["World mutation (single thread)"]
    W --> A["ANSI transform"]
    A --> O[("Outbound buffer")]
    O --> K
    K -->|"WebSocket frames"| B
    D["SQLite repository (async)"] -.->|"result via queue"| Q
    S["Script evaluator (async parse)"] -.->|"submission via queue"| Q
```

The loop is paced by `IPulseTimerFactory`, which production builds from the host's `TimeProvider`, so
a test drives `Step` without waiting on a timer.

## Threading boundary

| Concern | Runs | Mutates `MudWorld` | Notes |
| --- | --- | --- | --- |
| Kestrel accept and TLS | Thread pool | No | Framework-managed |
| WebSocket receive | Thread pool | No | Writes lines into the connection channel only |
| WebSocket send | Thread pool | No | Drains the outbound buffer, one writer per socket |
| Pulse loop | Dedicated loop | Yes | All game logic runs here, synchronously |
| Command interpretation | Pulse loop | Yes | No `async`, no `await` |
| Combat, movement, ticks | Pulse loop | Yes | Strictly ordered by pulse phase |
| MobProg interpretation | Pulse loop | Yes | `MobProgInterpreter` walks the parsed tree; nothing is compiled |
| Script evaluation | Thread pool parses, queue evaluates | Only through the queue | A submission is queued and runs inside the pulse step |
| SQLite reads and writes | Thread pool | No | Repository API is `ValueTask` based |
| Admin REPL listener | Thread pool | No | Parses input, enqueues the submission |

Rule of thumb: if a method can observe or change entity state it belongs to the loop. If it can
block on a socket or a disk it does not, and it hands work back through the queue.

## Boot sequence

`WorldBoot` replaces `boot_db` and runs once, before the loop starts. It has two named phases, and
a store added later has to pick one: phase one reads only immutable files, phase two reads only
the database and can override what phase one produced. One step comes before either of them.

**Before phase one, the shape.**

`BuildDatabase` opens the SQLite file, sets WAL, and calls `MigrationRunner.Apply` with the
catalogue read from `RotMud:MigrationsDirectory`. It is the only writer of the schema and of the
content snapshots, it reads immutable scripts, and it logs one line before either phase reads a
store:

```text
Migrations: {Applied} applied, {Pending} pending, at version {Version}.
```

The pass only ever rolls forward, so a restart can never delete a row; going back is an operator
verb. A failing script stops the boot with its name and the statement, the same posture as a
missing corpus, because a half-applied shape is worse than a world that refuses to start.

**Phase one, the immutable seed.**

1. `AreaCorpusLoader.Load` reads `area.lst` in order and parses every listed file with
   `AreaLoader`. A corpus directory that does not exist aborts the boot with
   `DirectoryNotFoundException`, because an empty world that starts anyway hides a broken image.
2. `content/licensing.are` supplies the merc, rom, and rot help entries the licences require, and
   `music.txt` beside the corpus supplies the songs. Either may be missing, with a warning.
3. The phase-one log line reports how many area files, licence help entries, and songs were read.

**Phase two, everything the database holds.**

1. `AreaOverlay` parses each stored `area_documents` row and replaces the corpus copy, so a
   builder's save wins and the world is assembled exactly once from the merged files.
2. `WorldAssembler` creates one `Area` per file, registers rooms and prototypes with `MudWorld`,
   attaches resets whose rooms live in another file, and runs the `fix_exits` pass that resolves
   exit targets and flags rooms with no usable exit as `ROOM_NO_MOB`. `LegacyObjectConverter`
   derives levels and rewrites legacy object prototypes on the way in.
3. A saved `area.lst` in `world_documents` reorders the areas and renumbers them, which is what
   `asave list` used to do to the file.
4. `NoteRepository` and `WizListRepository` load the boards and the roster, and `LegacyImport`
   reads the old `content/data/boards` files once when their tables are still empty.
5. `MobProgLibrary.Compile` parses every area's programs against the finished prototypes. The name is
   historical: it builds the typed trees, and a record that fails to parse is reported with its file,
   line, and vnum.
6. The phase-two log line reports stored area documents, notes, and immortals, and a final line
   reports the world totals.

Characters are the one store outside both phases: a character is read when its session logs in,
which is phase two applied per login. `GameLoop.RunAsync` then starts the pulse timer, and after
that point nothing mutates the world except the pulse step.

**What the process writes.**

One path, the SQLite file at `RotMud:DatabasePath` with its `-wal` and `-shm` partners. Characters,
area documents, the saved area order, notes, reports, the roster, and the ban list are all rows in
it. Everything the process reads is baked into the image and opened read only: the corpus, the
licence help file, the songs, and the migration scripts. The file log sink is the one other thing
that could write, so it is off unless `Logging:File:Enabled` says otherwise, and the console is the
log a container's driver collects. `ReadOnlyCorpusTests` holds the line: it runs a whole builder
session against a corpus with its write permission removed, asserts every change is a row and every
corpus file keeps its hash, and boots a fresh database from a scripts directory it cannot write to.

## Pulse schedule

`PULSE_PER_SECOND` is 4, so one pulse is 250 ms. Phase lengths come from
`rot14-src/src/merc.h` and the order from `update_handler` in
`rot14-src/src/update.c`.

| Phase | Constant | Pulses | Wall clock | Work |
| --- | --- | --- | --- | --- |
| Area | `PULSE_AREA` (480) | 480 | 120 s | `area_update` (repops, age) |
| Music | `PULSE_MUSIC` (24) | 24 | 6 s | `song_update` |
| Mobile | `PULSE_MOBILE` (16) | 16 | 4 s | `mobile_update` (wander, random triggers) |
| Violence | `PULSE_VIOLENCE` (12) | 12 | 3 s | `violence_update` (swings, stun decrement) |
| Tick | `PULSE_TICK` (240) | 240 | 60 s | `weather_update`, `char_update`, `obj_update`, `randomize_entrances` |

Source note: the periods come from `merc.h`. `PULSE_TICK` is `60 * PULSE_PER_SECOND`, which is 240
pulses, or 60 s.

After the timed phases, every pulse runs `aggr_update` and `tail_chain`.

## Order inside one pulse

1. Drain `ConcurrentQueue<Action>`. These are cross-thread results: REPL
   invocations, completed loads, hot-reload swaps.
2. Drain every connection's `Channel<string>`, in a stable order. At most one
   pending line per connection is dispatched per pulse, matching the `incomm`
   hold in `read_from_buffer`.
3. Decrement the phase counters and run the phases that are due, in the order
   above.
4. Flush each connection's outbound buffer, including the prompt.
5. Re-arm the timer and await the next 250 ms tick.

Steps 1 and 2 are the only ingress points. Nothing else may enqueue state
changes.

## Lifecycle of one input line

1. The browser sends a UTF-8 frame containing `look`.
2. The frame reader splits on `\n`, trims a trailing `\r`, and writes the
   line into that connection's channel. It performs no game logic.
3. The pulse loop drains the channel and calls `interpret`.
4. `interpret` strips leading whitespace, takes the first word, and resolves it
   against the ordered command table using first-character equality plus a
   case-insensitive prefix test. First match wins.
5. Gating runs in source order: frozen player check, trust level, position,
   tier rule (`tier != 1` needs `class >= MAX_CLASS / 2` or
   `level >= LEVEL_HERO`).
6. The verb handler mutates the world and calls `act` style output helpers.
7. Output strings pass through the ANSI transform, which converts `{` brace
   tokens to SGR sequences without allocating intermediate strings.
8. The bytes are appended to the connection's outbound buffer. The writer task
   flushes it to the socket.
9. If the handler produced output, the prompt is appended and flushed on the
   same pulse, with no trailing `\r\n`.

## Determinism rules

- No wall-clock reads inside combat, movement, or ticks. Time advances only
  through pulse counters.
- Gameplay randomness uses `Random.Shared`. Security material never does.
- Iteration order over rooms and characters must be stable. Prefer index arrays
  over hash-set enumeration.
- Cross-thread completions are applied in queue order, at a fixed point in the
  pulse, never mid-handler.
- A MobProg cannot call `await`, spawn a task, or capture world state in a
  closure that outlives the invocation.

## Ordering and backpressure

Each connection has exactly one reader and one writer, so bytes on the socket
preserve their original order. The inbound channel is bounded at 64 lines and
written with a non-blocking `TryWrite`, so a client that floods input has surplus
lines dropped and counted rather than blocking the pulse loop; the server may
close a connection whose dropped-input counter moves. The outbound queue is
capped at 1 MiB, and a client that stops reading is closed with code 4002.

The outbound path never blocks: if a socket send is slow, the writer task
awaits it while the loop continues.

## Prompt contract

Loaded and new players start with the coloured template `<{R%hhp {M%mm {G%vmv{x>`.
When a prompt string is empty, `bust_a_prompt` falls back to:

```text
<%dhp %dm %dmv> %s
```

The prompt is appended after output and flushed immediately. It must not end
with `\r\n`, otherwise the next line starts on a new row and the classic MUD
prompt behavior is lost. `COMM_PROMPT` gates the prompt; `COMM_AFK` replaces a
non-empty prompt with `<AFK>` and a trailing space. Tokens and their source
definitions are listed in `.github/copilot-instructions.md` section 3.

## Where the code lives

| Responsibility | Project | Path |
| --- | --- | --- |
| Pulse constants, world, entities | `RotMud.Core` | `Domain/` |
| Area lexing and loading | `RotMud.IO` | `Lexing/`, `Area/` |
| ANSI transform | `RotMud.IO` | `Ansi/` |
| Command table and interpreter | `RotMud.Commands` | `Interp/` |
| MobProg runtime | `RotMud.MobProg` | `MobProg*` |
| Evaluator, admin REPL, headless | `RotMud.Server` | `Scripting/`, `Headless/` |
| Kestrel, sockets, loop, persistence | `RotMud.Server` | `Net/`, `Loop/`, `Persistence/` |

## Invariants to preserve when changing this design

- No world mutation outside the pulse loop.
- No blocking I/O on the pulse loop.
- Command table order is significant; do not sort it.
- Flags are 64-bit; do not narrow to `int`.
- The prompt has no trailing newline.
- A parsed MobProg is invoked on the loop, never while the record is being parsed.

## Related

- [Security model](security.md)
- [Engine mechanics](../systems/engine-mechanics.md)
- [WebSocket protocol](../protocol/websocket.md)
