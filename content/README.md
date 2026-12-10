# content

Engine-owned game data. This directory is what a deployment copies beside the executable, so a
running server reads every file it needs from here rather than from the read-only reference tree
under `rot14-src/`.

## Layout

| Path | Contents |
| --- | --- |
| `area/` | The shipped area corpus: `area.lst`, every file it lists, and `music.txt` |
| `migrations/` | The ordered schema scripts: one directory per version with `up.sql` and `down.sql` |
| `wwwroot/` | The browser client: `index.html`, `style.css`, `terminal.js`, and the vendored xterm files |
| `data/` | Runtime state: the SQLite file and the legacy board and roster import. This is the only writable directory unless the file log is enabled |
| `logs/` | The opt-in file log, `rotmud.log`, created only when `Logging:File:Enabled` is set |
| `licensing.are` | The `merc`, `rom`, and `rot` help entries the upstream licences require |
| `game-help.are` | Help entries the corpus does not list: `story`, `surrender`, and the clan pages |

## Runtime state

`data/` is where the process keeps its state. `RotMud:DatabasePath` defaults to `data/rotmud.db`
relative to this directory (`content/data/rotmud.db` from the repository root), and
`RotMud:BoardsDirectory` defaults beside it. The directory is created on first boot, so an empty
`content/` still starts. Mount the rest of the tree read only; only `data/` needs to be writable.

`logs/` is written only when `Logging:File:Enabled` is set. `Logging:File:Path` defaults to
`content/logs/rotmud.log` from the repository root, or the same path inside a published bundle. A
deployment that leaves the sink off needs no writable `logs/` directory at all.

`data/` is runtime state, not shipped content: a release copies `area/`, `migrations/`, `wwwroot/`,
`licensing.are`, and `game-help.are`, and the directory is created on first boot. Do not copy a
local `data/` directory into a deployment.

## Adding or changing an area

`area/` is the editable corpus. Add, edit, or remove areas, mobiles, objects, help topics, and
songs here, and list a new area file in `area.lst` before the `$` terminator. Nothing in the
server writes to this directory.

`rot14-src/` is never edited. It is the pinned RoT 1.4 archive the port reads as behavioral ground
truth, and `tools/parity.sh` compares against it.

## Restoring the shipped files

`tools/export-content.sh` copies `rot14-src/area/area.lst`, every file it lists, and `music.txt`
into `area/`, replacing files that differ. Run it when this directory is first populated, or to
put the shipped files back after editing them. It never deletes: a file you added is reported as
extra and left in place.

```bash
tools/export-content.sh            # restore the shipped files, keep extras
tools/export-content.sh --check    # report drift without writing
tools/export-content.sh --check --content /tmp/bundle/content   # check a deployed tree
```

`--check` fails when a shipped file is missing or differs, which is what a release from a pristine
tree wants. A tree customised on purpose reports drift by design. `--content DIR` points both modes
at another tree, which is how a pre-flight checks an unpacked release or an installed prefix.

## Licence duty

`area/help.are` carries the `diku` entry, and `area/rot.are` carries the `merc`, `rom`, and `rot`
entries the boot answers with; `licensing.are` carries the Merc, ROM, and RoT entries as a fallback
for a corpus that lacks them. Do not remove them, retitle them, or lower their player level, and do
not edit the corpus copies. See `THIRD-PARTY-NOTICES.md`.
