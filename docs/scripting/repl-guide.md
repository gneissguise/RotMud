# Admin REPL and Debugging Guide

**Status:** operator guide for the live C# REPL planned in Phase 7
(`RotMud.Scripting.Repl.ScriptHost` and `RotMud.Server.Repl.ReplServer`). The
commands and ambient objects below are the design contract; confirm names
against `MudWorld` and `Character`, which landed in Phase 2.

## 1. What the REPL is for

The REPL evaluates C# against the live world. It exists for operators who need
to inspect or repair state without restarting the server: finding a stuck
mobile, repairing a room, checking a player's flags, or forcing a pulse phase
while diagnosing a bug.

It is not a scripting surface for untrusted users. It binds to loopback only
and requires immortal access in game.

## 2. Connecting

Two entry points share one `ScriptHost`:

| Entry point | How | Gate |
| --- | --- | --- |
| Loopback TCP | `nc 127.0.0.1 4040` | Local process access only |
| In-game command | `eval <expression>` | `LEVEL_IMMORTAL` (102) |

The listener binds `127.0.0.1` explicitly. Never bind `0.0.0.0`; there is no
authentication on the socket.

Level gate note: `.github/copilot-instructions.md` specifies
`LEVEL_IMMORTAL` for parity with ROT. `ROADMAP.md` milestone 7.3 currently
records 105+. The source has no `eval` command, so either value is a port
decision, but the two files must agree before implementation. This guide
assumes 102.

## 3. Session model

- Each connection owns a Roslyn `ScriptState<object>`. Definitions and `using`
  directives persist for that session.
- A submission is compiled on a background thread. On success, invocation is
  enqueued with `MudWorld.EnqueueAction` and runs inside the next pulse.
- Output is written back to the originating connection, framed as normal text.
- `:reset` discards the session state and starts a fresh `ScriptState`.
- `:quit` closes the connection. It does not stop the server.
- Submissions can span lines. An incomplete submission returns a continuation
  prompt instead of a compile error.

Proposed session verbs (Phase 7.1): `:help`, `:reset`, `:quit`, `:globals`.
The exact spelling is a scripting-layer decision and must be covered by
`ScriptHostTests`.

## 4. Ambient globals

| Global | Type | Purpose |
| --- | --- | --- |
| `World` | `MudWorld` | Rooms, characters, objects, area list, pulse counters |
| `Self` | `Character` | The operator's character when invoked from `eval`; a synthetic avatar for a TCP session |
| `Dump(object)` | `void` | Pretty-print an object graph to the REPL output |
| `Announce(string)` | `void` | Send a line to every connected immortal with wiznet on |

`Self` is a live reference, not a copy. Because the submission executes on the
pulse loop, mutating `Self` or `World` from it is allowed and observable on the
next pulse.

## 5. Diagnostic one-liners

Player and world inspection:

```csharp
World.Players.Count
World.Players.Select(p => new { p.Name, p.Level, Room = p.InRoom?.Name }).ToList()
Self.InRoom.Characters.Count
Dump(Self.InRoom)
Dump(Self.Vitals)
```

Repair and hot-edit:

```csharp
Self.Vitals.Hit = Self.Vitals.MaxHit
Self.Vitals.Mana = Self.Vitals.MaxMana
Self.Vitals.Stun = 0
Self.InRoom.HealRate
```

Finding problems:

```csharp
World.Characters.Where(c => c.Fighting is not null && c.InRoom is null).ToList()
World.Rooms.Where(r => r.People.Count == 0 && r.Vnum == 3001).ToList()
Dump(World.FindCharacter("Guard"))
```

Pulse inspection:

```csharp
World.PulseCount
World.PulseRemainder(PulseKind.Violence)
```

The exact member names for pulse counters and character lookup follow the
`MudWorld` API. If a name in this guide is stale, `Dump(World)` is the source of
truth in a live session.

## 6. The in-game `eval` command

```
eval Self.Vitals.Hit
eval Self.Vitals.Hit = 1000
eval World.Players.Count
```

Rules:

1. The command is gated at `LEVEL_IMMORTAL`. Below that, it is treated as
   unknown.
2. The expression is compiled off-loop. A compile error is returned to the
   caller and nothing runs.
3. On success, the delegate is enqueued. The result is delivered on the next
   pulse, not inline in the command handler.
4. The command has a short wall-clock budget for compilation. A submission that
   exceeds it is aborted with a diagnostic.

## 7. Safety rules

- **Never block the loop.** The submission runs inside the pulse step, so
  `Thread.Sleep`, synchronous network calls, or a long `for` loop stalls the
  entire world. Use REPL code that finishes in microseconds.
- **Restrict references.** Compile against `RotMud.Core`, `RotMud.IO`, and a
  small BCL allowlist. Do not expose `System.IO`, process APIs, or reflection
  escape hatches to the scripting compilation by default.
- **No process exit.** Reject calls that can terminate the host (`Environment.Exit`,
  `Process.Kill`). This is a compile-time reference restriction, not a string
  denylist.
- **Loopback only.** The listener must reject non-loopback peers even if the
  bind address is misconfigured.
- **Session isolation.** A crash in one submission must not tear down the
  `ScriptState` of another connection. Catch and report exceptions per
  submission.
- **Audit.** Log the remote address, the operator character name (for `eval`),
  the submission text, and the outcome at wiznet level.

## 8. Troubleshooting

| Symptom | Likely cause | Fix |
| --- | --- | --- |
| `nc` connects but nothing prints | Server not built with the REPL listener, or listener bound to a different port | Check startup log for `REPL listening on 127.0.0.1:4040` |
| Submission accepted but no effect | Invocation enqueued while the loop is paused or the pulse is not running | Check that `GameLoop` is started and advancing `PulseCount` |
| State from the previous line is gone | Session was reset, or the connection reconnected | Re-run the definition in the same session |
| `eval` says unknown command | Trust below `LEVEL_IMMORTAL` | Raise trust or use the TCP listener locally |
| Compile succeeds but types are ambiguous | Missing `using` for the namespace | Add `using RotMud.Core.Domain;` at the top of the session |
| REPL hangs other players | Submission performs blocking work | Restart the server if needed, then rewrite the submission to be non-blocking |

## 9. Testing the REPL

- `ScriptHostTests`: evaluate a statement, assert the returned value; verify
  state persists across submissions; verify `:reset` clears it.
- `ReplServerTests`: connect over TCP, send a line, assert the response, close.
- `EvalCommandTests`: gate at 102, compile failure path, enqueue path.
- Integration probe: from a live session, read a character's hit points,
  modify them, then confirm the value on the next pulse and on the wire.

## Related

- [Security model](../architecture/security.md)
- [MobProgs and the Roslyn pipeline](mobprogs-and-roslyn.md)
