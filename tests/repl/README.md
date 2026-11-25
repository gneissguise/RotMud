# REPL journey

One operator's C# session, over a real pty, with the client in another process and
the transcript kept. `tools/repl-journey.sh` is the driver; `journey.steps` is the
session. The mechanics and the reasons are in
[testing](../../docs/development/testing.md#the-repl-journey).

```bash
tools/repl-journey.sh            # run it, keeping artifacts/repl
tools/repl-journey.sh --check    # print the client tools and parse the steps
```

The client is `socat` under `script`, because `expect` is not installed here and
`script` is what gives the session a pty. A FIFO on the client's stdin, with the
write end held open by the driver, keeps the session alive between steps.

## The step file

One directive per line, in order:

| Directive | Meaning |
| --- | --- |
| `session: <name>` | Open a fresh connection; its transcript is `artifacts/repl/<name>.log` |
| `send: <text>` | Write one line |
| `wait: <regex>` | An extended regular expression that has to appear before `MUD_REPL_WAIT` (20 s) expires |
| `close:` | Close the session's input and require the client to exit 0 |

Two placeholders keep the file free of drift: `@password@` is the password the run
boots the development admin account with (`MUD_REPL_PASSWORD`, generated for the
run), and `@rooms@` is the room total read from `docs/items/areas.csv`, so the live
world's `World.Rooms.Count` is checked against the table rather than against a
number written down twice. A pattern ends in `[[:space:]]*` where the pty has
turned the server's line break into a carriage return.

## What it drives

Signing in as `admin`, `2 + 2`, `Self.Name`, `World.Rooms.Count`, a submission
that opens a brace on its own line and draws the `... ` continuation, a compile
error the session survives, `:help`, and `:quit`; then three failed logins to reach
`Too many attempts. Session closed.`, and one more connection to prove the listener
kept serving. The run boots the host twice: once with no `RotMud:Repl` setting, to
assert the session is off by default, and once with `Repl:Port` zero, reading the
bound port from the log. After SIGTERM it asserts the port refuses a connection.

The REPL stays off by default, so a journey run needs no credentials of its own:
the driver sets `ADMIN_PASS` for the length of the boot and never writes it down.
