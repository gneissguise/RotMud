# content

Engine-owned game data. This directory is what a deployment copies beside the executable, so a
running server reads every file it needs from here rather than from the read-only reference tree
under `rot14-src/`.

## Layout

| Path | Contents |
| --- | --- |
| `area/` | The shipped area corpus: `area.lst`, every file it lists, and `music.txt` |
| `licensing.are` | The `merc`, `rom`, and `rot` help entries the upstream licences require |
| `game-help.are` | Help entries the corpus does not list: `story`, `surrender`, and the clan pages |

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
```

`--check` fails when a shipped file is missing or differs, which is what a release from a pristine
tree wants. A tree customised on purpose reports drift by design.

## Licence duty

`licensing.are` and `area/help.are` carry the DikuMud, Merc, ROM, and RoT help entries the upstream
terms require. Do not remove them, retitle them, or lower their player level. See
`THIRD-PARTY-NOTICES.md`.
