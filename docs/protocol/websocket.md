# WebSocket Protocol

**Status:** Reference. The `/ws` endpoint, control messages, login flow,
outbound writer, origin allowlist, heartbeat, and browser client are live. This
page is the canonical wire contract; the client page links here. Checked against
the port on 2026-12-03.

The transport replaces Telnet with WebSocket over Kestrel. The browser client
renders with xterm.js. There is no Telnet negotiation, no IAC byte stream, and
no server-side terminal emulation.

## 1. Endpoint

| Property | Value |
| --- | --- |
| Path | `/ws` |
| Scheme | `ws://` in development, `wss://` behind a TLS proxy |
| Subprotocol | none |
| Text frames | UTF-8 game stream |
| Binary frames | UTF-8 JSON control messages |
| Max frame | 8 KiB |
| Max line | 254 characters (`MAX_INPUT_LENGTH - 2`, after canonicalisation) |

The text/binary split is the protocol's type discriminator. A game line never
needs JSON parsing, and a control message is never mistaken for player input.

### Connecting by hand

```bash
websocat --text --no-line ws://localhost:5000/ws
```

`--no-line` keeps the `\r\n` breaks the server sends. Without it, websocat's
line mode collapses each break into a space, which turns a page of output into
one long line. Text frames are player input, so a name can be the first line.

`client.hello` is optional. The server sends `server.hello` as soon as the
upgrade completes, and the client frame only selects the protocol version, so a
client that omits it still reaches the name prompt. Add
`--binary-prefix='@BIN@'` to print the binary control frames and to send one: a
line beginning with that prefix leaves as a binary frame with the prefix
stripped.

```text
@BIN@{"type":"server.hello","protocol":1,"encoding":"utf-8","ansi":true,"maxLine":254}
@BIN@{"type":"server.state","state":"get-name"}
Welcome to RotMud, a C# port of the RoT 1.4 codebase.
...
What name do you wish to use?
```

## 2. Connection sequence

```mermaid
sequenceDiagram
    participant C as Browser
    participant S as Kestrel
    C->>S: WebSocket upgrade /ws
    S-->>C: 101 Switching Protocols
    S-->>C: binary server.hello
    S-->>C: binary server.state get-name
    S-->>C: text login banner
    C->>S: binary client.hello (optional version check)
    C->>S: text player name
    S-->>C: binary server.echo mask=true
    C->>S: text password
    S-->>C: binary server.echo mask=false
    Note over C,S: Login state machine continues
    S-->>C: text game output + prompt
```

The server greets first. `server.hello`, `server.state`, and the banner arrive as
soon as the upgrade completes, and `client.hello` is only a version check, so a
client may send it later or omit it.

## 3. Text frames

### Client to server

- Each frame contains one or more lines of input.
- Lines are separated by `\n`, `\r`, or `\r\n`. Consecutive terminators are
  consumed as one break.
- The line is canonicalised exactly as `read_from_buffer` does: only printable
  ASCII survives, backspace deletes the previous character, and a blank line
  becomes a single space so an argument-less command still dispatches.
- The server does not trim trailing spaces. The interpreter strips leading
  spaces and applies its own rules.
- A line longer than 254 characters is rejected, not truncated. The server
  sends `server.error` with `line-too-long`, discards the line, and keeps the
  connection open, matching the C "Line too long." path.
- A leading `!` repeats the previous command. Repeat counters warn at 25 and 35
  and substitute `quit` at 45.
- A frame containing more than 64 lines is rejected with close code 1008.
- NUL bytes are rejected with close code 1007.
- Invalid UTF-8 is rejected with close code 1007.

The server does not echo input. The client renders local echo, except while
`server.echo` says masking is active.

### Server to client

- Each frame is a UTF-8 text chunk containing ANSI SGR sequences.
- Lines end with `\r\n`. Internal ROT strings use `\n\r`; the writer normalizes
  to `\r\n` for the browser.
- The prompt is sent without a trailing newline and flushed immediately. See
  [ANSI and prompt](../reference/ansi-and-prompt.md).
- A chunk may end mid-line. The client must append, not replace, its buffer.
- Server output is never JSON and never contains control metadata.

## 4. Binary control frames

Every binary frame is a UTF-8 JSON object with a `type` string. Unknown types
are ignored. Unknown fields are ignored.

### Client control messages

| Type | Fields | Purpose |
| --- | --- | --- |
| `client.hello` | `protocol`, `client` | Declares protocol version and client name |
| `client.resize` | `cols`, `rows` | Terminal size, for future paging decisions |
| `client.pong` | `nonce` | Heartbeat reply |

```json
{ "type": "client.hello", "protocol": 1, "client": "xterm.js/5.5" }
{ "type": "client.resize", "cols": 120, "rows": 40 }
{ "type": "client.pong", "nonce": 1730000000 }
```

### Server control messages

| Type | Fields | Purpose |
| --- | --- | --- |
| `server.hello` | `protocol`, `encoding`, `ansi`, `maxLine` | Protocol parameters |
| `server.echo` | `mask` | Enable or disable password masking |
| `server.state` | `state` | Current login state for diagnostics |
| `server.ping` | `nonce` | Heartbeat request |
| `server.error` | `code`, `message` | Non-fatal protocol or input error |

```json
{ "type": "server.hello", "protocol": 1, "encoding": "utf-8", "ansi": true, "maxLine": 254 }
{ "type": "server.echo", "mask": true }
{ "type": "server.state", "state": "get-old-password" }
{ "type": "server.ping", "nonce": 1730000000 }
{ "type": "server.error", "code": "line-too-long", "message": "Input exceeds 254 characters" }
```

## 5. Password masking

Masking replaces the Telnet `IAC WILL ECHO` dance:

1. The login state machine enters a password state.
2. The server sends `server.echo` with `mask: true` before writing the prompt.
3. The client hides keystrokes locally but still sends the plaintext line.
4. The server consumes the line, never logs it, and sends
   `server.echo` with `mask: false`.

The server must not rely on the client to mask. It must treat the line as
sensitive regardless of client behavior.

## 6. Login state machine

States come from `rot14-src/src/merc.h`. The port keeps the same order.

| State | Value | Client sends | Notes |
| --- | --- | --- | --- |
| `CON_GET_NAME` | 1 | Player name | Empty name disconnects |
| `CON_GET_OLD_PASSWORD` | 2 | Password | Masked |
| `CON_CONFIRM_NEW_NAME` | 3 | `Y` or `N` | New character only |
| `CON_GET_NEW_PASSWORD` | 4 | Password | Masked |
| `CON_CONFIRM_NEW_PASSWORD` | 5 | Password | Masked |
| `CON_GET_NEW_RACE` | 6 | Race selection | |
| `CON_GET_NEW_SEX` | 7 | Sex selection | |
| `CON_GET_NEW_CLASS` | 8 | Class selection | |
| `CON_GET_ALIGNMENT` | 9 | Alignment | |
| `CON_DEFAULT_CHOICE` | 10 | Menu choice | |
| `CON_GEN_GROUPS` | 11 | Weapon group | |
| `CON_PICK_WEAPON` | 12 | Weapon choice | |
| `CON_READ_IMOTD` | 13 | Continue | |
| `CON_READ_MOTD` | 14 | Continue | Enters play |
| `CON_BREAK_CONNECT` | 15 | `Y` or `N` | Link-dead takeover |
| `CON_PLAYING` | 0 | Commands | Normal game loop |

A wrong password and a nonexistent password naming an existing account must
produce the same delay and the same message. An unused name starts creation
instead, which does reveal that the name is free, exactly as `nanny` does.

A stored character document this build cannot read is a third answer, and a
deliberately different one: the credentials were right, so the player reads
`That character was saved by a newer version of this server and cannot be loaded
here. Nothing about it has been changed.` and the socket closes with 4003. The
stored row is not rewritten, so the build that wrote it can still load it.

The port reaches `CON_GET_ALIGNMENT` and then enters play, and `CON_BREAK_CONNECT`
is reached for a name that is already attached elsewhere. `CON_CONFIRM_NEW_NAME`
(no separate confirmation of the typed name), `CON_DEFAULT_CHOICE`, `CON_GEN_GROUPS`,
`CON_PICK_WEAPON`, `CON_READ_IMOTD`, and `CON_READ_MOTD` remain declared but
unreached; they arrive with the customization branch and the message of the day.

## 7. Errors and close codes

| Code | Meaning |
| --- | --- |
| 1000 | Normal closure |
| 1001 | Server going away |
| 1007 | Invalid UTF-8 or NUL in a text frame |
| 1008 | Policy violation (too many lines, oversized control message) |
| 1011 | Internal server error |
| 4000 | Idle timeout (no client input or pong) |
| 4001 | Protocol violation (an unsupported protocol version in `client.hello`) |
| 4002 | Slow consumer (outbound backlog exceeded) |
| 4003 | Origin rejected |
| 4004 | Session replaced: the same character connected from elsewhere |

Codes in the 4000 range are application-defined. The client should show a
short message and offer reconnect for 1001, 1011, 4000, and 4002. Code 4004 means
the player answered the takeover question on a second connection, so the client
should say so rather than treat it as a failure.

On a host shutdown the server asks every live connection to close with 1001 before
Kestrel's graceful stop starts, which keeps the stop to about a second instead of
waiting out the 30-second shutdown timeout. Cancelling the socket receive aborts the
transport at the same moment, so a browser can observe 1006 instead of the close frame,
and 1006 is already on the reconnect list above. The endpoint queues the departing
character's snapshot on the pulse thread, and the pulse loop drains the queue once more
before it stops, so a shutdown does not lose it.

### Refused names

A name is refused, never trimmed or quietly replaced. The rules are `check_parse_name`
(`rot14-src/src/comm.c`), applied in the source's order and case-insensitively: a prefix of a
reserved word (`all`, `auto`, `immortal`, `self`, `you`, `loner`, `honor`, and the rest), an
`Alander` variant, a name one of the `clan_table` names is a prefix of, one carrying `immortal`, a
space, or one of the screened words, a length under two or over twelve, a character that is not a
letter, a name built only from `i` and `l`, adjacent capitals, and finally a name a loaded mobile
already answers to. A refused name reads the source's five lines, beginning
`Illegal name, try another.`, then the prompt again on the same connection: the state stays
`get-name` and nothing is written to storage. The development account's own name is refused ahead of
those rules with the single line `That name is reserved.`, so a shouted `ADMIN` is told which name
it hit rather than being turned away for its capitals.

### The takeover question

Logging in a name that is already in play sets the descriptor to
`CON_BREAK_CONNECT` (wire name `break-connect`) and asks
`That character is already playing.` followed by
`Do you wish to connect anyway (Y/N)?` on the same line, with no trailing space,
matching `check_playing` in `comm.c`. `Y` detaches the other connection's
character on the pulse thread, attaches the character to this connection, and
closes the displaced socket with 4004. `N` discards the loaded document and
returns to the name prompt. Any other answer repeats the question.

## 8. Heartbeat and liveness

- The server sends `server.ping` every 30 seconds.
- The client replies `client.pong` with the same nonce.
- A connection with no input and no pong for 90 seconds is closed with 4000.
- A closed socket detaches its character at once, after the endpoint queues a
  snapshot of them, so the port has no link-dead hold to expire. A reconnect is a
  fresh login and the old socket, if it is still open, is the only case that can
  reach `CON_BREAK_CONNECT`.

`SessionHeartbeatHandler` runs on the `PulsePhase.Violence` phase, which is every
12 pulses (3 s). It sends the control frame every tenth run, so the interval is
30 s, and it compares `DescriptorData.LastClientActivity` against the 90 s
deadline on every run, so a dead connection is closed within 3 s of passing it.
Any inbound frame counts as activity, which is why a `client.pong` needs no
special case.

Kestrel also sends WebSocket protocol pings on `WebConstants.PingInterval`, set
through `WebSocketOptions.KeepAliveInterval`. Those are invisible to the
application but keep NAT mappings warm and detect dead peers below the
application layer.

## 9. Backpressure

- Inbound lines are queued in a bounded channel of 64 lines per connection.
  When it is full, surplus lines are dropped and counted rather than blocking
  the pulse loop, and the connection is closed with 1008.
- The pulse loop dispatches at most one queued command per connection per pulse,
  matching the C `incomm` hold.
- Outbound data is buffered per connection. If the backlog exceeds 1 MiB, the
  connection is closed with 4002. A stalled browser must not grow the server
  heap without limit.
- Writes from the pulse loop never await. The per-connection writer task drains
  the buffer.

## 10. Security

- Reject an `Origin` header that is not on the configured allowlist with 4003.
- Terminate TLS at the proxy; never expose plaintext WebSocket on a public
  interface.
- Apply a connection rate limit per source address and a login attempt limit per
  account.
- Do not log passwords, password frames, or raw login lines.
- Keep the control JSON parser small and strict. Reject duplicate or oversized
  fields.

## 11. Test matrix

| Test | Expected |
| --- | --- |
| Upgrade `/ws` | 101, then `server.hello` |
| Send `look\r\n` | Text output, then prompt without newline |
| Send `a\nb\n` in one frame | Two commands, dispatched one per pulse |
| Send a 255-character line | `server.error` `line-too-long`, line dropped |
| Send `!` twice | Second repeat replays the last command |
| Send invalid UTF-8 | Close 1007 |
| Send malformed control JSON | `server.error`, connection stays open |
| Omit `client.hello` | Still playable; hello is advisory |
| Password state | `server.echo mask=true`, then `mask=false` |
| 65 lines in one frame | Close 1008 |
| Stop reading output | Close 4002 after the backlog limit |
| No pong for 90 s | Close 4000 |

Every row above is covered by a test: the framing rows and the limits by
`SessionConnectionLoopTests`, which drives the loop over a scripted socket, the
journeys by `WebSocketTransportTests` against a real listener, the password state
by `LoginFlowTests`, the idle close by `SessionHeartbeatHandlerTests`, and the
repeat row by `CommandInputTests`. The slow-consumer row is covered where its
decision is made, the `OverBudget` budget in `OutboundBufferTests`, rather than
through a socket.

A reader who wants to see these frames rather than trust a case can run
`tools/ws-journey.sh`, which drives the upgrade, the hello, the login walk, the
password masking, a command batch, the pager, and the 255-character refusal
through a terminal client in another process and keeps the transcript. The steps
it asserts are `tests/ws/journey.steps`, and [testing](../development/testing.md#18-terminal-journeys)
describes the format.

## Related

- [Browser terminal](../client/web-terminal.md)
- [ANSI and prompt](../reference/ansi-and-prompt.md)
- [System topology](../architecture/overview.md)
