# Parallel parity runs

**Status:** Operator guide. `tools/parity.sh` plays one shared scenario against the original ROT 1.4
engine in its container and the C# port over WebSocket, then writes a comparison report. It is an
on-demand comparison tool, not a gate: no suite starts it, and every suite passes with nothing
running. Checked against the harness on 2026-12-02.

## Why it exists

The unit and integration suites pin behavior one function at a time. The two terminal journeys pin
one transport at a time. Neither answers the question a port needs most: does the same character,
walking the same route and typing the same commands, get the same result on the source engine and
on the port? A parity run answers that with two transcripts and a report.

The original engine is behavioral ground truth under `rot14-src/`. The harness never edits it. It
starts the container from `tools/rot14-stack.sh`, starts the port on a throwaway SQLite database,
runs a step file against both, and keeps the evidence.

## Prerequisites

| Tool | Why |
| --- | --- |
| Docker with the Compose plugin | builds and runs `tools/rot14-stack` |
| .NET 11 SDK | builds and runs `src/RotMud.Server` |
| `websocat` | the port transport, as a child process in raw message mode |
| `python3` | the driver, the scenario parser, and the comparer |
| `curl` | waits for `/healthz` |

`tools/parity.sh --check` verifies all five and parses the step file without starting a server.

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

## Known differences the driver handles

The two engines do not ask the same questions for a new name. The C engine asks
`Did I get that right, <name> (Y/N)?` and then for the new password. The port asks for a password
first, treats the unknown name as a new character, and then asks for the new password. The creation
action accepts either order and logs both prompt sequences. The report puts the sequence difference
in the known section.

The C engine pages the message of the day; the port resolves it to `No help on that word.` instead.
The pager action advances the C pages until a prompt appears, and the creation capture keeps both.

The port starts a new character with colour on, while the C source leaves `PLR_COLOUR` off. The
scenario probes both directions: it turns the port off (the C is already off), scores, turns the
port back on, and scores again. The report records the raw brace tokens the port emits when colour
is off, which the C source strips. The baseline and the rest of the run keep the C with colour off
and the port with colour on, and the comparer strips ANSI before a text comparison.

Two more differences are reported rather than hidden. The C score prints each stat as
`permanent(current)` and the port prints the current value only, and the C inventory groups duplicate
items as `(2) ...` while the port lists each copy. The comparer matches the extracted values and
the item multisets, and puts the formatting and listing order in the known section.

The C source compares the whole argument to `practice`, so `practice 'enhanced damage'` fails there
and `practice enhanced damage` succeeds. The port reads one word and strips the quotes, so the
quoted form succeeds and the unquoted form finds one practice left. The scenario spends the extra
session on the original after the probe, so the final practice count and percentage match.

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
