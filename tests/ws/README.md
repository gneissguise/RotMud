# WebSocket journey

One session through the real endpoint with the client in another process, kept as
a transcript a person can read. `tools/ws-journey.sh` is the driver; `journey.steps`
is the session. The mechanics and the reasons are in
[testing](../../docs/development/testing.md#18-terminal-journeys).

```bash
tools/ws-journey.sh            # run it, keeping artifacts/ws
tools/ws-journey.sh --check    # print the websocat version and parse the steps
```

## The step file

One directive per line, in order:

| Directive | Meaning |
| --- | --- |
| `send: <text>` | Write one frame. A payload beginning with `@BIN@` goes out as a binary frame with the prefix stripped; an empty payload is the blank line the pager advances on |
| `wait: <regex>` | An extended regular expression that has to appear before `MUD_WS_WAIT` (15 s) expires |

The driver resumes reading after the text that matched, not after the end of the
file, so two patterns in one frame are two waits. A failed wait ends the run,
because the remaining steps would fail the same way.

## What it drives

The binary hello with protocol 1 and `maxLine` 254, the login walk from
`get-name` to `get-old-password`, `read-motd`, and `playing`, `server.echo` masking on and then
off, the licence banner, the name and password prompts, the message-of-the-day acknowledgement, a
prompt after `look`, `say`, and `score`, the pager on `help colours` where a blank line
advances and a word cancels, a `line-too-long` refusal the session survives, and
the 1000 close. The development host reuses transient characters to exercise the existing-login path.

Two facts are out of scope and named in the step file's header: the prompt's
missing trailing newline, which this transport cannot show because `websocat`
terminates what it receives, and the room's contents, because mobiles wander.

## The transcript

`artifacts/ws/transcript.log` holds what the client received. Binary frames are
written with the `@BIN@` prefix, so the JSON control frames and the game text are
distinguishable in one file. `server.log` and `client.log` sit beside it; the
client's stderr is empty on a clean run.

The client is `websocat` (MIT), which the journey invokes as a separate process
and does not distribute. `WEBSOCAT` points the driver at another binary, which
is how the missing-client path is exercised.
