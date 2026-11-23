// The terminal frame: one xterm instance, the fit addon, and the WebGL renderer when it is
// available. 8.3 adds the WebSocket on top of the handle this file exposes.

(() => {
    "use strict";

    const host = document.getElementById("terminal");

    if (!host || typeof window.Terminal !== "function") {
        return;
    }

    // The palette lives in style.css so the frame and the terminal cannot drift apart.
    const styles = getComputedStyle(document.documentElement);
    const colour = (name, fallback) => styles.getPropertyValue(name).trim() || fallback;

    const terminal = new window.Terminal({
        theme: {
            background: colour("--bg", "#0d0f14"),
            foreground: colour("--ink", "#cdd3e0"),
            cursor: colour("--accent", "#8fd4ff"),
            cursorAccent: colour("--bg", "#0d0f14"),
            selectionBackground: colour("--line", "#262c38"),
            black: colour("--ansi-black", "#1a1f29"),
            red: colour("--ansi-red", "#e06c75"),
            green: colour("--ansi-green", "#98c379"),
            yellow: colour("--ansi-yellow", "#e5c07b"),
            blue: colour("--ansi-blue", "#61afef"),
            magenta: colour("--ansi-magenta", "#c678dd"),
            cyan: colour("--ansi-cyan", "#56b6c2"),
            white: colour("--ansi-white", "#cdd3e0"),
            brightBlack: colour("--ansi-bright-black", "#5c6370"),
            brightRed: colour("--ansi-bright-red", "#ff7b72"),
            brightGreen: colour("--ansi-bright-green", "#a5e075"),
            brightYellow: colour("--ansi-bright-yellow", "#ffd166"),
            brightBlue: colour("--ansi-bright-blue", "#8fd4ff"),
            brightMagenta: colour("--ansi-bright-magenta", "#e29cf5"),
            brightCyan: colour("--ansi-bright-cyan", "#7ce8f0"),
            brightWhite: colour("--ansi-bright-white", "#f4f6fb"),
        },
        fontFamily: colour("--font", "monospace"),
        fontSize: 15,
        lineHeight: 1.2,
        cursorBlink: true,
        // The design contract asks for at least 5,000 lines and no paging in the first version.
        scrollback: 5000,
    });

    const fit = new window.FitAddon.FitAddon();
    terminal.loadAddon(fit);

    // WebGL is the fast renderer and the one that silently degrades: a browser without a usable
    // context throws on construction, and a lost context has to take the addon with it rather than
    // leaving a blank grid, so the canvas renderer is the fallback in both cases.
    if (window.WebglAddon) {
        try {
            const webgl = new window.WebglAddon.WebglAddon();
            webgl.onContextLoss(() => webgl.dispose());
            terminal.loadAddon(webgl);
        } catch (error) {
            console.warn("RotMud: the WebGL renderer is unavailable, using the canvas one.", error);
        }
    }

    // The container holds the loading note until this point, and xterm appends rather than replaces.
    host.replaceChildren();
    terminal.open(host);

    // ---------------------------------------------------------------------------------------
    // Session: the wire client described by docs/protocol/websocket.md. A text frame is game
    // output or a line of input; a binary frame is a JSON control message. The frame type is
    // the whole discriminator, so nothing is ever parsed twice.
    // ---------------------------------------------------------------------------------------

    const PROTOCOL = 1;
    const CLIENT_NAME = "rotmud-web/1 xterm.js/5.5.0";
    // Completed lines kept for Up/Down recall. A session at a keyboard can easily type more than
    // fifty in an evening, and losing the earlier half of the evening costs nothing in memory.
    const MAX_HISTORY = 500;
    const MAX_PENDING = 10;
    // Codes worth a reconnect: going away, an internal error, the idle timeout, a slow consumer,
    // and 1006, which is what the browser reports when the server dies without a close frame.
    // 1008 and 4003 are policy rejections, so they are deliberately absent.
    const RECONNECTABLE = [1001, 1006, 1011, 4000, 4002];
    const RECONNECT_MAX_SECONDS = 15;
    // Consecutive automatic retries before the client waits for the user. A successful open
    // resets the count, so three failed attempts in a row is the whole budget for one outage.
    const MAX_RECONNECT_ATTEMPTS = 3;
    const SEQUENCES = [
        "\x1b[A", "\x1b[B", "\x1b[C", "\x1b[D",
        "\x1b[H", "\x1b[F", "\x1b[3~", "\x1b[1~", "\x1b[4~",
        "\x1bOH", "\x1bOF",
    ];

    const status = document.getElementById("connection");
    const notice = document.getElementById("notice");
    const reconnectButton = document.getElementById("reconnect");
    const disconnectButton = document.getElementById("disconnect");

    reconnectButton?.addEventListener("click", () => {
        connect();
        terminal.focus();
    });

    disconnectButton?.addEventListener("click", () => {
        disconnect();
        terminal.focus();
    });

    const session = {
        socket: null,
        masked: false,
        maxLine: 254,
        pending: [],
        retrySeconds: 0,
        retryAttempt: 0,
        retryTimer: 0,
        manualClose: false,
    };

    // The local line buffer, plus the text the server last left on the active line. That text is
    // the prompt, and a redraw has to put it back because the prompt carries no newline.
    const edit = { text: "", cursor: 0 };
    let prompt = "";
    const history = [];
    let historyIndex = 0;
    let draft = "";

    function setStatus(state, label) {
        if (status) {
            status.dataset.state = state;
            status.textContent = label;
        }

        updateControls();
    }

    // The two controls mirror the connection: reconnect is offered while nothing is live, and
    // disconnect while there is a socket to close or a retry to cancel.
    function updateControls() {
        const socket = session.socket;
        const active = socket !== null && socket.readyState <= WebSocket.OPEN;
        const retrying = session.retryTimer !== 0;

        if (reconnectButton) {
            reconnectButton.disabled = active;
        }

        if (disconnectButton) {
            disconnectButton.disabled = !active && !retrying;
        }
    }

    function setNotice(text) {
        if (notice) {
            notice.textContent = text;
        }
    }

    function writeNotice(text) {
        terminal.write(`\r\n\x1b[90m${text}\x1b[0m\r\n`);
        prompt = "";
    }

    // Manual connection: the user asked for it, so the retry ladder starts again from the top.
    function connect() {
        cancelRetry();
        session.retryAttempt = 0;
        session.retrySeconds = 0;
        open();
    }

    // Ends the connection at the user's request, and cancels any automatic retry waiting behind
    // it. Closing a socket that is still connecting reports 1006, which is otherwise
    // reconnectable, so the manual flag is what keeps the close handler from scheduling another.
    function disconnect() {
        cancelRetry();
        session.retryAttempt = 0;
        session.retrySeconds = 0;

        const socket = session.socket;

        if (!socket) {
            setStatus("offline", "disconnected");
            setNotice("disconnected");
            writeNotice("Disconnected. Reconnect with the button or press Enter.");
            return;
        }

        session.manualClose = true;
        socket.close(1000, "client disconnect");
    }

    function cancelRetry() {
        if (session.retryTimer) {
            clearTimeout(session.retryTimer);
            session.retryTimer = 0;
        }
    }

    function open() {
        if (session.socket && session.socket.readyState <= WebSocket.OPEN) {
            return;
        }

        const scheme = window.location.protocol === "https:" ? "wss:" : "ws:";
        const socket = new WebSocket(`${scheme}//${window.location.host}/ws`);
        socket.binaryType = "arraybuffer";
        session.socket = socket;
        setStatus("connecting", "connecting");
        setNotice("");

        socket.addEventListener("open", () => {
            if (session.socket !== socket) {
                return;
            }

            session.retrySeconds = 0;
            session.retryAttempt = 0;
            setStatus("online", "connected");
            sendControl({ type: "client.hello", protocol: PROTOCOL, client: CLIENT_NAME });
            reportResize();
            sendPending();
            terminal.focus();
        });

        socket.addEventListener("message", (event) => {
            if (typeof event.data === "string") {
                renderOutput(event.data);
            } else {
                handleControl(event.data);
            }
        });

        socket.addEventListener("close", (event) => {
            if (session.socket !== socket) {
                // A socket replaced by a manual reconnect finished closing; its state is stale.
                return;
            }

            session.socket = null;
            // A line queued for a session that just died must not arrive on the next login.
            session.pending.length = 0;

            const manual = session.manualClose;
            session.manualClose = false;

            setStatus("offline", "disconnected");

            if (manual) {
                setNotice("disconnected");
                return;
            }

            const detail = event.reason ? `: ${event.reason}` : "";
            writeNotice(`Connection closed (${event.code}${detail}).`);

            if (RECONNECTABLE.includes(event.code)) {
                scheduleReconnect();
            } else {
                setNotice("reconnect with the button or press Enter");
            }
        });

        // The close event that follows carries the code, so this only names the moment.
        socket.addEventListener("error", () => setNotice("the connection failed"));
    }

    // Exponential backoff, capped and finite: 1, then 2, then 4 seconds. After the third
    // automatic retry the client stops, so a host that stays down is not hammered forever.
    function scheduleReconnect() {
        if (session.retryAttempt >= MAX_RECONNECT_ATTEMPTS) {
            session.retryAttempt = 0;
            session.retrySeconds = 0;
            setStatus("offline", "disconnected");
            setNotice(`gave up after ${MAX_RECONNECT_ATTEMPTS} retries`);
            writeNotice(
                `Gave up after ${MAX_RECONNECT_ATTEMPTS} retries. ` +
                "Reconnect with the button or press Enter.");
            return;
        }

        session.retryAttempt += 1;
        session.retrySeconds = session.retrySeconds === 0
            ? 1
            : Math.min(session.retrySeconds * 2, RECONNECT_MAX_SECONDS);

        const attempt = session.retryAttempt;
        const seconds = session.retrySeconds;
        setStatus("connecting", `reconnecting in ${seconds}s (${attempt}/${MAX_RECONNECT_ATTEMPTS})`);
        writeNotice(
            `Reconnecting in ${seconds} second${seconds === 1 ? "" : "s"} ` +
            `(attempt ${attempt} of ${MAX_RECONNECT_ATTEMPTS}), or press Enter now.`);

        session.retryTimer = setTimeout(() => {
            session.retryTimer = 0;
            open();
        }, seconds * 1000);
    }

    function sendControl(message) {
        const socket = session.socket;

        if (socket && socket.readyState === WebSocket.OPEN) {
            // A browser sends a string as a text frame, so the JSON has to be encoded to bytes:
            // the frame type is the protocol's discriminator, and a text frame is player input.
            socket.send(new TextEncoder().encode(JSON.stringify(message)));
        }
    }

    function sendLine(text) {
        const socket = session.socket;

        if (socket && socket.readyState === WebSocket.OPEN) {
            socket.send(`${text}\n`);
            return;
        }

        // Typing before the socket is open holds the line until it is, as the contract asks.
        if (session.pending.length < MAX_PENDING) {
            session.pending.push(text);
        }
    }

    function sendPending() {
        for (const text of session.pending.splice(0)) {
            sendLine(text);
        }
    }

    function reportResize() {
        if (session.socket && session.socket.readyState === WebSocket.OPEN) {
            sendControl({ type: "client.resize", cols: terminal.cols, rows: terminal.rows });
        }
    }

    function handleControl(payload) {
        let message;

        try {
            message = JSON.parse(new TextDecoder().decode(payload));
        } catch (error) {
            setNotice("the server sent a control frame that is not JSON");
            return;
        }

        if (!message || typeof message.type !== "string") {
            return;
        }

        switch (message.type) {
            case "server.hello":
                if (typeof message.maxLine === "number" && message.maxLine > 0) {
                    session.maxLine = message.maxLine;
                }

                if (typeof message.protocol === "number" && message.protocol !== PROTOCOL) {
                    writeNotice(`This client speaks protocol ${PROTOCOL}; this server speaks ${message.protocol}.`);
                    session.socket?.close();
                }
                break;

            case "server.echo":
                // The frame arrives before the prompt it applies to, so nothing is repainted here:
                // only the keystroke path changes, and it reads the flag as it goes.
                session.masked = message.mask === true;
                setNotice(session.masked ? "input hidden" : "");
                break;

            case "server.ping":
                sendControl({ type: "client.pong", nonce: message.nonce ?? 0 });
                break;

            case "server.error":
                // Non-fatal: the connection stays up, so this is a notice rather than a failure.
                setNotice(`${message.code}: ${message.message}`);
                break;

            default:
                // server.state and anything a newer server adds: ignored, per the contract.
                break;
        }
    }

    function renderOutput(text) {
        // Output that arrives while a line is half typed would otherwise be spliced into it, so the
        // cursor is moved off that line first and the input is repainted underneath afterwards.
        if (edit.text.length > 0) {
            terminal.write("\r\n");
        }

        terminal.write(text);
        rememberPrompt(text);

        if (edit.text.length > 0 && endedWithBreak(text)) {
            repaint();
        }
    }

    function endedWithBreak(text) {
        return text.endsWith("\n") || text.endsWith("\r");
    }

    function rememberPrompt(text) {
        let cut = -1;

        for (let index = text.length - 1; index >= 0; index -= 1) {
            const code = text.charCodeAt(index);

            if (code === 10 || code === 13) {
                cut = index;
                break;
            }
        }

        if (cut < 0) {
            prompt += text;
            return;
        }

        // A payload that ends on a break says nothing about what comes next, so the prompt already
        // on the line is kept: it is the one the input has to be repainted under.
        const tail = text.slice(cut + 1);

        if (tail.length > 0) {
            prompt = tail;
        }
    }

    function repaint() {
        // Rewrite the prompt and the buffer, then step back to the cursor. A line that has already
        // wrapped is cleared only from its last row, which is the one limit of this redraw and sits
        // past the 254 character cap at any ordinary window width.
        terminal.write("\r\x1b[K");
        terminal.write(prompt);

        // A masked line is never drawn, so the cursor stays where the prompt ended.
        if (session.masked) {
            return;
        }

        terminal.write(edit.text.slice(0, edit.cursor));

        const tail = edit.text.length - edit.cursor;

        if (tail > 0) {
            terminal.write(edit.text.slice(edit.cursor));
            terminal.write("\b".repeat(tail));
        }
    }

    function insert(text) {
        if (edit.text.length + text.length > session.maxLine) {
            setNotice(`input is limited to ${session.maxLine} characters`);
            return;
        }

        const atEnd = edit.cursor === edit.text.length;
        edit.text = edit.text.slice(0, edit.cursor) + text + edit.text.slice(edit.cursor);
        edit.cursor += text.length;

        if (session.masked) {
            return;
        }

        if (atEnd) {
            terminal.write(text);
        } else {
            repaint();
        }
    }

    function backspace() {
        if (edit.cursor === 0) {
            return;
        }

        edit.text = edit.text.slice(0, edit.cursor - 1) + edit.text.slice(edit.cursor);
        edit.cursor -= 1;

        if (session.masked) {
            return;
        }

        if (edit.cursor === edit.text.length) {
            terminal.write("\b \b");
        } else {
            repaint();
        }
    }

    function deleteForward() {
        if (edit.cursor >= edit.text.length) {
            return;
        }

        edit.text = edit.text.slice(0, edit.cursor) + edit.text.slice(edit.cursor + 1);
        repaint();
    }

    function deleteWord() {
        if (edit.cursor === 0) {
            return;
        }

        let start = edit.cursor;

        while (start > 0 && edit.text[start - 1] === " ") {
            start -= 1;
        }

        while (start > 0 && edit.text[start - 1] !== " ") {
            start -= 1;
        }

        edit.text = edit.text.slice(0, start) + edit.text.slice(edit.cursor);
        edit.cursor = start;
        repaint();
    }

    function moveTo(position) {
        const target = Math.max(0, Math.min(position, edit.text.length));

        if (target === edit.cursor) {
            return;
        }

        edit.cursor = target;
        repaint();
    }

    function recall(text) {
        edit.text = text;
        edit.cursor = text.length;
        repaint();
    }

    function historyUp() {
        if (history.length === 0) {
            return;
        }

        if (historyIndex === 0) {
            draft = edit.text;
        }

        if (historyIndex < history.length) {
            historyIndex += 1;
        }

        recall(history[history.length - historyIndex]);
    }

    function historyDown() {
        if (historyIndex === 0) {
            return;
        }

        historyIndex -= 1;
        recall(historyIndex === 0 ? draft : history[history.length - historyIndex]);
    }

    function submit() {
        const text = edit.text;

        terminal.write("\r\n");
        edit.text = "";
        edit.cursor = 0;
        prompt = "";
        historyIndex = 0;
        draft = "";
        setNotice("");

        if (text.length > 0 && !session.masked) {
            history.push(text);

            if (history.length > MAX_HISTORY) {
                history.shift();
            }
        }

        // Enter on a dead connection is the reconnect the close message advertises.
        if (!session.socket) {
            connect();
        }

        // A blank line is input: the pager advances on it, and the interpreter ignores it. It is
        // only sent on a live socket, because a blank line queued for a new connection would arrive
        // as an empty name and close the session the Enter key just asked for.
        if (text.length > 0) {
            sendLine(text);
        } else if (session.socket && session.socket.readyState === WebSocket.OPEN) {
            sendLine("");
        }
    }

    function handleControlCharacter(code) {
        switch (code) {
            case 1: // Ctrl+A
                moveTo(0);
                break;

            case 3: // Ctrl+C, which drops the line rather than the connection.
                terminal.write("^C\r\n");
                edit.text = "";
                edit.cursor = 0;
                prompt = "";
                historyIndex = 0;
                break;

            case 5: // Ctrl+E
                moveTo(edit.text.length);
                break;

            case 12: // Ctrl+L
                // A clear while a secret is being typed would leave the session looking blank.
                if (session.masked) {
                    break;
                }

                terminal.clear();
                prompt = "";
                repaint();
                break;

            case 21: // Ctrl+U
                edit.text = edit.text.slice(edit.cursor);
                edit.cursor = 0;
                repaint();
                break;

            case 23: // Ctrl+W
                deleteWord();
                break;

            default:
                break;
        }
    }

    function readSequence(data, start) {
        for (const sequence of SEQUENCES) {
            if (data.startsWith(sequence, start)) {
                return sequence;
            }
        }

        // An escape this client does not use: consume the sequence rather than inserting it.
        if (data.startsWith("\x1b[", start)) {
            let end = start + 2;

            while (end < data.length && data.charCodeAt(end) >= 0x20 && data.charCodeAt(end) <= 0x3f) {
                end += 1;
            }

            return data.slice(start, Math.min(end + 1, data.length));
        }

        return data.slice(start, Math.min(start + 2, data.length));
    }

    function handleEscape(sequence) {
        // Recalling an earlier command into a password prompt is a trap, and so is drawing it.
        if (session.masked && (sequence === "\x1b[A" || sequence === "\x1b[B")) {
            return;
        }

        switch (sequence) {
            case "\x1b[A": historyUp(); break;
            case "\x1b[B": historyDown(); break;
            case "\x1b[C": moveTo(edit.cursor + 1); break;
            case "\x1b[D": moveTo(edit.cursor - 1); break;
            case "\x1b[H":
            case "\x1b[1~":
            case "\x1bOH": moveTo(0); break;
            case "\x1b[F":
            case "\x1b[4~":
            case "\x1bOF": moveTo(edit.text.length); break;
            case "\x1b[3~": deleteForward(); break;
            default: break;
        }
    }

    function handleInput(data) {
        for (let index = 0; index < data.length; index += 1) {
            const char = data[index];

            if (char === "\x1b") {
                const sequence = readSequence(data, index);
                index += Math.max(0, sequence.length - 1);
                handleEscape(sequence);
                continue;
            }

            const code = data.charCodeAt(index);

            if (code === 13 || code === 10) {
                submit();
                continue;
            }

            if (code === 127 || code === 8) {
                backspace();
                continue;
            }

            if (code < 32) {
                handleControlCharacter(code);
                continue;
            }

            insert(char);
        }
    }

    terminal.onData(handleInput);

    // Fitted after the session exists, because a fit reports the size to the server.
    function resize() {
        fit.fit();
        reportResize();
    }

    resize();

    if (typeof ResizeObserver === "function") {
        new ResizeObserver(resize).observe(host);
    } else {
        window.addEventListener("resize", resize);
    }

    terminal.focus();

    terminal.write(`\x1b[1;36mRotMud\x1b[0m  \x1b[90m${window.location.host}\x1b[0m\r\n\r\n`);
    connect();

    // The handles the rest of the client (and a console session) can use.
    window.rotmud = { terminal, fit, connect, disconnect, session };
})();
