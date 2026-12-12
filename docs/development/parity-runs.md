# Parallel parity runs

**Status:** Operator guide. `tools/parity.sh` plays one shared scenario against the original ROT 1.4
engine in its container and the C# port over WebSocket, then writes a comparison report. It is an
on-demand comparison tool, not a gate: no suite starts it, and every suite passes with nothing
running. Checked against the harness on 2026-12-02.

## Why it exists

The unit and integration suites pin behavior one function at a time. The terminal journey pins
one transport at a time. Neither answers the question a port needs most: does the same character,
walking the same route and typing the same commands, get the same result on the source engine and
on the port? A parity run answers that with two transcripts and a report.

The original engine is behavioral ground truth under `rot14-src/`. The harness never edits it. It
starts the container from `tools/rot14-stack.sh`, starts the port on a throwaway SQLite database,
runs a step file against both, and keeps the evidence. The tree is the RoT MUD v1.4 with OLC 2023
archive published by <jordan@itbacon.com>; [the third-party
notices](../../THIRD-PARTY-NOTICES.md#provenance-of-the-reference-tree) record its URL, size, and
hash.

## Prerequisites

| Tool | Why |
| --- | --- |
| Docker with the Compose plugin | builds and runs `tools/rot14-stack` |
| .NET 11 SDK | builds and runs `src/RotMud.Server` |
| `websocat` | the port transport, as a child process in raw message mode |
| `python3` | the driver, the scenario parser, and the comparer |
| `curl` | waits for `/healthz` |

`tools/parity.sh --check` verifies all five and parses the step file without starting a server.

## The reference engine container

`tools/rot14-stack.sh` runs the original engine in a container, so a ported behavior can be compared
against the engine that defines it:

```bash
tools/rot14-stack.sh up
telnet 127.0.0.1 4001
tools/rot14-stack.sh logs
tools/rot14-stack.sh down
```

`up` builds the source with GCC in C17 mode, installs `csh` for `area/startup`, and links the system
`libcrypt` the Makefile expects. The telnet port is published on `127.0.0.1:4001` and the who-file
trigger on `127.0.0.1:4080`; set `MUD_ROT14_PORT` or `MUD_ROT14_WWW_PORT` to change the host side. Both
are loopback only, so edit the `ports` entries in `compose.yaml` to publish them elsewhere. Characters,
logs, and the god list live in named volumes, so they survive `down`; `down --purge` deletes them.
`status`, `shell`, `build`, and `--check` are the other verbs.

The engine saves a character on `save` or `quit` and has no SIGTERM handler, so quit in game before
`down`; otherwise the container stops after the five second grace period. The image runs as a non-root
user and is never part of a gate: no suite builds it or starts it.

To make the first character an Implementor, log in once and `quit` to save, then edit
`/opt/rot14/player/<Name>` from `tools/rot14-stack.sh shell` and set `Levl` to `110` and `Sec` to `9`.
The upstream README calls that field `Lvl`; the file and the loader use `Levl`.

## Commands

```bash
tools/parity.sh --check
tools/parity.sh
tools/parity.sh --keep
tools/parity.sh --scenario tools/parity/scenario.steps --out artifacts/parity/my-run
```

| Command | Result |
| --- | --- |
| `--check` | tool versions, compose validation, and a parse of the step file |
| default | a clean run under `artifacts/parity/<timestamp>` and the report path |
| `--keep` | leaves both engines running and prints their endpoints |
| `--scenario` | uses another step file |
| `--out` | writes the run somewhere else |

The run exits 0 when every deterministic capture matches and every fact agrees, 1 when a capture or
fact differs, 2 when the run could not finish, and 3 when the step file is malformed.

## Isolation

The original engine runs under a compose project named `rotmud-parity-<timestamp>-<pid>` with its
own named volumes and ephemeral loopback ports. The normal `rotmud-rot14` stack and its volumes are
never touched. The port runs on an ephemeral loopback port with `RotMud__DatabasePath` under the
run directory and `RotMud__AllowAnyLogin=false`, so the run creates a real character through the
normal creation flow. Both engines are stopped at the end, and the original volumes are purged.

The first run may build the C image, which takes a few minutes. Later runs reuse the image cache.

## The step file

`tools/parity/scenario.steps` is data, not code. One directive per line; `#` starts a comment.

| Directive | Meaning |
| --- | --- |
| `phase: <name> [mode]` | names the phase and sets the default comparison mode |
| `allow-diff: <reason>` | marks a difference in this phase as known, with the reason in the report |
| `capture: <label>` | labels the next capture |
| `system: original\|port\|both` | applies only the next step to that engine |
| `create: key=value ...` | the branching creation action |
| `command: <text>` | sends the line and waits for the prompt |
| `send: <text>` | sends the line without waiting |
| `wait: <regex>` | waits for the pattern |
| `pager` | sends blank lines until a prompt appears |
| `combat: <target> [optional\|required]` | sends `kill`, waits for a death, flee, or refusal, then the prompt |
| `flee` | sends `flee`, retrying after a panic |
| `loot` | sends `get all corpse` and `sacrifice corpse` |
| `cage: <enter> <leave>` | enters a cage, fights the monster, loots, and leaves |
| `blob-recover` | reads the room, climbs out if needed, and walks on |
| `sleep: <seconds>` | waits for the game's pulse round |
| `quit` | sends `quit` and waits for the close |
| `wait-file` | waits for the port database row |
| `reconnect` | closes, reconnects, and logs the character back in |
| `note: <text>` | puts a note in the report |
| `expect: <regex>` | asserts the last capture contains the pattern |

## Comparison modes

| Mode | What it compares |
| --- | --- |
| `exact` | the normalized text, line by line, with ANSI stripped and trailing spaces removed |
| `facts` | extracted outcomes: death, flee, player death, item pickups, score values, prompts |
| `items` | an item multiset, so listing order does not count as a difference |
| `known` | the same as `exact`, but the report puts the difference in the known section |
| `ignore` | no comparison |

Dynamic combat rolls are never compared directly. A `facts` phase records whether the monster died,
whether the character fled or died, and what the corpse yielded. The raw transcripts keep every
round for a person to read.

## What the report contains

| Section | Contents |
| --- | --- |
| Outcome | created, pack items, equipment, training, practice, deaths per phase, relogin, diploma |
| State | every score capture side by side: level, vitals maxima, stats, practices, trains, experience, currency |
| Unexpected differences | exact text diffs, fact mismatches, and item differences that are not marked known |
| Known presentation differences | creation wording, the paged message of the day, and anything else the step file marks |
| Notes | run notes, aborted steps, and system overrides |
| Artifacts | the transcripts, control frames, server logs, the C player file, and the database |

## Deterministic random stream

The two engines share a 31-bit generator for a parity run. `tools/parity.sh` sets
`MUD_PARITY_SEED` (default `424242`) and `MUD_PARITY_TRACE` for the C container, and sets
`RotMud__ParitySeed` and `RotMud__ParityTracePath` for the port. The C image compiles
`tools/rot14-stack/parityrng.c` into `/tmp` and preloads it only when the seed is present; the
normal comparison stack still uses glibc `random()`. The port registers `ParityRandom` only when
the seed is configured and keeps `GameplayRandom.Shared` otherwise.

Both sides write every raw draw to a trace. `tools/parity.sh` copies the C trace and runs the
driver's `rng` mode after the scenario; it reports how many draws matched and stops at the first
value that differs. A trace that simply ends earlier is a note rather than a failure, because the
C engine keeps ticking while the port is stopped.

The two engines still consume different numbers of draws during combat, so a kill's random reward
and a level-up's random vital gain are not reproducible even with the shared stream. The post-combat
`experience`, `hit_max`, `mana_max`, and `move_max` values are shown side by side in the State table
and excluded from exact comparison; the earlier values in the same run are compared normally.

The helpers in `src/RotMud.Core/Dice/Roll.cs` mirror `number_range`, `number_percent`, and
`number_bits`, including the power-of-two mask and the rejection loops. A plain `Random` still
works for a unit test by using `Next() >> 6` as the raw draw, but only a `ParityRandom` or another
`INumberSource` promises the C stream.

## Accepted differences

Three contract exceptions remain and are marked known in the step file:

- The C greeting is `This is Greeting #N` plus the DikuMUD, Merc, ROM, and ROT notices. The port
  prints `LoginOptions.Banner`, which carries the notices the licences require and must not be
  trimmed.
- The C arrival line says `has entered RoD.`; the port says `entered the realm`, because the project
  contract forbids naming Rivers of Mud.
- The port is named RotMud, so its welcome line and banner identify the port rather than claiming to
  be the original game.

The run also marks two timing notes as known: an adept special procedure can speak between two
captures, and the C pager can leave a blank line at a page boundary. A difference in capture order is
not a gameplay difference; read the surrounding transcript before treating one as a regression.

Every presentation difference the parity work found is gone: the name confirmation, the login MOTD
on new and returning characters, the pack `Ok.`, the race and class blank lines, the unread-note
line, the colour default and colour-off stripping, the `permanent(current)` score, the inventory
grouping and order, and the whole-argument `practice` lookup.

The corpse residue in the reconnect room is a death-cry body part. Its roll follows the same
draw-count limit as combat, so the two rooms can name different parts even though the stream matched
to that point. It is a timing and RNG note, not a corpse-formation defect.

## Reading a run

Start with the outcome table. A `DIFF` there means a later section has the detail. Then read the
unexpected differences in step order; each one names the phase, the command, and a unified diff or
a key-by-key fact comparison. A known difference is still worth reading once, because it can hide a
real change behind an expected prompt sequence.

Combat captures are long and random. Compare the terminal facts rather than the rolls, and open the
raw transcript only when a fact disagrees. `run.json` has every capture and every diff for a script
that wants to slice the run.

## Troubleshooting

| Symptom | Check |
| --- | --- |
| `parity: '<tool>' is not on PATH` | install the tool, or set `DOCKER`, `DOTNET`, `PYTHON`, or `WEBSOCAT` |
| the C image build fails | `tools/rot14-stack.sh build` and the log under the run directory |
| the port never answers `/healthz` | `logs/port-server.log` under the run directory |
| a wait times out | the raw transcript ends with the last 500 characters the driver saw |
| the creation run reaches an existing character | start from a clean run; each run uses a fresh database and fresh C volumes |
| `--keep` leaves engines behind | stop them with the printed compose project and the port pid, or run `tools/parity.sh` again after stopping |

Never point a parity run at the normal `rotmud-rot14` stack. The wrapper always chooses its own
project, ports, and database.
