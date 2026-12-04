# REPL journey

One operator's C# sidecar session, over a real pty, with the client in another
process and the transcript kept. `tools/repl-journey.sh` is the driver;
`journey.steps` is the session. The mechanics and the reasons are in
[testing](../../docs/development/testing.md#the-repl-journey).

```bash
tools/repl-journey.sh            # run it, keeping artifacts/repl
tools/repl-journey.sh --check    # print the client tools and parse the steps
```

The client is `socat` with `EXEC,pty`, because `expect` is not installed here and
the pty is what lets `Console.ReadLine` see a terminal. A FIFO on the client's
stdin, with the write end held open by the driver, keeps the session alive
between steps.

## The step file

One directive per line, in order:

| Directive | Meaning |
| --- | --- |
| `session: <name>` | Start a fresh sidecar process; its transcript is `artifacts/repl/<name>.log` |
| `send: <text>` | Write one line |
| `wait: <regex>` | An extended regular expression that has to appear before `MUD_REPL_WAIT` (20 s) expires |
| `close:` | Close the session's input and require the client to exit 0 |

`@rooms@` is the room total read from `docs/items/areas.csv`, so the sidecar
world's `World.Rooms.Count` is checked against the table rather than against a
number written down twice. A pattern ends in `[[:space:]]*` where the pty has
turned the sidecar's line break into a carriage return.

## What it drives

`RotMud.Scripting.Sidecar --interactive`, then `2 + 2`, `Self!.Name`,
`World.Rooms.Count`, a submission that opens a brace on its own line and draws
the `... ` continuation, a compile error the session survives, `:help`, and
`:quit`. The sidecar exits with the session; the main app is not booted and no
port is opened. The in-process loopback protocol remains covered by
`ReplServerTests` against the JIT-only `RotMud.Server.Repl` library.
