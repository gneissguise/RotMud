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

    const resize = () => fit.fit();
    resize();

    if (typeof ResizeObserver === "function") {
        new ResizeObserver(resize).observe(host);
    } else {
        window.addEventListener("resize", resize);
    }

    terminal.focus();

    // Written through the parser rather than the DOM, which is what proves SGR rendering works.
    terminal.write(
        [
            "\x1b[1;36mRotMud\x1b[0m  \x1b[90mthe terminal is live.\x1b[0m",
            "",
            "The WebSocket client arrives in the next milestone; until then any client can log in at",
            "\x1b[36m/ws\x1b[0m.",
            "",
        ].join("\r\n"),
    );

    // The seam 8.3 binds to: the socket needs the terminal to render into and the buffer to send.
    window.rotmud = { terminal, fit };
})();
