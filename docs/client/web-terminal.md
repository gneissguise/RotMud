# Browser Terminal Client

**Status:** Reference. `content/wwwroot` serves the shell with the xterm.js emulator
mounted in it, `terminal.js` speaks the wire protocol and owns the line editor,
and a password is hidden while it is typed. The wire contract is in
[the WebSocket protocol](../protocol/websocket.md). Checked against the port on
2026-11-04.

## 1. Stack

| Component | Version | Where | Role |
| --- | --- | --- | --- |
| `@xterm/xterm` | 5.5.0 | `content/wwwroot/vendor/xterm/xterm.js`, `xterm.css` | Terminal emulator and SGR rendering |
| `@xterm/addon-fit` | 0.10.0 | `content/wwwroot/vendor/xterm/addon-fit.js` | Resize the terminal to its container |
| `@xterm/addon-webgl` | 0.18.0 | `content/wwwroot/vendor/xterm/addon-webgl.js` | GPU renderer, with canvas fallback |
| `terminal.js` | n/a | `content/wwwroot/terminal.js` | Terminal construction, the socket, input framing, and control messages |
| `index.html`, `style.css` | n/a | `content/wwwroot/` | The shell, its palette, and the frame the terminal fills |

Versions are pinned and the three packages are vendored rather than loaded from a
CDN, so a deployment does not depend on a third party at boot. The provenance,
the exact download commands, and the one change applied to the published builds
(the trailing source map reference is removed) are recorded in
`content/wwwroot/vendor/xterm/README.md`, and the MIT notice is in
[THIRD-PARTY-NOTICES.md](../../THIRD-PARTY-NOTICES.md).

The ANSI palette is CSS: `style.css` declares `--ansi-*` variables and
`terminal.js` reads them into the xterm theme, so the frame and the terminal
cannot drift apart.

Open the client at the server root: `http://localhost:5286/` on the launch
profiles, `http://localhost:5000/` with `--no-launch-profile`, or whatever
`Now listening on:` reports. `terminal.js` derives the socket URL from the page
origin (`ws:` or `wss:`, the same host and port, then `/ws`), so no configuration
is needed on the client.

## 2. Boot sequence

1. Load `index.html`, create the terminal, and attach the fit addon. **Done in 8.2.** The scripts
   are deferred and ordered: xterm first, then the two addons, then `terminal.js`, which also
   exposes `window.rotmud` for a console session to use.
2. Open the WebSocket to `/ws` using `ws://` or `wss://` from the page scheme. **Done in 8.3.**
3. Send `client.hello` as a binary control frame. **Done in 8.3**, and the encoding is not
   optional: a browser sends a string as a *text* frame, and the server reads text as player
   input, so the JSON is encoded to bytes before it is sent.
4. Wait for `server.hello`. If the protocol version is unsupported, show a
   message and stop. **Done in 8.3**, including the `maxLine` it advertises.
5. Render text frames as they arrive. **Done in 8.3**, with the input line repainted underneath
   output that lands mid-typing.
6. On close, show the close code and offer reconnect. **Done in 8.3**: the code and the reason are
   printed, and Enter reopens the socket for the codes worth retrying.

The terminal is usable for typing before `server.hello` arrives, but input is
queued until the socket is open.

## 3. Rendering contract

- Append every text frame to the terminal. Never replace the buffer.
- A frame may end mid-line. Do not assume line boundaries.
- The server sends `\r\n` for line breaks. Do not translate them again.
- The prompt has no trailing newline. Render it on the active line and keep the
  cursor after it.
- SGR sequences are already in the stream. Do not reparse `{}` tokens in the
  browser; the client displays the server's ANSI output verbatim.
- Keep a scrollback of at least 5,000 lines. Do not implement paging in the
  first version.
- Clear the screen only on an explicit server clear sequence or a client reset.

## 4. Input

**Implemented in 8.3 and 8.4.** The mask is the client's whole job, because the
server never echoes: `insert`, `backspace`, `repaint`, the history, Ctrl+L, and
Up/Down all consult the flag `server.echo` sets, so a masked line is never drawn
and never replayed.

- Assemble input into a line buffer. Send each completed line as a text frame
  with a trailing `\n`.
- Handle `Enter`, `Backspace`, arrow keys for local editing, and paste.
- Send at most 254 characters per line. Truncate locally as a convenience; the
  server rejects a longer line with `server.error` `line-too-long`.
- Do not send control sequences for line editing to the server. Only the final
  line is sent.
- Local echo is on by default. It is disabled while `server.echo` reports
  `mask: true`.
- Keep the last 500 completed lines for Up/Down recall, and never store a line
  that was typed while masked. This is separate from the 5,000 line rendering
  scrollback: the history is what the arrow keys walk, the scrollback is what
  the wheel scrolls.
- While masked, render nothing for typed characters, but keep the cursor in
  place. Do not store the password anywhere except the pending line buffer,
  and clear it after sending.
- On paste, split on line breaks and send each line separately.
- Send a completed blank line too, as long as the socket is open: the pager advances on one, and
  the interpreter ignores it. A blank line is not queued for a socket that is still opening,
  because it would arrive as an empty name and close the session.

## 5. Control messages

Client sends:

```json
{ "type": "client.hello", "protocol": 1, "client": "xterm.js" }
{ "type": "client.resize", "cols": 120, "rows": 40 }
{ "type": "client.pong", "nonce": 1730000000 }
```

Client handles:

| Message | Action |
| --- | --- |
| `server.hello` | Validate `protocol`, store `maxLine`, enable rendering |
| `server.echo` | Toggle local echo masking. It arrives before the prompt it applies to, so record it and repaint nothing |
| `server.state` | Optional debug display; never show raw state to players |
| `server.ping` | Reply `client.pong` with the same nonce |
| `server.error` | Show a non-blocking notice in the status bar |

Unknown message types are ignored.

## 6. Connection and reconnect

**Implemented in 8.3**, with two additions: `1006`, which is what a browser
reports when the server dies without a close frame, is retried too because it is
the commonest disconnect of all, and the ladder is bounded so a dead host stops
consuming attempts.

- Reconnect automatically at most three times per outage: 1, 2, then 4 seconds.
  After the third failure the client stops and reports `gave up after 3 retries`.
- A successful open resets the counter, so the next outage gets a full ladder.
- The `disconnect` button closes the socket with `1000` and cancels any pending
  retry. A deliberate disconnect never starts the ladder.
- The `reconnect` button opens a fresh socket and resets the counter. It is the
  way back in after the ladder gives up, and pressing Enter in the terminal does
  the same thing while the socket is closed.
- Do not auto-reconnect after close code 1008 or 4003. Those are policy
  rejections and will repeat.
- After reconnect, the player must authenticate again. There is no session
  resume in protocol version 1.
- If the name is still link-dead, the login flow reaches `CON_BREAK_CONNECT`
  and requires the password.

## 7. Resize

- Use `FitAddon.fit()` on container resize and on `ResizeObserver`.
- Debounce resize events to 100 ms.
- Send `client.resize` with `cols` and `rows` after the fit settles.
- The server uses the size only for future paging decisions. The game stream
  does not wrap to terminal width in version 1.

## 8. Errors and status

Show a small status bar with:

- Connection state (connecting, open, reconnecting, closed).
- The last `server.error` code in human-readable form.
- Bottom controls, to the right of the connection light and the notice label
  after it: `reconnect` is enabled whenever the socket is not open or already
  trying, and `disconnect` is enabled only while the socket is open or a retry
  is pending. The notice keeps its own width and the controls follow it, so a
  long message pushes them along instead of hiding underneath.

Map close codes:

| Code | Message |
| --- | --- |
| 1000 | Disconnected |
| 1001 | Server restarting |
| 1007 | Invalid data from client |
| 1008 | Connection rejected |
| 1011 | Server error |
| 4000 | Idle timeout |
| 4001 | Protocol error |
| 4002 | Connection too slow |
| 4003 | Origin rejected |

## 9. Accessibility and fallback

- The terminal must be keyboard reachable and expose a visible focus outline.
- Announce connection state changes through an ARIA live region.
- If WebGL is unavailable, fall back to the canvas renderer.
- If WebSocket is unavailable, show a static message; do not attempt a Telnet
  fallback.

## 10. File layout and tests

Files:

```text
content/wwwroot/index.html
content/wwwroot/style.css
content/wwwroot/terminal.js
content/wwwroot/vendor/...
```

`TerminalJourneyTests` in `tests/RotMud.Tests.E2E/Browser` drives this client in Chromium against
a real Kestrel host and covers the banner, the masked login, the prompt on the active line, ANSI
colour, pager advance and quit, resize, reconnect, and a phone viewport. It is described in
[testing](../development/testing.md#15-browser-journeys).

What automation cannot judge, and a person should still check:

1. Kill the server, confirm the 1, 2, 4 second retries and the `gave up after 3
   retries` notice, then press `reconnect` once the server is back.
2. Paste multi-line text, confirm each line is sent as a command.
3. Read a screen of ordinary play for legibility: colour, wrapping, and the cursor position after a
   long output.

## Related

- [WebSocket protocol](../protocol/websocket.md)
- [ANSI and prompt](../reference/ansi-and-prompt.md)
