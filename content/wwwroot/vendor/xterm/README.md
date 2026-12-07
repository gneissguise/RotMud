# Vendored xterm

The terminal emulator is vendored rather than loaded from a CDN, so the browser client does not
depend on a third party at boot and a deployment works offline.

| File | Package | Version |
| --- | --- | --- |
| `xterm.js`, `xterm.css` | `@xterm/xterm` | 5.5.0 |
| `addon-fit.js` | `@xterm/addon-fit` | 0.10.0 |
| `addon-webgl.js` | `@xterm/addon-webgl` | 0.18.0 |

All three are MIT licensed, from https://github.com/xtermjs/xterm.js. `LICENSE` beside this file
holds the upstream notice followed by the RotMud MIT notice that covers the edit described below,
and both are repeated in [THIRD-PARTY-NOTICES.md](../../../../THIRD-PARTY-NOTICES.md).

Each file is the package's own UMD build, unmodified except for one removal: the trailing
`//# sourceMappingURL=` comment, because the maps are not vendored (`xterm.js.map` alone is 1.1 MB
of debugger data that no player downloads) and a reference to a missing file is a 404 in the
browser console.

## Re-vendoring

Change the versions in the table, then run the same commands from this directory:

```sh
base=https://cdn.jsdelivr.net/npm
curl -sS -O "$base/@xterm/xterm@5.5.0/lib/xterm.js"
curl -sS -O "$base/@xterm/xterm@5.5.0/css/xterm.css"
curl -sS -O "$base/@xterm/addon-fit@0.10.0/lib/addon-fit.js"
curl -sS -O "$base/@xterm/addon-webgl@0.18.0/lib/addon-webgl.js"
sed -i '/^\/\/# sourceMappingURL=/d' xterm.js addon-fit.js addon-webgl.js
curl -sS --max-time 60 -o LICENSE.upstream "$base/@xterm/xterm@5.5.0/LICENSE"
```

`LICENSE` is not a verbatim download: everything above the `====` separator is the upstream text
and everything below it is the RotMud MIT notice covering the edit above. A version bump refreshes
the first half from `LICENSE.upstream` and leaves the second alone, unless the upstream terms
themselves changed.

The UMD globals the page and `terminal.js` rely on are `Terminal`, `FitAddon.FitAddon`, and
`WebglAddon.WebglAddon`.
