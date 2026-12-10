# RotMud Architecture

RotMud is a reimplementation of the RoT 1.4 MUD engine in C# on .NET. The original
C source in `rot14-src/` is the specification: where the port and the C source
disagree, the C source wins and the port is corrected.

This page is the short version, aimed at a C# developer who has never read a MUD
codebase. [docs/architecture/overview.md](docs/architecture/overview.md) is the
long version: boot sequence, persistence, scripting, and the transport in detail.

## 1. The one rule

The world is a single cyclic, mutable object graph. `Character.Fighting` points at
a victim whose `Fighting` points back, `Room.People` is an intrusive list of
characters that hold `InRoom`, and `Leader` and `Followers` form a two-way chain.
C# suits this shape: the generational tracing collector reclaims those cycles
without arena indices or interior mutability.

Only one thread may touch that graph. Concurrency exists at the edges (sockets,
disk, the evaluator) and never in the middle. Given one command sequence and one
dice seed, the world reaches one state, and that is what makes the tests
deterministic.

## 2. Solution layout and the world model

Five libraries plus one executable, all `net11.0`. Arrows are project references,
and they only ever point inward.

```text
RotMud.Server ─┬─→ RotMud.Commands ─┐
               ├─→ RotMud.IO ───────┼─→ RotMud.Core
               └─→ RotMud.MobProg ──┘

RotMud.Core references nothing.
```

| Project | Owns |
| --- | --- |
| `src/RotMud.Core` | Entities (`Character`, `GameObject`, `Room`, `Area`), 64-bit flag types, vitals, currency, dice, affects, the skill and group tables, the ANSI transform, `PulseConstants`, `PulseScheduler` |
| `src/RotMud.IO` | `AreaSpanLexer`, the `.are` section dispatch, area assembly, ROM 2.4 normalization |
| `src/RotMud.Commands` | `Interpreter`, the ordered `CommandTable`, the verbs, combat, spells, and Oasis OLC |
| `src/RotMud.MobProg` | The MobProg lexer, typed AST, and interpreter |
| `src/RotMud.Server` | The only executable: Kestrel and WebSocket transport, `GameLoop`, SQLite persistence, the scripting evaluator, the admin REPL, and the headless runner |

Nothing references `RotMud.Server`, and only it is published as Native AOT. If a
helper is needed by both a command and a handler, it belongs in `RotMud.Core`,
not in the server.

The runtime graph has two layers that are easy to confuse. A **prototype** is the
`#MOBILES` or `#OBJECTS` record read from an area file: a class definition, shared
and immutable. A **live entity** is one instance of it standing in a room:
`Character` and `GameObject`, with their own vitals, inventory, and affects. Areas
reset by copying a prototype onto a fresh instance, never by editing the
prototype.

```mermaid
erDiagram
    MUDWORLD ||--o{ AREA : holds
    AREA ||--o{ ROOM : contains
    ROOM ||--o{ CHARACTER : "is home to"
    ROOM ||--o{ GAMEOBJECT : holds
    MOBILE_PROTOTYPE ||--o{ CHARACTER : instances
    OBJECT_PROTOTYPE ||--o{ GAMEOBJECT : instances
    CHARACTER ||--o{ AFFECT : "carries timed"
    GAMEOBJECT ||--o{ AFFECT : "carries timed"
```

An `Affect` is a timed lease on a skill: it names the skill, the remaining
duration in pulses, a modifier, and the message to send when the lease expires.
The tick phase walks those leases and drops the expired ones.

Around the code:

| Path | Contents |
| --- | --- |
| `content/area/` | The shipped, editable area corpus the server boots, listed by `area.lst` |
| `rot14-src/` | The read-only C reference. Never edit it, and never make a test pass by changing it |
| `tests/` | Five xUnit suites, `RotMud.TestKit`, fixtures, and the k6 scripts |
| `benchmarks/` | BenchmarkDotNet harness for the hot paths |
| `tools/` | Table generators, shell gates, and the load-test runner |

## 3. The pulse loop

The world advances on a fixed 4 pulses per second, 250 ms apart. `GameLoop.Step`
is one pulse and the only place the world may change. Its order is the order in
`game_loop_unix` and `update_handler`:

1. Drain the cross-thread action queue (`MudWorld.EnqueueAction`), up to a
   per-pulse budget so a flood cannot starve the world.
2. Dispatch at most one queued command per connection, in registration order.
3. Run the timed phases whose counter reached zero, in `update_handler` order.
4. Flush each connection's outbound buffer.
5. Publish the world counts that `/healthz` and `/metrics` read.

Pulses are partitioned into timed phases, not into threads. There is one world,
one loop, and no per-area shard. Think of a shop clock that trips a different
machine on every Nth swing: the 250 ms beat never changes, only which phase
engages. `PulseScheduler.Advance` counts the phases down exactly as
`update_handler` does, including the detail that every counter starts at zero, so
every phase fires on the very first pulse:

| Phase | Handler | Period | Wall clock |
| --- | --- | --- | --- |
| `Area` | `AreaResetHandler` | 480 pulses | 120 s |
| `Music` | `MusicHandler` | 24 pulses | 6 s |
| `Mobile` | `MobileUpdateHandler` | 16 pulses | 4 s |
| `Violence` | `CombatHandler`, `SessionHeartbeatHandler` | 12 pulses | 3 s |
| `Tick` | `TickHandler`, `AutosaveHandler` | 240 pulses | 60 s |
| `Every` | `AggressionHandler` | 1 pulse | 250 ms |

A handler implements `IPulseHandler`, declares its `PulsePhase`, and is sorted
into order by the loop. A faulting handler is reported and the pulse continues,
because one bad area reset must not stop the world.

```mermaid
flowchart LR
    B["Browser (xterm.js)"] -->|frames| K["Kestrel /ws"]
    K --> R[Frame reader]
    R -->|"UTF-8 lines"| C[("Channel per connection")]
    C --> S[GameLoop.Step]
    Q[("Action queue")] --> S
    S --> T[Timed phases]
    S --> O[("Outbound buffer")]
    O --> K
```

The loop has no hidden dependencies on the clock. It is paced through
`IPulseTimerFactory`, tested against `TimeProvider` and `FakeTimeProvider`,
scheduled through `PulseScheduler`, and rolls dice from `MudWorld.Generator`
rather than a shared generator reached from gameplay code. A test calls `Step` in
a loop; it never sleeps.

## 4. Threading boundary and the connection lifecycle

| Work | Runs on | Mutates the world |
| --- | --- | --- |
| WebSocket receive and send | Thread pool | No, it moves bytes and enqueues lines |
| Command interpretation, combat, ticks | Pulse loop | Yes |
| SQLite reads and writes | Thread pool, `ValueTask` | No, results return through the queue |
| Scripting evaluator and admin REPL | Thread pool parses, queue invokes | Only through `EnqueueAction` |
| MobProg execution | Pulse loop | Yes |

Rule of thumb: if a method can observe or change entity state it belongs on the
loop. If it can block on a socket, a disk, or a compiler it does not, and it
hands work back through `MudWorld.EnqueueAction`.

Login is a state machine on the connection, not a pile of flags on the character.
`ConnectionState` names each step the C source spells `CON_*`, and the transport
reads the next line into the step the state names:

```mermaid
stateDiagram-v2
    [*] --> GetName
    GetName --> GetOldPassword: name exists
    GetName --> ConfirmNewName: name is free
    GetOldPassword --> Playing: password verifies
    ConfirmNewName --> GetNewPassword
    GetNewPassword --> ConfirmNewPassword
    ConfirmNewPassword --> GetNewRace
    GetNewRace --> GetNewSex
    GetNewSex --> GetNewClass
    GetNewClass --> GetAlignment
    GetAlignment --> DefaultChoice
    DefaultChoice --> Playing: weapon chosen
    Playing --> BreakConnect: character already linked
    Playing --> [*]: quit or disconnect
```

The same rule that guards the world guards the session: only the pulse step
advances a state, and a password prompt is a state rather than a special case in
the reader.

## 5. Zero allocation on hot paths

Combat, movement, the affects tick, command dispatch, `.are` parsing, and frame
writing run hundreds of times a second, so they do not allocate. The mechanical
rules:

- Slice text with `ReadOnlySpan<char>` and `ref struct` scanners
  (`AreaSpanLexer`, `FrameBuilder`), never `Substring`, `Split`, `Replace`, or
  `Regex`.
- Search with `System.Buffers.SearchValues<char>` rather than scanning loops.
- Use `stackalloc` for bounded scratch buffers, such as number formatting.
- Keep structs small and `readonly`; pass context by `in`.
- Use `ValueTask` on socket and I/O seams; never make a gameplay method `async`.
- Read static tables from generated arrays or a dictionary frozen once at startup,
  never reflection, so the AOT image stays closed and a lookup allocates nothing.

This is enforced, not advised. `AllocationBudgetTests` asserts zero bytes on the
measured hot paths, `ArchitectureTests` scans the source for `Random.Shared`,
`DateTime.Now`, runtime reflection, and direct entity-list rewiring, and
`benchmarks/RotMud.Benchmarks` reports latency and allocation per operation. If
an allocation is genuinely unavoidable, measure it before and after and say why
in the commit message.

## 6. Where the C went

| C source | C# home |
| --- | --- |
| `comm.c` | `Server/Net` (transport, pager, prompts), `Core/Ansi` |
| `interp.c`, `act_*.c` | `Commands/Interp`, `Commands/Verbs` |
| `update.c` | `Server/Loop`, `Core/Domain/PulseScheduler` |
| `fight.c` | `Commands/Combat/Fight.*.cs` |
| `magic.c` | `Commands/Spells/*`, `Core/Magic` |
| `db.c` | `IO/Lexing`, `IO/Area`, `Core/Flags`, `Core/Dice` |
| `handler.c` | `Core/Domain`, `Core/Affects` |
| `const.c` | Generated tables in `Core/Domain/*.Generated.cs` via `tools/generate_tables.py` |
| `mob_prog.c` | `RotMud.MobProg` |
| `olc.c` | `Commands/Olc` |
| `save.c` | `Core/Serialization`, `Server/Persistence` |

## 7. Reading next

- [CONTRIBUTING.md](CONTRIBUTING.md): how to add a command or a spell, and how to
  run the suites and the load tests.
- [docs/architecture/overview.md](docs/architecture/overview.md): system topology,
  boot phases, and the durability model.
- [docs/development/testing.md](docs/development/testing.md): test layers,
  determinism rules, benchmarks, and the k6 chapters.
- [docs/formats/area-file-spec.md](docs/formats/area-file-spec.md) and
  [docs/protocol/websocket.md](docs/protocol/websocket.md): the two file formats a
  newcomer meets first.
