# QA checklist

**Status:** Operator guide. The manual checks a person runs before a release, and the reason each one
is manual: what automation already covers, what it cannot judge, and what to write down when a step
fails. Checked against the suite on 2026-11-25.

Automation is the first gate. Before this list, run the five dotnet suites
(`tools/test-all.sh`), the hygiene gate (`tools/security-check.sh`), the benchmark and allocation
gates (`tools/test-perf.sh`), the smoke pass including the release variant
(`tools/smoke.sh --release --database <a recent backup>`), and the two terminal journeys
(`tools/ws-journey.sh`, `tools/repl-journey.sh`). Everything below is about judgement rather than
about a machine finding a fault. [testing.md](testing.md) names the command behind each suite and
what each one answers.

## What the suite already answers

| Question | Covered by |
| --- | --- |
| Does the server boot from the shipped corpus, with every area, help entry, and licence notice? | `ShippedCorpusTests`, `FixtureCorpusTests`, `LicensingComplianceTests` |
| Does a player get from the name prompt to play, and does the character come back after a relog? | `CharacterCreationTests`, `PlayAndSaveTests`, `LoginPersistenceTests` |
| Does the client render colour, mask a password, page help, refit on resize, and reconnect? | `TerminalJourneyTests` |
| Does the operator session sign in, evaluate, keep state, and leave? | `ReplJourneyTests`, `ReplServerTests` |
| Does a change survive the area writer and the loader? | `RoundTripTests`, `AreaSaveTests` |
| Does a slow consumer, a bad frame, or a peer that never answers end a connection cleanly? | `CloseHandshakeTests`, `SessionConnectionLoopTests` |
| Do the migrations apply and revert, and does a fault leave the store usable? | `MigrationTests`, `FaultTests` |
| Is a hot path still allocation free and fast enough? | `AllocationBudgetTests`, `test-perf.sh`, `k6` scenarios |
| Does the wire protocol answer a terminal client the way the protocol page says? | `tools/ws-journey.sh` and its transcript |
| Does the sidecar REPL accept an operator over a pty, span a submission, and survive a compile error? | `tools/repl-journey.sh` and its transcript |
| Does a built server boot, log in, play, and stop inside a minute, and does the upgrade of a database copy still serve a session? | `tools/smoke.sh`, and `--release` against a copy |
| Can a mortal reach a staff command, and is a stored hash's cost ceiling enforced? | `StaffMatrixTests`, `PhcParsingTests` |
| Can a name, a table argument, or a description do something other than read as data? | `InjectionTests`, `PathTraversalTests` |
| Can a password or a hash reach a log line or a stored document? | `SecretLeakTests` |
| Has a stored document, an area file, a prompt, or a colour table drifted? | `RegressionGoldenTests` with `tests/golden` |

## What only a person can judge

Each row names what to do, what to look at, and what "wrong" looks like. Write the date and the
build in the release note when you finish, and record every failure with the step number.

1. **Read twenty lines of real output.** Log in and play for a minute: `look`, `score`, `who`,
   `help combat`, a social, a spell, a fight to the death. Judgement: whether a line reads like
   English written for a player. The suite pins the words, not whether they still make sense
   together, and no assertion notices that a room's description contradicts its exits.
2. **Watch the terminal during a fight.** Automation asserts the numbers; a person sees the pacing.
   A burst of six lines from one swing, or a prompt that lands mid-word, is readable as wrong and
   passes every test.
3. **Play on a phone, in sunlight, over a slow link.** `MobileViewportKeepsTheTerminalUsable` pins
   the grid, not the legibility. Throttle the network in the browser's dev tools and type at the
   same time: the client should never lose keystrokes or leave a half-drawn prompt.
4. **Read the credits and the help.** `credits` (which is `help diku`) must name the DikuMud
   authors, their addresses, and the notice that they created DikuMud. `help rom`, `help merc`,
   `help rot` must all be readable at player level. The suite checks that the entries exist and are
   reachable; only a reader can tell whether the text is intact rather than merely present.
5. **Create a character as a player would, thinking about the choices.** The journey answers the
   prompts; a person judges whether the race, class, and weapon lists are presented clearly enough
   to choose from, and whether the customization menu explains itself.
6. **Open an area in OLC and save it.** `redit`, change three fields, `asave area`, then boot a
   second server from that area. The round trip is automated; whether the save wrote where a builder
   would expect, and whether `alist` shows what they expect, is not.
7. **Walk a fresh install.** Clone to a new directory, follow `README.md` and the quickstart with
   nothing else installed. A missing package, an unstated environment variable, or a step that only
   works on the author's machine shows up here and nowhere else.
8. **Stop the server the way an operator would.** `Ctrl+C` during play, then restart. The shutdown
   drain is tested; whether the last save was the player's latest state, and whether the console
   output reads like a clean stop rather than a crash, is a judgement.
9. **Check the log at warning level.** Run for five minutes with `Logging:LogLevel:Default=Warning`
   and read every line. A line an operator cannot act on is noise; a line that reveals a secret is a
   defect.
10. **Play a session with somebody else.** Two browsers, two characters: a tell, a group, a fight, a
    trade. The suite drives one client at a time, so the interesting failures live in the gap
    between two sessions that both believe they are alone.

## Before you call it done

- Every step above either passed or has an issue with the step number, the expected text, and the
  actual text.
- The three gates ran on the commit being released, not on an earlier one.
- `CHANGELOG.md` names anything a player would notice, and `ROADMAP.md` has the milestone checked
  off with its done note.
- Nothing in `rot14-src/` changed, and the licence files and the four licence help entries are
  untouched.
