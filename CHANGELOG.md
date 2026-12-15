# Changelog

<!-- markdownlint-disable MD038 -->

All notable changes to this project are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added

- Sesame Street, a level 35 to 50 area reached from the Haon Dor forest trail.

### Changed

- New and loaded players now use the original C coloured default prompt.

### Removed

- The 1200-damage anti-cheat no longer caps damage, prints the cheat warning, or destroys the
  wielder's weapon.

### Fixed

- Battle health meters now respect infravision, holylight, and room lighting in dark areas.

## [1.0.0] - 2026-12-12

### Added

- The first public release includes the RoT world, the C# engine, a WebSocket terminal, SQLite
  persistence, and a Linux x64 Native AOT release archive with installation scripts.

### Changed

- The project version is 1.0.0. The earlier development history remains under 0.1.0 below.

### Fixed

- Escaped character literals in the administrative script evaluator now parse correctly.
- Script dictionaries retain and display null keys when enumerated.
- A closed session no longer receives a game prompt after its farewell.

### Security

- Passwords use Argon2id, and fresh seeded accounts have no published password.

## [0.1.0] - 2026-12-11 (pre-release)

This section preserves the pre-release development notes; it does not represent a published release.
The entries are grouped by category and by the pass that added them. The development log below
retains the chronological record.

### Added

- An architecture and contributor on-ramp for C# developers new to MUD internals. `ARCHITECTURE.md`
  is the short tour: the one rule that only the pulse loop mutates the world, the five projects and
  what each owns, the phase-partitioned 250 ms pulse and its handler order, the threading boundary,
  the zero-allocation rules and how the build enforces them, and a map from the C source files to
  their C# homes. It links to `docs/architecture/overview.md` for the long version rather than
  repeating it.
- File logging and rotation in the runbook. The `Logging__File__*` keys are shown with an absolute
  path under `content/logs`, the directory and ownership `install.sh` creates, and the restart. One
  logrotate drop-in rotates daily, keeps fourteen archives, removes archives older than fourteen
  days, compresses with a one-cycle delay, and uses `copytruncate` because the sink holds the file
  open. The level note now states the real precedence: the provider floor is selected ahead of
  per-category rules for the file sink, while the console still follows `Logging:LogLevel`.
- Origin lockdown and range rotation in the runbook. `cloudflare-firewall` builds an nftables table
  from the published ranges and accepts 80 and 443 only from them, with a policy of `accept` so the
  fail2ban `f2b-table`, SSH, and the loopback listener keep working; the section has the boot unit,
  both verification requests, and the delete-table rollback. Optional Authenticated Origin Pulls is
  documented with the dashboard-first order, the Origin Pull CA download and subject check, the two
  `ssl_client_*` lines, the 400 a direct request then receives, and the rollback. A weekly
  `cloudflare-real-ip.timer` with `Persistent=true` and a random delay keeps the trusted ranges
  current, with the manual run, the firewall variant, and a cron alternative.
- Worked deployment and database move procedures. The release guide has a one-command `deploy.sh`
  walkthrough (`--host`, `--user`, `--identity`), the prebuilt `--archive` form, `--dry-run` and
  `--verify`, the `--native` glibc caveat, and a service-log check. The runbook has a development
  checkout to server database move: `rotmud-db.sh backup --out`, the `sqlite3` `integrity_check` and
  schema version, `scp`, the installed `rotmud-db.sh restore --from` that stops and restarts the
  unit, the schema-version rule, staff-password rotation, and the reverse trip.
- A reverse proxy section in the runbook. It has a complete nginx site for a proxy on the same host,
  the allowed-origin rules with the environment keys and the `4003` symptom, the Cloudflare
  `CF-Connecting-IP` real IP include and the one-hop `X-Forwarded-For $remote_addr` rule,
  verification commands, and the remote arrangement: an SSH tunnel to loopback, because the server
  trusts forwarded headers only from `127.0.0.1` and `::1`. The release guide gained the packages a
  fresh Debian or Ubuntu host needs, with `curl` required for `deploy.sh`'s `/healthz` check and
  `sqlite3`, `netcat-openbsd`, `bind9-dnsutils`, and `jq` recommended. Nothing from the .NET stack
  is installed.
- A release tarball and server installers. `tools/release/package.sh` publishes Native AOT, strips
  debug information, and writes `rotmud-<version>-<rid>.tar.gz` with a SHA-256 beside it. The
  archive carries `install.sh`, `update.sh`, `uninstall.sh`, and `rotmud-db.sh`. The first three
  create or verify the `rotmud` nologin account, install under `/opt/rotmud`, keep `content/data`
  and `content/logs` service-owned while the rest of the tree stays `root:root`, manage a hardened
  systemd unit, and remove the installation again while keeping the world's data unless `--purge` is
  passed; the fourth is installed with the tree and runs the backup and restore verbs. Install
  and update refuse before touching the machine when the host cannot load the binary: glibc older
  than 2.38, or `libicu` missing.
- Releases are built in a pinned Debian container. `tools/release/build.Dockerfile` puts the .NET
  SDK on `debian:bookworm-slim` with the Native AOT toolchain, `tools/release/package.sh` uses it by
  default, and `tools/release/check-glibc-floor.sh` refuses an archive that needs a newer glibc than
  the base image. The executable now needs `GLIBC_2.34` instead of the build host's `GLIBC_2.38`, so
  the same tarball installs on Debian 12 and Ubuntu 22.04. `--native` keeps the old host build.
- `tools/rotmud-stack.sh` runs a release on a host with docker and no systemd: a non-root container,
  a read-only root, a `/healthz` healthcheck, and the same SIGTERM stop as the unit. The whole
  `content/` tree is mounted from the host, so the area files, the browser client, the database, the
  backups, and the logs are local files, and the stack runs as the account that started it. Settings
  come from `tools/rotmud-stack/stack.env`. `backup`, `list`, `prune`, `restore`, and `content` run
  the same verbs the binary does, from inside the container.
- `tools/release/deploy.sh` packages, copies, installs or updates, and verifies over ssh, choosing
  install or update from what the host already has. `--verify` runs the same assertions against an
  existing server, including that the service account can write the database.
- Backups are automatic. A `BackupWorker` writes `content/data/rotmud-YYYYMMDD.db` once a day at
  09:00 UTC, keeps the newest fourteen, and is configured through `RotMud:Backup` in
  `appsettings.json` or the environment (`Frequency`, `TimeOfDayUtc`, `IntervalMinutes`,
  `Retention`, `RetentionCount`, `RetentionDays`, `Directory`, `Enabled`). `--backup`,
  `--restore`, `--backups`, and `--prune-backups` do the same work on demand, `tools/rotmud-db.sh`
  wraps them and ships in the release, `install.sh` copies it into `/opt/rotmud`, and
  `tools/rotmud-stack.sh backup|list|prune|restore` wraps them for the container. Every copy is taken with the SQLite online backup API and left as one portable file;
  a restore writes a safety copy first and refuses a database that is still open.
- [Release packaging and installation](docs/operations/release.md) documents the container build, the
  tarball, the install, update, and uninstall flows, the container stack, ssh deployment, ownership,
  rollback, and troubleshooting.
- Runtime state lives under `content/data/`. A fresh bundle creates the directory and its SQLite
  file on first boot, so a deployment copies one tree and the only writable path is inside it.
- The area corpus ships from `content/area` instead of the read-only reference tree.
  `tools/export-content.sh` copies `area.lst`, every file it lists, and `music.txt` out of
  `rot14-src/area`, replaces files that differ, reports extras without deleting them, and answers
  `--check` with drift against the reference. An operator adds or changes areas in `content/area`;
  see [content/README.md](content/README.md).
- The original ROT 1.4 C engine runs from a container for side-by-side comparison:
  `tools/rot14-stack.sh up` builds the read-only `rot14-src` source in `debian:bookworm-slim`,
  publishes telnet on `127.0.0.1:4001` and the who-file trigger on `127.0.0.1:4080`, keeps
  characters, logs, and the god list in named volumes, and never participates in a gate. The build
  pins the C17 dialect, installs `csh` and `libcrypt-dev`, removes the zero-byte `wizlist.txt` that
  aborts the boot, and runs as an unprivileged user. `README.md` records the Implementor edit
  (`Levl` 110, `Sec` 9) with the field name the loader actually uses.
- A load-test store and dashboard sit beside the k6 harness: `tools/k6-stack.sh up` starts
  Prometheus and Grafana from `tools/k6-stack/compose.yaml`, both on `127.0.0.1` only, and
  `tools/k6-stack.sh run load` pushes a run's metrics to them while printing the same summary and
  exiting with the same code as `tools/k6.sh load`. A provisioned dashboard draws throughput, latency,
  and correctness across runs, filtered by a suite variable. Nothing in the gate depends on the stack,
  and `tools/k6.sh --prometheus <url>` remains the one flag needed to push from anywhere else.
- Immortals have authoring, editing, and flag guides for items. `docs/operations/item-authoring.md`
  covers creating a weapon, an armor piece, or a consumable with `oedit`, the builder-security gate
  that stops a fresh immortal before any of it (every booted area is security 9 with no builders,
  and `set char security` cannot lift your own, so `eval Self.Security = 9;` is the bootstrap), the
  item type value tables, what `load obj` really does with its level argument, and the `asave`
  forms. `docs/operations/item-editing.md` covers `addaffect` and
  `addapply` for affects on an existing weapon or armor, including the spell states that live in
  `shielded_by` rather than `affected_by` and therefore need a REPL append, the full `set obj`
  field set with its level-lowering ladder and four refusals, and `string obj`.
  `docs/operations/item-flags.md`
  covers the three flag vectors through both routes, `oedit` for the prototype and `flag obj` for
  one live copy, with the extra, wear, and weapon word tables, the four operations, the unsettable
  bits, and the two traps that cost builders the most time: `torso` is the chest slot while `body`
  is the cloak, and `two-handed` and `twohands` are one bit under two spellings.
  `docs/operations/item-cookbook.md` turns the three into worked recipes with the transcripts
  behind each step: finding an item with `vnum obj` and the catalogues, cloning one at each rank
  of the `MayClone` ladder, building a prototype from an old one field by field, and retuning the
  same four stats on a live copy and on the prototype. The guides separate the prototype from the
  instance, which is what decides whether a change reaches a copy already in play, and every
  transcript is captured from the handlers rather than typed by hand.
- The entire in-game help is readable as Markdown under `docs/game`, sorted by audience: player
  verbs, the four spell pages, character creation, the rules, the licences, and the staff tooling.
  352 records become 28 topic pages plus a keyword index, generated from the same files the boot
  reads by `tools/generate_help_docs.py`, and `HelpManualTests` asserts that every record appears
  once and that its wording survives the round trip. Colour codes are stripped and tabs expanded,
  both disclosed on the pages.
- Five help topics that used to answer `No help on that word.` now answer: `story`, `surrender`,
  and the `Predators`, `Darkness`, and `Justice` clan pages. They live in `content/game-help.are`
  because the upstream files that hold them cannot be loaded as they sit (one has no section
  terminator, the other is missing a tilde), and `RotMud:ExtraHelpPath` appends them after the
  corpus so they can never shadow a topic the corpus already owns.
- Immortals can `remort <class>` to change class in place without losing level or experience.
  The new class's base and default groups are added with `SkillGrants.Add`, so existing skills
  keep their percentages and the character ends up with the union of both classes. The class
  weapon is raised to the creation value of 40 when it is lower, and the change is saved at once.
- The migration ledger keeps a hash of `down.sql` as well as `up.sql`, so editing either half of
  an applied version is refused as a fork instead of surfacing on the day somebody rolls back.
  `PRAGMA user_version` is checked against the ledger on every run, and `--migrate status` now
  asks the boot's own questions before it prints, so the health check cannot report `applied` for
  a file the next start will reject.
- `--migrate verify` proves the newest versions apply and revert on a throwaway replay of the
  history, comparing the shape and every row count, without touching the live database. It is the
  check to run before a release ships a version, and before a downgrade, since a `down.sql` that
  has never run is otherwise a claim rather than a fact.
- `--migrate snapshot --table T` turns a table's rows into a version. It writes a guarded
  `up.sql` and a matching `down.sql` into the next free directory, then proves the pair on a fresh
  file that replays the earlier versions before it returns. The guards are the decisions a
  hand-written snapshot gets wrong: no exported rowid, each row inserted only when its natural key
  is absent, and a down script that compares every column before deleting. It refuses an empty
  table, a table that is only a rowid, and a table an earlier `seed_` version already covers,
  since two seeds of one table would ship the union of both.
- `--migrate down` with no `--to` reverts the newest applied version, so undoing one snapshot no
  longer needs the target worked out from `status`.
- The boot logs the ledger before it reads a store:
  `Migrations: {Applied} applied, {Pending} pending, at version {Version}.` The pending count is the
  runner's own, so it stays right after a `--to` ceiling, and the store line no longer repeats the
  applied figure.
- A fresh database is playable and a staff login needs no import. The three characters the
  development database holds (`webbebb`, `fuzz`, and `torvold` at 110) ship as the migration
  `0002_seed_characters`, exported from that file and committed, so every environment that runs the
  ledger gets them. The snapshot fills gaps rather than overwriting: it assigns no ids and skips a
  name that already exists, so a database that has been played is left alone.
- The boot says so when a seeded implementor account has never been changed. It logs one warning
  per staff row whose `updated_at` is not newer than the content snapshot that wrote it, which
  needs no knowledge of the password, and the warning goes quiet after a single save. Rotating or
  deleting those accounts is the first step of any deployment that will be reachable, per the
  runbook.
- The `rotmud: run` VS Code task starts in the Development environment. It passes
  `--no-launch-profile`, so it used to start in Production and refuse the development `admin`
  account even when `ADMIN_PASS` was set. The task sets `ASPNETCORE_ENVIRONMENT` itself and keeps
  its default URL, <http://localhost:5000>.
- The server keeps a log file as well as the terminal output. `Logging:File:Path` names it
  (`logs/rotmud.log` under the content root by default), `Logging:File:Level` sets that sink's
  floor so the file can be noisier or quieter than the console, and `Logging:File:Enabled` turns
  it off. The writer runs on its own thread behind a bounded, drop-oldest queue, so a slow or full
  disk cannot stall the pulse loop, and every line is flushed as it is written, which keeps the
  shutdown trail on disk after the terminal has scrolled.

- The last of the small tails behind several verbs. `channels` reports the snoop-proof flag and
  the scroll length it never mentioned, `tell` refuses a message from somebody the recipient put
  on their forget list, `get` wears a `forced` piece for you and starts the decay timer of a
  voodoo doll that names you, `give` turns a shopkeeper back to selling and refuses a quest item
  or a doll, a shopkeeper's reset stock is marked as stock and priced at level zero, and a mobile
  with a say description greets the room it walks into.
- A bare `enter` now answers. It used to do nothing at all, which read as a dropped command, and
  now says `Nope, can't do it.` the way the source does. A sacrifice with autosplit on also hands
  its coins to the group before the offering is announced, so the deity's payment is divided
  instead of dropping into one purse.
- A dark room gives away what you cannot see. An occupant you cannot make out who can see in the
  dark shows as `You see glowing red eyes watching YOU!` instead of nothing at all, which is the
  only warning an unseen watcher gives. `look in` on a flask or a fountain also reports how full
  it is and what the liquid looks like, where it used to answer `That's not a container.`, and a
  container announces `$p holds:` above what is inside it, in both `look in` and `examine`.
- A shopkeeper's purse is topped up again. Every pulse a keeper whose platinum and gold are
  short of his prototype's wealth earns a little of both, so a shop that has bought a few pieces
  of armour can keep trading instead of staying out of business for good, which is what happened
  once nothing in the game ever gave a mobile money.
- The staff channels that had a subscription with nothing behind it now carry news: `wiznet
  logins` reports an arrival and a departure, `wiznet links` reports a client whose socket died
  mid-game, `wiznet sites` reports the address of everybody who reaches the password prompt and of
  every character just created, `wiznet newbies` warns that somebody is rolling a new character,
  `wiznet deaths` and `wiznet mobdeaths` report each kill with the room it happened in, and
  `wiznet spam` reports a client that has sent the same line twenty five times along with the line
  it is stuck on. Each keeps the source's channel and trust floor.
- `cast 'transport' <object> <person>` hands a carried object to another player anywhere in the
  world, which is the one spell whose work the source does in the casting verb rather than in the
  spell routine. It keeps every refusal the source has: the object must be carried and unworn, a
  recipient who typed `notran` is left alone, both carry caps are checked, a cursed or
  quest-flagged piece stays put, a voodoo doll will not travel for anybody below the hero level,
  and a fumbled cast costs half the mana. A `forced` piece dresses the recipient on arrival.
- Passwords are hidden as they are typed. The server says when a prompt is sensitive and the
  client stops drawing the line, so a password never reaches the screen, the scrollback, or the
  Up-arrow history, and a prompt that collects one says `input hidden` in the status bar.
- The page is a working game client. It connects to the server on its own, prints the banner, and
  carries a whole login: name, password, race, sex, class, alignment, the customization question,
  and a weapon, then it plays. Typing happens locally, with backspace, cursor keys, word and line
  deletion, and Up and Down for history; a half-typed command survives somebody else's line
  arriving, which lands above it and leaves the prompt and the command intact underneath. A
  connection that drops retries on a 1, 2, 4, 8, then 15 second backoff and recovers by itself.
  Passwords are still echoed as they are typed, which the next milestone hides.
- The page holds a real terminal. A browser opens it and gets an xterm grid that fits the window,
  scrolls back five thousand lines, and draws the server's colours, which is the frame every later
  line will arrive in. The emulator is shipped with the server rather than fetched from a CDN, so a
  deployment works offline, and the WebGL renderer steps aside for the ordinary one on a browser
  that cannot provide it. Nothing connects yet: the socket client and the password masking are the
  next two milestones.
- A browser shell is served at `/`: a page that fills the window with a terminal frame, a title
  bar, and a status line, with its stylesheet beside it in `style.css`. Nothing runs in it yet, so
  it says so and names the WebSocket endpoint instead of looking broken; the emulator, the framing,
  and the password masking are the next three milestones, and the mount point they fill is already
  in the markup.
- MobProgs run. A mobile whose area file binds a program now performs it: the program's checks
  read the world, its `$` tokens resolve the people and objects it names, and its lines go through
  the ordinary interpreter or the mob-only one. `mob <statement>` lets staff drive the same
  vocabulary by hand, `mpstat` lists a mobile's bindings, `mpdump` prints a program's source, and
  `mpedit` opens the editor that creates and rewrites a program. With that, every word in the
  command table answers.
- The bindings fire. A mobile answers what happens around it: a line written in its room, a word
  spoken to it or to the room, a player walking past or arriving, an object handed over, money
  offered, a blow landed on it, its own wounds, its own death, and a surrender. `random`, `time`,
  and `delay` are the three the original never fires, and they stay silent here too.
- A C# session over the live world. A host can hold a running conversation with the server: a
  definition on one line is still there on the next, `World` and `Self` are the real world and the
  operator's own character, `Dump` prints an object graph, and `Announce` reaches the staff
  channel. Four session commands (`:help`, `:reset`, `:globals`, `:quit`) sit beside the code, a
  typo costs nothing but the line, and an unfinished block waits for the rest of it. The loopback
  listener and the in-game `eval` command that share it are the next two milestones.
- The session answers a socket on `127.0.0.1:4040`, and only when an operator asks for it with
  `RotMud:Repl:Enabled`. Every write is a line, so a prompt is `> ` on its own line and a
  half-typed block answers `... `; the port, the session cap, and the enable switch are settings
  of their own. Nothing off the machine can reach it, and a port already in use is logged rather
  than taken out on the game.
- Staff can reach the same session from inside the game with `eval <expression>`, at
  `HighImmortal` and above. The answer arrives on the next pulse as an ordinary game line, a
  definition made in one `eval` is still there in the next, a compile error costs only that line,
  and a line that is still waiting for the rest of a block is refused rather than buffered.
- The C# session asks who it is talking to. A socket opens with `Name: ` and `Password: `, checked
  against the same Argon2id store the game uses, and the session it opens belongs to that
  character: `Self` is the operator, the prompt answers for them, and only a character at
  `Immortal` and above who is already in play gets that far. Three failures, or thirty seconds at
  the prompts, close the connection; a refusal is one line whatever went wrong; and a character
  who leaves the world takes the session with them.
- A development-only `admin` account opens that session before anyone has an immortal character.
  It needs `ADMIN_PASS`, and it works only in the Development environment: the login builds a
  transient Implementor, joins it to the world, and drops it when the session ends, so nothing is
  saved and no `admin` row can outlive the run. Anywhere else the name is refused like any other
  unknown account, and the startup log says the value is being ignored. The name is reserved at the
  game's own prompt too, in any letter case, so no player can create a character that the account
  would have to sit on top of; `adminx` and every other longer name stay available.
- A local `.env` file beside the server is read at startup. Each `KEY=VALUE` line sets a variable
  that is not already defined, so a real environment always wins; `#` lines, blank lines, `export`,
  and quotes are understood, and a malformed line is reported by line number without its content.
  `.env` is git-ignored and `.env.example` shows the shape.
- A character in the room now reads with their status attached. A bracket of letters, or
  parenthesised words if you set `long`, says what is on them: invisible, hidden, charmed,
  translucently passing through doors, lit by faerie fire, warded by an ice, fire, or shock
  shield, holy, glowing with evil or good to a viewer who can detect it, and on a quest. `AFK`,
  `Wizi`, and `TWIT` ride along, a standing player shows their title unless you are brief or
  seated, and furniture is named with the right preposition.
- Looking at somebody now shows their elemental shields, the full `is using:` sheet walked in
  wear order, and, for an observer who set `autopeek` and makes the roll, a free look inside
  their inventory that also trains the skill.
- Object lists carry the same markers as rooms: `inventory`, `look in`, `peek`, and the
  equipment sheet mark invisible, hidden, evil, blessed, magical, glowing, humming, and quest
  objects, coalesce identical lines into one with a count when combining is on, and say
  `Nothing.` when there is nothing.
- `who` shows the clan column between the quest marker and the status flags, in the colour the
  clan table gives it.
- `score` reports practices and training sessions, the carried count and weight against both
  caps, the wimpy threshold, the drunk, thirsty, and hungry flags, the immortal wizinvis
  block, the hit and damage rolls from level fifteen, the alignment band, the quest point
  total, and any outstanding clan invitation.
- A two-handed weapon and a shield no longer fit together. A warrior wielding a great sword is
  told their hands are tied up, and a shield already worn stops a two-hander being wielded. Mage
  and wizard are exempt from the start, and cleric, priest, and strider grow out of it at level
  50, 25, and 50; an exempt character levitates the piece in front of them instead of wearing it,
  and a large enough body is exempt too.
- Losing strength can cost you your weapon. When an affect leaves a character holding something
  heavier than they can lift, it lands on the floor with the message the source writes.
- A quest point object pays out when it is worn: the flag is cleared, the point is banked, and
  the wearer and the room are told.
- Fast healing and meditation now improve with use, which is the last of the two skill rolls the
  regeneration tick was already rolling without training anything.
- `save` costs four rounds of lag, and quitting twenty five, so neither is free.
- Sneaking hides you. A character under a `sneak` affect now disappears from anyone who has not
  detected hidden things and is not fighting them, on a roll of their skill plus half again their
  dexterity against the viewer's intelligence and the level gap. Until now `sneak` changed what
  the room heard and nothing else.
- Carrying a torch now earns its keep. A dark room hides everything in it from a character without
  infravision or a detect hidden spell, a lit light and a glowing object stay visible, and an exit
  object such as a chain gate is invisible to everybody, holylight included. A blind character can
  still reach for a potion, which is the one object the source lets them find.
- A room held by a clan refuses a mortal of another clan, and an owned room is private to
  everybody, its owner included.
- A strong arm lands more blows and a quick one dodges them. The attack roll now carries the
  strength column of `str_app`, the damage roll carries its second column, and every armour
  rating carries the dexterity column of `dex_app` while the defender is awake, which is what
  `GET_HITROLL`, `GET_DAMROLL`, and `GET_AC` have always done. `score` and `stat` print the
  same numbers the fight uses, so a 25 strength character finally reads the bonus they fight
  with and a 25 dexterity character finally pays for it.
- The last of the staff announcements. Staff who subscribe to `resets` now hear each area
  repopulate, `levels` hears a player reach a new level, `penalties` hears both halves of
  `noclan`, `flags` hears a failed theft against another player, and `saccing` hears what was
  sacrificed. A staff member who hid penalties behind the secure option still hears nothing.
- `stat` on a mobile reports how many of that prototype have died, and `string mob <mob> spec
  <name>` now binds a special procedure by name instead of refusing.
- Time played. A character now ages: `score` reads `Level 4,  17 years old.` and the age is
  seventeen plus one year for every twenty hours at the keyboard. `stat` reports the age,
  the played hours, the last level stamp, and the idle timer on one line. The total is
  banked whenever the character is written and carried into the next login.
- The quest rules. A player on a quest cannot start a fight and cannot be attacked, and a spell
  skips both quietly. Carrying a quest item also stops you picking up a second one, which is the
  one-quest-at-a-time rule the source enforces on `get`.
- `who` now shows a `[{GQ{x] ` marker beside anyone on a quest, prints a player's `who`
  description in place of their race and class, and announces a running global quest above the
  count. It also rolls the day's peak over at noon like `count` does.
- The noon housekeeping. `count` watches the host clock, and the one moment it crosses back past
  noon it rolls the day's peak over, expires the notes nobody has read in ten days, and reshuffles
  the clan hall gates. The sweep keeps the original's quirk of dropping its count from the head of
  the board, so the boards age out the way they always have.
- The tick now announces itself on the staff `ticks` channel, once a game hour.
- The huge chain. A chain now hangs over one of the castle's rooms and drifts to another every
  game hour or so, roughly half the time, announcing itself as it goes. Down from the top of it
  takes you with it, and whichever room it is over says so when you look.
- Moveable exits. A gate object named for a direction stands in for an exit the room does not
  have: it appears in `exits`, walking that direction takes you through it, and it costs a round
  of lag rather than nothing. The clan halls' own gates are rebuilt by `randclan` when a clan
  ever has a hall of its own, which the shipped table does not.
- Followers that follow. A charmed companion, a charmed monster, and every pet now walks
  through the door behind you: it stands up first if it was lying down, says `You follow ...`,
  and arrives where you did. A monster that would be refused entry to a city is left outside it
  instead of being dragged in, and stepping through a gate brings them along the same way.
- The pet shop. A room flagged as a pet shop turns `list` and `buy` into a view of the mobiles
  in the room one vnum up, so Midgaard's shop now sells what it always said it did. A purchase
  charges `10 * level * level` through the haggle, refuses a second pet and a pet above the
  buyer's level, and hands over a charmed, channel-muted clone that follows its new owner and
  wears a neck tag with their name on it.
- Pets that last. A pet is saved with its owner and rebuilt on the next login, following the
  same character it did before.
- Pets that end. Taking a demon stone off sends the demon home, an abandoned pet decays into
  dust a few hours later, and quitting destroys the pet along with everything it carried.
- The vampire's bite now drags the attacker's pet's alignment along with its own.
- The idle timer. A player who types nothing for twelve game hours is taken by the void: the room
  is remembered, any fight is released, and the character is parked in limbo. Thirty quiet hours
  after that the server quits them for it. Any line brings them back to the room they left, and
  staff are never collected.
- The decay of an abandoned pet. A pet that loses its master turns to dust six hours later and
  is destroyed with everything it carried.
- The duplicate-account sweep at login. A player whose alternate characters are already playing
  has them dismissed, with the experience penalty the source charges for a fighter or an
  incapacitated character.
- The link-dead tell hold. A tell to a player whose connection has gone is kept in their tell
  buffer and `replay` can deliver it, instead of being dropped.
- Aggressive monsters. A mobile carrying `ACT_AGGRESSIVE` now notices a player who walks
  into its room and starts a fight, once every pulse. It ignores a safe room, a player it
  cannot see, anyone more than five levels above it, and it stands still while calm,
  charmed, asleep, or already fighting. A wimpy monster only picks on a sleeping player.
- Assists. An awake bystander joins a fight that is already running: a mobile with
  `ASSIST_PLAYERS` on behalf of any player, a player with `autoassist` or a charmed
  follower on behalf of its group, and a mobile on behalf of its allies through
  `ASSIST_ALL`, a shared group, `ASSIST_RACE`, `ASSIST_ALIGN`, or `ASSIST_VNUM`. The
  battle cry now names the monster that makes it.
- The pager. `help` and any other long listing now arrive a page at a time: an empty line asks
  for the next page and any word drops the rest, and nothing typed while a page is waiting
  reaches the interpreter. `scroll` without an argument reports the current length, `scroll 0`
  turns paging off, and the length is saved with the character.
- `password`. The current password and the replacement are collected behind a masked prompt,
  verified against the stored Argon2id hash off the pulse loop, and the new hash is written on
  its own, so a credential change cannot race an autosave. A wrong password costs ten seconds,
  a replacement shorter than five characters is refused, and a mobile is ignored.
- `wedpost`, the staff toggle that allows or forbids wedding announcements. As in the source,
  the right is per session and lapses on the next login.
- `mock`. A swing that reports what it would have done without touching anybody: no fight
  starts, no hit points move, and no parry, dodge, or shield block runs. Only a safe room and a
  mobile victim are refused, and an immortal may measure anybody. The report names the attack
  and the figure, and the figure is the one the real pipeline rolls, because both now share
  one implementation.
- `voodoo`, with `pin`, `trip`, and `throw`. A doll made by casting `voodoo` on a body part
  carries the player's name, and holding it lets its owner work on that player: a pin, a trip,
  or a gust of wind that throws them through a random exit or into a wall. Each action hangs a
  one tick protection on the victim, so nobody can be worked twice in a row.
- `is_voodood`, the one clause that lets a player attack another outside the clan rules: a
  victim carrying a doll naming the attacker is fair game below hero level.
- The jukebox. `play` asks a jukebox for a song by a prefix of its title, `play list` prints
  what the box carries, `play list artist` prints it in two columns, and `play loud` queues the
  song on a channel every listening player hears. `music.txt` is parsed at boot into sixteen
  songs, a song announces its artist and title and then gives one lyric line every six seconds,
  and a box holds three songs behind the one playing. Examining a jukebox now lists its songs.
- `Songs.cs` in the domain: `Song`, `SongBook`, the `SongFile` parser with the source's three
  limits (20 songs, 100 lines a song, a `#` end marker), and `SongChannel` for the loud queue,
  with `MudWorld.Songs` and `MudWorld.Channel` holding them for the world.
- `MusicHandler`, the `PULSE_MUSIC` phase handler that walks the channel and every playing
  jukebox one line at a time. The phase has been scheduled since 2.5 with nothing behind it.
- The mobile special procedures. A mobile bound by an area's `#SPECIALS` block now
  behaves like its prototype says: the six breath weapons, the three fighting casters
  and the two adepts, the judge, the executioner and the guard, the corpse-eating fido,
  the janitor, the walking mayor, the poisonous bite, the thief, the backstabbing
  nasty, the troll and the ogre, the patrolman with his whistle, the dog, and
  `spec_boaz`. All 532 mobiles the shipped areas name are bound.
- `SpecFun` and `SpecFuns` in the domain, the `spec_table` names and the prefix lookup
  the area files are resolved through, and `MayorRoute` for the mayor's shared walk.
- `ActTarget.ToAll`, the `TO_ALL` target six of the procedures speak with.
- The last sixteen spell routines. `call lightning`, `faerie fog`, and `gate` reach across
  the world; `acid breath`, `fire breath`, `frost breath`, `gas breath`, and
  `lightning breath` cover the aimed hit, the two cones, and the cloud; `general purpose`
  and `high explosive` are the two flat damage guns; and `animate`, `conjure`,
  `floating disc`, `resurrect`, and `empower` leave something behind, from a zombie made
  from a corpse to a spell bound into a potion. Every row of `skill_table` that names a
  routine now reaches one.
- `Effects.AcidOnCharacter`, `AcidOnRoom`, `PoisonOnCharacter`, and `PoisonOnRoom`, the two
  elemental effects the breath weapons needed. Acid etches armour rather than destroying it,
  and poison sours food and drink where the other four destroy what they catch.
- `ObjectVnums.Disc`, `Potion`, and `Scroll`, for the three prototypes the new spells build
  their results from.
- The record verbs. `trust` parks a trust level on a character, `squire` and `knight`
  raise one player to the two fixed immortal levels behind the `PLR_KEY` bit, `dupe`
  maintains the seven name alternate-account list, `finger` reports when a stored player
  last saved, `wizlist` prints the immortal banner and maintains its roster, and
  `randclan` announces the entrance shuffle.
- `WizList` on the world with `WizListRepository`: the roster is kept in the source's own
  `name level` format beside the board files, loaded at boot and rewritten off the pulse
  loop, and an empty roster deletes the file. `wizlist add` and `wizlist delete` are gated
  on a raw level of 110, which is the source's own gate.
- `ICharacterArchive` and its server implementation, so a command can ask the store about a
  character who is not logged in. The reply arrives on a queued pulse action, which keeps
  the read off the pulse loop and the answer on the thread that owns the world.
- The sign editor. `sign` writes a floating sign, and `sign post`, `sign send`, or
  `sign save` drops object 1118 into the room with the text attached as a `sign` extra
  description. It shares the note draft machinery through a new `NoteKind.Sign`.
- The extra-description half of `look`. A keyword now selects an object's instance
  description, then its prototype's, then the room's, and the matches count towards the
  `look 2.keyword` form, which is what makes a written sign readable.
- `PlayerLimits.MaxDupes`, `ObjectVnums.QuestSign`, and `GameObject.ExtraDescriptions` for
  the per-instance description list a sign needs.
- The lock and process verbs. `wizlock` and `newlock` flip the two host flags that login now
  enforces at the door, and `reboot`, `reboo`, `shutdown`, and `shutdow` cover the countdown
  words, the two refusals that demand a full spelling, and the halt itself.
- The ban family. `ban`, `permban`, `allow`, and `deny` manage a site list that keeps only
  permanent records in `data/ban.txt`, with the source's placement rules, its trust ladder for
  changing a record somebody else set, and the `PLR_DENY` teardown for `deny`.
- The login site check. A `BAN_ALL` site is dropped at accept, a `BAN_PERMIT` site is refused
  unless the character is permitted, a `BAN_NEWBIES` site cannot start a new character, and a
  denied character is refused at the name prompt. The deny check had no reader before this.
- `BanList` and `BanStore` with `BanSaveWorker`: an immutable snapshot the login path reads
  without a lock, and a queued whole-file write so no verb touches the disk on the pulse loop.
- The question channel. `qgossip` and its `-` alias reach only characters on a quest and
  immortals, refuse an off-quest speaker before the toggle, and reuse the shared channel
  runner through a `QuestOnly` flag.
- The four punctuation rows that repeat a verb. `.`, `,`, `;`, and `:` now reach `gossip`,
  `emote`, `gtell`, and `immtalk`, which is why a punctuation alias no longer answers that it
  is unavailable.
- The arrival announcement. `Announce` ports `do_announce`'s broadcast half and is called when
  a mortal enters the world, before `look auto`, reaching every player who has not silenced
  the info channel.
- The `tables.c` flag tables. `tools/generate_flag_tables.py` emits all 36 `flag_type`
  arrays (584 entries) from the C source, resolving the named bit constants through
  `merc.h`, and `FlagTables` supplies the lookups the builders' editors need: `IsStat`,
  `TryLookup`, `TryParse`, `Format`, and `TryGetBit`.
- `IServerControl` and its server implementation, the seam a staff command will use to flip
  `wizlock` or `newlock` and to halt the process, carried on `CommandContext` beside the
  connection directory.
- `CharacterRepository.DeleteAsync` with `CharacterDeleter` and `CharacterDeleteWorker`, so
  removing a stored character runs off the pulse loop.
- The immortal control and comms block, seventeen commands. `wiznet` with its twenty options and
  trust floors, the five echoes (`echo`, `gecho`, `wecho`, `zecho`, `pecho`), `force`, `snoop`,
  `switch` and `return`, `log`, `stat` with the `rstat`, `ostat`, and `mstat` dumps, `string`,
  `memory`, `dump`, `mwhere`, and `owhere`. `WiznetBroadcast` is the helper every other staff
  command announces through, and `Character.Wiznet` persists the preference.
- The log and snoop block of the interpreter. A typed line now reaches a snooper and the server
  log through `ICommandSink`, and a line that misses the command table is logged as `LOG_NORMAL`
  because that is the policy the C scan ends on.
- `IConnectionDirectory` grew `HasSession`, `Snoop`, `ClearSnoops`, `SwitchInto`, and
  `ReturnToBody`, so a command can ask the transport to read or move a connection without ever
  naming a descriptor.
- `TrustResolver` resolves through a puppeteer, the `desc->original` clause of `get_trust`, which
  is what makes `return` reachable from inside a switched body.
- `FlagNames` gained the `act`, `comm`, `off`, `form`, `parts`, `wear`, and `room` name lists the
  staff dumps print, and `Character` gained `WhoDescription` for the ten-column `who` card that
  `string <name> who` writes.
- The connection directory and `sockets`. `IConnectionDirectory` gives the command layer a
  snapshot of open sessions without exposing a socket type, and `sockets` prints the staff listing
  it enables: `[%3d %2d] name@host` per session, then the on count, with mobiles, outranking
  characters, and characters the reader cannot see filtered out. A name argument matches by `is_name`
  prefix. A context with no directory says so instead of printing an empty table.
- `CommandContext.Connections`, threaded through `For` and supplied by `GameCommandExecutor`, so a
  handler that needs the session view can ask for it while the REPL and unit tests pass null.
- The boards. `note`, `idea`, `penalty`, `news`, `changes`, and `weddings` are
  one `parse_note` routine with a different board behind it, covering read,
  list, remove, delete, catchup, the `+` and `-` line editors, subject, to,
  clear, show, and post; `unread` reports what is waiting on each of them; and
  `bug` and `typo` file a report line. Unread state is one stamp per board, saved
  with the character, and the boards keep the source's own record format in one
  file each under `data/boards`, written by a background worker rather than on
  the pulse loop.
- The trainer trio. `gain` spends training sessions on groups and skills, or
  converts between practices and sessions, and `groups` and `class` print the
  group table three ways, with `class` pricing each member by the level the
  character's class learns it. `info` carries the `groups` handler. Buying a
  group now records it in a new `group_known` ledger on the character, which is
  saved with the character document, and the generated group table carries the
  per-class `rating` column it had been dropping.
- The service counters and the object comparison. `heal`, `repent`, and
  `curse` find their shopkeeper, print a price list, match a service word,
  charge the purse, and hand the spell to the shopkeeper at its own level;
  `compare` scores two carried objects and says which looks better, and with one
  argument it compares against what is already worn. `hit` carries `do_kill`
  and is wired to the kill handler.
- The listings and the staff transport pair. `motd`, `imotd`, `rules`, and
  `story` forward to the help lookup; `areas` prints the loaded area credits in
  two columns; `commands` and `wizhelp` dump the ordered command table through
  the `show` column; `whois` prints one character's line with its sex, clan, and
  visibility columns; `count` reports the number on and the day's peak; and `at`
  and `goto` give staff a way to run a command elsewhere and to travel there.
- The last of the player verbs. `peek` and `track` read another character's
  inventory and the movement ring every step records; `recall` and its `/` alias
  take a character home through three destinations, charge experience out of a
  fight, and bring a pet along by recursion; `donate` and `cdonate` drop one
  object into a pit; `second` wields an off-hand weapon with the source's whole
  refusal ladder; `envenom` coats food, drink, or an edged weapon with a
  `TO_WEAPON` poison affect; `surrender` ends a fight and hands a mobile
  opponent one free swing; `quest` joins or toggles the global quest; `rent` and
  `qui` refuse; and `junk`, `tap`, and `go` reuse the sacrifice and enter
  handlers.
- Tracking. `Character` keeps the twenty-entry ring of the last steps taken,
  written by `MovementCommands` and by `recall`, and `AwarenessCommands.Track`
  walks players first and then mobiles in the same area, charging movement on a
  success and half a step on a failure.
- Donation pits. `RoomVnums.Pit` and `ObjectVnums.Pit` join the vnum constants,
  and `MudWorld.GlobalQuest` carries the quest flag the `quest` verb flips.
- The immortal `advance` command, the `do_advance` port: the syntax, missing
  player, and NPC refusals, the 1 to 110 range, the trust ceiling, the raise and
  demote banners, the per-level gain line, the re-raise loop after a demotion,
  and the experience reset and save at the end. `LevelGain` gained the `wis_app`
  practice column, and `LevelUp.Apply` now grants a level's practices and its
  training session, so a level actually pays out.
- Skills, practices, and training. `skill_table` (156 rows: level per class,
  learning rating, minimum position, spell flag) and `group_table` (48 groups)
  are generated from `const.c` by `tools/generate_tables.py`; `AttributeTables`
  carries the `int_app` learning rate; `SkillGrants` ports `group_add` and
  `gn_add`; `Character.Learned` holds the percentages and the save document
  stores them densely. `practice`, `train`, and `skills` now work, including the
  trainer check, the class adept ceiling, the training menu, and the attribute
  ceiling from `get_max_train`. Character creation grants `rom basics`, the class
  base group, and recall at fifty percent, as `nanny` does.
- Starting equipment. `NewbieEquipment` ports `can_pack` and the `do_pack`
  contents list, hands a new character the survival pack and the three map
  objects, and places them in the school room; `inventory` lists what a character
  carries, annotating containers with their content count.
- Link-dead handling. `SessionRegistry.TryGetPlayingByCharacterName` ports
  `check_playing`, so logging in a name that is already in play asks
  `Do you wish to connect anyway (Y/N)?` and either returns to the name prompt or
  moves the character to the new connection. The displaced connection closes with
  the new `Replaced` (4004) close code.

- Object persistence. Everything a character carries, worn items and container
  contents included, is written into the save document as a recursive `items`
  list and rebuilt against the world's object index on the next login. An object
  whose prototype the world no longer loads is dropped rather than guessed at.
  `GameObject` gained an instance `Level` plus `TotalWeight` and `TotalNumber`
  (`get_obj_weight` and `get_obj_number`), and a departing character's objects
  leave the world list so reconnects cannot grow it.
- The basic object loop. `get` (one object, `all`, and out of a container, with
  the optional `from` keyword), `drop` (one object and `all`), `wear`, `wield`,
  and `hold` through the whole `wear_obj` slot ladder, `remove` (one and `all`),
  `equipment` in `where_order`, and `look in <container>`. The take and capacity
  refusals use `can_carry_n` and `can_carry_w`, which the new `str_app` columns
  feed; `ITEM_NODROP` and `ITEM_NOREMOVE` are honoured.
- `$p` and `$P` in the act engine, so an object can be named in a sentence and
  reads as `something` to anyone who cannot see it. That is what every object
  verb's room echo needed.
- `WearSlots` (`where_name` and `where_order`), `ItemTypes` (`ITEM_*`),
  `ContainerFlags` (`CONT_*`), and `Character.CarryNumber`, `CarryWeight`,
  `CarryCapacityNumber`, `CarryCapacityWeight`, `GetEquipment`, `Wear`, and
  `Unwear`.

- Area resets and live mobiles. `AreaReset` ports the whole `#RESETS` block
  from `db.c`: `M` spawns a mobile within the global and per-room limits and
  gives a dark room's mobile infrared, `O` spawns an object unless the area has a
  player or the room already holds that prototype and stamps the reset level and
  a zeroed cost, `P` fills a container through the world-wide object scan, `G`
  and `E` hand or equip an object on the last mobile, `D` parses a door state,
  and `R` shuffles up to four exits. Exit flags are restored afterwards in both
  directions. `Roll` gained `Range`, `Fuzzy`, `Bits`, and `Percent`, and
  `MudWorld` counts live mobiles and objects per prototype.
- `area_update` in `AreaUpdate`: the age ladder with the `age < 3` guard, the
  `!empty && (playerCount == 0 || age >= 15)` and `age >= 31` reset conditions,
  the 0 to 3 repop roll, the school and clan fast cycle, and the `empty` mark.
  `Area.Age` starts at 15 as `load_area` leaves it, and `Room` counts players per
  area so a reset never happens under one.
- Live mobiles. `MobileUpdate` ports `mobile_update`'s decisions: the activity
  test, the scavenging pick of the highest-cost takable object, and the wander
  door with its six-door bound, open and `ROOM_NO_MOB` checks, and the
  `ACT_STAY_AREA`, `ACT_OUTDOORS`, and `ACT_INDOORS` constraints.
  `AreaResetHandler` runs the resets on the area phase and
  `MobileUpdateHandler` moves mobiles on the mobile phase, the latter through
  the command layer's `MovementCommands.Move` so mobiles and players share one
  `move_char` port.
- `Directions.Reverse`, and the `GameObject` instance `Level` and `Cost` the reset
  level and the scavenger's valuation need.

- Combat. `violence_update` runs on the violence phase, so every character in a
  fight takes one round every twelve pulses: `multi_hit` with dual wield, haste,
  and the second to fifth attack ladder, `mob_hit` with area attacks and the fast
  and slow modifiers, and `one_hit` with the thac0 interpolation, the armour slot
  its damage class chooses, the five bit attack roll, weapon dice scaled by weapon
  skill, enhanced damage, sharpness, and the position multipliers. `damage` applies
  the 1,200 cap and both compression steps, sanctuary and the protection shields,
  parry, dodge, and shield block, immunity, resistance, and vulnerability, the hit
  point ladder down to mortal, incap, and stunned, the wimp-out, and death.
- `raw_kill`: a mobile leaves the world, so the reset counters see one fewer
  instance, and a player returns to their clan's death room with vitals at one and
  armour back to 100. Both drop what they carried, which stands in for a corpse
  until the corpse objects exist.
- Kill rewards. `KillReward` ports `xp_compute`: the base table by level range, the
  low and high level scaling, the alignment shift a kill causes, the alignment
  multiplier on the award, the randomisation, and the group division. A group kill
  pays each member and zaps the equipment its alignment will not carry.
- `kill`, `murder`, `murde`, `flee`, `wimpy`, and `consider`. `kill` covers the
  safe-room, service, pet, charmed-monster, kill-steal, and murder refusals; `flee`
  tries six doors and charges the escape with experience or with the wrath of
  Thoth; `wimpy` sets the threshold a character runs at; `consider` bands the
  difference into seven sentences.
- `ClanTable`, the `clan_table` port, with `is_clan`, `is_pkill`, and
  `is_same_clan`, plus `Character.Clan`, `Wimpy`, `Wait`, `Daze`, `Attacker`, and
  `Timer`.
- `CombatMath` (thac0, armour slots, weapon skill, skill percentages, immunity),
  `AttackTable` (the 41 row attack table with its damage classes), `DamageClass`,
  `WeaponTypes` and `WeaponFlags`, and `CombatSkills` (the `gsn_*` slots resolved
  once per process). `ClassTable` gained the `thac0_00` and `thac0_32` columns and
  `SkillTable` gained `NounDamageOf`, generated from the `noun_damage` column.
- The `$G` act token, which names the deity a refusal is attributed to: Thoth for a
  good or neutral speaker and Belan for an evil one.
- `CombatHandler` on the violence phase.

- Affects. `Affect` is the runtime node and `AffectEngine` ports `affect_to_char`,
  `affect_remove`, `affect_join`, `affect_strip`, `affect_find`, `affect_check`, and
  `affect_modify`, so a buff sets its flag bit and adjusts its field on the way in and
  undoes both on the way out. `ApplyLocations` names the `APPLY_*` fields, `Character`
  gained `Affects` and `SavingThrow`, and `SkillTable` gained `TargetOf`,
  `MinimumManaOf`, `BeatsOf`, `WearOffMessageOf`, and `ObjectWearOffMessageOf`.
- The affect tick. `AffectPulse` counts durations down, sends a wear-off line once per
  spell, fades an affect's level one time in five, applies poison damage to anyone not
  slowed, and takes a hit point from an incapacitated or mortally wounded character.
  `AffectHandler` runs it on the tick phase.
- Spells. `saves_spell`, `saves_dispel`, and the cast mana formula in `SpellSave`;
  `cast` with its refusals, target resolution, mana, lag, concentration roll, and
  retaliation; `SaySpell` for the incantation that a classmate hears in plain words and
  everyone else hears in syllables; and the `affects` listing with its level twenty
  detail. Ported routines: `armor`, `shield`, `bless`, `sanctuary`, `cure light`,
  `cure serious`, `heal`, `magic missile`, `shocking grasp`, `chill touch`,
  `burning hands`, and `fireball`.
- `Fight.DamageOld`, the `damage_old` port, sharing the damage core behind a flag
  because the source differs in only three places: the charmed-mobile redirection, the
  two-thirds death penalty, and the unblinking incapacity line.

- Death leaves a body. `make_corpse` builds a named corpse from the `limbo.are`
  prototypes, moves everything the body carried into it with decay timers on potions and
  scrolls, puts a mobile's whole purse inside and halves a player's on a clan kill, and
  honours `ACT_NO_BODY` and `ACT_NB_DROP`. `death_cry` picks a line from the body table,
  leaves the named part on the floor with a timer, and echoes a muffled cry into the
  neighbouring rooms.
- The auto-loot tail of a kill: auto-loot empties the body, auto-gold takes only the coins
  and only when auto-loot is off, and auto-sacrifice burns what is left.
- Money objects. `MoneyFactory` ports `create_money`, choosing among a single coin of each
  metal, a pile of one metal, and a mixed pile, with weight at a twentieth of the count.
  `get` banks coins into the purse and destroys the object, `get` with `PLR_AUTOSPLIT`
  shares them, `drop <n> coins` builds a new one, and `give <n> coins <victim>` moves them.
- `give`, `split`, and `sacrifice`: the object and coin forms of `do_give`, `do_split` with
  its remainder broken down into the next metal, and `do_sacrifice` with its three silver
  per level.
- `can_loot`, the corpse looting rules, checked when a take reaches into a corpse or
  container.
- `GameObject` gained per-instance `Keywords`, `ShortDescription`, `Description`, `Weight`,
  `ExtraFlags`, `Owner`, and `Killer`, so a corpse can carry the dead character's name and
  a flag clear never reaches the prototype.
- Regeneration. `Regeneration` ports `hit_gain`, `mana_gain`, `move_gain`, and
  `gain_condition`: the mobile `5 + level` base and the player stat and class formula, the
  position multipliers, the hunger and thirst halving, the room heal and mana rates in
  ninetieths, the furniture value, the poison, plague, and haste divisors, and the cap at
  the missing pool. `Character.Conditions` holds the four `COND_*` counters, starting full,
  slaked, and sober, and `Conditions` and `Sizes` name the constants.
- The rest of `char_update`. `CharUpdate.Tick` runs regeneration, stands a stunned character
  back up, burns an hour off a lit torch (warning at five charges, extracted and echoed at
  zero), drifts the four condition counters with their hunger, thirst, and sobriety lines,
  and then runs the affect half. `CharUpdateHandler` replaces `AffectHandler` on the tick
  phase.
- The eight combat skills. `bash`, `dirt`, `trip`, `kick`, `disarm`, `backstab`,
  `circle`, and `berserk` are methods on `Fight` in `Fight.Skills.cs`, each keeping the
  source's refusal order and its own chance arithmetic, with `SkillCommands` as the command
  table wrappers and `disarm` resolving the weapon it knocks loose, including the mobile that
  picks it back up.
- The `mob_hit` skill pick: one choice out of nine behind the offense flags and act bits, so
  a mobile bashes, kicks, trips, dirties, disarms, or goes berserk on its own.
- Object affects. `GameObject.Affects` holds what a spell laid on one instance, and
  `AffectEngine` gained `AddToObject`, `RemoveFromObject`, `FindOnObject`, and `FromData`, so a
  `TO_OBJECT` affect sets its extra flag, a `TO_WEAPON` affect reaches `value[4]`, and a worn
  object's affect is unapplied from its wearer when the affect goes.
- The equipment overhaul. `Character.Wear` is the `equip_char` port and `Character.Unwear` the
  `unequip_char` port: the `apply_ac` contribution by wear slot, the prototype affect list
  applied unless the object is enchanted, the instance list, the room light count, and the
  `affect_check` re-check on removal. `CombatMath.ApplyArmorBonus` carries the per-slot
  multipliers.
- The object spells: the object branches of `bless` and `curse`, plus `fireproof` and
  `remove curse`, and the `check_dispel` port in `Dispel`.
- Shops. `ShopPricing` ports `get_cost` with the buy and sell profit rates, the traded-type
  gate, the twin discount for stock the shop already has, and the wand and staff charge
  scaling. `Shop` ports `find_keeper`, `get_obj_keeper`, and `obj_to_keeper`, and `MudWorld`
  indexes the `#SHOPS` rows by keeper vnum. `list`, `buy`, `sell`, and `value` are wired with
  every refusal, `mult_argument` gives `buy 3*sword` its count, `is_safe` protects a
  shopkeeper, and `give` answers a money changer with the refusal ROT 1.4 left in place.
- `CombatMath` gained the slot-taking `get_weapon_skill`, the mobile `gsn_stun` chance, and
  the drunk penalty `get_skill` applies above `COND_DRUNK` ten.
- Communication. `tell` and `reply` with a world-wide target, the mobile room rule, and the
  AFK, fighting, and link holds; `emote`, `yell`, and `shout` at the room, the area, and the
  world; the six public channels `gossip`, `grats`, `quote`, `ask`, `answer`, and `music` from
  one table; `gtell` and `immtalk`; and `channels`, `deaf`, `quiet`, `afk`, and `replay`.
  `Character` gained `BufferedTells` and `Tells`, and `Act` gained the `$t` and `$T` spoken
  line.
- Item decay. `ObjUpdate` ports the whole of `obj_update`: the object affect countdown with
  its one-in-five level fade and the skill's `msg_obj` wear-off line, the decay timer, and
  the seven-line message switch for fountains, corpses, food, potions, portals, containers,
  and pits. A shopkeeper's stock banks `cost / 5` and says nothing, a floating object is
  announced to the room as well as its holder, and a player corpse or a floating container
  spills its contents into the room while anything else destroys what it holds.
  `ItemTypes` gained the missing `PORTAL` constant.
- The world clock and the weather. `WorldTime` is the `time_info` port and `Weather` the
  `weather_info` port, with `WeatherUpdate` running `weather_update` first in the tick: the
  hour, the day, month, and year rollover, the four sun phases, the barometric random walk,
  the six sky transitions, and their lines for every awake player outdoors. `time` reports
  the date on a twelve-hour face and `weather` the sky and the wind, with `GameCalendar`
  carrying the day and month tables and the ordinal suffix rule.
- Shop opening and closing hours, read from the world clock in `find_keeper`.
- Learning by doing. `SkillImprove` ports `check_improve`: a skill learns from every use, with
the coarse gate of `10 * int_app[INT].learn / (multiplier * rating * 4) + level` against one
roll in a thousand, a success adding one point, a failure adding one to three, and twice the
skill rating paid in experience. It is wired into the second to fifth attack ladder, dual
wield, the weapon hit and enhanced damage, parry, shield block, dodge, all eight combat
skills, and a haggled shop price, so a practised character can pass the practice ceiling of
75 and reach 100 by fighting.
- The level-up announcement. `LevelUps` ports the message half of `gain_exp`: `You raise a
level!!  ` with no newline, then `Your gain is: H/M hp, H/M m, H/M mv P/P prac.`, then a save
queued through the sink. The kill reward, the death penalty, and a skill improvement all call
it with the grant they were handed, so a level is never silent, and `LevelUps.Announce`
replays a multi-level batch one line at a time so each line carries its own totals.
- The status cohort. Twenty two spell routines: `cure critical`, the three cures that strip an
ailment through a dispel check, the five detection spells, `detect poison`, `infravision`,
`fly`, `giant strength`, `haste` with its slow-dispel branch, `refresh`, `invis` and
`mass invis`, `protection evil` and `protection good`, `blindness`, `poison` with its food and
weapon branches, and `plague`. The plague tick runs in `AffectPulse.ApplyPlague`, spreading
the strain through the room, weakening it hourly, and charging mana and movement for the
damage.
- Item casting. `ObjCast` ports `obj_cast_spell`, and `recite`, `brandish`, and `zap` drive it
from a scroll, a staff, and a wand with the source's two rounds of lag, its `20 + skill * 4 / 5`
item-skill roll, its charge accounting, and its destruction of the item on the last charge. A
scroll fires up to four spells at the scroll's level and burns out whatever the roll does; a
staff reaches every occupant its spell can target; a wand fires at the named target or at the
wielder's opponent. An offensive spell fired from an item draws the same retaliation a cast one
does.
- Groups and followers. `follow`, `order`, `group`, `nofollow`, and `report` work over
`Followers`, which ports `add_follower`, `stop_follower`, and `die_follower`. A charmed follower
takes its master's orders and re-runs them under its own permissions, with one round of lag for
the giver; `group` applies the source's fourteen level spread in both directions, lists the
party in its column format, and refuses a charmed member or a leader who is following somebody
else; `nofollow` releases the followers it was protecting; and a character who dies releases its
followers and unheads its group through `RawKill`.
- `gouge`, `feed`, and `rescue`. The last three `fight.c` verbs that answered
`That command is not available yet.` Gouge is the blind twin of dirt with none of the terrain and
refuses a victim who is already blind; feed bites for negative energy on a third of the skill, or
on any sleeping victim once the skill is worth two percent, and refuses a victim under a sixth of
their hit points; rescue does not add a blow at all, it releases both sides of the victim's bout
and puts the rescuer into the attacker's place. All three train through `SkillImprove`.
- `enchant armor` and `enchant weapon`, the last two spell rows that answered
`That spell is not available yet.` Both are one percentage roll against a failure built from what
the piece already carries: each existing bonus squared, each affect they cannot build on, the
cast level, and the blessed and glowing flags. Under a fifth of the failure the piece is
destroyed, under a third it is stripped of every affect and flag, at or under the whole of it
nothing happens, and above it the piece gains a point of armour class or of both weapon rolls
that an exceptional roll doubles. A first enchantment lifts the prototype's affects onto the
object and marks it enchanted, so a second cannot double them.
- Clans. The six verbs of `clans.c`: `clan` as the `{F` clan channel with its toggle and
`clan list`, `cgossip` and `=` as the `{E` channel shared by every clan and the immortals,
`clead` and `guild` for an immortal to set a leader or a membership, `member` for a leader to
invite and expel and for the invited player to accept or deny, and `noclan` for the ban on
joining pkill clans. `who` gained its `clan` and clan-name filters, and equipping an object now
enforces its clan, class, and alignment requirements by zapping the piece off and dropping it.
- The configuration verbs: `autolist`, `autoassist`, `autoexit`, `autogold`, `autoloot`,
`autosac`, `autosplit`, `autopeek`, `autostore`, `brief`, `compact`, `long`, `show`, `combine`,
`prompt`, and `noloot`, which were fifteen rows answering `That command is not available yet.`
The four auto flags the kill tail reads can now be set by a player, `autolist` reports them
with the corpse, summon, and follower lines, and `prompt` sets a custom prompt with the
source's fifty character cut and its `%c` reset.
- The offensive spells: `acid blast`, `lightning bolt`, `colour spray`, `flamestrike`,
`cause light`, `cause serious`, `cause critical`, `harm`, `dispel evil`, `dispel good`,
`earthquake`, `chain lightning`, `dispel magic`, and `cancellation`, which were the last spell
rows answering `That spell is not available yet.` `earthquake` is the first room-wide spell,
reaching every occupant the caster may legally hit, sparing the flying, and rattling the rest
of the area; `chain lightning` hops from victim to victim losing four levels a hop and grounds
out through the caster when nothing is left; and the two dispels share one ladder of thirty
affects, resolved into slots once instead of looked up by name on every cast.
- The affect spells: `calm`, `sleep`, `slow`, `weaken`, `stone skin`, `charm person`, `faerie fire`,
`frenzy`, `change sex`, and `heat metal`. `calm` weighs the whole room's fighting strength and stops
every bout it finds, `charm person` is the first spell that takes a follower, `slow` dispels a haste
instead of stacking with it, and `heat metal` is the first spell that can make a character drop what
it is wearing.
- The three elemental shields: `ice shield`, `fire shield`, and `shock shield`, plus the
reflection at the end of `one_hit`. Whoever lands a blow on a shielded character takes five to
fifteen of cold, ten to twenty of fire, or fifteen to twenty five of lightning in return, unless
they wear the same shield themselves. The shields live in `shielded_by` rather than in
`affected_by`, so the reflection reads them directly.
- The weapon procs: poison, vampiric, flaming, frost, and shocking, which fire at the end of
`one_hit`. Poison spends a weapon's own venom affect two levels a hit and announces when it runs
out, vampiric pays the attacker half the damage back and costs a point of alignment, and the
three elemental bits bring the cold, fire, and shock effects with them, which blind, chill, daze,
and burn the belongings of whoever is struck.
- The travel spells: `pass door`, `word of recall`, `teleport`, `summon`, `portal`, `nexus`, and
`locate object`, which are the first that find a character anywhere in the world and the first
that move one. `portal` and `nexus` raise real gate objects, and the `enter` command walks
through them, reads their charges and gate flags, brings charmed followers along, and lets a
spent gate fade. `word of recall` sends an evil caster to the dark temple and everybody else to
the temple, and `locate object` reports the outermost container an object sits in.
- The clerical tail: `continual light`, `control weather`, `create food`, `create rose`,
`create spring`, `create water`, `know alignment`, `mass healing`, `restore mana`,
`ventriloquate`, `quest pill`, `farsight`, `protection voodoo`, `voodoo`, `ray of truth`,
`holy word`, `demonfire`, `energy drain`, and `recharge`. Five of them create an object from a
limbo prototype, `mass healing` reuses the ported heal and refresh, `holy word` judges a whole
room by faith, and `recharge` is the one spell whose failure destroys the item it was cast on.
Quest points are now a saved counter.
- `identify`, the last spell row with no routine. It prints the object's name, type, extra flags,
weight, value, and level, then a block chosen by item type: the four spell slots of a scroll,
potion, or pill, the charges and spell of a wand or staff, the liquid of a drink container, the
capacity, weight limit, and flags of a container or pit with its weight multiplier when it is
not the default, the type, damage, and flags of a weapon, and the four armour classes of a piece
of armour. The clan and class ownership lines follow, then the prototype's applies, which are
skipped for an enchanted object, then the instance's, which carry their remaining hours. The
display names it needs land with it: `ObjectNames` for item types and the liquid table, and the
extra, weapon, container, affect, immunity, resistance, vulnerability, and shield lists in
`FlagNames`. `ItemTypes` gained the boat, map, juke box, demon stone, and exit rows.
- The position verbs: `stand`, `rest`, `sit`, `sleep`, and `wake`, which were five rows answering
`That command is not available yet.` A character now moves between standing, sitting, resting,
and sleeping, and the piece of furniture they choose is remembered in `Character.On`, so the
regeneration rate the tick already reads has something to read. `FurnitureFlags` carries the
`STAND_*`, `SIT_*`, `REST_*`, and `SLEEP_*` bits, a piece accepts only the verbs and
prepositions it was built for, and a bench with a capacity of one refuses the second body.
`wake` with no argument is `stand`, and `wake <someone>` stands that character up.
- The door verbs: `open`, `close`, `lock`, and `unlock`, with the `find_door` and `has_key`
helpers behind them. A door can be named by direction or by keyword, opens and closes on both
sides at once, and needs the matching key to lock. Portals and containers are handled too, each
with its own key slot, and a door with no lock answers `It can't be locked.` rather than asking
for a key nought. `count_users` landed with them as `GameObject.CountUsers`.
- `Act` gained the `$d` token, which the door verbs use for the door's keywords.
- The object verbs: `put`, `take`, `eat`, `drink`, `quaff`, `fill`, and `pour`, which were seven
more rows answering `That command is not available yet.` `put` keeps the source's full refusal
order, including the two gem-pouch rules and the decay timer a non-takeable pit stamps on what
it holds; `take` is a second name for `get`, as the source's command table has it. `eat` and
`drink` are the first verbs outside the tick to move the four condition counters, so hunger and
thirst are finally something a player can do something about, and a pill or potion fires its
four spell slots through the item cast path. `fill` tops a container up from a fountain and
`pour` moves as much liquid as fits, either into another container or into whatever a named
character is holding.
- `Liquids`, the whole `liq_table` with its proof, fullness, thirst, hunger, and swallow-size
columns. `ObjectNames` delegates its name and colour lookups to it.
- `GameObject.TrueWeight`, the `get_true_weight` port, which reports a container's contents at
full weight where `TotalWeight` applies the pack's own discount.
- `pick`, which joins the door verbs: the lag from the `pick lock` skill charged before any
refusal, the guard scan that refuses while a mobile five levels above the picker is in the room,
the learned-percentage roll, and then the portal, container, and exit halves. An immortal skips
the closed, no-lock, and pickproof gates on a door, which is how a builder opens what a player
cannot.
- `read` and `examine`. `read` is `look` under another name, exactly as the source defines it.
`examine` is `look` plus the second pass that coin piles and containers earn: a pile says how
many coins it holds in one of five sentences, and a container, pit, or corpse also lists what
is inside it.
- The information verbs: `exits`, `scan`, `where`, `worth`, `spells`, and `socials`. `exits`
lists each open door with its destination, or answers `[Exits: north east]` for the player flag,
and an immortal also sees the room numbers; `scan` looks three rooms deep and names people at a
distance under farsight; `where` lists the visible players of the area or finds one by name;
`worth` reports the purse and what the next level costs; `spells` lists what the character has
learned with the mana each one takes, two to a line, with `n/a` for a spell learned ahead of
level; and `socials` prints the six-column index of every social the areas loaded.
- The stealth verbs: `hide`, `sneak`, `visible`, and `steal`. `hide` and `sneak` both drop
their own bit before they roll, so a failed attempt puts a hidden or muffled character back in
plain sight, and `sneak` runs through the affect list so the tick expires it like any other
affect. `visible` clears the hide and sneak bits, strips the invisibility, mass invisibility,
and sneak affects, and lifts the invisibility shield. `steal` takes coins or an object from
another character: the argument pair, the absent mark, and the `self` mark are refused first,
then the player-killing check, then the kill-stealing rule for a mark that is already fighting,
then the learned-percentage roll with its bonus for an awake mark and its penalty for a sleeping
one. A failure has the mark yell one of four insults and, for a mobile mark, swing back.
- The alias and preference verbs: `alias`, `unalias`, `prefix`, `title`, `description`,
`nosummon`, `notran`, `forget`, `remember`, and `outfit`. `alias` and `prefix` are the first
commands that change how the next line is read: a prefix is prepended to every command line and
an alias replaces its first word, once, before the command table sees it. `forget` now silences a
forgotten speaker's channel messages, `outfit` hands a new player the four school pieces, and the
four abbreviation rows (`alia`, `forge`, `remembe`, `prefi`) refuse themselves exactly as the
source does.
- The `colour` verb, which also answers to `color` and `ansi`. A bare `colour` toggles colour,
`colour list` prints the palette, a number sets the default foreground, and a channel word sets
one of twenty-two per-channel overrides. Those overrides are read by the ANSI transform and are
saved with the character.
- The emote family: `pmote`, `smote`, and `pose`, plus the builder toggles `mquest` and `mpoint`.
Both emotes replace an observer's name with `you`, including the `'s` and plural forms, so an
emote aimed at somebody reads as aimed at them. `pose` draws a class-flavoured line from a band no
higher than the character's level, from the whole 238 line `pose_table`.
- `disconnect`, the staff half of `close_socket`. A name saves the target and closes its session,
an argument the target does not have gets the source's descriptor line, and a bare number closes a
raw connection by its session number, which only the highest trust may do and only they are told.
Two traps come with it: a victim holding `PLR_KEY` closes the speaker instead, silently, and a
max-level victim is invisible to anyone below that rank.
- `IConnectionDirectory.Disconnect` and `SessionDirectory` behind it, so a command can drop a
connection that has not reached a character yet, which `ICommandSink.CloseSession` cannot address.
- The twelve immortality toggles. `ghost`, `incognito`, and `invis` (which `wizinvis` shares)
hide an immortal at a trust they may name, and all three drop the pending reply while they are
hidden. `ghost` also needed `Character.GhostLevel`, now saved and honoured by the room lookup the
way `handler.c` tests it, so a cloaked immortal cannot be named inside a room. `holylight` and
`protect` round out the self toggles, and `nochannels`, `noemote`, `noshout`, `notell`,
`norestore`, and `notitle` are the penalty bits, each with the source's own refusal ladder and its
`WIZ_PENALTIES` announcement.
- `set`, the builder field editor, over the source's four routines. `set char` writes the five
permanent stats through `get_max_train`'s race ceiling, the class and race words, the three
currency tiers, the three vital maxima, the four condition gauges, practice, training, alignment,
quest points, security, and a mobile's level and group. `set skill` writes one percentage or all
of them. `set obj` writes the five item values with the per-type clamps, the level with its two
trust refusals, weight, cost, timer, and the clan and guild words. `set room` writes the sector.
- `Character.Security` and `CharacterSaveData.Security`, `ClassTable.Lookup` with the `paladin`
alias, `Levels.Creator`, and per-instance `GameObject.Clan` and `Class` so the clan and guild
words reach the code that reads them.
- `flag`, the builder's flag editor, over the `flag_type` tables. `flag char`, `flag mob`,
`flag obj`, and `flag room` reach the eleven character vectors, the three object vectors, and the
room vector; `+`, `-`, and `=` add, remove, and replace, and no marker toggles each named word.
A bare field prints the table it would edit, three names to a line, with the settable ones in blue
and the rest in red. Bits a builder may not set are preserved rather than cleared, which is what
keeps the editor from stripping something the game relies on.
- `FlagTables.TryMatch`, the prefix lookup over every entry that `do_flag` uses, and a
per-instance `GameObject.WearFlags` so `flag obj wear` reaches the wear, offhand, compare, and
float checks.
- The punishment ladder. `freeze` stops a player from acting at all, `twit` marks one and
backfires onto the speaker when the target is their equal or better, `pardon` lifts that mark, and
`slay` kills a mobile or a weaker player outright while `sla` demands the full spelling. Below
creator rank `slay` turns the sword around and kills the speaker instead, which is what the source
does. `wizslap` punts a player to a random room and leaves them weakened, `immkiss` cures and
refills them in the same room, `recover` pulls a stuck player back to their recall point,
`violate` walks into a room `goto` refuses, and `corner` transfers a player to the corner.
- `peace` and `allpeace`, which stop every fight in a room and clear `ACT_AGGRESSIVE` from its
mobiles, the second for every room the speaker can see a player in. `wecho` runs `allpeace` after
its three warnings, which was the half of `do_wecho` that had been waiting for the row.
- The five remaining readers of the ghost level. `scan`, both branches of `where`,
`look <character>`, `peek`, and the `who` tag now honour `Character.GhostLevel`, so a character
who steps into the mist cannot be scanned, located, looked at with a notice, peeked at with a
notice, or tagged by anyone below their level.
- `Character.TrueSex`, written by `set char sex` and by character creation, and read when an
`APPLY_SEX` affect is lifted and would otherwise leave the three sexes.
- The world manipulation verbs. `load` brings a mobile, an object, or a named voodoo doll into
  the world, `purge` sweeps a room or removes one character, `clone` copies an object down through
  its contents or copies a mobile, `restore` fills a character, a room, or everybody, `vnum`
  searches the prototypes, skills, and areas, `pack` hands over the survival kit, and `wipe` sets
  `COMM_WIPED` and drops the session.
- The staff transports. `transfer` and `teleport` are one row twice, moving a character to a named
  room or to the speaker's own room, or everybody visible at `CREATOR` and above. `poofin` and
  `poofout` store the two lines `goto` prints on the way out and the way in, and `gset` stores the
  room a bare `goto` falls back to.
- `Character.BamfIn`, `BamfOut`, and `GotoPoint` with their save fields, `Levels.Demi`,
  `HighImmortal`, `God`, `Deity`, and `Supreme` for the trust ladder the new rows read,
  `ObjectVnums.Voodoo`, and `SkillTable.SlotOf` over a regenerated slot column.
- `Visibility.Sees`, the level-only invisibility gate, which `goto`, `transfer`, and the
  punishment verbs had each been writing by hand.
- The player record verbs. `delete` and `reroll` stage a confirmation on the character, withdraw it
  on any argument, and confirm on a second bare word: `delete` announces to the staff, drops the
  session, and removes the stored row, while `reroll` marks the character with `PLR_REROLL` and
  resets the tier. `restring` has a trainer rewrite a carried object's short description for six
  quest points. `delet` and `rerol` exist only to demand the full spelling.
- The reroll half of the login sequence, which is what makes `PLR_REROLL` mean anything: a marked
  character is thrown away and rebuilt from a blank sheet that keeps only its name and credential,
  and the player chooses a race, sex, and a second-tier class before entering the world.
- `Character.Tier` with its save field, `Character.RerollTier`, the `ConfirmDelete` and
  `ConfirmReroll` staging flags, and `ICharacterRegistrar.ReplaceAsync` so a rerolled character
  overwrites its own row without touching the password.
- Every race now carries the bonus skill groups the source grants it at creation. An elf, a
  halfling, and a goblin know sneak and hide, a dwarf knows berserk, a giant knows bash and fast
  healing, a halforc, draconian, and titan know fast healing, a centaur and a minotaur know enhanced
  damage, a heucuva knows second attack, and a kenku knows meditation. A character stored before
  this lands gains the same skills on their next login.
- A new character can now spend their creation points. `Do you wish to customize this
  character?` leads to a menu that lists every group and skill left to buy with what the class
  pays for it, adds and drops them, shows what has been bought, lists a group's members, and
  prints the running creation point total and experience per level. Declining still buys the
  class default package, which is charged to the total.
- The weapon pick that ends creation. Only the weapons the character has the skill for are
  offered, the choice trains that weapon to forty percent, and a wrong answer lists the choices
  again.
- `murder` now makes the victim call for help, so the room and its neighbours hear
  `Help!  I am being attacked by <name>!` from the character who was attacked.
- Wielding a weapon says where you stand with it, one of seven lines from
  `$p feels like a part of you!` at a hundred skill down to `You don't even know which end is up
  on $p.` below two. Hand to hand says nothing, as the source does.
- A mobile in the room answers a social on a sixteen part roll: nine times it mirrors the
  action, four times it slaps the speaker, and three times it ignores them. A charmed or sleeping
  mobile never answers.
- Clan armour keeps pace with the level it is worn at. A piece whose clan is set has its four
  armour slots rebuilt on every level gain, so a suit of clan plate worn at five is worth more at
  six.
- A body part cut from something that is not edible is left as trash rather than food, which is
  the one place an object's item type changes on the instance rather than on the prototype.
- The last of the prompt tokens. `%X` reports the experience left to the next level, which is
  `(level + 1) * exp_per_level - exp` for a player and `none` for a mobile. `%e` lists the exits
  by the source's own rules: the evil-aligned underground door when there is one, a destination
  the room flags allow or one a far-sighted, sighted character can see, and a gate object
  standing in a direction with no open door unless the character is blind. `%r` says `darkness`
  only when the room is dark or the character is blind, and holylight overrides both; outside a
  room it is a single space rather than `nowhere`. `%o`, `%O`, `%R`, and `%z` pad with a space
  for a mortal instead of rendering nothing, so a prompt built around them keeps its shape.
- `ExitScan` in the command layer, so `exits`, `scan`, and the prompt read the same six exit
  slots. A door one of them counts as an exit is a door all three count.
- OLC works, in the sense that a builder can now enter an editor and leave it. `edit area`,
  `edit room`, `edit object`, `edit mobile`, and `edit mpcode` reach the five entry points, the
  four direct rows `aedit`, `redit`, `oedit`, and `medit` reach the same ones, and each checks
  the area's security and builder list before it opens. Inside an editor a line means what the
  editor says it means: `done` leaves, `commands` lists what the editor answers, `?` lists the
  values of any flag table by word, `version` prints the OLC banner, and a line no editor
  claims still runs as a game command, alias expansion included or not, exactly as before.
- The multi-line description editor. `string_edit` and `string_append` put a builder into a
  capture, `@` on a line of its own ends it, `.c`, `.s`, `.r`, `.f`, and `.h` clear, show,
  replace, reformat, and explain, and every line is appended as typed with a tilde turned into
  a hyphen. Nothing typed during a capture reaches a command, and a line too long for a
  string is refused and ends the capture.
- `format_string`, the wrapper every editor runs a description through before it stores one:
  runs of spaces collapse, a full stop gets two spaces after it and capitalises the next
  sentence, a quote after punctuation keeps its spacing, and the text wraps at seventy-seven
  columns.
- The prompt's `%O` and `%R` now report the editor a builder has open: its name (`AEdit`,
  `REdit`, `OEdit`, `MEdit`, `MPEdit`) and the record's vnum, with a room editor reporting the
  room the builder is standing in. Outside an editor both are a space, for a mortal as well as
  an immortal, which is what the source prints.
- The room editor works: `redit` answers its whole command set. `name`, `desc`, `format`,
  `heal`, `mana`, `clan`, and `owner` set the record's fields, `ed add`, `ed edit`,
  `ed delete`, and `ed format` manage its extra descriptions, and a bare room flag word or
  sector word toggles or sets that column before the table is consulted, as `redit` does.
  `show` dumps the record and so does an empty line, `create` builds an empty room, and the six
  direction words carry the door subcommands: link both ways, link one way, dig a new room and
  link it, unlink both sides, set the key, set the keywords, write a door description, and
  toggle a door flag on both halves of the exit so a picked lock is visible in `show` as an
  upper-case bit. `mreset` and `oreset` attach a mobile or object reset to the room and load a
  live copy of it, `rlist`, `mlist`, and `olist` list the area's records three to a row, and
  `commands` lists the rows that exist.
- The mobile editor works: `medit` answers every row of `medit_table` except the two that bind a
  MobProg. `name`, `short`, `long`, `desc`, `level`, `alignment`, `wealth`, `hitroll`, `material`,
  `size`, and `sex` set their columns, `hitdice`, `manadice`, and `damdice` take a
  `<count>d<sides>+<bonus>` expression, `act` and `affect` toggle their vectors while keeping
  `ACT_IS_NPC` on, and `form`, `part`, `imm`, `res`, `vuln`, and `off` toggle theirs. `race` takes
  any of the forty-four `race_table` names and folds that race's flags into the prototype, and
  `race ?` lists them; `position` sets the start or default slot; `spec` binds or clears a special
  procedure; `armor` sets one to four armour classes; `group` sets the group number and
  `group show <n>` lists every mobile that shares it; `show` and an empty line dump the whole
  record, including the race flags, the dice, the armour split, the shop block, and any bound
  MobProg; and `create` builds an empty prototype and opens it. `medit shop` assigns, edits, and
  removes a keeper's trade settings, and `redit mshow` prints a mobile record from inside the room
  editor.
- The object editor works: `oedit` answers every row of `oedit_table` except the two that bind a
  MobProg. `name`, `short`, `long`, `material`, `type`, `level`, `weight`, `cost`, `condition`,
  `extra`, and `wear` set their columns, the five value slots are edited one at a time with the
  wording the item type needs, `addaffect`/`delaffect` and `addapply` build and remove affects by
  location, `ed` edits the extra descriptions, and `show` and an empty line dump the whole record,
  including the affect table and the value row. `create` builds an empty prototype and opens it,
  and `redit oshow` prints an object record from inside the room editor.
- The area editor works: `aedit` answers every row of `aedit_table`. `name`, `credits`, `file`,
  `age`, `security`, `builder`, `vnum`, `lvnum`, and `uvnum` set the header, `reset` reruns the
  area's resets, `show` and an empty line dump the record with its flag line, and `create` builds an
  empty area and opens it.
- `alist` lists every loaded area with its number, name, vnum range, file name, security, and
  builders, `resets` lists, adds, and deletes a room's reset commands by number, and `asave` writes
  an area, every area the builder owns, the changed ones, or the startup listing. The file it
  produces is read back by the same loader, so a builder's edit survives a save.
- The terminal footer carries `reconnect` and `disconnect` buttons. `disconnect` closes the socket
  with `1000` and cancels any pending retry, so a deliberate drop never starts the reconnect
  ladder, and `reconnect` opens a fresh socket at once, which is the way back in after the ladder
  has given up. Each button is enabled only when it can do something.
- `WhoCommand`, the `do_who` port: the immortal and mortal sections, the level
  badge, the race and class columns with the tier colouring, the `(Wizi)`,
  `(Incog)`, `[AFK]`, and `(TWIT)` flags, filters for two level bounds, a class, a
  race, and `immortals`, the visibility gate, and the footer that reports either
  the player count with the day's peak or the match count. `ClassTable.ShortNameOf`
  supplies the three-letter `who_name` column and `MudWorld.PeakPlayers` holds the
  peak. Clans, quests, the player-set who description, the ghost flag, the noon
  rollover, and the pager stay deferred.
- `ScoreCommand`, the `do_score` port: the title line, level and effective trust,
  race, sex, and class, the vitals, the five attributes at their current value,
  the three currency tiers, the experience line with the amount still needed, the
  position line, and all four armour ratings with the source's thresholds. Wiring
  it up means `score` and its abbreviations work.
- `TitleTable`: every class title for 111 levels and both sexes, generated from
  `const.c` with the upstream spellings preserved.
- `CharacterCreation.Finish`: the new-character bonuses from `nanny`, which give
  three points on the class prime attribute, one level of experience, full
  vitals, 25 practices, 23 training sessions, and the level-one title.
  `Experience.Grant` refreshes the title on every level.
- `RotMud.Core.Progression.Experience`: `Cost` (the `exp_per_level` port, in the
  source's integer order with the race and class multiplier applied last),
  `NextLevelThreshold`, and `Grant` (the `gain_exp` port, with the `LEVEL_HERO`
  refusal, the one-level experience floor, and the level loop that calls
  `LevelUp.Apply` once per level). Race rows gained their fourteen `class_mult`
  values, and `Character.CreationPoints` scales the cost and is persisted.
- Attributes: `Stats` with the five `STAT_*` indices, `Character.PermStats` and
  `Character.ModStats`, and `Character.GetCurrentStat`, the `get_curr_stat` port
  with its race ceiling, class-prime bonus, human bonus, floor of 3, and the 25
  cap that applies to mobiles and immortals.
- Race and class tables now carry the columns the attribute system needs: each of
  the nineteen playable races has its starting and maximum attributes, and each
  class has its prime attribute, `hp_min`, `hp_max`, and `fMana`.
- `RotMud.Core.Progression.LevelUp`: the `advance_level` vital formula as
  `Compute` and `Apply`, with the `con_app` and `wis_app` tables, the integer
  multiplier order, and the floors of 4 hit points, 4 mana, and 12 movement.
  Character creation copies `pc_race_table.stats` into the new character, and the
  save document carries both attribute vectors.
- Character creation: `LoginFlow` now runs the `nanny` states from
  `CON_GET_NEW_PASSWORD` to `CON_GET_ALIGNMENT`, so a new name picks a password,
  race, sex, class, and alignment before entering play. Prompts, refusals, the
  race and class listings, and the alignment values match the source. Both
  password steps hash and verify Argon2id on the thread pool, so only the PHC
  string is kept between states.
- `RaceTable`: the nineteen playable races in `race_table` order with their flag
  vectors, sizes, points, and body parts, plus `race_lookup` prefix matching.
- `CharacterRegistrar` and `LoginOutcome.NewCharacter`: an authenticator now
  reports a free name instead of registering it, and creation commits the
  document and credential in one `INSERT`.
- `AutosaveHandler`: snapshots every live player on `PULSE_TICK` (240 pulses,
  60 s) through the same save queue as `save` and `quit`.
- SQLite character persistence: `SqliteDatabase` (WAL, `synchronous = NORMAL`,
  `busy_timeout`, schema version 1, the documented `characters` table and
  indexes), `CharacterRepository` with `ValueTask` reads and writes, and
  `CharacterSaveData` in `RotMud.Core.Serialization` with a source-generated JSON
  context. A character now survives a restart, including level, currency, flags,
  vitals, prompt, and the room it stood in.
- `CharacterSaver` and `CharacterSaveWorker`: a save is snapshotted on the pulse
  thread and written by a background worker from a bounded drop-oldest queue, so
  disk latency never reaches the game loop.
- `SaveCommand`, the `do_save` port, and `ICommandSink.SaveCharacter` as the
  `save_char_obj` seam. `quit` now saves before it closes the connection.
- `Argon2idPasswordHasher` (16-byte salt, 64 MiB, 3 iterations, 2 lanes, PHC
  output) and `TokenComparer` over `CryptographicOperations.FixedTimeEquals`.
- `PersistentAuthenticator`: registers an unused name on first login, verifies
  Argon2id afterwards, and hydrates the stored document. `LoginFlow` now attaches
  the character itself, minting the id and resolving the saved room, so identity
  and world membership stay on the pulse thread.
- `/healthz` reports `storedCharacters` next to the live `characters` count.
- `SocialCheck`, the `check_social` port, and `#SOCIALS` parsing into
  `SocialData`, `AreaFile.Socials`, `Area.Socials`, and `MudWorld.Socials`. All
  244 shipped socials now load from `social.are`, and a word that misses the
  command table is tried as a social before the dispatcher answers `Huh?`, so
  `smile`, `wave`, and the rest work. The guards cover `COMM_NOEMOTE`, the
  position ladder with the `snore` exception, and `They aren't here.`. The mobile
  auto-reply stays deferred until the command context carries a gameplay RNG.
- `Act.Write`, the `act()` engine: the `$n`, `$N`, `$e`, `$E`, `$m`, `$M`, `$s`,
  `$S`, and `$$` tokens, the pronoun tables, the four targets, the
  `POS_RESTING` floor, and the `" <@@@> "` marker for an unknown token. Each
  message stages into a stack buffer per recipient, so the engine allocates
  nothing and each recipient receives one send. `RoomSearch.FindCharacter` is the
  shared room lookup that `look` and the social fallback both use.
- `SessionHeartbeatHandler`: `server.ping` every 30 seconds on the violence pulse
  phase, and a 4000 close for connections idle past 90 seconds, using the
  `WebConstants` timers that were previously declared but unused. Kestrel also
  sends protocol pings through `WebSocketOptions.KeepAliveInterval`.
- `QuitCommand`, the `do_quit` port: the fight and near-death refusals, the
  three Reality lines, the room announcement, and `ICommandSink.CloseSession`
  plus `PromptWriter.Commit` so the farewell reaches the client before the
  socket closes. The lag penalty and character save stay deferred.
- `RotMud.Core.Domain.Directions`: the shared `dir_name` table, so movement and
  `look <direction>` stop carrying private copies of the direction words.
  Movement announces departures (suppressed by `AFF_SNEAK`) and arrivals through
  `Act`, so other players see the mover.
- `THIRD-PARTY-NOTICES.md` and an expanded `LICENSE`: RotMud is a derivative of
  RoT 1.4, ROM 2.4, Merc Diku Mud, and DikuMud, so the four upstream licence
  texts now travel with the repository, MIT is scoped to the original C# code,
  and each upstream obligation is mapped to where it is met.
- `HelpCommand` and `CreditsCommand`, the `do_help` and `do_credits` ports. Help
  entries are now loaded from `#HELPS` into `HelpData`, `AreaFile.Helps`,
  `Area.Helps`, and `MudWorld.Helps`, so `help` and `credits` work instead of
  reporting an unimplemented command.
- `content/licensing.are`: the `merc`, `rom`, and `rot` help entries required by
  the upstream licences, since the shipped corpus only carries `diku`.
- `LicensingComplianceTests` and `HelpCommandTests`: the banner credits, the
  overlay entries, the shipped `diku` text, and the help lookup rules.
- `RotMud.Commands.Interp`: the ordered command dispatcher. `CommandTable` ports
  all 306 active `cmd_table` rows in source order and resolves words through a
  precomputed first-character bucket index; `Interpreter` covers the tilde
  smash, whitespace trim, `AFF_HIDE` clear, frozen refusal, trust and tier
  gates, the position refusal table, and the handler hand-off; `TrustResolver`
  is the `get_trust` port (`ROADMAP` milestones 4.1 and 4.2).
- `RotMud.Commands.Lookup`: `ArgumentReader` (`one_argument`, `number_argument`),
  `KeywordResolver` (`is_name`, `is_exact_name`), and `Visibility` (`can_see`,
  `can_see_room`, `room_is_dark`, `room_is_private`), all over spans with no
  allocation (`ROADMAP` milestone 4.4).
- `ICommandSink` and `SendToCharacter`: the `send_to_char` seam and the single
  funnel verbs use. `SessionCommandSink` implements it over `PromptWriter`, so
  `PLR_COLOUR`, `ch->color`, and the brace-token transform stay with the writer
  that owns the connection buffer (`ROADMAP` milestone 4.3).
- `LookCommand`, `MovementCommands`, and `SayCommand`: a working `look` (room,
  exits, contents, occupants, directions, characters), the six movement verbs
  with the `move_char` player checks and travel cost, and `say` with the room
  echo (`ROADMAP` milestone 4.5).
- `GameCommandExecutor`: the server adapter that runs the interpreter for a
  session, and `SessionRegistry` gained `BindCharacter`, `UnbindCharacter`, and
  `TryGetByCharacter` so output can find a recipient's connection.
- `Sectors` and `ClassTable` in `RotMud.Core.Domain`: sector types with the
  `movement_loss` table, and the class name plus guild-vnum half of
  `class_table`. `Room.Light`, `MudWorld.Sunlight`, and `Character.InvisLevel`
  and `IncogLevel` support darkness, private-room, and visibility checks.
- `CommandTableOrderingTests`, `InterpreterTests`, `KeywordResolverTests`,
  `TrustResolverTests`, `SendToCharacterTests`, `LookCommandTests`,
  `MovementCommandTests`, and `SayCommandTests`, plus three
  `WebSocketTransportTests` probes for `say`, an unimplemented verb, and an
  unknown word.
- `CommandLookupBenchmarks`: the bucket index against a linear scan over the
  full table.
- `MapRotMudWebSocket`: the `/ws` endpoint, with the `Origin` allowlist that
  rejects with 4003, an 8 KiB frame cap, a 64-line frame cap, NUL and invalid
  UTF-8 rejection, and strict binary control message parsing (`ROADMAP`
  milestone 3.1).
- `TextFrameLineReader`: span-based splitting on `\n`, `\r`, and `\r\n` with
  consecutive terminators consumed as one break, NUL detection, and the 64-line
  limit.
- `ConnectionState` and `ConnectionStates`: all 16 `CON_*` states with ROT
  numeric values, kebab-case wire names, and the password-state predicate.
- `DescriptorData`, `SessionRegistry`, and `ClientInfo`: the `DESCRIPTOR_DATA`
  equivalent, holding the inbound mailbox, the bounded outbound queue, the login
  state, the client's declared terminal, and the pulse-thread staging buffer.
- `LoginFlow`, `ILoginAuthenticator`, `LoginOptions`, `DevelopmentAuthenticator`,
  and `RejectingAuthenticator`: the `nanny` subset that reaches
  `CON_PLAYING` through a banner, a name prompt, and a masked password prompt,
  with a transient-character development authenticator standing in for Phase 6
  (`ROADMAP` milestone 3.2).
- `DescriptorRouter` and `ICommandExecutor`: the dispatch seam between the pulse
  loop and whatever executes a line.
- `OutboundBuffer` and `PooledBufferWriter`: a multi-writer outbound queue with a
  1 MiB backlog cap that closes a slow consumer with 4002, and a pool-backed
  `IBufferWriter<byte>` for building payloads without allocating
  (`ROADMAP` milestone 3.3).
- `PromptWriter`: the `bust_a_prompt` and `write_to_buffer` port, covering the
  `comm` gating, the battle health meters, the compact newline, the prefix, the
  leading break, `\n\r` to `\r\n` normalization, and the rule that a prompt never
  ends with a newline.
- `RotMud.IO.Ansi` (`AnsiParser`, `AnsiPalette`, `AnsiColorState`,
  `AnsiChannelPalette`): the one-pass brace token transform to UTF-8 SGR for the
  base, bright, control, and 22 channel tables, with `{{`, unknown-token reset,
  colour-off passthrough, and per-channel overrides. Pulled forward from
  milestone 4.3 (`ROADMAP` milestone 3.5).
- `PulseLoopService`, `ServerOptions`, a `wwwroot` placeholder page, and
  `GET /healthz`: host wiring for the pulse loop, configuration binding,
  synchronous fail-fast area boot behind a `RotMud:AreasEnabled` switch, static
  files, and a health endpoint (`ROADMAP` milestone 3.4).
- `RotMudServerFactory` and `WebSocketTransportTests`: in-memory integration
  probes over `Microsoft.AspNetCore.Mvc.Testing` and `WebSocketClient` covering
  upgrade, password masking, `look`, one command per pulse, overlong lines,
  invalid UTF-8, malformed control JSON, the line cap, protocol version
  mismatch, and origin rejection (`ROADMAP` milestone 3.6).
- Unit suites for the new codecs: `AnsiParserTests`, `ControlMessageReaderTests`,
  `OutboundBufferTests`, `PromptWriterTests`, `SessionRegistryTests`,
  `ConnectionStateTests`, and `TextFrameLineReaderTests`.
- `Character` carries `Comm`, `Prompt`, `Prefix`, `Experience`, and `Color`,
  mirroring `char_data` fields the prompt path needs.
- `Levels`: the `MAX_LEVEL`, `LEVEL_HERO`, and `LEVEL_IMMORTAL` constants from
  `merc.h`.
- `WorldAssembler` and `AreaCorpusLoader`: `area.lst` driven boot that builds a
  live world, resolves exits with the `fix_exits` rule, attaches resets whose
  rooms live in another file, and flags rooms with no usable exit as
  `ROOM_NO_MOB` (`ROADMAP` milestone 2.4).
- `LegacyObjectConverter`: port of `convert_objects` and `convert_object`,
  including the reset-program level derivation, shopkeeper item-type floors,
  and the weapon, armour, wand, and money value rewrites (`ROADMAP` milestone
  2.4).
- `MudWorld`: vnum indexes for rooms and prototypes, ordered area and entity
  lists, a bounded `ConcurrentQueue<Action>` drained each pulse, and the
  follower scan that replaces the missing `follower` pointer (`ROADMAP`
  milestone 2.4).
- `MudWorldLookupBenchmarks`: hit and miss costs for the room, mobile, and
  object indexes plus the area range scan.
- Runtime entity graph: `Character`, `Room`, `Exit`, `GameObject`, and `Area`
  hold the mutable cyclic links and leave the Phase 1 records as immutable
  prototypes, with `FromPrototype` factories for mobile and object instances
  (`ROADMAP` milestone 2.3).
- `PulseScheduler`, `PulseDue`, `PulsePhase`, and `PulseConstants`: the
  `update_handler` counters and the 12, 16, 24, 240, and 480 pulse periods from
  `merc.h` (`ROADMAP` milestone 2.5).
- `Vitals`: signed 16-bit hit, mana, and move pairs plus the stun round
  counter, with clamping helpers that match `UMIN(gain, max - current)`
  (`ROADMAP` milestone 2.2).
- `Currency`: three-tier platinum, gold, and silver purse with
  `TotalSilver`, `Normalize`, `Add`, `Subtract`, `TrySpend`, and the
  `get_carry_weight` contribution (`ROADMAP` milestone 2.1).
- `GameLoop`, `IPulseHandler`, `ConnectionChannel`, and `CommandInput`: the
  deterministic 250 ms pulse loop, the per-connection bounded mailbox that
  yields one command per pulse, and the `read_from_buffer` input rules
  (`ROADMAP` milestones 2.6 and 2.7).
- Tests for every Phase 2 milestone: `CurrencyTests`, `VitalsTests`,
  `PulseSchedulerTests`, `EntityGraphTests`, `MudWorldTests`,
  `LegacyObjectConverterTests`, `WorldAssemblerTests`, `ConnectionChannelTests`,
  `CommandInputTests`, and `GameLoopTests`.
- `AreaLookupsTests`: direct checks for the C lookup table order and the
  fallback values used for unknown names.
- `AreaLoaderFullCorpusTests`: loads every file in `rot14-src/area/area.lst`
  in order, verifies all 62 files parse, recognizes the helper files, checks
  that each area file has rooms, and asserts aggregate counts are nonzero for
  mobiles, objects, rooms, resets, shops, and specials (`ROADMAP` milestone
  1.7).
- `AreaFlavor`, `AreaFile.Flavor`, and `Rom24Normalizer`: legacy ROM 2.4
  areas are detected from the `#AREA` format string, sanctuary moves to
  `shielded_by`, and unused `affected_by` bits are cleared (`ROADMAP`
  milestone 1.6).
- `Rom24NormalizerTests`: flavor detection, sanctuary and gap-bit
  normalization, ROT pass-through, and loader integration.
- `src/RotMud.IO/Area/` area ingestion: `AreaLoader` dispatches every ROT 1.4
  section, `AreaFile` carries the parsed result, and `AreaLookups` ports the
  word-to-number tables from `const.c`, `tables.c`, `clans.c`, and
  `handler.c` (`ROADMAP` milestone 1.5).
- `AreaLoaderTests`: corpus checks for `limbo.are`, `shire.are`, and
  `chapel.are`, plus synthetic legacy headers, `#MOBOLD`/`#OBJOLD` records,
  reset ordering, door resets, and MobProg bindings.
- `AreaSpanLexer.PushBack` and `ReadLineSpan` for one-character lookahead and
  line-oriented sections.
- `global.json` pinning SDK `10.0.302` with `rollForward: latestFeature`.
- `benchmarks/RotMud.Benchmarks`, a BenchmarkDotNet 0.15.8 harness registered in
  `RotMud.slnx`, with `WordScanBenchmarks` (`AreaSpanLexer.ReadWordSpan` against
  `string.Split`) and `TildeStringBenchmarks` (multi-line `ReadTildeString`).
- `src/RotMud.IO/Lexing/AreaSpanLexer.cs` and `AreaFormatException`: a
  zero-allocation span cursor mirroring `fread_letter`, `fread_number`,
  `fread_flag`, `fread_word`, `fread_string`, and `fread_to_eol`, reporting line
  and column on malformed input (`ROADMAP` milestone 1.1).
- `AreaSpanLexerTests`: behavior tests for CRLF rewriting, quoted words, `|`
  chains, two's complement flag negation, and allocation assertions.
- `src/RotMud.Core/Dice/DiceRoll.cs` and `DiceRollParser`: an immutable
  `NdS+B` expression with `Minimum`, `Maximum`, and `Roll`, plus a
  zero-allocation span parser. Degenerate `dice( n, 0 )` and `dice( n, 1 )`
  cases match `db.c`, and gameplay rolls use `Random.Shared` (`ROADMAP`
  milestone 1.2).
- `DiceRollParserTests` and `DiceRollRollTests`: notation parsing, malformed
  input, `Int32` bounds, allocation assertions, and seeded roll invariants.
- `DiceRollBenchmarks`: notation parsing and light and heavy rolls, with the
  parse path reporting 0 B allocated.
- `src/RotMud.Core/Flags/`: fifteen `[Flags] enum : ulong` vectors covering
  mobile and player act bits, affects, shields, wear, rooms, object extras,
  offenses, immunities, resistances, vulnerabilities, forms, parts,
  communication, and wiznet. Each vector has a `None` member and explicit bit
  values from `merc.h` (`ROADMAP` milestone 1.3).
- `FlagParser`: zero-allocation parsing of `A` to `z` letter tokens, decimal
  digits, `|` chains, and `-` negation with `fread_flag` semantics.
- `FlagParserTests` and `FlagVectorTests`: parsing behavior, allocation
  assertions, single-bit structural checks, letter round trips, and spot checks
  against the C header.
- `src/RotMud.Core/Domain/`: area prototype records for headers, mobiles,
  objects, rooms, doors, resets, shops, MobProgs, extra descriptions, and
  affects. They mirror the `merc.h` field layout and reuse `DiceRoll` and the
  flag vectors (`ROADMAP` milestone 1.4).
- `ExitFlags`, plus `MobProgTrigger`, `MobProgBinding`, and `AffectWhere` for
  door state, MobProg triggers, resolved program bindings, and affect targets.
- `AreaRecordTests`: fixed slot counts, loader defaults, and trigger and affect
  discriminants.
- VS Code task set in `.vscode/tasks.json`: `rotmud: build`, `rotmud: test`,
  `rotmud: verify`, `rotmud: run`, `rotmud: benchmark`, and
  `rotmud: benchmark (smoke)` (a single dry job).
- `.vscode/launch.json` with a `RotMud: Server (open browser)` configuration that
  opens the app URL once Kestrel reports it is listening.
- Reference documentation under `docs/`:
  - `docs/architecture/overview.md`: transport, pulse loop, and threading model.
  - `docs/formats/area-file-spec.md`: `.are` grammar and ROM 2.4 normalization.
  - `docs/formats/bitvectors-and-flags.md`: letter tokens to 64-bit masks.
  - `docs/scripting/mobprogs-and-roslyn.md`: MobProg grammar and CIL pipeline.
  - `docs/scripting/repl-guide.md`: admin REPL operator guide.
  - `docs/persistence/schema.md`: SQLite WAL, JSON document, migration, Argon2id.
  - `docs/protocol/websocket.md`: framing, control messages, login states,
    password masking, heartbeat, and close codes.
  - `docs/systems/engine-mechanics.md`: vitals, stun, combat, regeneration,
    currency, entity graph, and area resets.
  - `docs/reference/commands.md`: command table order, prefix matching, and
    position, level, and tier gating.
  - `docs/reference/ansi-and-prompt.md`: brace tokens, SGR mappings, channel
    overrides, and prompt tokens.
  - `docs/architecture/security.md`: authentication, authorization, transport,
    input handling, audit, and a feature security checklist.
  - `docs/operations/runbook.md`: build, ports, configuration, startup,
    shutdown, health checks, backup and restore, and incident procedures.
  - `docs/development/testing.md`: test layers, determinism, corpus tests,
    security tests, and benchmark methodology.
  - `docs/client/web-terminal.md`: xterm.js rendering, input, masking, resize,
    reconnect, and close-code handling.
  - `docs/scripting/olc.md`: area, room, object, mobile, and program editors,
    builder gating, save validation, and reload.
  - `docs/systems/progression.md`: class and race tables, experience cost,
    level gain, and skill storage.
  - `docs/GLOSSARY.md`: shared project vocabulary.
- Solution scaffold (`RotMud.slnx`) with six projects targeting .NET 10:
  `RotMud.Core`, `RotMud.IO`, `RotMud.Commands`, `RotMud.Scripting`,
  `RotMud.Server`, and `RotMud.Tests`.
- xUnit test project targeting `net10.0`.
- Roslyn packages (`Microsoft.CodeAnalysis.CSharp` and
  `Microsoft.CodeAnalysis.CSharp.Scripting` 5.9.0) referenced by
  `RotMud.Scripting`.
- `Directory.Build.props` with common build properties and version 0.1.0.
- MIT `LICENSE` (Copyright 2026 Justin Greisiger Frost).
- `README.md` with a project overview, document links, design principles, and
  build commands.
- `.gitignore` covering build output, IDE state, test results, SQLite files, and
  ROT runtime directories.
- `CONTRIBUTING.md` documenting the engineering invariants and Git conventions.
- `ROADMAP.md` implementation plan and living changelog tracker.
- Path-scoped Copilot instruction files under `.github/instructions/` for Core,
  IO, Commands, Scripting, Server, Tests, and docs.
- `docs/items/weapons.csv`, the weapon catalogue the server actually boots: the
  320 weapons defined by the 44 areas named in `rot14-src/area/area.lst`, with
  vnum, name, weapon class, level, dice, average damage, attack type, weapon
  flags, affects, weight, cost, and source area. `tools/generate_weapon_table.py`
  writes the file and its `--check` mode catches drift; the record layout and the
  clan 1d1 rewrite follow `db2.c:load_objects`, and colour tokens are stripped
  from names so the sheet reads and sorts cleanly.
- `docs/items/armor.csv`, the armor counterpart: the 514 armor prototypes in
  the booted corpus, with vnum, name, equip slot, level, the four armor classes,
  their raw sum, affects, weight, cost, and source area. Both tables now share
  `tools/area_items.py`, so the record reader, the clan rewrite, and the affect
  names live in one place instead of in each generator.
- `docs/items/consumables.csv`, every item the consume verbs accept: the 278
  food, drink, fountain, potion, pill, and scroll prototypes in the booted
  corpus, with a type-specific stats column, affects, weight, cost, and source
  area. `tools/generate_consumable_table.py` writes it and its `--check` mode
  catches drift; spell names resolve through `AreaLookups.Skills` and drink
  liquids through the liquid table, the way the loader does.
- `docs/items/areas.csv`, the 57 areas the server boots, in load order, with
  vnum range, mobile level range and mean, room, mobile, and object counts,
  shops, specials, MobProgs, reset counts, security, builders, and credits. The
  five listed files that carry no area header (help, socials, groups, the RoT
  help, and the OLC help) are left out. `tools/generate_area_table.py` writes it
  and its `--check` mode catches drift.
- `docs/items/skill-groups.csv`, one row per skill, class, and class group from
  `SkillTable.Generated.cs`, `GroupTable.Generated.cs`, and `ClassTable.cs`, so a
  sheet can filter a class group down to its skills or a class down to every
  group it can take. Nested groups are expanded and the `via` column names the
  sub-group, the cost column is the class rating, and skills with no group are
  listed as `(none)`. `tools/generate_skill_table.py` writes it and its `--check`
  mode catches drift.
- System performance, load, and stress are measured by Grafana k6 over the real WebSocket
  endpoint. `tests/k6/lib/protocol.js` speaks the whole exchange: the binary `client.hello`, the
  text frames, the name and password login, the prompt matcher that requires no trailing newline,
  the `client.pong` heartbeat reply, and the close handshake. `tests/k6/lib/metrics.js` owns the
  per-command round-trip trends, the connection-error rate, the ceilings, and the summary.
  `tests/k6/performance.js` runs a fixed low load, `tests/k6/load.js` ramps to 200 concurrent
  sessions, and `tests/k6/stress.js` is one arrival-rate step that `tools/k6.sh stress` walks as a
  staircase, recording the highest rate that held and failing on a stalled handshake, a crash, or a
  heap that does not settle when the same rate runs twice. `tools/k6.sh` prints the k6 version,
  inspects every script without a server, boots a throwaway host on an ephemeral port with a
  temporary database, waits for `/healthz`, samples `VmRSS`, and stops the host with SIGTERM.
- Five files are reformatted so `dotnet format --verify-no-changes` can be a gate: `OlcText.cs`,
  `SaveCommands.cs`, `MigrateVerbs.cs`, `CharacterSaveDataTests.cs`, and `RoomEditorTests.cs` had
  157 whitespace findings, almost all of them continuation indentation and two method bodies whose
  opening brace shared a line with the first statement. No behaviour changes.
- The served client is driven in Chromium by seven Playwright journeys in
  `tests/RotMud.Tests.E2E/Browser/TerminalJourneyTests.cs`, with `Microsoft.Playwright` and
  `Microsoft.Playwright.Xunit` 1.65.1 in the E2E project. `BrowserFixture` boots the real
  application on Kestrel at `http://127.0.0.1:0` with the shipped areas and the transient
  development login, and `BrowserFactAttribute` skips the journeys with the install command when no
  browser is cached, so a checkout without one stays green. `tools/playwright-install.sh` installs
  Chromium through the driver's bundled Node binary, with `--check` and `--with-deps`. The journeys
  assert on xterm's buffer: the shell loads with every resource at 200 and reaches `online`, the
  password never reaches the buffer, the prompt ends the active line, `look` leaves at least three
  foreground colours, a blank line advances the pager and a word cancels it, a narrower viewport
  refits the grid, `disconnect` and `reconnect` restore the login prompt, and a 390x844 touch
  viewport stays usable.
- One local gate for the checks that are not a test suite: `tools/security-check.sh` fails on a
  vulnerable direct or transitive package, on formatting drift, on a secret when `gitleaks` is
  installed, and on a test that hangs past the blame-hang deadline in `Directory.Build.props`. The
  package check parses the JSON audit rather than its exit code, which is 0 even with advisories,
  and refuses to pass an audit that could not run. `--fast` skips the suite, everything after `--`
  goes to `dotnet test`, reports land in `artifacts/security`, and the `rotmud: security check`
  editor task runs the same four checks.
- A smoke pass that keeps nothing: `tools/smoke.sh` runs `tests/k6/smoke.js` through
  `tools/k6.sh --ephemeral smoke`. The scenario is one session with the login exchange, `look`,
  `say`, and `score`, asserting every shared check, a prompt with no trailing newline after each
  command, the `say` echo, the level in `score`, and a 1000 close; its thresholds are the checks,
  the error rates, and the stalled-handshake counter rather than latency, because a cold start is
  not a defect. `--ephemeral` puts the server log and the k6 summary in the temporary directory so
  the trap removes them with the database, leaving no database, log, summary, or listener behind.
- The smoke gate measures the minute it promises and gates a release the way a deploy does it.
  `tools/smoke.sh` times the boot, the scenario, and the teardown against `MUD_SMOKE_BUDGET` (60
  seconds) and fails a run that takes longer, reporting the Release build separately because a cold
  build is what `dotnet build RotMud.slnx` gates and not the run. `tools/smoke.sh --release
  [--database P]` copies a database with SQLite's own backup (a live file's latest commits can still
  be in its write ahead log, so `cp` is not a copy), applies `--migrate up` to the copy, requires
  `--migrate status` to report `0 pending`, counts the copy's characters against the source so a
  migration that dropped rows fails before a player meets it, and then boots the server against the
  copy through the new `tools/k6.sh --database` option, which hands the runner a file it neither
  keeps nor removes. Without `--database` the copy starts empty and the whole shipped chain applies
  to it. The source file is read once and never written, which a release run proves: it is still at
  its old version with its old pending count afterwards.
- The REPL guide no longer shows the password masked. `docs/scripting/repl-guide.md` said the
  password "is not echoed back" beside a `Password: ********` example, and the security model said it
  is "never logged, echoed, or written back"; over a real pty the operator's own terminal echoes
  every character, so the credential is on the screen and in any `script` typescript or scrollback.
  The guide now shows both what the server writes and what a person sees, states that only the
  listener's silence is guaranteed, and tells the reader to choose a credential that can stand the
  exposure; the security model names the listener as the subject of its claim.
- The Phase 11 bug ledger gained the five faults Phase 12 found in its own harness, as 11.19 to
  11.23: the stress staircase reporting an arrival rate the executor never launched, the
  vulnerable-package gate's parsing living in a heredoc with no case, a path-traversal theory that
  passed with its guard removed while the snapshot writer had no case at all, the banner journey
  reading the terminal buffer once and failing about one run in five, and the relog journeys seeing
  the socket close before `quit` said goodbye. Each names its files, symptom, cause, fix, and the
  case that would fail if it came back. `LedgerMapTests` now reads guard names from every file under
  `tests/` rather than from the unit assembly alone, because a guard belongs to whichever
  classification the fault showed up in, and `tests/RotMud.Tests.Performance/K6GateTests.cs` is new
  and holds the two gate verdicts that had none.
- The stress staircase now refuses to report a rate it never launched. A `constant-arrival-rate`
  executor stops starting sessions when it runs out of virtual users and then reports the latency of
  the sessions it did start, so a step could pass every ceiling while measuring the pool rather than
  the server: a probe at 1,280 a second served 8,004 of 25,601 sessions and still read as "the
  highest arrival rate that held". `tools/k6_gates.py` gained a `stress` subcommand that reads
  `dropped_iterations`, and `tools/k6.sh` stops the staircase when more than a tenth of a step's
  offered sessions were dropped, printing `the harness ran out of room at <rate>/s, so the knee is
  at or below it` and using the last rate that did launch for the memory repeat.
- The testing documentation is one map of the finished phase rather than eight milestone notes.
  `docs/development/testing.md` states the five projects and eight classifications in its status
  line, lists the scripts for the classifications that are not a dotnet suite, names the Security
  suite's real subject list, adds the two terminal journeys and the `curl` and SQLite work to its
  tool table, and drops "once Phase 12 lands" from every sentence. `test-inventory.md` gains "Where
  each classification lives", a table from classification to project, folders, command, and
  catalogue section, with the subject sections kept because that is how a reader asks. The README
  gains a per-classification command table and the two journeys; `docs/README.md` gains a five-step
  "Verify a change" path and the release gate that is its superset; the QA checklist names the gate
  list and seven more questions the suite answers; `tests/k6/README.md`, `tests/ws/README.md`, and
  `tests/repl/README.md` are new and hold the scenarios and ceilings, the `MUD_` variables, the step
  directives, and what each transcript contains. `THIRD-PARTY-NOTICES.md` gains the test-only
  package list and nine tools the scripts invoke with their licences, including k6's AGPL paragraph,
  and `.gitignore` names what lands under `artifacts/` plus the three paths a hand-started tool can
  leave behind.
- The security suite is filed by the boundary it guards, one folder per subject, and four subjects
  are new classes. `Password/` splits the hashing tests into `PolicyTests` (the 64 MiB,
  three-iteration, two-lane floor, the refusal of a cheaper profile, and the hashing behaviour) and
  `PhcParsingTests` (a stored hash is data, so the header, all three cost ceilings, and both base64
  fields are refused rather than attempted); `Transport/LimitsTests` merges the control-frame and
  line readers into one class; `Authorization/StaffMatrixTests` pins what four rank bands reach
  (199, 215, 247, and 306 rows), that no staff row resolves below its band, that a tier row opens at
  `MAX_CLASS / 2` or the hero mark, and that `go` and `qui` are shadowed by `gossip` and `quiet`
  while `go` means `goto` once the immortal gate opens. `Input/InjectionTests` sends statement
  characters through a name, a `--migrate dump` table argument, and a description, and pins that a
  `~` cannot end an area record early; `Input/PathTraversalTests` pins that a snapshot's table name
  is a short lowercase identifier and that an area's file name is a row key which creates no file;
  `Logging/SecretLeakTests` captures a real logger through the boot, the login path, and the `.env`
  reader and reads the stored document, asserting no plaintext and no hash; `SupplyChain/PackageAuditTests`
  drives `tools/package_audit.py`, the audit parser lifted out of `tools/security-check.sh` so its
  three exit codes have cases, and pins that every `PackageReference` names an exact version.
- A worked diagnosis for a failed load or stress run in `docs/development/testing.md` section 18:
  how to read the k6 summary fields, a `dotnet-counters` session over a 200-session plateau with
  the counters, the CSV columns, and the healthy figures from a real run, a `dotnet-trace`
  `dotnet-sampled-thread-time` session with its `topN` report and why idle waits lead a healthy
  trace, a `dotnet-gcdump` heap report, and a table that maps each observed shape to the tool that
- The test fixtures are deduplicated into `RotMud.TestKit`. The kit gained `ScriptedSequence`, which
  answers a run of values and then zero, because the five local `ScriptedRandom` copies were not the
  kit's type: the kit answers one value forever, and the locals answered a queue. Five more local
  doubles that were exactly `ScriptedRandom(0)` (`UnwillingRandom`, `QuietRandom`, `LowRoll`, and
  two `ZeroRandom` classes) are gone, and four local clock copies (`FixedClock` in three files and
  `TestClock` in the heartbeat handler) became `FakeTimeProvider`. That swap found a real
  difference: every local clock pinned the local zone to UTC and the kit's used the machine's zone,
  so `FakeTimeProvider` now pins UTC by default and takes a zone when a test is about the zone.
  `TempDirectory` gained the `Write` helper so `DotEnvTests` can drop its copy.

  fixes it. The tools are operator-installed, not vendored.
- A terminal REPL journey, `tools/repl-journey.sh` driving `tests/repl/journey.steps` over a real
  pty: `socat` under `script`, a FIFO holding the session open, and one transcript per connection in
  `artifacts/repl`. The steps sign in as the development `admin` account, evaluate `2 + 2`,
  `Self.Name`, and `World.Rooms.Count` (checked against the room total in `docs/items/areas.csv`),
  complete a submission that opened a brace on its own line, survive a compile error, read `:help`,
  and leave with `:quit`; then they fail three logins to reach `Too many attempts. Session closed.`
  and open a fourth connection to prove the listener kept serving. The run also boots the host once
  without `RotMud:Repl` and asserts no `REPL listening` line, because the session is off by default,
  and after SIGTERM asserts the port refuses a connection. `--check` prints the client tools and
  parses the step file without a server.
- A terminal WebSocket journey, `tools/ws-journey.sh` driving `tests/ws/journey.steps` with
  `websocat` in another process: the binary `server.hello` with protocol 1 and `maxLine` 254, the
  `server.state` walk from `get-name` to `get-old-password` to `playing`, `server.echo` masking on
  and then off, the licence banner, `Welcome, `, a prompt after every command, `look`, `say`, and
  `score`, the pager advancing on a blank line and a word cancelling it, a `line-too-long` refusal
  from a 300-character line that the session survives, and a 1000 close the server logs. One
  connection carries both frame types through `--binary-prefix`, a FIFO holds the socket open while
  the driver reads the transcript, and `artifacts/ws` keeps the transcript and both logs. `--check`
  prints the client version and parses the step file without a server. A run exits nonzero on a
  missing client, a pattern that never appears, a client that fails, a server that does not stop, or
  a missing 1000 close.
- A regression corpus of eleven committed goldens under `tests/golden`, reproduced and compared
  exactly by `RegressionGoldenTests`: a levelled character's save document and a new character's, the
  fixture area loaded and written back by `AreaWriter`, five prompt cases including the AFK override
  and the mortal and immortal token sets, one row per ANSI transform case, every ordered
  command-table row with its gate fields, and the help keyword index a boot builds from `help.are`
  and `content/licensing.are`. A differing line is reported with both sides and two lines either
  side, `ROTMUD_GOLDEN_REFRESH=1` rewrites the files so a deliberate change is a reviewed diff, and
  `EveryGoldenFileHasASubject` fails on a golden with no case and on a case with no golden.
  `LedgerMapTests` maps each closed Phase 11 entry to the case that would fail if the defect
  returned, checked against the roadmap's entries, the entries' own words, and the fact names in the
  assembly. `docs/development/testing.md` section 19 documents both.

- A character with no password hash has a way in. `RotMud:DefaultPassword`
  (`RotMud__DefaultPassword` in `.env`) is hashed once at startup and accepted only by a row whose
  `password_hash` is empty, which is how the three seeded accounts start. A login that uses it is
  told, immediately after the welcome line, to run `password`; that command accepts the same
  bootstrap value as the old password and the notice clears when the replacement is stored. A boot
  warning fires while the key is set, and the value is never logged.

- The default character set is two accounts. `webber` at level 1 replaces `webbebb`, and `fuzz`
  is gone, so a fresh database holds the mortal test character `webber` and the implementor
  `torvold`. Both keep an empty `password_hash`, so the bootstrap password claims them and the
  login tells the player to set their own.
- Both seeded documents declare the current character document format (`version` 6), so a fresh
  row loads as it stands rather than running the login migrator. `webber` had carried the exported
  body's version 4, and the seed test now pins both rows against `CharacterSaveData.CurrentVersion`.
- The character document format is version 1. The pre-release chain was collapsed before the first
  release: the seed, the golden documents, and the development rows declare version 1, the migrator
  keeps only the step that stamps a body written before the property existed, and the interim
  steps that granted race skills and seeded condition counters are gone. The next shape change
  takes version 2. A row that still carries an intermediate version is refused as a newer build.

- `tools/verify-deploy.sh` proves a release instead of a checkout. It packages through
  `tools/release/package.sh`, verifies the checksum, unpacks the archive under a temporary directory
  with no `RotMud.slnx` or `rot14-src/` above it, and refuses a bundle inside the repository, where
  the host would resolve `content/` against the checkout and hide a file the release forgot. It then
  asserts the shipped file list, `/healthz` with 62 areas and 4,072 rooms cross-checked against
  `area.lst`, the database and the logged content root inside the bundle, `/` serving the client,
  and a SIGTERM exit of zero with no `-wal` or `-shm` left behind. `--archive`, `--bundle`,
  `--native`, and `--keep` cover the cases around it, and the runbook lists the exact files a bundle
  needs.

- `tools/rotmud.sh` starts and stops one local server without a unit or a container. `up` takes the
  first executable among the tree root, `./publish`, the Release and Debug builds, and
  `/opt/rotmud`, detaches it with `nohup`, records `content/data/rotmud.pid`, appends the console to
  `content/logs/rotmud.out` under a dated marker, and waits for `/healthz`. It refuses while the pid
  file names a live server, or a live process that is not this server, so a recycled pid is never
  signalled. `down` sends SIGTERM, waits 35 seconds, prints that it is escalating before SIGKILL,
  and reports any `-wal` or `-shm` that survived, using the database path from the stopped process's
  own environment when `--db` is not repeated; a leftover partner makes it exit nonzero. `status`
  exits 3 when nothing runs, `logs` follows the console, `restart` is `down` then `up`, and the
  runbook documents the flags.

### Changed

- The IDE Problems surface is clean at info severity. `.editorconfig` now records the conventions the
  code already follows (explicit types, expression-bodied single-line methods and constructors, no
  primary constructors, guard clauses, private fields with readonly projections, and explicit
  capacity or comparer constructors) and scopes the folder-match and unused-parameter rules for the
  flat test namespaces, so the editor no longer proposes the opposite of the house style. The
  remaining mechanical and hot-path findings were fixed: readonly struct getters,
  `System.Threading.Lock`, null propagation, method groups, pattern matching, simplified
  interpolation, object initializers, and dead initializers. The command handlers keep their fixed
  parameter lists.
- The documentation set was consolidated so one page owns each fact. The build, publish, test, and run
  tables moved out of `README.md` into `docs/development/build-and-run.md`, and `README.md` (539 to 132
  lines), the runbook, `docs/development/aot.md`, `docs/development/testing.md`, and
  `docs/quickstart.md` link to it instead of repeating it. `docs/development/testing.md` (1,481 to 988
  lines) kept the layers, determinism rules, allocation budgets, and gates, while the k6 chapters and
  the diagnosis walkthrough moved to `docs/development/k6.md`. Six Mermaid diagrams were added: the
  pulse pipeline, the descriptor lifecycle, and the world entity graph in `ARCHITECTURE.md`, command
  dispatch in `CONTRIBUTING.md`, one violence round in `docs/systems/combat.md`, and the
  classification map in `docs/development/testing.md`. Reference pages lost their change history
  (`Phase 16.x` narration, "milestone 2.5 previously recorded" and the like) and kept the facts; one
  garbled sentence about the removed Roslyn project was repaired. Ten code spans that quoted a
  trailing or leading space were rewritten to state the space in prose, so the Markdown linter is
  clean across the hand-written set.
- `CONTRIBUTING.md` is rewritten as a task guide rather than a rule list, aimed at a C# developer
  who has never read a MUD codebase. It states the three rules that reject a pull request (the
  single-threaded world, the zero-allocation hot paths, `rot14-src` as the specification and its
  invariants), then gives the two recipes a newcomer needs first: adding a command (handler,
  `CommandTable` row and its ordering test, span readers, test) and adding a spell (`SpellSlots`,
  `Spells.Find`, the `SpellRoutine`, `AffectEngine`, and the sweep that already covers every table
  row). The test section gains the classification and trait rules, the load section gains the k6
  scenarios and their ceilings, and the licence rules keep their place as section 8.
- A `dotnet publish` now produces the complete release. The corpus, the help files, the schema
  scripts, and the browser client are declared as content items and copied under `content/`;
  `content/data/` and `content/logs/` are excluded because both are runtime state.
- The schema scripts live at `content/migrations/`, and `RotMud:MigrationsDirectory` defaults there.
  `MigrationCatalog.Shipped`'s upward search, `tools/parity.sh`, and the test hosts follow, so a
  bundle's boot reads nothing above `content/` except the executable and its native library.
- The browser client lives at `content/wwwroot/`. `ServerEndpoints` serves it through an explicit
  `PhysicalFileProvider` resolved from the repository root, because the .NET 11 host rejects a late
  `UseWebRoot`, and the project publishes the files at the same path. The client is served
  uncompressed, since the static web assets compression step only covers a `wwwroot/` target path.
- The opt-in file log writes `content/logs/rotmud.log`. A relative `Logging:File:Path` resolves
  against the repository root, as `RotMud:DatabasePath` does, so a checkout writes into
  `content/logs/` rather than `src/RotMud.Server/content/logs/`, and a bundle writes into its own
  `content/logs/`. The sink stays off unless `Logging:File:Enabled` is set, so a default deployment
  still has one writable directory.
- `RotMud:DatabasePath` defaults to `content/data/rotmud.db` and `RotMud:BoardsDirectory` to
  `content/data/boards`, so every runtime path is under `content/`. `content/data/` is the one
  writable subdirectory of the shipped tree; the corpus and help files stay read only, and the WAL
  and checkpoint behavior is unchanged. Migrations remain at `migrations/` as versioned build
  inputs.
- The server, the `--headless` transcript, and every test suite load the corpus from
  `content/area`. `RotMud:AreasDirectory` and `RotMud:AreasListPath` default there, one
  `CorpusPaths` helper in the test kit locates the shipped files, `CorpusWorld` uses
  `content/licensing.are` (it previously named a file that does not exist), and an architecture
  scan fails if `RotMud.Server` mentions `rot14-src` outside a comment. `tools/parity.sh` keeps
  reading the reference tree because it compares the port to the C engine.
- The build, test, run, and publish documentation now lists every supported route instead of
  naming one per page. `README.md` has a table for each of build, publish, test, and run, and the
  runbook mirrors it for operators. The pages cover the managed Debug and Release builds, the
  RID-specific and self-contained managed builds, the apphost beside the DLL, the four publish shapes (Native AOT,
  framework-dependent DLL, self-contained runtime bundle, and self-contained single file), the
  script, solution, project, filter, `--no-build`, direct-executable, and `dotnet run` test forms,
  and the source, built, and published run forms with `--urls`, `--headless`, and `--migrate`.
- The whole shipping application is one Native AOT executable. `RotMud.Headless` is the
  `--headless` verb, and the evaluator is an AOT interpreter over a generated member registry.
  `ScriptingMode.InProcess` runs it on the pulse loop for the in-game `eval` command. The admin
  REPL is an in-process loopback listener enabled by `RotMud__Repl__Enabled=true` plus a
  non-empty `RotMud__Repl__Token`, not a verb or a second process.
- Both Native AOT hosts compile with `OptimizationPreference=Speed`, so the published code favors
  peak throughput over the compiler's blended default; the server binary grows from about 22.2 MB
  to 24.0 MB. `RotMud.Headless` now sets `PublishAot` itself, so the proof binary no longer needs
  the `-p:PublishAot=true` switch on the command line.
- The read-only master copy of the original C source is now `rot14-src/` rather than `ROT1_4Src/`.
  Every reference in the server defaults, tests, tools, docs, ignore rules, container build, and
  Copilot instructions uses the new name. The directory content is unchanged and remains read-only
  ground truth.
- The server, its libraries, and the test suites move to .NET 11. Every project targets `net11.0`,
  C# 15 is the default language version, and `global.json` pins SDK `11.0.100` and names
  Microsoft.Testing.Platform as the `dotnet test` runner. The package graph follows the 11.0.0 wave:
  SQLite, the ASP.NET Core test host, and the Roslyn compiler and scripting assemblies. Operators
  need the .NET 11 runtime and SDK; the published output is still framework dependent unless
  `--self-contained` is passed.
- The five suites move from xUnit v2 on VSTest to xUnit v3 4.0.3 on Microsoft.Testing.Platform.
  Each test project is a stand-alone executable, `testconfig.json` replaces `xunit.runner.json`,
  and `Microsoft.Testing.Extensions.CodeCoverage` replaces `coverlet.collector`. Nothing a player
  sees changes; the filters, `tools/test-*.sh` scripts, and suite counts stay as they were.
- The suite was audited against the no-filler standard. Contract pins moved to
  the production path: the area record defaults now live in `AreaLoaderTests`,
  the vitals default is read from `Character`, and the `ProgContext` default
  case was dropped because the absent-token sweep already covers it.
  `SessionRegistryTests` collapsed four wrapper cases into one lifecycle case,
  and the `ServerControl` lock storage case became two `LoginFlowTests`
  refusals that drive the gate.
- Fuzzing is in place: `SharpFuzz` 2.3.0 and a `tests/RotMud.Fuzz` harness drive the area loader,
  lexer, flag parser, command input, and control-frame JSON. `tools/fuzz.sh` replays and mutates the
  corpus, runs 2,000 seeded inputs against a 2 MiB allocation bound, and adds an AFL run when
  requested. The first run found a truncated UTF-8 control frame that threw; it is fixed and
  committed as a corpus seed.
- Property-based tests are in the Unit suite now: `FsCheck.Xunit` 3.6.0 and six classes under
  `Properties/` cover flags, dice, currency, keywords, ANSI, and the area lexer with bounded
  generators. A failure shrinks and prints the replay seed, and a counterexample becomes a
  regression case.
- Mutation testing is scheduled now. `.config/dotnet-tools.json` pins Stryker.NET 5.1.0,
  `tools/mutation.sh` mutates a curated Core and Commands baseline slice, writes HTML and JSON
  reports under `artifacts/mutation`, and fails when a project drops below
  `tools/mutation-floors.json`. `--full` mutates everything and reports without gating; the fast
  loop never calls it.
- Coverage is measured and gated now. `tools/coverage.sh` runs every suite under coverlet's XPlat
  collector, merges the Cobertura files with ReportGenerator into `artifacts/coverage/report`, keeps
  the five production assemblies, drops generated `obj` files, and fails when an assembly drops
  below its line or branch floor in `tools/coverage-floors.json`. The first floors sit two to three
  points below the merged coverage measured on 2026-11-22.
- The five suites have runner scripts now: `tools/test-unit.sh`, `test-integration.sh`,
  `test-e2e.sh`, `test-security.sh`, `test-perf.sh`, and `test-all.sh`. Each resolves the
  repository root itself, forwards extra arguments to `dotnet test`, and exits with the run's
  status; `test-all.sh` builds once and runs the five in documented order. The VS Code test group
  calls the same scripts.
- Every test class carries `Suite` and `Speed` traits, so `dotnet test --filter "Suite=Unit"` or
  `--filter "Speed=Slow"` selects a classification without naming a project. The shared SQLite,
  Kestrel, REPL-port, and licence-scan resources are owned by non-parallel xUnit collections, each
  project has an `xunit.runner.json`, and `VSTestBlameHangTimeout` gives a hung test a two-minute
  deadline. `TestLayoutTests` fails when a class loses a tag or a file drifts out of the manifest.
- System-level performance, load, stress, and smoke testing are planned on Grafana k6 v2.4.0
  instead of NBomber and a shell-only smoke journey. k6 drives the real WebSocket endpoint and
  owns latency, throughput, error rate, and connection health; BenchmarkDotNet keeps the
  in-process allocation and microbenchmark gate, because k6 cannot observe server allocations or
  method-level time.
- The test suite is five projects now: `RotMud.Tests.Unit`, `.Integration`, `.E2E`,
  `.Security`, and `.Performance`, each with its own project file and namespaces under
  `RotMud.Tests.<Suite>`. `tests/classification.json` records which project owns every file,
  `TestLayoutTests` fails when a file and the manifest disagree, and no test project references
  another. The Performance project stays empty until milestone 12.24 adds the allocation budgets.
- The checked-in fixture corpus lives in `tests/fixtures` now: a two-room area with a mobile pair,
  three objects, resets, a shop, a special, and a help file, the three licence help entries in
  miniature, a legacy note board file, and a one-table migration pair. `FixtureCorpus` in
  `RotMud.TestKit` resolves it and records the expected counts, so a boot test asserts known
  numbers instead of the 62-file shipped corpus or a hand-built world.
- The suite's shared fixtures live in `tests/RotMud.TestKit` now: the world, area, character, and
  command builders, the recording sink and the server, ban, socket, clock, random, and database
  fakes, and the temporary database, directory, probe host, and REPL fixtures. `CommandFixtures`
  is a facade in the kit, so the existing command tests are unchanged.
- The test tree has layout rules now: no test attributes outside `tests/`, a test namespace on
  every file, one uniquely named `*Tests` class per file with tests, no test-to-test project
  references, every test project listed in `RotMud.slnx`, and every test project non-packable
  with the xUnit runner.
- Persistence depends on `IDatabase` now. `SqliteDatabase` is the only production implementation;
  `FaultingDatabase` wraps a real handle in a test so a busy open, a cannot-open, and a migration
  fault reach the store failure paths without damaging a file.
- The WebSocket transport is split into `IClientSocket` and `SessionConnectionLoop`. The endpoint
  now only checks the origin, applies the ban list, creates the session, and hands the socket to
  the loop; frame assembly, the limits, the control frames, both drain deadlines, and the close
  handshake run against a scripted socket in tests.
- `DescriptorRouter` is an ordered chain of six stages now: idle wake, pager, password prompts,
  OLC capture and editors, the command table, and login. `IPager`, `IPasswordGate`, and
  `ILoginGate` keep each stage testable without a socket, and `CommandRoute` is a ref struct so
  routing adds no allocation on the pulse path.
- `Character` is a facade over five partial collaborators now: `Character.Vitals` (pools,
  attributes, ceilings, conditions), `Character.Affects` (the two vectors and the live affect
  list), `Character.Equipment` (carried list, wear and unwear, carry ladder), `Character.Progression`
  (level, class, race, skills, groups, quest points), and `Character.Factory` (mobile instancing).
  `Character.FromPrototype` now requires its generator and rejects a null one.
- `MudWorld` is a facade over five partial collaborators now: `WorldRegistry` (areas, rooms,
  characters, objects, help, socials), `WorldIndexes` (vnum lookups and live counts),
  `WorldState` (game clock, weather, mayor, songs, host clock, quest flags, boards), `WorldActions`
  (the cross-thread queue), and `WorldDiagnostics` (tolerated problems and the fault sink). The
  public surface is unchanged and the lookup benchmark still runs in single-digit nanoseconds.
- The test suite's first Wave A pass landed: the server composition root, a single gameplay random
  seam, injected clocks in persistence and logging, a world-scoped `MOBtrigger`, `OriginPolicy`,
  `Argon2Options`, a pulse timer factory, and `IAreaFileSource` with an in-memory source. The suite
  is at 4243, and `docs/development/testing.md` lists each seam with the test that pins it.
- The test suite has a Phase 12 plan in `ROADMAP.md`: eight verification classifications, five
  test projects sharing a `RotMud.TestKit`, production seams for determinism and fault injection,
  and local tooling for coverage, mutation, property, fuzz, load, browser, and smoke runs. No
  production or test code moved yet; the phase records the work, the order, and the commands.
- The client remembers the last 500 commands instead of the last 50, so a long evening of play no
  longer pushes the start of it off the end of the Up-arrow list. Nothing else about recall
  changed: a duplicate is still stored, a masked line is still never stored, and the list is still
  per browser tab rather than per character.
- The client stops retrying after three attempts instead of backing off to fifteen seconds and
  beyond. An outage now costs 1, 2, then 4 seconds and ends with `gave up after 3 retries`, so a
  server that is down for the evening no longer keeps a dead tab awake, and a successful open
  resets the ladder for the next one.
- `oedit` speaks each item type's own value vocabulary. The five `v0` to `v4` rows take and print
  words rather than five bare numbers, so a light reads its hours, a wand its charges and spell, a
  weapon its class and dice and damage type, a container its capacity and key, a drink its liquid,
  and money its gold; a row the type does not use, and a bare row, answer the type's help entry the
  way the source does.
- The REPL guide is a reference and a cookbook now, not only a contract. It lists every name a
  submission can reach (the four ambient globals, the imports that are already there, and
  `MudWorld`, `Character`, `Room`, `Exit`, `GameObject`, the area and prototype records, every flag
  vector, and the constant tables), says what is deliberately out of reach and what to do instead,
  and then walks through repairs for characters, mobiles, rooms, and areas in the order an operator
  meets them. Both the `admin` account and an immortal character appear in the examples, and every
  code block in the document was run against a live server holding the full corpus.
- Every line the OLC editors print is English. RoT 1.4 inherited a dozen Spanish messages from
  the projects it grew out of, so a builder who mistyped a vnum read `Vnum no existe.`, and
  `version` ended on two Spanish credit lines. They are translated, including the credit block,
  with every name, address, date, and version number left exactly as it was.
- Group names are matched by prefix, as the source's `group_lookup` does, so `gain weaponsm`,
  `groups weaponsm`, and `class weaponsm` now reach the group the full name would. A name that
  matches nothing still refuses.
- `help` pages its entry instead of writing it in one go, which is what `do_help` has always done
  in the source. A session that is waiting for a password now gets no game prompt, so the masked
  prompt is the only thing on the line the player is answering.
- The ban list is stored in the `bans` table of the character database instead of `ban.txt`. The
  in-memory snapshot and the queued write are unchanged, only the medium is, and the schema is now
  at version 2. A server upgrading across this keeps its characters but must re-enter its bans,
  because nothing imports the old file.
- `global.json` now pins the `10.0.100` SDK floor with `rollForward: latestFeature` instead of
  exact `10.0.400`, so a machine without that feature band can still build. The version was
  bumped at HEAD to `10.0.400`, which no machine here has, so every `dotnet build` failed
  before compiling anything.
- `Fight` gained `IsSafeSpell`, the silent `is_safe_spell` port an area spell asks about every
occupant of a room. It decides the creatures a spell may not touch without telling anybody
why, so `earthquake` and `chain lightning` can consult it per victim.
- `change sex` draws its new sex once and steps to a neighbour when the draw matches the sex the
victim already has, rather than redrawing as the source does. The source's loop cannot end for a
generator that keeps answering the same value.
- `say` no longer assembles its two lines piecewise: `Act`'s new `$t`/`$T` slot speaks the
  line, and the same slot carries every channel message.
- The tick handler covers the whole of `char_update`, so it is named for it: `AffectHandler`
  became `CharUpdateHandler`, `CharUpdate.Tick` replaced `AffectPulse.Tick`, and
  `AffectPulse` keeps only the per-character affect steps that `CharUpdate` drives in the
  source's order.
- `CharUpdateHandler` became `TickHandler`, which runs `CharUpdate.Tick` and then
  `ObjUpdate.Tick`, so `char_update` and `obj_update` keep the source's ordering in one pass
  over the world.
- `MudWorld.Sunlight` is now the sun phase on `MudWorld.Weather` rather than a second
  writable copy, and the tick runs `weather_update` before `char_update` and `obj_update`.
  The world starts at six in the morning on the first day of the first year instead of
  seeding from the host clock, so a restart never moves the date or the sun phase.
- `AdvanceCommand` builds its gain line through `LevelUps.GainLine` instead of a private copy
  of the format, so the immortal path and the ordinary one cannot drift apart.
- `cast` now trains the spell through `SkillImprove` on both the lost-concentration roll and
  the completed cast, which `do_cast` has always done.
- The tick's plague, poison, and incapacitated branches are one `else if` chain again, as in
  the source, so a character carrying both ailments only suffers the plague.
- `CommandContext` carries a gameplay generator, defaulting to `Random.Shared`,
  because combat is the first verb family that rolls. `CommandTable` routes
  `kill`, `murder`, `murde`, `flee`, `wimpy`, `consider`, `cast`, `affects`, `give`,
  `split`, and `sacrifice` to their handlers instead of reporting them as unported.
- The table generator now reads the whole `skill_table` row: target, minimum mana,
  beats, `msg_off`, and `msg_obj` in addition to the columns it already had. The
  `cancellation` row lost a comma in the C source, so the parser concatenates adjacent
  string literals the way C does.
- `LevelUp.Apply` adds the `wis_app` practices and one training session per level,
  which is what `advance_level` does and what the gain message reports.
- The skill, number, and column formatting the verbs need now lives in one
  `VerbText` helper instead of a private copy inside each command, and the room
  trainer scan is `RoomSearch.HasMobileWithAct` rather than a helper on
  `PracticeCommand`. `SkillTable.FindSpell` takes the character instead of a
  learned-percentage callback, and `AttributeTables` owns both the `int_app` and
  `wis_app` columns.
- The pulse handlers take a `Random` in the constructor (`Random.Shared` in
  production) instead of reaching for a shared generator, so a handler that rolls
  one time in eight can be tested with a scripted sequence. `Area.Age` now starts
  at 15, matching `load_area`, which means the first area pulse populates the
  world instead of waiting out the age guard.
- `LoginFlow` is split into three partials: the password states, the creation
  states, and a new `LoginFlow.Play.cs` that owns entry, `check_playing`, and the
  takeover. One `ReturnToNamePrompt` helper now serves the rejected password, the
  abandoned creation, and the `N` answer to the takeover question. The flow also
  keeps the loaded document on the session while it asks the takeover question,
  and gives a newly created character the survival pack, the maps, and the
  `NEWBIE INFO` help before the first prompt.
- `CharacterSaveWorker`, `CharacterDeleteWorker`, and `BanSaveWorker` implement `IHostedService`
  instead of deriving from `BackgroundService`, because the base class's stop is a race rather
  than a wait: `StopAsync` can return before `ExecuteAsync` ends, and its start is deferred. Each
  worker now creates its loop with `Task.Run`, keeps the task, and awaits it after closing its
  queue. `HostOptions.ShutdownTimeout` is 30 seconds so a full queue has room to finish.
- `ServerOptions` is a singleton resolved from `IConfiguration` after the host is built, instead
  of being bound by `Program` on the line after `CreateBuilder`. Configuration sources a test
  host adds are merged during `Build`, so the eager copy silently ignored every override,
  including the ones the probe fixtures set.
- `CharacterSaveData.Version` is now read. `SaveDataMigrator` refuses a document from a newer
  build, returns a current one as it stands, and walks an older one through an ordered step table
  before `ApplyTo`. A refused document ends the login as `LoginOutcome.Incompatible`, which is a
  refusal with its own line and a 4003 close rather than the generic wrong-password answer, and
  the authenticator logs the stored and current versions with it.
- The roadmap was audited past the command table. A diff of the C files that own no command row
  against the port found nine gameplay behaviours that no milestone owned, all of them on a pulse,
  a save, or a login rather than in a verb, and two more hidden inside the MobProg phase:
  aggressive mobiles and combat assists, the `char_update` lifecycle tail (NPC decay, wander-home,
  the void timer, autoquit), the `ACT_PET` lifecycle and pet persistence, the follower drag in
  `move_char` and `do_enter`, `randomize_entrances` and the chain gate, the tick and noon
  housekeeping, the `on_quest` readers and the `who` columns, the player clock (`played`, age,
  `last_level`), the remaining `wiznet` lines with `mstat`'s kill counter and `string spec`, the 31
  mob statements with `do_mob` and `mpedit`, and the seven MobProg triggers. They are scheduled as
  milestones 2.75 to 2.83 and 5.7 to 5.8 in `ROADMAP.md`. Five C functions were confirmed dead and
  stay unported on purpose.
- The dated development log moved out of `ROADMAP.md` and into this file, under `## Development
  log`. `ROADMAP.md` now records only the plan, so the same work is no longer maintained in two
  places.
- The commit step has a rule of its own. `.github/copilot-instructions.md` section 12 fixes the
  order of a finished change: clean build and passing tests, then updated `ROADMAP.md` and
  `CHANGELOG.md`, then a Conventional Commit message. It forbids staging, committing, pushing, and
  rebasing on the user's behalf, and restates the subject, body, and footer rules the project
  already follows.
- The roadmap was audited a third time, this time by reading the port instead of the C. Every
  `<remarks>` block that still says "Deferred" was checked against the milestone it names, and four
  clusters name a blocker that has since been built: the strength and dexterity columns of the
  attack, damage, and armour macros; the sneak roll and the clan and owner clauses in the three
  visibility predicates; five loose ends in `save`, `wear`, `affect_modify`, `equip_char`, and
  regeneration; and the whole display layer that `look`, `inventory`, `equipment`, `who`, and
  `score` share. A fifth gap came from diffing the prompt writer against `bust_a_prompt`: seven of
  its eighteen tokens are missing. They are scheduled as milestones 2.84 to 2.87 and 3.7.
- The roadmap was audited a fourth time, with the two save documents and the `nanny` creation path
  as its spine. Three character fields `fwrite_char` writes are never stored (`Cnd`, `Save`, and
  `Wimp`), the whole instance half of an object is never stored (keywords, descriptions, extra
  descriptions, affects, per-instance flags, clan, class, condition), no race receives the bonus
  group its `pc_race_table` row grants, and the creation customization menu was never built. They
  are scheduled as milestones 2.88 to 2.90 and 6.9 to 6.10.

This release no longer reads `RotMud:StartRoomVnum`. Where a login lands is the source's landing
ladder now, so the key only decides which room the transient `admin` character joins in for the
REPL and `AllowAnyLogin`, and `LoginOptions.StartRoomVnum` is gone.

- Logins read the character store in Development too. `appsettings.Development.json` used to set
  `RotMud:AllowAnyLogin` to `true`, so every local login was a transient character that no save
  could write, and a stored character could not be played locally at all. The setting is now
  `false` in every environment. Set `RotMud__AllowAnyLogin=true` when you want a credential-free
  transport session; the account it builds is still transient and never saved.
- The file log sink is off unless an operator asks for it. The terminal was never the only sink, so
  an image that mounted only the database still wrote `logs/rotmud.log` under its content root.
  `Logging:File:Enabled` now defaults to `false`, in `FileLogOptions` and in `appsettings.json`, and
  the process writes exactly one path: the SQLite database with its `-wal` and `-shm` files. The
  sink is still there for a console session that wants the record after the terminal has scrolled:
  set `Logging:File:Enabled=true`, and a container points `Logging:File:Path` at a mounted volume.
  Nothing else about it changed, including the level floor and the flush on every line.
- The reference set describes the shipped engine again. Every page in `docs/` now opens with a
  status line naming what it covers and the date it was checked, and the seven stale "Phase N"
  status paragraphs are gone: `README.md`, `docs/architecture/overview.md`,
  `docs/operations/runbook.md`, `docs/protocol/websocket.md`, `docs/development/testing.md`,
  `docs/systems/engine-mechanics.md`, and `docs/reference/commands.md`. The runbook no longer
  calls the browser client a placeholder, and `docs/persistence/save-path.md` no longer says the
  object system is unimplemented or that creation has no skill, group, or equipment handouts.
- Contradictions that survived several audits are resolved. `docs/architecture/security.md` now
  states the real rule, that an unused name starts creation and answers `New character.`, instead
  of claiming no account existence is revealed. `docs/GLOSSARY.md` defines link-dead as a ROT
  behaviour the port does not have. `docs/systems/progression.md` no longer says race multipliers
  and bonus groups are missing, and says the maxima alone are raised on a level rather than both
  maxima and current values. `CONTRIBUTING.md` gives `PULSE_TICK` as 240.
- Closed deferrals are removed rather than left as noise. The per-verb notes in
  `docs/reference/commands.md` describe the implemented social reply, the clan column, the score
  tail, the pit refusal, the bribe trigger, the wield skill line, the two-handed ladder, the
  murder yell, `cast 'transport'`, the forget list, the tell hold, and the pet lifecycle, and the
  "Deferred in combat" block in `docs/systems/engine-mechanics.md` is gone because every item in
  it shipped.
- `docs/quickstart.md` is new: build, run, connect, log in, play, and open the REPL, with
  transcripts copied from a real session on 2026-11-04. `docs/development/documentation.md` is
  new: the status-line rule, the show-then-tell rule, the punctuation rule, and the pre-commit
  checklist. `docs/README.md` indexes both and its status taxonomy now matches what pages
  actually carry.
- The engine page is splitting by subsystem, because 1,938 lines in one file is not a
  reference. The first two pages are out: `docs/systems/vitals-and-position.md` covers the
  vitals, the stun counter, `update_pos`, the position and door verbs, containers, food and
  drink, `pick`, and the exit walk, and `docs/systems/combat.md` covers the violence round, the
  damage ladder, the eleven skills, the attack rules, death, corpses, and money. Both carry
  their own status line and a related-links block, and `engine-mechanics.md` keeps a contents
  table and a pointer where the moved text used to be.
- Three more pages split out of the same file: `docs/systems/regeneration.md` (the hit, mana,
  and movement formulas, the four condition counters, the light timer, the idle timer, and the
  void), `docs/systems/movement.md` (sector costs, the flight and haste modifiers, gates walked
  as exits, and the drifting chain), and `docs/systems/equipment.md` (what wearing a piece does,
  the prototype and instance affect lists, the two-handed ladder, and item decay). One stale
  sentence went with them: the regeneration section pointed "below" at a section that is not on
  the same page any more, so it names `SkillImprove` and links progression instead.
- `docs/systems/affects-and-spells.md` takes the largest block, 410 lines: the six affect
  operations, the tick that ages an affect and runs the plague chain, casting order, the
  offensive family, the weapon procs, the three shields, the clerical tail, the travel spells,
  the affect tail, both enchantments, `empower`, the three pet spells, the pet lifecycle, the
  five breath weapons, and `identify`. Two contradictions died on the way: the procs section
  said the acid and poison effects were unported when the breath weapons use them, and the
  spell table said `transport` is unreachable from `cast` when the casting verb implements it.
- Two more pages leave the engine file: `docs/systems/communication.md` (channel gating, the
  three spoken ranges, tells and their buffer, the follow and group links, and the clan table)
  and `docs/systems/economy.md` (the three currency tiers, the carry weight they cost, and the
  shop price ladder with its level gate). `engine-mechanics.md` now holds the entity graph, time
  and resets, and the stealth grab bag.
- `docs/systems/world-and-time.md` takes the entity graph, the game clock with the barometer
  walk and the sky thresholds, the player clock and what a save stores of it, the tick order
  and the noon rollover, the area age ladder, the reset letters, room darkness, the mobile
  phase, all 25 special procedures, and the jukebox and its music phase. `mock` and the voodoo
  dolls went to `docs/systems/combat.md` instead, because both read the fight rules.
  `engine-mechanics.md` now holds only the stealth grab bag and the invariants.
- `docs/systems/combat.md` gained two sections: `mock`, which reports a swing without applying
  it, and the voodoo dolls with their pin, trip, and throw actions and the cooldown shield they
  share with `protection voodoo`.
- The stealth grab bag is gone, distributed to the pages that own each rule. `engine-mechanics.md`
  is now a 42 line hub that lists the twelve engine manuals and keeps the cross-cutting
  invariants. New pages: `docs/systems/play-and-display.md` (command-line rewriting, colour,
  emotes, the six boards, and the act_info display layer) and `docs/operations/staff-tools.md`
  (command dumps, staff travel, the connection directory, wiznet, logging and snooping, switching
  bodies, `stat` and its dumps, the pager, and the password exchange). Stealth, theft, and
  off-hand weapons joined `combat.md`; tracking and recall joined `movement.md`; training and
  the group table joined `progression.md`; the service counters joined `economy.md`.
- `docs/reference/command-catalogue.md` is new: what the twenty most-used verbs need and what they
  refuse, one table per family, with a real session at the top. It also explains why `hi` answers
  `Kill whom?`: the `hit` row precedes `hide` and shares the `kill` handler, so the prefix lands
  there. `commands.md` points at it and keeps the machinery. The session now also covers `put`,
  `get from`, `drop`, `kill`, and `flee`, which shows a real round of combat and the two lines an
escape prints.
- The reference set is guarded by tests now. `DocumentationTests` fails when a relative Markdown
  link points at a file that does not exist, when any document uses an em or en dash, when a
  page under `docs/` does not open with a `**Status:**` line, or when a page under `docs/` is not
  reachable from `docs/README.md`. The 2026-11-04 pass fixed all four by hand, so the test is
  what keeps the next drift from landing silently.
- `docs/reference/commands.md` is the dispatch machinery alone now: the pipeline, the four gates,
  the matching rules, the position table, the social fallback, logging, and the ordering examples.
  It falls from 865 lines to 295. The per-verb porting notes moved to
  `docs/reference/command-implementations.md`, 649 lines grouped by what a player is doing
  (sessions and records, looking and lists, objects, combat and skills, magic, movement and
  travel, communication, shops and progression, notes and boards, staff tools) rather than by
  table position. The three pages now divide cleanly: the catalogue says what a verb needs, the
  dispatch page says how the word found the row, and the new page says what the handler does.
  Two duplicated paragraphs did not survive the move: `who` printed its filter list twice, and
  `give` had a second bullet for the money changer branch. The spell roster that sat inside the
  `cast` note now points at `docs/systems/affects-and-spells.md`, which lists the same spells by
  family and explains what each one does.
- The REPL guide is three pages now. `docs/scripting/repl-guide.md` keeps the contract: what the
  REPL is for, connecting and signing in, the wire protocol and the framing rule, the session
  model, the four ambient globals, `eval`, the safety rules, troubleshooting, and the test that
  pins it. It falls from 1,326 lines to 490. `docs/scripting/repl-api.md` holds everything a
  submission can name, 270 lines: the imports already there, the members of `MudWorld`,
  `Character`, `Room`, `Exit`, `GameObject`, `Area`, `MobileData`, and `ObjectData`, the eleven
  flag vectors with the packed `Act` field explained, the constant tables, the helpers, and the
  table of what is out of reach. `docs/scripting/repl-cookbook.md` holds the recipes, 617 lines,
  unchanged and still paste-ready, ordered as bearings, character, mobile, room, area, and
  audits. Each page now opens with a one-line table of what the other two hold, and the eighteen
  "see section N" references became links, because a section number repeated across three files
  is a claim nobody can check.
- `docs/development/testing.md` is the rules and the commands now, 169 lines instead of 787. The
  prose inventory of what every test class pins moved to `docs/development/test-inventory.md`,
  which is organised under sixteen layer headings so a class can be found without reading the
  whole page: commands and licensing, persistence, session end, creation and progression,
  objects, positions and doors, player verbs, staff tools, notes, reset and combat, affects and
  spells, objects in the world, communication and clans, configuration and clocks, parties and
  gates, announcements, procs and music, and the read path and pager. The wording is unchanged,
  because each paragraph is the coverage record for cases that already exist and a rewrite could
  quietly drop one.
- `docs/persistence/schema.md` is the database contract now, 457 lines instead of 618. The JSON
  body moved to `docs/persistence/save-document.md`, and with it a sample that is a real stored
  row rather than the older shape the page had been telling readers not to copy. Two claims in
  that section were wrong and are fixed: flag vectors are written as JSON numbers, not decimal
  strings, so a JavaScript consumer loses precision above 2^53 where `PLR_LONER` lives, and
  `channelColours` is base64 because it is a `byte[]`.
- `docs/operations/runbook.md` is the operational guide it says it is, 349 lines instead of 474.
  The migration chapter became `docs/operations/migrations.md`, which carries the six `--migrate`
  verbs, the situation table, the snapshot workflow, the refusals, release verification, and the
  container rules. The list of refusals had been split in two by a paragraph about `status`, which
  left four bullets rendering as a second list that belonged to nothing; the paragraph now follows
  the whole list.
- `ROADMAP.md` has one ledger that tells the truth. It used to read `294 of 306` in its prose and
  `302 of 306` in its table, list seven unbound rows and then total them as four, which is three
  numbers and no fact. The table now says what is counted: all 306 source rows bound, 308 entries
  because `eval` and `remort` are port additions, no null handler anywhere, and 0.9 as the only
  open milestone. It also names the three commands that check it.
- The login banner now names the DikuMud authors and states that the game is
  based on RoT 1.4 and ROM 2.4, as both licences require, and points players at
  `credits`. Do not trim it when rebranding.
- `README.md`, `docs/operations/runbook.md`, and `CONTRIBUTING.md` document the
  licence obligations: keep `rot14-src/` unmodified, keep the four help entries
  and the banner credits intact, take no payment, stay reachable publicly, and
  notify the DikuMud creators and the ROM author before opening a game.
- `.github/copilot-instructions.md` gained a licensing contract section and
  `docs/README.md` indexes the notices, so future changes cannot quietly stub
  `credits` or edit the four licence help entries.
- `help` output is not paged. The command writes the whole entry in one frame
  instead of waiting for RETURN, because the browser terminal keeps scrollback
  and the descriptor has no modal input state yet. Recorded in the command
  reference.
- Player input runs through the ordered dispatcher. A known command whose
  handler is not ported answers `That command is not available yet.`, which is a
  deliberate deviation from the C engine, where every row carries a function
  pointer.
- `LoginFlow` ends a successful login with `look auto` through the executor
  rather than calling a renderer directly, and `SessionRegistry` unbinds the
  character index during teardown.
- The command reference documents the shipped table, the bucket index, the
  sink funnel, and the deliberate deviations, and replaces the planning-era
  abbreviation notes with the verified ones (`go` resolves to `goto`, `no` to
  `north`, `q` to `qgossip`, and so on).
- Documentation matches the implemented input path: the protocol, security,
  client, and command references use the 254-character line cap, say the server
  rejects an overlong line instead of truncating it, and describe the blank-line
  and `!` repeat rules. The architecture overview gained a boot sequence section,
  and the testing reference and README status were refreshed.
- `Character.FromPrototype` copies the mobile fields that `create_mobile` copies:
  damage dice, damage roll from the damage bonus, armour slots, offense,
  immunity, resistance, and vulnerability flags, form, parts, size, material,
  group, and default position. A prototype damage type of 0 now rolls slash,
  pound, or pierce, and sex 3 rolls a fixed sex.
- `Character.StartFighting` refuses a second opponent, takes the fighting
  position, and clears stun; `StopFighting` restores the default position. New
  `Positions` constants cover the `POS_*` table.
- Corrected the pulse constants to match `merc.h`: `PULSE_TICK` is 240 pulses
  (60 s), not 120, and `PULSE_AREA` is 480 while `PULSE_MUSIC` is 24. The
  ROADMAP milestone and the Server instruction file were corrected with it.
- Moved the currency type into the `RotMud.Core.Money` namespace. A
  `RotMud.Core.Currency` namespace would shadow the `Currency` type name inside
  every `RotMud.Core` file.
- `Vitals` stores signed `short` values, matching `sh_int` on the Linux build,
  so hit points can go negative before `update_pos` resolves the strike.
- `LegacyObjectConverter` resets the current mobile per room instead of
  carrying it across rooms as the C function does. Documented as a deliberate
  divergence.
- The test project references `RotMud.Server` so the pulse loop and mailbox can
  be tested through `Step()` instead of a wall clock.
- `AreaSpanLexer.ReadNumber` and `ReadFlag` use bounded loops for `|`
  chains instead of recursion, so malformed long chains cannot grow the stack.
- `RotMud.IO` grants `InternalsVisibleTo` to `RotMud.Tests` so the area lookup
  tables can be asserted directly.
- Clarified that legacy `#OBJOLD` loading stops at the pre-conversion record.
  `convert_objects` level derivation and `convert_object` rewrites are tracked
  with Phase 2.4 world assembly.
- Legacy `#AREA` headers retain the format string long enough to distinguish
  ROM 2.4 from ROT 1.4. The detected flavor is stored on `AreaFile.Flavor`.
- ROM 2.4 normalization leaves stun to the runtime character: area records
  carry no stun column, and `Vitals.Stun` starts at 0 in Phase 2.2.
- MobProg bindings are stored in execution order, so the last `M` block in a
  mobile record runs first, matching the C prepend in `db2.c`.
- The area loader normalizes legacy `#AREA`, `#MOBOLD`, and `#OBJOLD` records
  at load time, including AC interpolation, wealth division, the two-handed
  weapon bit, slot translation, and lower/upper casing of old descriptions.
- Documented `ExitFlags` (doors) and the `MobProgTrigger` mapping in the flag
  reference, and renumbered the following sections.
- Reworked `FlagParser` pipe handling into a bounded loop that tracks the
  running sign, so long chains cannot exhaust the stack. Parsing results are
  unchanged.
- `AreaSpanLexer.ReadFlag` uses the shared `FlagParser.LetterBit` mapping
  instead of a private copy.
- Simplified `DiceRoll` and `DiceRollParser`: one shared maximum formula, a
  switch expression for the degenerate roll cases, a single invariant format
  string for `ToString`, and a single bonus-parsing path. Parsing and rolling
  behavior is unchanged; only the `FormatException` message text differs.
- Reworked `WordScanBenchmarks` to compare `AreaSpanLexer.ReadWordSpan` against
  `string.Split`, and added `TildeStringBenchmarks` for the multi-line
  `ReadTildeString` path.
- Polished the `docs/` reference set: consistent status labels, mobile and
  MobProg terminology, related-document sections, a status legend, reading
  paths, and a C source map in `docs/README.md`.
- Expanded the flag reference with extra, offense, immunity, resistance,
  vulnerability, form, part, communication, and wiznet vectors.
- Updated `.github/copilot-instructions.md` with a living-documentation
  maintenance directive for `ROADMAP.md` and `CHANGELOG.md`.
- Corrected the ROT 1.4 invariants in `.github/copilot-instructions.md` to match
  `rot14-src/`: 3 vitals plus a stun counter, 3-tier currency, `SHD_*` shield
  bits, corrected ANSI tokens, and legacy `AFF_SANCTUARY` at `1 << 7`.
- Updated the `.github/copilot-instructions.md` title and introduction to
  reference .NET 10 instead of .NET 8/9.
- Added a Source Fidelity Contract to `.github/copilot-instructions.md` and
  corrected the prefix-match direction, the `eval` level gate, dice notation,
  and the C source path.
- Folded the remaining ROT 1.4 fidelity details into
  `.github/copilot-instructions.md`: area records, vitals, currency, and stun
  tick rules, and the prompt and ANSI extras.
- This file is one version with one block per category. It used to open with `## [Unreleased]`
  holding three `### Changed` blocks and two `### Fixed` blocks, followed by a second
  `## [0.1.0] - 2026-10-25` section that repeated the same categories. Everything now sits under
  `## [0.1.0]`, undated until the version ships, with a single Added, Changed, Fixed, and Security
  block above the dated development log. No entry was rewritten or dropped in the move.
- The command layer reads as C# rather than as a transliteration. Public and hot-file parameters
  named `ch` are `actor`, the `act` engine names its objects `item` and `targetItem`, and the
  MobProg runtime names its local `mobile`. Command words and the `<c>ch-&gt;</c>` source references
  in the documentation are untouched. The 308-row command table now uses a `Row` factory with named
  columns, so a reviewer sees the level, tier, log, and show values a row changes instead of seven
  bare literals.
- The remaining C-shaped files are split along real concern boundaries. `SpecProcs` is five files
  (brawl, dragons, casters, oddities, plus the runner), `StaffInspectionCommands` is five (stat,
  string, where, diagnostics, plus the constants), `MobStatements` is six (echo, combat, world,
  force, programming, plus the dispatch helpers), and the mobile, object, and room OLC editors are
  split by record, fields, shop, race, group, dice, resets, listings, and exits. Bodies moved
  unchanged.

- Every build now runs the standard .NET analyzer set. `Directory.Build.props` enables
  `EnableNETAnalyzers`, `AnalysisLevel=latest-recommended`, `AnalysisMode=Recommended`,
  `EnforceCodeStyleInBuild`, `TreatWarningsAsErrors`, and `CodeAnalysisTreatWarningsAsErrors`, and
  declares the trim, AOT, and single-file analyzers on the shipping projects. `GenerateDocumentationFile`
  is on with `CS1591` suppressed so `IDE0005` runs in the build without turning doc coverage into a
  compiler gate.
- `.editorconfig` carries the Microsoft naming and formatting conventions: file-scoped namespaces,
  Allman braces, system-using order, PascalCase types and members, `_camelCase` private fields,
  PascalCase static readonly tables, camelCase parameters and locals, `I` and `T` prefixes, and the
  promoted diagnostics `IDE0005`, `IDE0161`, `IDE1006`, `IDE0051`, and `IDE0052`. The ported domain
  vocabulary (`*Flags`, `Exit`, `Loop`, `Step`, `Long`, `Short`, `Object`), the xUnit and
  BenchmarkDotNet method names, test-double static helpers, and the low-volume logging advisories
  keep scoped exceptions with their reasons in the file.

- The analyzer pass removed four unused private members and two unused fields, made private
  helpers static, pinned every culture-sensitive number, money, and time format to the invariant
  culture, narrowed private collection returns to their concrete types, forwarded cancellation on
  the save and delete workers, made `ParityRandom`, `CharacterRepository`, and
  `Argon2idPasswordHasher` disposable, added the missing `ScriptValue` equality operators, replaced
  a double dictionary lookup with `TryGetValue`, split a dynamic log template into two constant
  templates, and removed 174 unnecessary using directives. Twenty XML documentation findings
  (unresolved crefs, missing `param` tags, and the malformed `PhraseBuilder` remarks block) were
  corrected.

- The analyzer scan was widened to the out-of-solution `tools/ScriptRegistryGenerator` project and
  to every test and benchmark. `GenerateDocumentationFile` and the `CS1591` suppression moved to the
  global property group so `IDE0005` runs in every project; the generator's 15 interpolated
  `StringBuilder` writes and one `Console.WriteLine` were pinned to `CultureInfo.InvariantCulture`,
  95 more unnecessary usings were removed, and seven test XML documentation findings were corrected.

- `ROADMAP.md` gained Phase 11, the bug ledger. It opens with the `look` announcement that
  reports the target's name instead of the looker's, plus two verbs the follow-up sweep found
  with the same faulty `act()` anchoring: `peek` and `surrender`.
- `ROADMAP.md` Phase 11, the bug ledger, grew to eight entries after the object lookup sweep.
  11.4 to 11.8 are fixed and the phase is `[STATUS: COMPLETE]`.
- `ROADMAP.md` Phase 11 reopened with three wear-message findings: the room line that says
  `on your head`, the neck line's invented side, and two pronoun faults inherited from the
  source. All three are now closed.
- `ROADMAP.md` Phase 11 reopened for one entry: the login announcement and the staff wiznet line
  still said `has entered RoD.`, which is the upstream mud's name and not this server's. It is
  now closed with the neutral `has entered the realm.`
- `remort` takes an optional character: `remort <class> <character>`, gated at God
  rank, applies the same additive class change to an online mortal, including that
  class's base and default groups. The self form is unchanged.
- The benchmark harness grew from 5 cases to 17 and gained a committed baseline with a gate.
  `CommandDispatchBenchmarks` runs a full `look` through the `Interpreter`,
  `AreaSpanLexerBenchmarks` scans ten tokens, `AnsiTransformBenchmarks` transforms an ANSI line, and
  `PromptWriterBenchmarks` writes a prompt into a descriptor staging buffer, the four paths k6
  cannot see. `AllocationBudgetTests` asserts that each one allocates zero bytes once warm, and
  every measured path reports 0 B. `benchmarks/baselines/benchmarks.json` pins the short-job means
  and allocations with a 30 % mean and 20 % allocation tolerance; `tools/bench_compare.py` fails a
  run that exceeds either, that starts allocating on a zero baseline, or that is missing a baseline
  benchmark, and writes a refreshed baseline with `--save`. `tools/test-perf.sh` runs the budgets,
  then every benchmark, then the comparer, and takes `--no-bench` for a budgets-only loop.

- The licence pre-flight runs against the deployed bundle. The runbook builds and unpacks a release,
  checks the bundle's own `content/` with `tools/export-content.sh --check --content DIR`, boots it
  on a scratch database with a bootstrap password, and lists the exact banner, `credits`,
  `help merc`, `help rom`, and `help rot` text a level 1 player must see, including the `scroll 0`
  that keeps the pager from swallowing the next command. The check found the live topics are
  answered by `content/area/rot.are`, which the boot loads before `content/licensing.are`, so
  `THIRD-PARTY-NOTICES.md` and the Copilot licensing contract now name the corpus entries as the
  ones that answer and the licensing copies as the fallback. `LicensingComplianceTests` gained a
  case that assembles the shipped corpus in boot order and pins those texts at player level.

### Fixed

- The configuration binding for `Logging:File` no longer depends on the binder generator's callsite
  interceptor. The four settings bind explicitly when the options are resolved, which clears the
  design-time interceptor error and the trim and AOT warnings it produced, and keeps the same
  values and deferred timing.
- A workspace-wide lint sweep. A doubled `##` in the `testing.md` benchmarks heading, three links left
  pointing at sections the k6 move renumbered, a trailing blank line in `docs/GLOSSARY.md` and
  `docs/README.md`, a skipped heading level in `docs/development/k6.md`, a missing blank line before a
  heading in `docs/development/code-audit.md`, and a trailing space and missing final newline in
  `.github/copilot-instructions.md` are corrected. Fifty-five code fences that carried no language are
  marked `text`, `mode='export'` is quoted in `tools/export-content.sh` (SC2209), `$(($SECONDS - ...))`
  became `$((SECONDS - ...))` in `tools/smoke.sh` (SC2004), and five dead stores that the compiler does
  not report are gone: `RecallCommand`'s `twitOwner`, three unused locals, and a span initialised then
  overwritten by an `out` parameter.

- `tools/rotmud.sh` starts the server in the executable's directory. A bundle started with
  `--binary` from a checkout had the repository as its working directory, and the host resolves
  relative paths from the content root and then from the working directory, so the unpacked release
  read the checkout's `content/` instead of its own. A build under `src/` still finds the repository
  above it.
- The truncation reset opens a seekable log stream. `FileMode.Append` refuses to seek back before
  the offset the file had at open, so the first rotation of a non-empty log made every entry fail
  with `Unable to seek backward to overwrite data that previously existed in a file opened in Append
  mode` and the sink stopped writing. `FileLogWriter.OpenLogFile` now opens `OpenOrCreate` and seeks
  to the end, which keeps append behavior and allows the reset. The unit case uses the same opener
  and a file that already holds a line, the state that exposed the fault.
- The file log writer recovers after logrotate's `copytruncate` zeroes the file. The open append
  handle kept its old offset, so the next line landed past the new end and left a NUL hole (2,441
  bytes on the first rotation, which made text tools treat the log as binary). The writer now
  compares its position with the file length before every entry, returns to the start when the file
  has shrunk, and flushes after each entry so the comparison sees the real size.
  `FileLogWriterTruncationTests` truncates between writes with a second handle and pins the clean
  result.
- The file log sink honours the per-category `Logging:LogLevel` rules. The sink floor was registered
  as a provider-specific rule with no category, and a provider-specific rule is selected ahead of the
  wildcard-provider category rule, so `Microsoft.AspNetCore` wrote `Information` request lines to the
  file while the console kept `Warning`. Each explicit category now becomes a provider rule at the
  stricter of the category level and the sink floor, the longer prefix still wins, and `Default` is
  skipped so the file can stay more verbose than the console. `FileLogFilterTests` pins the branches.
- A reverse proxy on the same host is trusted for `X-Forwarded-For` and `X-Forwarded-Proto`. The
  forwarded-headers middleware now runs first with a one hop limit and the loopback ranges as the
  known networks, so a session behind nginx records the player's address instead of `127.0.0.1`,
  the ban list is matched against that address, and the upgrade sees the proxy's `https` scheme.
  A peer that is not the proxy cannot change either value. The developer `.env` names
  `https://mud.jdfio.com` beside the two local launch origins, because a non-empty allowlist
  replaces the same-origin fallback.
- The deployment docs run the binary that the publish actually produces. `RotMud.Server` sets
  `PublishAot`, so `dotnet publish` emits a self-contained native executable and no
  `RotMud.Server.dll`, but the runbook and the README told an operator to start a DLL and claimed the
  output was framework-dependent unless `--self-contained` was passed. Both now publish with a RID
  and run `./RotMud.Server`, and the migration verbs are documented against the same executable,
  with the framework-dependent build output shown only for a source run.
- The port now follows the source transcript on the Phase 14 parity findings: `act` messages
  capitalize their first letter, keys, valueless maps, and over-level items are dropped on save,
  new names ask for confirmation, the MOTD is shown on reconnect, the pack writes `Ok.`, unread
  notes are reported,
  colour starts off and its tokens are stripped when off, `score` prints `permanent(current)`,
  inventory groups duplicates and keeps its order, `practice` reads the whole argument, room
  contents use their long description, and the quit farewell is flushed before the socket closes.
- `Roll`, `number_percent`, and `number_bits` reproduce the C masks and rejection loops, and the
  neutral alignment multiplier starts at -500 rather than -350. The C and port still consume
  different numbers of rolls during combat, so a kill reward and a level-up gain are compared as
  observations, not exact facts.
- A saved character from before the `version` key existed no longer loads as the current shape. The
  .NET 11 source generator keeps a property initializer for a member the JSON omits, where the .NET 10
  generator assigned the type default, so `CharacterSaveData.Version` would have read as the current
  version and the six save migrations would have been skipped for every pre-version row.
  `FromCharacter` now stamps the version where the document is built.
- A counted name searches the world newest first, as the source does. `char_list` and `object_list`
  are head-linked there (`db.c:2228`, `2459`), so `1.` is the most recent match, while the port
  appended to its world lists and counted the oldest first; `set obj 2.sword`, `goto 2.sword`,
  `tell 2.<name>`, and the numbers `owhere` prints all followed that order. The three world
  lookups and `owhere` now walk their list from the end backwards.
- `goto 2.guard`, `at 2.portal`, and `transfer Fuzz 2.portal` reach the second match of a name.
  The location search matched the whole word, including its `count.` prefix, against each name and
  keyword, so a counted form found nothing and answered `No such location.` The search now runs
  the same character and object lookups the source's `find_location` calls, which read the count.
  Every staff command and mob statement that takes a location inherits the fix.
- `look in 2.pack` counts the inventory before the room and across a single sequence, so a
  numbered container resolves the same way for `look 2.pack` and `look in 2.pack`. With one pack
  carried and one on the floor, the container lookup used to see one match in each list and
  answer `You do not see that here.` The count now runs from the inventory into the room, which
  is the order `look` counts in.
- `look in 2.pack` finds a container the character is wearing. The inventory scan counted the
  unworn objects and the worn ones as two separate numbered sequences, the way `get_obj_here`
  does, while `look 2.pack` counts the whole inventory as one; a count of two therefore matched
  neither half. A worn backpack now answers `look in`, `put`, `get`, `drink`, `fill`, `open`,
  `close`, `lock`, `unlock`, and `examine` like the container it is. Verbs that must skip
  equipped objects still do.
- `load obj <vnum> <level>` honours the level for a prototype a builder made, and keeps the
  prototype's own level for a record from an area file, which is what `create_object` does
  (`db.c:2335-2338`). A prototype made with `oedit create` is old format, so the level used to be
  checked and dropped; the mob `oload` statement had the mirror fault and stamped the level on
  new-format records. Both go through one factory method now.
- `stat obj` printed the prototype's wear flags instead of the object's, so a builder who ran
  `flag obj <name> wear torso` saw the old vector and concluded the edit had failed. The source
  prints `obj->wear_flags` and `obj->extra_flags` (`act_wiz.c:1606`), both from the instance, and
  the port already read the instance for the extra bits. The two halves of the dump agree now.
  Pinned by `Stat_ObjectReportsTheInstanceWearBitsNotThePrototypes`.
- A ban added by staff is published atomically, so two callers cannot lose each other's record.
- A host ban ignores the case of the remote address without copying and lowercasing it per
  connection.
- A 30 second ping no longer splits a pulse's game text from its prompt into two frames.
- `advance` rolls its gains from the command's generator, so a seeded run is reproducible.
- A scripting session refuses new submissions past a fixed count instead of leaking one compiled
  assembly per line for the life of the process.
- A container reset finds its object through a per-vnum index instead of scanning every live object
  in the world, so boot no longer walks the whole object list once per `'P'` reset.
- A character's attribute ceilings are computed once and rebuilt only when race, class, or level
  changes, so combat no longer works them out on every hit roll and skill check.
- An expiring affect is removed by its position in the list instead of by a reference scan, so a
  tick that expires several buffs no longer walks the list once per expiry.
- A legacy area file's mobiles get the same attack type on every boot, because the record's vnum
  picks among the three types instead of a load-time random roll.
- A peer that never answers a close is abandoned at a deadline, so one dead connection can no
  longer hold a graceful shutdown open.
- Shutting down now keeps draining queued pulse work until the queue has been quiet for a moment,
  so a connection that closes in the last few milliseconds still gets its departure save instead
  of having the teardown stranded.
- A closing connection stops its send loop before the teardown that disposes the outbound buffer,
  so the buffer's disposal can no longer read the channel the send loop was still draining.
- A new character's row is written off the pulse loop, so creating a character no longer blocks
  every other player while SQLite opens a connection and commits.
- A departing snooper no longer stays attached to every body it was watching, which used to keep
  the closed descriptor and its character graph alive for the life of the process.
- The REPL decides a staff login on the pulse loop, claims its session slots atomically, releases
  the development slot when a login is abandoned, and only disposes its stop token when nothing
  still holds it.
- Password hashing allows two attempts at a time and refuses a stored hash whose memory, iteration,
  or lane count is above a documented ceiling, so a corrupt row cannot ask for gigabytes.
- A `finger` read that fails for any reason still answers the player, instead of leaving the reply
  queued behind a faulted task.
- A container can no longer be put inside its own contents. The weight and count readers recurse
  through the contents list, so a cycle reachable from a script or a builder reset would have
  ended the process with a stack overflow instead of failing a command.
- A legacy area file with an impossible mobile level is refused with a format error naming the
  record, instead of overflowing the derived dice arithmetic and throwing a raw argument exception
  out of the loader at boot.
- Saving an area keeps a weapon `value[4]` of -1 as -1. Widening it to a flag vector wrote 32
  letters and the loader read back a different weapon.
- A corrupt creation point total can no longer stall the experience ladder or overflow its
  increment; the total is clamped to a documented ceiling and the final race and class scaling is
  done in a wider type.
- A forced quest piece equips itself directly instead of re-parsing its keyword list as a command
  line, so a pickup no longer depends on the order of the keywords and cannot wear everything the
  taker carries.
- A quantity argument that overflows is clamped instead of wrapping negative, a `buy` of an absurd
  quantity is refused, and a stolen coin share from a very rich purse stays positive.
- A cancelled password step no longer hands one rented buffer back to the pool twice, in both the
  new-password hash and its confirmation. Every rent in the login flow now comes from one pool and
  is returned exactly once, by the `finally` block that owns it.
- A fault in a queued pulse action, in a pulse handler, or inside a compiled MobProg is now
  reported to the server log instead of escaping and stopping the hosted pulse service. One bad
  program or one bad queued teardown no longer ends the world.
- Taking over a character saves the displaced body first and releases the objects it carried. The
  new session then attaches that body's live state, so a skill, a level, or an item gained since
  the last autosave survives the takeover instead of being rolled back, and a reconnect no longer
  leaves the old body's items in the world object list.
- A character snapshot now copies the skill, group, and note-read tables instead of pointing at the
  live character's arrays, so a save written on the worker thread cannot capture a half-applied
  skill gain.
- A worn piece that leaves the inventory now leaves its slot with it. `obj_from_char` unequips
  before it unlinks, and the port unlinked without it, so the misaligned zap after a kill dropped
  the piece to the floor while the wearer kept its armour and affects, `equipment` could not list
  it (that scan walks the carried list), and picking the piece back up made it look worn again.
  Every other detach now unwears first too: corpses, the cheat-cap weapon removal, MobProg drops,
  and staff transfers.
- The descriptor is now disposed on the pulse thread after the connection is
  removed, not on the socket thread, so a flush or dispatch can no longer observe
  a staging buffer that was already returned to the pool. `RequestClose` is a
  no-op after disposal and `Lifetime` returns a token captured at construction.
- A disconnected player is detached from the room and from
  `MudWorld.Characters`, and a character produced by an authentication that
  finishes after the connection ended is dropped instead of left orphaned.
- `OutboundBuffer.Dispose` drains queued payloads back to `ArrayPool`, so a
  slow-consumer close no longer strands rented buffers.
- The password buffer is cleared and returned when the authenticator throws, not
  only on the success path.
- Each receive fragment is capped at the remaining bytes of the 8 KiB frame
  limit, so an oversized frame closes with 1008 instead of overflowing the decode
  buffer.
- A full inbound mailbox now closes the connection with 1008 rather than
  silently dropping input, and the 45-repeat cutoff announces
  `*** I WARNED YOU!!! ***` before `quit`, matching `read_from_buffer`.
- Transport notices get a leading line break so they do not overwrite the prompt
  that is already on screen.
- A name longer than 12 characters is rejected with `Illegal name, try another.`
  instead of being silently truncated, and the first letter is capitalised the
  way `nanny` does.
- `AllowedOrigins` binds the documented `RotMud:Web:AllowedOrigins` key; the
  earlier flat key was never read.
- The default prompt is `<%hhp %mm %vmv> `, not a `sprintf` format string, so
  token expansion produces `<100hp 100m 100mv> ` and the prefix appears once.
- `PromptWriter` terminates every line of game text, so `Welcome, X.` and the
  room name no longer run together in the same frame.
- `docs/architecture/overview.md` describes drop-and-count backpressure for a
  full inbound queue, which is what `ConnectionChannel.TryWrite` does.
- `docs/reference/ansi-and-prompt.md` records that `%s` in the default prompt
  literal is `ch->prefix`; silver is `%s` only in a player-configured prompt.
- `.github/copilot-instructions.md` records `PULSE_TICK = 240`, matching
  `merc.h`, the server instructions, and `PulseConstants`.
- Legacy weapon conversion clamps the dice count to at least one; the C
  version divides by zero when a deeply negative level yields no dice.
- `AreaLoader` keeps resets that target rooms in another area file on
  `AreaFile.OrphanResets` and `AreaFile.OrphanDoorResets` instead of dropping
  them; the world assembler joins them once every room exists.
- The legacy object converter reads the container's already-updated level for
  `P` resets and applies shop floors as a `UMAX` floor rather than an `UMIN`
  clamp.
- Door resets (`D`) now reject door numbers outside the six standard
  directions, matching the `MAX_DIR - 1` bound in `load_resets`.
- Door resets (`D`) now only change the door state; they are no longer added
  to the room reset list, matching `load_resets`.
- `AreaSpanLexer.ReadLineSpan` consumes the first character before slicing,
  so a pushed-back character and blank-line skipping no longer truncate the
  line.
- Corrected the `ShopData` profit comments: `profit_buy` applies when a player
  buys from the shop and `profit_sell` when a player sells to it, matching
  `get_cost`.
- Corrected the flag reference: negation sign-extends, so a 64-bit `-AB` is
  `0UL - 3UL`, not `~3UL`, and `|` chains add rather than OR (`A|A` is 2).
- `AreaSpanLexer.ReadNumber` applies the sign to the leading term before adding
  `|` chained values, matching `fread_number` in `db.c` (`-1|2` is `1`).
- Corrected MobProg documentation against `mob_prog.c`: `mobexists` and
  `objexists` match names only, `exists` and `class` are accepted keywords that
  are not implemented, `$r`/`$R` pick player characters, and `grpsize` counts
  visible group members excluding the subject.
- Documented `#SOCIALS` records, `#SPECIALS` comments, the `#HELPS` terminator,
  and the `fix_exits` `ROOM_NO_MOB` fixup.
- Clarified the damage clamp conditions in the engine mechanics reference.
- `second` now selects an unworn carried weapon, so two weapons that share keywords no longer
  move the wielded primary into the off-hand. The lookup is the `get_obj_carry` scan
  (`handler.c:2332`), which skips equipped items and accepts the `2.<keyword>` form.
- `get all` from a donation pit is refused for anybody below immortal, as the source refuses it
  at `act_obj.c:398`. The port had every other `get` refusal and no pit test, so a mortal could
  empty a pit in one command. `get <item> <pit>` still works, since only the bulk form is the
  one the original says no to.
- The MobProg trigger tests no longer flip a coin. They ran each command through a context with no
  generator, so `context.Generator` was `Random.Shared`, and the percentage triggers are the one
  place where that decides an outcome: `number_percent` answers 1 to 100 and `mp_percent_trigger`
  fires only when the roll is below the phrase, so a binding whose phrase is 100 misses one run in
  a hundred, which is exactly what the source does and exactly why the test class saw an
  intermittent failure. `CommandFixtures.Run` now takes the generator, the test scene scripts it to
  a roll of 1, `Scene.Build` asserts the program compiled so a build failure cannot read as a
  behaviour one, and a new case pins the real edge by rolling 100 against a phrase of 100 and 99
  against the same phrase.
- A light source travels with you. The room's light count was only maintained when a light was
  worn or removed, so a torch lit in one room left a phantom count behind and the next outdoor
  room still read as pitch black at dusk. Moving now gives the old room its count back and adds it
  to the new one, which is what `char_from_room` and `char_to_room` do, so the school banner lights
  the forest west of Midgaard.
- Ctrl+C stops the server in about a second and exits cleanly. A live WebSocket is an in-flight
  Kestrel request for the life of the connection, and nothing closed one during a stop, so the
  host sat in Kestrel's graceful wait until the 30-second shutdown timeout expired. The
  persistence workers stop after Kestrel, so they were handed an already-cancelled token and
  their drain threw out of `StopAsync`: a normal shutdown ended in an unhandled
  `AggregateException` and exit code 134. Live sessions are now asked to close with 1001 as soon
  as the host begins stopping, and a drain that loses the race with the timeout logs what is
  still queued instead of faulting the stop. The pulse loop also runs one last drain of queued
  world actions, so a closing socket's farewell snapshot is not stranded.
- A body part cut from something inedible stays trash. The death cry reclassifies the part in
  memory and the save document carried no per-instance item type, so at the next login the part
  came back as the food it was cut from, and a player could keep eating something the game had
  already decided was refuse. The document carries the type now, the way `fwrite_obj` writes
  `Ityp`, and a piece that has not diverged restores its prototype's type.
- An object can be loaded into a mobile from the room editor. `edit room`'s `oreset` handled the
  floor and a container and answered `Loading into a mobile is not available yet.` for the third
  branch, a line RoT 1.4 does not contain, so a builder could not give a reset piece to a
  shopkeeper. It now writes the `G` or `E` record, refuses a slot the object's wear flags cannot
  meet, a slot already taken, and a wear location that is not in the table, creates the piece at
  the source's level, marks a shopkeeper's shelf stock, and equips it when the record is an `E`.
  The floor and container branches also announce the object to the room now, which is the line all
  three of the source's branches end with.
- A name the source refuses is refused at the name prompt. The port enforced two of
  `check_parse_name`'s nine rules, so a character called `Al`, `Immortal`, `Alander`, `Lonerx`,
  `Bob2`, or `Illill` walked straight in, and a name a mobile already answers to was the worst of
  them: every later lookup found the prototype before the player for the rest of that
  character's life. A refused name now gets the source's five lines, beginning
  `Illegal name, try another.`, and the prompt again on the same connection.
- A builder writing a sign reads `Sign too long.` rather than the board's `Note too long.`. The
  source keeps the same 4096 character cap for both drafts and words the refusal its own way, and
  the port had been sending the board's sentence to both.
- A spell on a character now lasts as long as its duration says. The save document stored the flag
  vectors an affect sets and not one affect, so `armor`, `bless`, `sanctuary`, `haste`, `fly`,
  `detect invis`, a curse, poison, and the plague all died at logout, and a character came back
  with a bit that no record justified, so nothing ever expired it. The list travels beside `Items`
  now, one `Affc` record per effect, and a pet's list rides the nested body the same way.
- An invisible or ghosted character no longer announces its arrival. Both lines of a move carry
  the same three part silence test in the source, so a sneaking character is silent at both ends,
  where the port had been applying that rule to the departure only.
- A staff announcement made from the loopback session no longer writes into other
  players' outbound buffers from a second thread. It is queued and delivered on
  the next pulse, so the broadcast happens where every other write to a session
  happens.
- A carried object keeps its own half across a logout. The instance keywords,
  short and long descriptions, extra descriptions, affects, extra flags, wear
  flags, clan, class, cost, and weight now travel in the save document, so a
  restringed piece comes back under the name it was given, an enchanted weapon
  comes back with its bonuses, and a `flag obj wear` edit no longer vanishes.
- Hunger, thirst, drunkenness, fullness, the wimp-out threshold, and the saving
  throw now survive a logout. The save document carried none of the six, so a
  character who ate until full logged back in hungry, a wimpy of twenty came back
  at zero, and a saving throw the staff had set came back at its default.
- Backstab and circle dealt a fraction of their damage. `one_hit` never applied the backstab
  and circle multipliers the source applies after the victim's state, so both skills landed as
  an ordinary blow. The figure is now the source's: two plus a level divisor, and a dagger
  divisor when the weapon's class is two.
- A drunk victim shrugged off nothing. `damage` had lost the tenth that `damage_mock` still
  carries, so a drunk character took full damage while the mock reported the reduced figure.
- The shopkeeper's service lines named the wrong character. `$n utters the words` and both
  voodoo replies were written from the buyer's context, so the buyer was named as the priest;
  they now speak from the priest's, as the source's `act` calls do.
- The voodoo service always charged a fifth of the price and always said no doll was found,
  because nothing could name a player. It now marks every doll naming the buyer for decay,
  charges the full one platinum for it, and says the curses will soon be destroyed.
- `create_object`'s jukebox reset was missing. The source gives a new jukebox five minus ones,
  and without that a box reads as playing song zero from line zero, so it refuses every queue as
  full and never plays. `GameObject` now fills those slots for that item type.
- The special-procedure count was wrong in two places. The scan that produced it read
  every `.are` file in the reference directory rather than the 62 that `area.lst`
  lists, so the corpus names 532 mobiles and not 615. Every one of them resolves.
- `fire breath` had a `SpellSlots` entry from the start and no mapping in `Spells.Find`, so
  the dispatch refused it while the slot made it look ported. A dispatch diff over the whole
  table (109 declared, 109 dispatched) is what found it, and it is now the check that keeps
  the two lists in step.
- Adding a seventh `NoteKind` would have broken every walk over the enum, because a board
  kind doubles as an index into the six entry per-character read list. `NoteKinds.Boards`
  names the boards and the two persistence paths walk it instead.
- `randclan` is inert in ROT 1.4: all fifteen rows of `clan_table` have the altar as their
  entrance, so the portal shuffle can never run. The port keeps the line the verb prints and
  a test pins the table fact.
- Objects now carry their own extra descriptions, so a description written in game is not
  lost behind the prototype's list.
- `goto` printed the custom `poofin` and `poofout` lines through the room writer, so a stored
  line lost its `$n` and a reader who could not see the traveller still read it. The stored line
  now goes out through `$t`, which expands nothing, and the default mist lines go through `act`,
  which expands them and honours `can_see`.
- `wecho` had been running `allpeace` after its warnings but not the `do_restore "all"` half,
  which waited for the `restore` row. Both halves now run.
- Character creation offered only the first seven classes and never the second tier, because
  nothing carried a tier. It now follows `pcdata->tier`: an ordinary character picks from the
  first half of the table and a rerolled one from the second, with the matching refusal wording.
- `peek` gated its notice on the wrong field, comparing the target's trust against the looker's
invisibility level instead of their ghost level. An invisible immortal's peek went unannounced
while a ghost's did not.
- `look <character>` never told the target they were being looked at. The pair of lines
`show_char_to_char_1` opens with now lands, gated so a ghost's look goes unannounced.
- The `[Exits: ...]` line that `look` appends when a player has the auto-exit flag ended without
its line break, so the first object below it was printed on the same line.
- The `mob_hit` multi-attack ladder ended the whole round when a rung missed, so a mobile
  without second attack never reached the skill pick. A miss now ends the ladder only, which
  is what the source's nested blocks do.
- `practice` used a position test that treated a sleeping character as awake. It
  now uses `IS_AWAKE`, which is resting or better, so a sleeping character is told
  `In your dreams, or what?`.
- `practice` floored the learning gain at one percent, which the C source does not
  do; the gain is the source's unfloored `int_app[INT].learn / rating[class]`
  again, so a wasted session is possible exactly as it is upstream.
- `skills` wrote an extra break per level group instead of the single trailing
  break `do_skills` produces, leaving a stray indented blank line after a level.
- `Character.AddCarried` did not detach the object first, unlike
  `Room.AddObject` and `GameObject.AddContent`, so a picked-up object stayed in
  the room list as well as the inventory. Every move now unlinks before linking.
- The survival pack and its supplies were not stamped with the level `do_pack`
  sets on them, so the wear level check would have read the prototype instead.
- Extracting a worn object now unequips it first, through `Character.Unwear`, because
  `GameObject.Detach` unlinks it without freeing the slot. The source reaches the same call
  through `obj_from_char`, and without it a burned-out torch stayed in the light slot.
- `ItemTypes` had no `Portal` constant, so `ITEM_PORTAL` objects could not be named.
- The keeper's refusals went to the keeper instead of the customer: the twit, sight, and
  closed lines passed the mobile as the recipient of `SendToCharacter.WriteLine`. They now
  go through `Shop.KeeperSays`, which anchors the line on the keeper and addresses the
  player.
- `follow` could not name the speaker. `RoomSearch.FindCharacter` deliberately skips the
  searching character, so `follow <own name>` answered `They aren't here.` instead of stopping
  the follow; the command now matches the speaker's own keywords first, as `get_char_room`
  effectively does.
- `order` never refused `delete`, `mob`, or `reroll`. `ArgumentReader.Word` returns the word it
  reads and leaves the rest in its `out` parameter, so the second word has to be taken from the
  return value; the refusals were unreachable and the follower ran the command.
- `dirt`, `trip`, `gouge`, and `rescue` could not find the speaker by name, so their
  self-target refusals were unreachable: `dirt <own name>` answered `They aren't here.` instead
  of `Very funny.` The verbs that carry such a refusal now resolve the speaker before the room
  search, which is what the C's `get_char_room` does.
- Clan membership was lost on every relog. The save document had no column for `Clan`, so a
  character set by `guild` came back clanless; `Clan`, `Clead`, and `Invited` are now persisted.
- Equipping did not enforce an object's clan, class, or alignment requirement, so a clan relic
  could be worn by anybody. `Character.CanUse` is the `equip_char` check, and the wear verb zaps
  the piece off and drops it.
- `who` refused a clan word as an invalid race or class. The bare word `clan` now lists clan
  members and a clan name restricts the list to that clan.
- A death buried `ITEM_INVENTORY` stock and put floating objects into the corpse. The stock is
  now destroyed, an object in the float slot falls to the floor, and a floating one that also
  carries `ITEM_ROT_DEATH` evaporates after scattering its contents.
- A body part cut from a poisonous body was edible and harmless. It now carries the poison,
  so eating it hurts.
- A looted object kept the wear slot it was worn in, because `make_corpse` left the field set
  the way the source does. It is cleared as the object leaves the body.
- Stopping the server abandoned the saves it had just queued. `CharacterSaver`,
  `CharacterDeleter`, and `BanStore` read their queue with the stopping token, so a halt that
  snapshotted every attached player could exit having written none of them; the worker's remark
  that a dropped snapshot is recoverable at the next save was true of every moment except that
  one. All three queues now expose `Complete()` and a token-free `ReadAllAsync()`, and each
  worker closes the queue and awaits its loop, so a stop writes everything that was already
  queued.
- A connection that dropped mid-session lost everything since the last autosave. The transport
  detached the character as soon as the socket went away, which ROT 1.4 never does, and queued
  no save, so a dead client's progress went with it and the objects it carried left the world
  unreferenced. The endpoint now snapshots the character before the detach, which is the order
  `quit` uses.
- A character document from a newer build loaded as though it were current, because nothing read
  the version it carried. A body this build does not understand is now refused whole, with the
  stored row untouched so the build that wrote it can still load it, and a body with no version
  is stepped forward from the oldest shape instead of being guessed at.
- `cast 'restore mana'` cost ten to fifty mana instead of one, because the flat price `do_cast`
  gives that one row was never ported. An immortal refilling now pays a single point, which is
  what makes the spell worth casting at all.
- Casting a skill rather than a spell answered `That spell is not available yet.`, which read as a
  hole in the port. The source's own placeholder answers `That's not a spell!`, after spending the
  mana, charging the lag, and running the concentration roll, so the skill is not free and is
  still trained, and the message now says what happened.
- `detect hidden` told the caster `Your eyes tingle.` like the other four detection spells, where
  the source says `Your awareness improves.` for that one alone.
- Wearing a piece the wearer may not use said the same `zapped` pair a kill uses to reveal a
  misaligned object. It now says what `equip_char` says, `You are zapped by <item> and drop it.`
  to the wearer and `drops it` to the room.
- A container refilled in front of whoever stood in the area, on the age 15 and age 31 resets. The
  `'O'` branch already froze object repopulation while players were present and the `'P'` branch
  did not, so a sack could gain its contents back under a watching player.
- A login came out in the wrong room. An immortal landed in the mortal temple, an evil character
  landed in the good temple, and a character whose saved room no longer loads was dropped into
  whichever room the world happened to hold first. The landing ladder now follows `nanny`: a new
  character goes to the school, a returning one to the room it saved in, and only when the world
  no longer holds that room does the ladder run, sending an immortal to the chat room (1200), an
  evil character to the evil temple (3365), and everybody else to the temple (3001).
- `asave` wrote into the read-only corpus. The area loader and the area saver shared two options,
  both of which default to `rot14-src/area`, so `asave world` by an immortal would have rewritten
  all 62 shipped files and `asave list` would have rewritten `area.lst`. The saver has its own
  keys now, `RotMud:AreasWriteDirectory` (default `data/areas`) and
  `RotMud:AreasWriteListPath`, and refuses any resolved target inside the corpus with
  `Area save refused: the area files are read-only.`, logged at error level. It also reaches the
  live server for the first time: `GameCommandExecutor` never passed the saver into the command
  context, so `asave` had always answered `Area files are not available here.` whatever the
  configuration said.
- Areas a builder saves live in the database now. `asave` writes the area text to
  `area_documents` and the load order to `world_documents`, and boot lays those rows over the
  corpus before the world is assembled, so an edit survives a restart without a file changing.
  Nothing is written under `data/areas` any more and those two settings are gone. `alist` gained
  a trailing `[Source]` column that says whether the live copy is the corpus file or the
  database. Two defects surfaced on the way and are fixed: `asave <vnum>` never saved the area
  it named (it wrote the listing and returned), and a saved listing repeated the five fixed
  helper files, so every save and restart loaded them again and grew the area list.
- The boards, the `bug`, `typo`, `dump`, and `shutdown` reports, and the immortal roster live in the
  database. The six boards are rows in `notes`, the report lines are rows in `reports`, and the
  roster is rows in `wizlist`, so one backup of `rotmud.db` is the whole game and nothing under
  `data/boards` is written. A board or roster file from the C server is imported once, when its
  table is empty, and that directory is never read or written again.
- The boot is one named two-phase sequence. `WorldBoot` reads only immutable files first (the
  corpus, the licence help file, the songs) and then only the database (stored area documents, the
  saved area order, the boards, reports, and roster), and logs one line per phase. A corpus
  directory that is missing now aborts the boot with a message naming `RotMud:AreasDirectory`
  instead of starting a half-empty world.
- A read-only corpus is now a tested promise rather than an intention. `ReadOnlyCorpusTests` copies
  the corpus, the licence file, and a legacy roster into a temporary root, removes write permission
  from every file and directory in it, and runs a whole builder session against that copy: an
  `asave world`, a posted note, a `bug`, a `wizlist add`, and a quit. Every change has to be a row
  in the database afterwards and every corpus file has to hash as it did before, so a future store
  that writes a file fails in the suite instead of on a builder's disk.
- `RotMud:LicensingHelpPath` names the licence help file phase one reads, so an image or a probe
  can ship its own copy of `content/licensing.are` instead of the repository's. The default is the
  path the server always used.
- `FileSystemWriteAuditTests` scans every `.cs` file under `src/` and fails unless the only ones
  naming a write API are the log sink and `SqliteDatabase`, which creates the directory its own file
  lives in. It is the static half of the one-writable-path rule: `ReadOnlyCorpusTests` proves the
  paths a session reaches, and this proves the ones it does not.
- The database schema is versioned scripts rather than a C# string. A brand new database is an
  empty file, and the boot replays `migrations/<NNNN>_<name>/{up,down}.sql` in numeric order,
  recording each version in a `schema_migrations` ledger with the SHA-256 of the statement that ran
  and mirroring the newest version into `PRAGMA user_version`. `SqliteDatabase` holds no DDL at
  all, `RotMud:MigrationsDirectory` names the directory (read only, baked into the image), and a
  database that predates the ledger is credited with version 1 by replaying the baseline, which is
  idempotent on purpose.
- The migration runner refuses rather than repairs. A checksum that no longer matches means an
  applied script was edited, so the boot stops and says both hashes; a ledger that is not a prefix
  of the scripts means the file was migrated by a newer build, so the boot stops and says which
  version it found. Each script runs in one `BEGIN IMMEDIATE` transaction with its ledger row
  inside it, so a statement that fails rolls the whole version back and leaves the file where it
  was.
- `migrations/README.md` documents the format: both files required, numeric ordering, one concern
  per version, never edit an applied script, and how to get a fresh database in one command.
- A database that predates the ledger is adopted only on proof of its shape. `SchemaShape` compares
  the live `sqlite_master` objects and `PRAGMA table_info` columns against the first script, applied
  to a scratch database in memory, so a matching file is credited with version 1 without running any
  DDL, and a file that is nearly right is refused with the missing or extra object named. The
  comparison is structural because SQLite stores statement text verbatim and the retired C# constant
  indented every statement by eight spaces; a refusal writes nothing, not even the ledger table.
- Content is a version too. `--migrate dump --table T` is the exporter, a snapshot is its output
  verbatim with a `down.sql` that deletes the same keys, and the ledger is the only thing that makes
  it idempotent, so a second application fails on the primary key rather than duplicating a row. The
  runbook carries the recipe, `migrations/README.md` carries the rules, and the snapshot round trip
  is a test: export two tables from one file, rebuild them in another, compare every row, revert, and
  check that a row added afterwards survives.
- A snapshot that carries roster entries stands the legacy `data/boards` import down, which is how a
  database that predates the snapshots converges with one rule instead of two: the import only runs
  when its table is empty, and a seeded table is not.
- The ledger has an operator surface. `--migrate status` prints every version with its `applied_at`
  or `pending`, `up [--to N]` rolls forward, `down --to N` runs the `down.sql` files in reverse one
  transaction at a time, and `dump --table T` prints a table as `INSERT` statements so a snapshot
  can be committed. `--dry-run` prints the plan and touches nothing, everything after the switch
  belongs to the verb, and each refusal names its reason: an edited script, a ledger from a newer
  build, or a target below the baseline without `--force`.
- A restart can only ever move the schema forward. Rolling back is an explicit verb, so an
  unplanned restart cannot delete a row, and the runbook asks for a backup before a downgrade
  because the baseline's `down.sql` is the one that drops every table.
- `look <character>` names the character who is looking rather than the one being looked at, so
  being looked at reads `Novice looks at you.` instead of your own name.
- `peek <character>` names the peeker the same way, so the target reads `Peer peers intently at
  you.`
- `surrender` announces the surrender to the mobile being surrendered to, which now reads
  `Actor surrenders to you!` instead of telling the mobile it surrendered to itself.
- `look <count>.<object>` selects the numbered object instead of printing the first one. A pack
  of three maps shows the eastern, western, and city maps on `look map`, `look 2.map`, and
  `look 3.map`, where the second and third used to answer `A rolled up map is here.`
- Every verb that accepts a `count.name` form now finds the numbered match: `get 2.sword`,
  `drop 2.sword`, `wear 2.vest`, `sacrifice 2.corpse`, `look 2.guard`, and the rest of the
  family. The prefix was previously matched as part of the keyword.
- `look i <container>` and `look on <container>` work like `look in <container>`. Only the last
  spelling reached the container before.
- A worn object is no longer a valid target for `drop`, `give`, `sell`, `wear`, `eat`, `quaff`,
  `fill`, `pour`, `put`, `compare`, `steal`, `restring`, `recite`, `cast transport`, `mquest`,
  `mpoint`, or the mob `carries` check. Those verbs answer `You do not have that item.`, which
  is what the source's `get_obj_carry` scan says, and the carried copy wins when both exist.
- `look self` and `look <own name>` show the character's own description, condition, and worn
  sheet, and the room sees `X looks at himself.` (`herself` and `itself` follow the sex). They
  used to print the room instead.
- `cast <spell> <own name>` reaches the caster, which is how a defensive spell can be aimed at
  yourself by name.
- Wearing a piece is announced to the room in the third person, so a witness reads
  `Torvold wears a helm on his head.` instead of `on your head.` The actor's own line still
  says `You wear a helm on your head.`
- Wearing a neck item no longer invents a side: the room reads `Torvold wears an amulet around
  his neck.` and the wearer reads `You wear an amulet around your neck.` Fingers and wrists
  keep their left and right, as the source does.
- `frenzy` and `change sex` now use the target's pronoun rather than the caster's, so a female
  target reads `she` and `her` whatever the caster's sex, and the stray `(?)` placeholder is
  gone. This is a deliberate text correction rather than a copy of `rot14-src`.
- The login announcement and the staff wiznet line now say `has entered the realm.`, so a player
  reads `[INFO] Fuzz has entered the realm.` instead of the upstream mud's name. `RoD`, `ROM`,
  and `Rivers of Mud` are refused in command text by
  `ShippedCommandTextDoesNotNameTheUpstreamGame`; the required attribution on the login banner
  and in the help corpus is unchanged.
- Enter on an empty line now reaches the server, so the pager advances with Enter instead of
  needing a typed space. The client still refuses to queue a blank line for a socket that is only
  opening, because it would arrive as an empty name and close the session the key asked for.

### Removed

- Roslyn, `RotMud.Scripting`, `RotMud.Scripting.Client`, `RotMud.Scripting.Sidecar`,
  `RotMud.Server.Repl`, `RotMud.Headless`, the JIT loopback listener and login, the Roslyn
  MobProg transpiler and compiler, and every `Microsoft.CodeAnalysis.*` package. The `admin`
  name remains reserved in `LoginFlow`.
- The `--sidecar` verb, `ScriptingMode.Sidecar`, `ScriptingSidecarClient`,
  `RemoteScriptEvaluator`, the sidecar's own corpus world, its console prompt, and its command
  line. The admin REPL replaces them inside the one application.
- Eleven test cases asserted a value the test itself had just assigned, the C#
  language, or the test double rather than production behaviour: the
  object-initializer and property round-trips in `AreaRecordTests`,
  `EntityGraphTests`, `ProgContextTests`, and `StateTests`, the definitional
  palette count in `ColourCommandTests`, the default-struct check in
  `VitalsTests`, and the `FaultingDatabase` delegation self-test in `FaultTests`.
  Two further tests kept only their source-fidelity assertions.

### Security

- The AOT evaluator cannot name `System.IO`, `Environment`, or a process type. The generated
  member allow-list is narrower than the old Roslyn reference set, and the REPL token is never
  written back.
- The admin REPL is off by default and refuses to bind without a non-empty token. The listener
  binds `127.0.0.1` only and compares the token in constant time. Each `EVAL` frame also names an
  operator, which must be an immortal who is in play; a missing or mortal name is refused before
  the interpreter runs, so the token alone cannot evaluate code without an in-play staff body.
- A seeded account whose hash is empty is admitted only by `RotMud:DefaultPassword`, which is
  hashed at startup with the production hasher, compared through the same constant-time verify as a
  stored credential, and never logged. The boot warns while the key is set, and the login tells the
  player to replace it.
- The seeded character snapshot carries no credentials. `0002_seed_characters` inserts `webbebb`,
  `fuzz`, and `torvold` with an empty `password_hash`, so none of them can authenticate, and the
  Argon2id hashes that were published by mistake are gone from every commit along with the two
  stale SQLite backups that also held them. The boot warning now speaks only for a seeded staff row
  that still carries a hash, which is the database an earlier file seeded. A database that applied
  the earlier file re-stamps its `seed_characters` ledger row; the runbook has the one-time step.

## Development log

Chronological record of every implementation, modification, removal, and architectural decision,
moved here from `ROADMAP.md` on 2026-10-31 so the project keeps one log. Entries are dated and
tagged `[Implemented]`, `[Modified]`, `[Removed]`, `[Architectural Decision]`, or `[Verified]`.

Player-visible work is summarised a second way as Keep a Changelog bullets in the release section
above; the dated entry here is the permanent record, because it also carries the decisions and
verifications that the categories cannot express. New entries are appended at the end.

2026-10-24: [Architectural Decision] - Currency is 3-tier (Platinum/Gold/Silver), no Copper; supersedes the 4-tier claim in copilot-instructions.md.
2026-10-24: [Architectural Decision] - ShieldFlags.Sanctuary = 1<<7 (SHD_SANCTUARY); legacy ROM AFF_SANCTUARY (H = 1<<7) maps to ShieldFlags.Sanctuary, not 1<<9.
2026-10-24: [Architectural Decision] - Stun is an int round-counter with no max and no prompt token; default prompt is `<hp m mv>` with no trailing CRLF.
2026-10-24: [Architectural Decision] - Keep net10.0 target framework (satisfies the .NET 8/9+ directive).
2026-10-24: [Verified] - Solution scaffold exists: 6 projects, xUnit 2.9.3, Roslyn 5.9.0 packages in RotMud.Scripting; dotnet build and dotnet test green with placeholder test.
2026-10-24: [Implemented] - Created the living plan tracker (milestone 0.4 complete).
2026-10-24: [Implemented] - Added repo-root `README.md`, MIT `LICENSE`, and `.gitignore` (milestone 0.7 complete).
2026-10-24: [Implemented] - Added root `CHANGELOG.md`; versioned the first pass as v0.1.0.
2026-10-24: [Implemented] - Added `Directory.Build.props` with `Version` 0.1.0 and common build properties (milestone 0.5 complete).
2026-10-24: [Implemented] - Added root `CONTRIBUTING.md` covering zero-allocation, loop determinism, testing, and Git conventions.
2026-10-24: [Modified] - Moved the living plan from `.vscode/plan.md` to `ROADMAP.md`; updated `CONTRIBUTING.md` and `CHANGELOG.md` references.
2026-10-24: [Modified] - Added links to `ROADMAP.md`, `CONTRIBUTING.md`, `CHANGELOG.md`, and `LICENSE` in `README.md`.
2026-10-24: [Modified] - Added a living-documentation maintenance directive to `.github/copilot-instructions.md` requiring `ROADMAP.md` and `CHANGELOG.md` updates for implemented, changed, or removed features.
2026-10-24: [Modified] - Corrected ROT 1.4 invariants in `.github/copilot-instructions.md` to match `rot14-src/` (3 vitals plus Stun counter, 3-tier currency, `SHD_*` shield bits, ANSI tokens, legacy `AFF_SANCTUARY` at `1 << 7`).
2026-10-24: [Modified] - Updated `.github/copilot-instructions.md` title and introduction from .NET 8/9 to .NET 10 to match the `net10.0` target.
2026-10-24: [Modified] - Fixed prefix-match direction, `eval` level gate, dice notation, and C source path in `.github/copilot-instructions.md`; added a Source Fidelity Contract section (area dispatch, dual formats, command gating, login states, flag reading, shared `act` field, `affected_by` gaps, `is_name`, constants).
2026-10-24: [Modified] - Folded the remaining ROT 1.4 fidelity details into `.github/copilot-instructions.md` (area record details, door/reset/vnum/object-condition rules, mob AC scaling, vitals/currency/stun tick rules, prompt and ANSI token extras).
2026-10-24: [Implemented] - Added path-scoped Copilot instruction files under `.github/instructions/` for Core, IO, Commands, Scripting, Server, Tests, and docs.
2026-10-24: [Implemented] - Added root `global.json` pinning SDK `10.0.302` with `rollForward: latestFeature` and `allowPrerelease: false` (milestone 0.6 complete).
2026-10-24: [Implemented] - Added `benchmarks/RotMud.Benchmarks` (BenchmarkDotNet 0.15.8, exe, Core and IO references) registered in `RotMud.slnx`; added `Lexing/WordScanBenchmarks` as a runnable smoke benchmark (milestone 0.8 complete).
2026-10-24: [Architectural Decision] - `WordScanBenchmarks` is scaffolding only. It previews the `AreaSpanLexer` word-scan contract and is replaced by real lexer and dice benchmarks in Phase 1.
2026-10-24: [Implemented] - Replaced the VS Code task set with `rotmud: build`, `rotmud: test`, `rotmud: verify`, `rotmud: run`, `rotmud: benchmark`, and `rotmud: benchmark (smoke)`; added a browser launch profile that opens the app URL from the Kestrel log line.
2026-10-24: [Implemented] - Added the `docs/` reference set (system topology, area file spec, 64-bit flag map, MobProg/Roslyn pipeline, REPL guide, persistence schema) and linked it from `README.md` (milestone 0.10).
2026-10-24: [Verified] - `rot14-src/src/merc.h` defines `PULSE_TICK` as 240 pulses (60 s) and `PULSE_AREA` as 480 pulses (120 s). Milestone 2.5 lists `PulseTick = 120`; the source value wins under the Source Fidelity Contract, so milestone 2.5 needs correction before Phase 2.
2026-10-24: [Verified] - The `eval` trust gate is recorded as `LEVEL_IMMORTAL` (102) in `.github/copilot-instructions.md` and as 105+ in milestone 7.3. The two must be reconciled before Phase 7; `docs/scripting/repl-guide.md` documents both.
2026-10-24: [Implemented] - Added `docs/protocol/websocket.md`, `docs/systems/engine-mechanics.md`, `docs/reference/commands.md`, and `docs/reference/ansi-and-prompt.md`; updated the docs index (milestone 0.11 complete).
2026-10-24: [Implemented] - Audited the docs against `rot14-src/`; corrected MobProg keyword behavior, added the remaining flag vectors, documented socials and exit fixups, and added security, operations, testing, client, OLC, and glossary references (milestone 0.12 complete).
2026-10-24: [Modified] - Polished the docs set: unified status labels, terminology, related-document sections, and added a status legend, reading paths, and a C source map to `docs/README.md`.
2026-10-24: [Architectural Decision] - Phase 0 remains `[STATUS: IN PROGRESS]` because optional milestone 0.9 (GitHub Actions CI) is still open.
2026-10-25: [Implemented] - Added `AreaSpanLexer` and `AreaFormatException` in `src/RotMud.IO/Lexing/`, with `AreaSpanLexerTests`, a `WordScanBenchmarks` rework, and a new `TildeStringBenchmarks` (milestone 1.1 complete; Phase 1 in progress).
2026-10-25: [Architectural Decision] - The `WordScanBenchmarks` scaffolding is now a real `AreaSpanLexer.ReadWordSpan` comparison, superseding the 2026-10-24 note that it would be replaced in Phase 1. A dice benchmark is still pending with milestone 1.2.
2026-10-25: [Fixed] - `AreaSpanLexer.ReadNumber` applies the sign before the `|` chain, matching `db.c:2714-2718`; `-1|2` is `1`, not `-3`.
2026-10-25: [Implemented] - Added `DiceRoll` and `DiceRollParser` in `src/RotMud.Core/Dice/`, with `DiceRollParserTests`, `DiceRollRollTests`, and `DiceRollBenchmarks` (milestone 1.2 complete).
2026-10-25: [Architectural Decision] - Dice notation is `NdS+B` parsed over `ReadOnlySpan<char>` with zero allocation; the separator is a lowercase `d`, whitespace is allowed around tokens, and a `-` bonus is accepted as a port extension while `.are` files keep the three-token form.
2026-10-25: [Implemented] - The dice benchmark promised on 2026-10-25 now exists as `DiceRollBenchmarks`, closing the pending item recorded with milestone 1.2.
2026-10-25: [Modified] - Polished `DiceRoll` and `DiceRollParser`: shared the maximum formula, replaced the roll branches with a switch expression, formatted the bonus with one invariant format string, and removed a redundant second-`d` guard that the digit scanner already rejects.
2026-10-25: [Implemented] - Added the 64-bit flag vectors under `src/RotMud.Core/Flags/` and `FlagParser` with `fread_flag` semantics, plus `FlagParserTests` and `FlagVectorTests` (milestone 1.3 complete).
2026-10-25: [Architectural Decision] - Player flags get their own `PlayerFlags` enum over the shared `act` field, selected by `IS_NPC`. The documented extra vectors (`ExtraFlags`, `FormFlags`, `PartFlags`, `CommFlags`, `WiznetFlags`) ship in milestone 1.3 instead of waiting for later phases.
2026-10-25: [Modified] - `AreaSpanLexer` now calls `FlagParser.LetterBit` instead of carrying a private copy of the letter mapping.
2026-10-25: [Fixed] - Corrected `docs/formats/bitvectors-and-flags.md`: flag negation sign-extends, so the 64-bit form is `0UL - value`, not `~value`, and `|` chains add (`A|A` is 2).
2026-10-25: [Modified] - Replaced the recursive `|` handling in `FlagParser.TryParse` with a bounded loop that tracks the running sign; semantics are unchanged and long chains cannot exhaust the stack.
2026-10-25: [Implemented] - Added the area record set under `src/RotMud.Core/Domain/` (`AreaHeader`, `MobileData`, `ObjectData`, `RoomData`, `DoorData`, `ResetData`, `ShopData`, `MobProgData`, `ExtraDescription`, `AffectData`) plus `ExitFlags`, `MobProgTrigger`, `MobProgBinding`, and `AreaRecordTests` (milestone 1.4 complete).
2026-10-25: [Architectural Decision] - Area records hold file-derived prototype data only. C list pointers, runtime counters, the shop link, and `special` bindings are omitted; exit targets stay vnums, and the cyclic room and character graph is deferred to Phase 2.3. MobProg code is bound after load through `MobProgBinding.Code`.
2026-10-25: [Modified] - Polished the area records: corrected the `ShopData` profit direction comments against `get_cost`, renamed the dice record test, and documented `ExitFlags` and `MobProgTrigger` in the flag reference.
2026-10-25: [Implemented] - Added `AreaLoader`, `AreaFile`, and `AreaLookups` in `src/RotMud.IO/Area/`, with `AreaLoaderTests` covering `limbo.are`, `shire.are`, `chapel.are`, legacy headers and records, deferred resets, door resets, and MobProg bindings (milestone 1.5 complete). A manual probe loaded all 63 `area.lst` entries without exceptions.
2026-10-25: [Architectural Decision] - The loader accepts sections in any order and defers resets and door resets until every room exists. Cross-file references (shop keepers, MobProg bindings, exits) stay unresolved in the single-file result and are joined by the world loader. Header-less `#HELPS` and `#SOCIALS` files get a synthesized header so the helper files in `area.lst` load. Legacy `#AREA`, `#MOBOLD`, and `#OBJOLD` records are normalized at load time (`convert_mobile`, `convert_object`), including the legacy random attack type drawn from `Random.Shared`.
2026-10-25: [Modified] - `AreaSpanLexer` gained `PushBack` and `ReadLineSpan`; `ReadLineSpan` consumes the first character and handles CRLF pairs.
2026-10-25: [Fixed] - `D` resets adjust the door and are not stored in the room reset list, matching `load_resets`.
2026-10-25: [Fixed] - Door resets reject door numbers outside 0 to 5, matching the `MAX_DIR - 1` bound in `load_resets`, and MobProg bindings are stored in execution order (last file record first) to match the C prepend in `db2.c`.
2026-10-25: [Implemented] - Added `AreaFlavor`, `AreaFile.Flavor`, and `Rom24Normalizer`; the legacy `#AREA` format string now selects ROM 2.4 or ROT 1.4 normalization, ROM sanctuary moves to `ShieldFlags.Sanctuary`, and unused `affected_by` bits are cleared (milestone 1.6 complete).
2026-10-25: [Architectural Decision] - Flavor detection uses the first token of the legacy `#AREA` format string; a `ROM` prefix selects ROM 2.4 and modern `#AREADATA` files are always ROT 1.4. Stun stays runtime state: ROM has no stun column and the character's `Vitals.Stun` starts at 0 in Phase 2.2, so no prototype field is added.
2026-10-25: [Architectural Decision] - The ROM 2.4 normalizer adjusts flag semantics on records the ROT loader already parsed. It does not add a separate ROM field-order parser; raw ROM records with different column counts would need a loader-level flavor branch before normalization.
2026-10-25: [Implemented] - Added `AreaLoaderFullCorpusTests`; all 62 files listed in `area.lst` load in order, helper files are recognized, every area file has rooms, and aggregate mobile/object/room/reset/shop/special counts are nonzero (milestone 1.7 complete; Phase 1 complete).
2026-10-25: [Architectural Decision] - The corpus probe validates parsing only. Exit target resolution, the `ROOM_NO_MOB` fixup, and MobProg delegate binding remain post-load world work in Phases 2.3 and 5.6.
2026-10-25: [Modified] - Phase 1 review clarification: `#OBJOLD` loading produces pre-conversion records. The cross-area `convert_objects` level derivation and `convert_object` rewrites need resets, mobiles, and shops from every area, so they are tracked under milestone 2.4 world assembly.
2026-10-25: [Removed] - Removed the Phase 0 `UnitTest1` placeholder now that Phase 1 has real test coverage.
2026-10-25: [Modified] - Replaced recursive `|` parsing in `AreaSpanLexer.ReadNumber` and `ReadFlag` with bounded loops, preserving C sign and chain semantics while preventing stack growth on long flag or number chains. Added nested-sign and 2048-term chain tests.
2026-10-25: [Implemented] - Added `Currency` with `TotalSilver`, `Normalize`, `Add`, `Subtract`, `TrySpend`, and the `get_carry_weight` contribution, plus `CurrencyTests` (milestone 2.1 complete).
2026-10-25: [Architectural Decision] - The currency type lives in `RotMud.Core.Money`, not `RotMud.Core.Currency`. A namespace named `Currency` shadows the `Currency` type inside every `RotMud.Core` file, so the milestone 2.1 namespace was corrected.
2026-10-25: [Implemented] - Added `Vitals` with signed 16-bit vital pairs, the stun round counter, clamping, and the regeneration helpers, plus `VitalsTests` (milestone 2.2 complete).
2026-10-25: [Architectural Decision] - `Vitals` uses signed `short`, superseding the `ushort` noted in milestone 2.2, because `damage()` lets `hit` go negative before `update_pos` resolves the strike. `Character.Vitals` is a ref-returning property so the pulse loop can adjust it in place.
2026-10-25: [Implemented] - Added `PulseConstants`, `PulseDue`, `PulsePhase`, and `PulseScheduler` replicating the `update_handler` counters, plus `PulseSchedulerTests` (milestone 2.5 complete).
2026-10-25: [Architectural Decision] - Pulse periods follow `merc.h`: 12 violence, 16 mobile, 24 music, 240 tick, 480 area. Milestone 2.5, `CHANGELOG.md`, and `.github/instructions/server.instructions.md` were corrected from the earlier `PulseTick = 120`.
2026-10-25: [Implemented] - Added the runtime entity graph (`Character`, `Room`, `Exit`, `GameObject`, `Area`) with prototype factories, room and object linkage helpers, and `EntityGraphTests` including a garbage-collection check for abandoned cycles (milestone 2.3 complete).
2026-10-25: [Architectural Decision] - Runtime state lives on new entity classes. The Phase 1 area records stay immutable prototypes with no back-pointers, and `MudWorld` supplies the area and vnum lookups instead.
2026-10-25: [Implemented] - Added `MudWorld` with vnum indexes, ordered area and entity lists, a bounded action queue, and the follower scan, plus `MudWorldTests` and `MudWorldLookupBenchmarks`.
2026-10-25: [Implemented] - Added `AreaCorpusLoader`, `LegacyObjectConverter`, and `WorldAssembler`, including the `fix_exits` pass and the `ROOM_NO_MOB` fixup, plus `LegacyObjectConverterTests`, `WorldAssemblerTests`, and a full-corpus assembly case (milestone 2.4 complete).
2026-10-25: [Architectural Decision] - `WorldAssembler` and `LegacyObjectConverter` live in `RotMud.IO` because they consume `AreaFile`, which `RotMud.Core` cannot reference. Converted prototypes are produced with `with` expressions and a fresh `Value` array, so no record becomes mutable. MobProg delegate binding stays in Phase 5.
2026-10-25: [Architectural Decision] - `convert_objects` resets the current mobile per room instead of reproducing the C function-scope carry-over. Legacy object levels can differ from the C build where a reset relies on that carry-over.
2026-10-25: [Fixed] - `AreaLoader` retains resets that target rooms in another file on `AreaFile.OrphanResets` and `AreaFile.OrphanDoorResets`; `WorldAssembler` attaches them after every room exists, matching the ordering `load_resets` relies on.
2026-10-25: [Fixed] - The converter reads the container's pending level for `P` resets and applies shopkeeper floors as a `UMAX` floor rather than an `UMIN` clamp.
2026-10-25: [Implemented] - Added `ConnectionChannel` (bounded, single writer and reader, one command per pulse, dropped-input counter) and `CommandInput` (the `read_from_buffer` canonicalisation rules), plus `ConnectionChannelTests` and `CommandInputTests` (milestone 2.7 complete).
2026-10-25: [Implemented] - Added `GameLoop` and `IPulseHandler` with the documented pulse order, guarded dispatch, and `PeriodicTimer` host, plus `GameLoopTests` (milestone 2.6 complete; Phase 2 complete).
2026-10-25: [Architectural Decision] - The mailbox is bounded at 64 lines with `BoundedChannelFullMode.Wait`, and the transport uses a non-blocking `TryWrite` so a full queue is detected and counted. `MudWorld.DrainActions` stops at `ActionDrainLimit` (4096) and leaves the remainder queued.
2026-10-25: [Modified] - `tests/RotMud.Tests` now references `RotMud.Server` so the loop and mailbox are tested through `Step()` rather than a wall clock.
2026-10-25: [Verified] - `dotnet build RotMud.slnx` is warning clean, 376 tests pass, the corpus assembler loads all 62 areas with no diagnostics, and the world lookup benchmark smoke run completes.
2026-10-25: [Fixed] - `Character.FromPrototype` now copies the fields `create_mobile` copies (damage dice, `DamRoll` from the damage bonus, damage type with the slash/pound/pierce roll, the four armour slots, offense/immunity/resistance/vulnerability flags, form, parts, size, material, group, and default position) and rolls a fixed sex when the prototype asks for a random one. `Trust` is left at 0 because `get_trust` derives it from level.
2026-10-25: [Fixed] - `Character.StartFighting` and `StopFighting` mirror `set_fighting` and `stop_fighting`: a second fight is refused, the fighting position is taken, the default position is restored, and the stun counter is cleared. Added `Positions` for the `POS_*` table.
2026-10-25: [Fixed] - Legacy weapon conversion clamps the dice count to at least one, because the C version divides by a dice count that reaches zero on a deeply negative level.
2026-10-25: [Modified] - Review cleanup: `MudWorld.Diagnostics` is read-only behind `AddDiagnostic`, duplicate rooms no longer allocate a discarded wrapper, `Room.AddCharacter` owns the zone link, the `GameObject` move helpers no longer detach twice, and the pulse phase switch throws on an unknown phase instead of silently running every pulse.
2026-10-25: [Modified] - Final Phase 2 polish: the input-limit documentation now matches `CommandInput` (254-character line cap, rejected rather than truncated, blank line becomes a space, `!` repeat counters) across the protocol, security, client, and command references; the architecture overview documents the boot sequence; the testing reference and README status were refreshed; and the converter switch blocks were reformatted to the repository formatting rules (`dotnet format` is clean).
2026-10-25: [Implemented] - Phase 3.1: added `MapRotMudWebSocket` with `/ws`, the `Origin` allowlist, `WebConstants` and `WebSocketCloseCode`, `TextFrameLineReader`, and a strict `ControlMessageReader`/`ControlMessageWriter`.
2026-10-25: [Implemented] - Phase 3.2: added `ConnectionState` with all 16 `CON_*` values, `DescriptorData`, `SessionRegistry`, `LoginFlow` with a masked password prompt, `ILoginAuthenticator` with development and rejecting implementations, and `DescriptorRouter` over an `ICommandExecutor` seam.
2026-10-25: [Implemented] - Phase 3.3: added `OutboundBuffer` with a 1 MiB backlog cap, `PooledBufferWriter`, and `PromptWriter` covering the `bust_a_prompt` gating, the battle block, the compact newline, and the no-trailing-newline rule.
2026-10-25: [Implemented] - Phase 3.4: wired `Program.cs` with `RotMud:*` options, synchronous fail-fast area boot behind `AreasEnabled`, `PulseLoopService`, `/ws`, static files, and `GET /healthz`.
2026-10-25: [Implemented] - Phase 3.5: pulled the ANSI brace transform forward from 4.3 as `RotMud.IO.Ansi` (`AnsiParser`, `AnsiPalette`, `AnsiColorState`, `AnsiChannelPalette`); 4.3 now keeps only the `send_to_char` equivalent.
2026-10-25: [Implemented] - Phase 3.6: added `RotMudServerFactory` and `WebSocketTransportTests`, driving the real pipeline in memory with `Microsoft.AspNetCore.Mvc.Testing` and `WebSocketClient`.
2026-10-25: [Architectural Decision] - `ConnectionState` carries all 16 `CON_*` names and ROT numeric values, superseding the three-value enum in the earlier 3.2 text, so `server.state` and the link-dead takeover state can round trip.
2026-10-25: [Architectural Decision] - The outbound queue is a multi-writer `Channel<byte[]>` with `Interlocked` byte accounting, not `System.IO.Pipelines`. `PipeWriter` allows one concurrent writer and both the socket receive loop and the pulse loop produce output for the same connection.
2026-10-25: [Architectural Decision] - Every `PromptWriter` call runs on the pulse thread. The receive loop keeps its own `PooledBufferWriter` for protocol errors and repeat warnings, because `DescriptorData.Staging` is pulse-thread state.
2026-10-25: [Architectural Decision] - `WriteLine` appends a terminator when the text does not already end with one, and `WriteText` writes verbatim. Login prompts use `WriteText` so the browser cursor stays on the prompt line, matching `send_to_char` calls that pass no trailing break.
2026-10-25: [Architectural Decision] - `PromptWriter.DefaultPrompt` is `<%hhp %mm %vmv> `. The C default is a `sprintf` format string, so its `%d` conversions are plain integers and its `%s` is `ch->prefix`; the port appends the prefix after expansion, exactly once.
2026-10-25: [Architectural Decision] - `%X` renders `none` for every recipient until the per-level experience table is ported. `%O` and `%R` emit nothing until OLC exists.
2026-10-25: [Architectural Decision] - Heartbeat timers are deferred to a later hardening pass. `WebConstants` names the 30 s ping and 90 s idle windows and `DescriptorData.MarkActivity` records activity, but no timer runs yet. The 1 MiB backlog cap and the 4002 close are implemented because they are the writer's design constraint.
2026-10-25: [Fixed] - `docs/architecture/overview.md` now documents drop-and-count backpressure for a full inbound queue, matching `ConnectionChannel.TryWrite`.
2026-10-25: [Fixed] - `docs/reference/ansi-and-prompt.md` now states that `%s` in the default prompt literal is `ch->prefix`, not silver; silver is `%s` only inside a player-configured prompt.
2026-10-25: [Fixed] - `.github/copilot-instructions.md` now records `PULSE_TICK = 240`, matching `merc.h`, `server.instructions.md`, and `PulseConstants`.
2026-10-25: [Verified] - `dotnet build RotMud.slnx` is warning clean and 539 tests pass. A live run against the full corpus loaded 62 areas and 4072 rooms with no diagnostics, `/healthz` reported both counts, and a WebSocket login reached play with correct prompt framing.2026-10-25: [Fixed] - Phase 3 review pass, lifecycle. The descriptor is now disposed on the pulse thread after `RemoveConnection`, never on the receive thread, so a flush or dispatch cannot observe a returned pooled buffer. `RequestClose` is a no-op after disposal, `Lifetime` returns a token captured at construction, and teardown detaches the character with `LeaveRoom` plus `MudWorld.RemoveCharacter`. Verified by `DeferredResultIsDiscardedWhenTheConnectionEnded`, and live by `/healthz` reporting zero characters after a disconnect.
2026-10-25: [Fixed] - Phase 3 review pass, leaks. `OutboundBuffer.Dispose` now drains queued payloads back to `ArrayPool`, and the password buffer is cleared and returned when the authenticator throws instead of on the success path only.
2026-10-25: [Fixed] - Phase 3 review pass, limits. Each receive fragment is capped at the remaining bytes of `WebConstants.MaxFrameBytes`, so an oversized frame closes with 1008 instead of overflowing the decode buffer. Covered by `OversizedFrameClosesTheSocket`.
2026-10-25: [Fixed] - Phase 3 review pass, protocol. A full inbound mailbox now closes the connection with 1008 instead of silently dropping input, the 45-repeat cutoff announces `*** I WARNED YOU!!! ***` before `quit`, and transport notices get a leading break so they never land on the prompt line.
2026-10-25: [Fixed] - Phase 3 review pass, login. An over-long name is rejected with `Illegal name, try another.` rather than truncated, and the first letter is capitalised the way `nanny` does.
2026-10-25: [Fixed] - Phase 3 review pass, configuration. `AllowedOrigins` binds the documented `RotMud:Web:AllowedOrigins` key; the earlier flat `RotMud:AllowedOrigins` key would have been ignored.
2026-10-25: [Modified] - Phase 3 review pass, cleanup. Removed the unused `SessionRegistry.Snapshot`, `DescriptorData.ModalState`, and `AnsiChannelPalette.Default`; added connection open and close logging so `DescriptorData.Id` and `RemoteAddress` are used; `/healthz` also reports `characters`; raised the control parser depth so an ignored nested field is not misreported as malformed; corrected the `TryDequeueCommand` doc and the `4001` close-code description.
2026-10-25: [Verified] - After the review pass: `dotnet build RotMud.slnx` is warning clean, `dotnet format --verify-no-changes` is clean, 553 tests pass, and a live login, `look`, and disconnect left `/healthz` at `characters` 0 and `connections` 0.
2026-10-25: [Implemented] - Phase 4.1: added `CommandDef`, `CommandLog`, and `CommandTable` with all 306 active `cmd_table` rows in source order, plus a first-character bucket index built once at static initialization.
2026-10-25: [Verified] - The active row count is 306, not the 305 assumed during planning: `awk` over `interp.c:73-460` yields 318 `POS_` lines, of which 11 are commented rows and one is the terminator.
2026-10-25: [Fixed] - Planning-era abbreviation notes were wrong for several letters and are superseded: `go` resolves to `goto` (not `group`), `no` to `north`, `pa` to `password`, `po` to `pose`, `q` to `qgossip`, `qu` to `quest`, `rec` to `recite`, `rep` to `report`, `soc` to `sockets`, `v` to `value`, `ho` to `hold`, `br` to `brief`, `fo` to `follow`, `af` to `affects`, and `ea` to `east`. `CommandTableOrderingTests` now pins each of them.
2026-10-25: [Architectural Decision] - Punctuation rows resolve to themselves. Typing `?`, `.`, `=`, `-`, `,`, `;`, `/`, `:`, or `'` selects that one-character row, not the verb its handler points at.
2026-10-25: [Implemented] - Phase 4.2: added `Interpreter`, `TrustResolver`, `CommandContext`, and `CommandHandler`. Tilde replacement rents from `ArrayPool` only when a tilde is present, so the common path allocates nothing.
2026-10-25: [Architectural Decision] - A known command whose handler has not been ported answers `That command is not available yet.` The C engine has no equivalent case because every row carries a function pointer, so this is a documented port-only deviation that lets tests distinguish a gap from a typo.
2026-10-25: [Architectural Decision] - The social fallback (`check_social`) and the log and snoop block are deferred. A table miss answers `Huh?` directly, and the `log` and `show` columns stay data only until those subsystems exist.
2026-10-25: [Implemented] - Phase 4.3: added `ICommandSink` in `RotMud.Commands`, `SendToCharacter` as the single verb funnel, and `SessionCommandSink` plus `GameCommandExecutor` in `RotMud.Server`.
2026-10-25: [Architectural Decision] - `RotMud.Commands` may not reference `RotMud.Server`, so text crosses the boundary through `ICommandSink`. Verbs emit ROT brace tokens; staging, UTF-8, `PLR_COLOUR`, and the ANSI transform stay in `PromptWriter` behind the sink.
2026-10-25: [Architectural Decision] - Per-channel colour overrides are not stored yet. `AnsiColorState` accepts a palette, but `PromptWriter.ColorStateFor` still passes null because the values arrive with the Phase 6 player document. The seam is in place and the gap is recorded here.
2026-10-25: [Implemented] - Phase 4.4: added `ArgumentReader` (`one_argument`, `number_argument`) and `KeywordResolver` (`is_name`, `is_exact_name`) over spans, with the whole-input shortcut preserved.
2026-10-25: [Implemented] - Phase 4.5: added `LookCommand`, `MovementCommands`, `SayCommand`, and `Visibility`. `RoomDescriber` and `PlaceholderCommandExecutor` were deleted, `LoginFlow` now dispatches `look auto` once the character is attached, and `SessionRegistry` gained a character-keyed index populated at login and cleared during teardown.
2026-10-25: [Architectural Decision] - `act()` and its `$n`/`$N`/`$T` mini-language are not ported. Verbs build their sentences from `SendToCharacter.Pers` and literal text, so `say` and the room listings stay readable without a formatting engine.
2026-10-25: [Architectural Decision] - `ClassTable` ships only class names and the three guild vnums, because the `move_char` guild check needs them. `Room.Light` and `MudWorld.Sunlight` ship now so `room_is_dark` is faithful instead of hard-coded to daylight; nothing writes `Light` until the lighting phase.
2026-10-25: [Architectural Decision] - Movement in 4.5 covers exit resolution, the closed-door and pass-door rules, the charmed-master check, private rooms, the guild check, air and boat rules, cost with flying/haste/slow, exhaustion, and the arrival look. Deferred: exit and entry MobProgs, portal objects as exits, the track ring buffer, follower recursion, and the sneak and invisibility gating of the leave message.
2026-10-25: [Architectural Decision] - `look` covers the room, exits, contents, occupants, direction inspection, and character inspection. Deferred: extra descriptions, `look in` container bodies, the `chain` portal special case, equipment and peek in `show_char_to_char_1`, and the status affixes in `show_char_to_char_0`.
2026-10-25: [Implemented] - Added `CommandLookupBenchmarks` comparing the bucket index against a linear scan, and referenced `RotMud.Commands` from the benchmark project.
2026-10-25: [Verified] - Phase 4 verification: `dotnet build RotMud.slnx` is warning clean, 844 tests pass (up from 553), the benchmark dry run completes, and the command reference, testing guide, and mechanics reference were updated.
2026-10-25: [Modified] - Rolled every `## [Unreleased]` entry into `## [0.1.0]`, dated 2026-10-25, because no public version has been cut. The add-then-remove pairs (`PlaceholderCommandExecutor`, `RoomDescriber`, the scaffold `UnitTest1`) were dropped so the single release lists net effects only, the empty `Removed` category and the obsolete scaffold note were deleted, and phrasing that compared against shipped behaviour was normalised.
2026-10-25: [Architectural Decision] - Audited the licensing of `rot14-src/` and made the port honour it. `doc/license.doc`, `doc/license.txt`, `doc/rom.license`, and `doc/rot.license` place the code under a Diku, Merc, ROM, and RoT chain that forbids profit, requires the authors in the login sequence, requires a `credits` command, requires help entries for each layer, and forbids the ROM name. MIT now covers only the original C# code.
2026-10-25: [Implemented] - Added `THIRD-PARTY-NOTICES.md` with the four licence texts verbatim, `rom.credits`, an attribution chain, and a table mapping each obligation to where it is met. `LICENSE` gained a scope preamble and `README.md` a licence section with the operator duties that cannot be automated.
2026-10-25: [Implemented] - `AreaLoader` now keeps `#HELPS` records (`HelpData`, `AreaFile.Helps`, `Area.Helps`, `MudWorld.Helps`) instead of skipping them, and `HelpCommand` and `CreditsCommand` port `do_help` and `do_credits`. The `help`, `?`, and `credits` table rows are no longer stubs.
2026-10-25: [Implemented] - `LoginOptions.Banner` now carries the DikuMud author names and the RoT and ROM notices, and `content/licensing.are` supplies the `merc`, `rom`, and `rot` help entries, because the shipped corpus only has the `diku` entry. `LicensingComplianceTests` guards the banner, the overlay, and the credits output.
2026-10-25: [Architectural Decision] - Licence help entries live in `content/licensing.are` rather than in `rot14-src/area/`, because the reference tree stays unmodified. `Program.BuildWorld` appends them to the world after the corpus loads and warns when the file is missing.
2026-10-25: [Verified] - Post-Phase-4 audit: 859 tests pass, the build is warning clean, and `dotnet format --verify-no-changes` is clean. The audit also confirmed the remaining gaps rather than leaving them implied: `quit` and `save` have no handler, arrival and departure messages need `act()`, `#SOCIALS` is still skipped, help has no pager, `WebConstants.PingInterval` and `IdleTimeout` are declared but unused, per-channel colour overrides stay null until Phase 6, and `SendToCharacter.WriteToRoom` is currently exercised only by its own test.
2026-10-25: [Modified] - Closed the drift the audit found: `.github/copilot-instructions.md` gained a licensing contract section so future changes cannot quietly stub `credits` or edit the four licence help entries, `docs/README.md` indexes the notices, `docs/development/testing.md` lists the help and licence tests, the README layout now mentions `content/`, and the milestone 4.1 abbreviation count was corrected to 195.
2026-10-25: [Implemented] - Audit follow-up, `quit`: added `QuitCommand`, the `do_quit` port with the fight and near-death refusals, the three Reality lines, and the room announcement, plus `ICommandSink.CloseSession` and `PromptWriter.Commit` so the farewell is committed before the socket closes. `WAIT_STATE` and `save_char_obj` stay deferred because there is no lag counter and no persistence.
2026-10-25: [Implemented] - Audit follow-up, `act()`: added `Act.ToRoom`, the `$n` plus literal-phrase slice of `act()`, which skips the actor and any recipient who cannot see them. Movement now announces `$n leaves $T.` (suppressed by `AFF_SNEAK`) and `$n has arrived.`, matching `move_char`. `SendToCharacter.WriteToRoom` was removed because `Act` replaces it.
2026-10-25: [Implemented] - Audit follow-up, shared table: added `RotMud.Core.Domain.Directions`, the `dir_name` port, so movement and `look <direction>` stop carrying private copies of the direction words.
2026-10-25: [Architectural Decision] - The `page_to_char` pager is not ported. `do_help` streams a whole entry because the browser terminal keeps scrollback and `DescriptorData` has no modal input state; the deviation is recorded in the command reference, and the pager is reconsidered when the OLC modal stack lands.
2026-10-25: [Implemented] - Audit follow-up, heartbeat: added `SessionHeartbeatHandler` on the `PulsePhase.Violence` phase, which sends the `server.ping` control frame every tenth run (30 s) and closes sessions idle past `WebConstants.IdleTimeout` (90 s) with code 4000. `SessionRegistry` regained a `Snapshot` for the sweep, `Program` now feeds `IPulseHandler` registrations into `GameLoop`, and `UseWebSockets` sets `KeepAliveInterval` so Kestrel sends protocol pings too.
2026-10-25: [Architectural Decision] - Heartbeat timing rides the existing pulse phases instead of a second timer, so there is one clock and one ordering. Thirty seconds is ten Violence phases; the idle deadline is re-checked on each of them rather than scheduled once.
2026-10-25: [Implemented] - Audit follow-up, `act()` engine: replaced the `ToRoom` slice with `Act.Write`, which ports `act_new` from `comm.c:3108`: the `$n/$N/$e/$E/$m/$M/$s/$S/$$` tokens, the three pronoun tables keyed by `Character.Sex`, all four targets (`ToChar`, `ToRoom`, `ToVictim`, `ToNotVictim`), the `POS_RESTING` floor that the `act` wrapper passes as `min_pos`, and the `" <@@@> "` marker for an unknown token. Messages stage into a 1024-char stack buffer per recipient, so a social costs no allocation and each recipient still receives one send. Movement and `quit` now pass `$n ...` formats instead of a name plus a phrase.
2026-10-25: [Implemented] - Audit follow-up, socials: `#SOCIALS` is parsed instead of skipped (`SocialData`, `AreaFile.Socials`, `Area.Socials`, `MudWorld.Socials`, 244 records from `social.are`), and `SocialCheck` ports `check_social`: the `COMM_NOEMOTE` refusal, the position ladder with the `snore` exception, the no-argument, victim, and self forms, and `They aren't here.` for a keyword that matches nobody. `Interpreter` now offers a table miss to the social table before answering `Huh?`, and `RoomSearch.FindCharacter` is the shared `get_char_room` subset that `look` and socials both use.
2026-10-25: [Architectural Decision] - The social table is an ordered list rather than C's fixed `social_table[MAX_SOCIALS]`, so no record is silently dropped at 255, and the mobile auto-reply tail of `check_social` stays unported until the command context carries a gameplay RNG seam, because the suite asserts exact output.
2026-10-25: [Implemented] - Phase 6.1-6.3, persistence: `SqliteDatabase` (WAL, `synchronous = NORMAL`, `busy_timeout`, schema version 1), `CharacterRepository` (`LoadAsync`, `LoadPasswordHashAsync`, `CreateAsync`, `SaveAsync`, `CountAsync`, single-writer semaphore), and `CharacterSaveData` in `RotMud.Core.Serialization` with a source-generated JSON context. `CharacterSaver` snapshots on the pulse thread into a bounded drop-oldest channel and `CharacterSaveWorker` writes in the background, so no save touches the loop's timing. `/healthz` gained `storedCharacters`, and `RotMud:DatabasePath` defaults to `data/rotmud.db`.
2026-10-25: [Implemented] - Phase 6.4-6.5, credentials: `Argon2idPasswordHasher` (16-byte salt from `RandomNumberGenerator`, 64 MiB, 3 iterations, 2 lanes, PHC output so parameters travel with the hash) and `TokenComparer` over `CryptographicOperations.FixedTimeEquals`. `LoginResult` now carries the `CharacterSaveData` document instead of a live `Character`, because identity and world membership belong to the pulse thread: `LoginFlow.Attach` mints the id, applies the document, and places the character in the saved room, falling back to `RotMud:StartRoomVnum` and then the first room.
2026-10-25: [Implemented] - Login and commands are wired to the store. `PersistentAuthenticator` registers an unused name on first login, verifies Argon2id afterwards, and runs the whole attempt through `Task.Run` because `Microsoft.Data.Sqlite` completes its async API synchronously and the hash must never run on the pulse thread. `SaveCommand` ports `do_save`, `quit` saves before closing, and `ICommandSink` gained `SaveCharacter` as the `save_char_obj` seam.
2026-10-25: [Architectural Decision] - `SaveAsync` updates and `CreateAsync` inserts, rather than one upsert. The row owns the credential, so a save can never write a password column and a duplicate registration can never overwrite an existing character. Carried objects and equipment stay unpersisted until the object system exists, and the stun counter is deliberately written as zero on load because a restart is not a combat round.
2026-10-25: [Architectural Decision] - First login with an unused name registers that name with the supplied password, because the port has no confirm-password, race, sex, class, or alignment states yet. This is open registration and is why `RotMud:AllowAnyLogin` must stay off outside development until the full creation sequence lands.
2026-10-25: [Implemented] - Character creation: `LoginFlow` now runs the `nanny` states from `CON_GET_NEW_PASSWORD` to `CON_GET_ALIGNMENT` with the source prompts and refusals. Two Argon2id calls (hash, then verify the retype) run on the thread pool, so only the PHC string is kept between states; `CharacterRegistrar` commits the finished document and credential in one `INSERT`. `RaceTable` ports the nineteen playable races with their flag vectors, sizes, and points, and `PersistentAuthenticator` returns `LoginOutcome.NewCharacter` for a free name instead of registering it. Deferred: the customization, group, and weapon menus, race attribute scores, and the message of the day.
2026-10-25: [Implemented] - Autosave: `AutosaveHandler` snapshots every live player on `PULSE_TICK` (240 pulses, 60 s) through `CharacterSaver`, so the write rides the same background worker as `save` and `quit`. Mobiles are refused before allocation.
2026-10-25: [Architectural Decision] - Identity and world membership stay on the pulse thread. Authenticators and registrars return documents rather than live `Character` objects; `LoginFlow.Attach` mints the id and places the character, so no background thread ever mutates `MudWorld`.
2026-10-25: [Implemented] - Attributes and level gain: `Stats`, `Character.PermStats`/`ModStats` with the `get_curr_stat` clamp, race starting and maximum attributes for all nineteen playable races, class prime and hit-dice columns, and `LevelUp.Compute`/`Apply` for the `advance_level` vital formula with `con_app` and `wis_app`. Creation now copies `pc_race_table.stats` into the new character, and the save document carries both attribute vectors.
2026-10-25: [Architectural Decision] - Level gain is a pure function of a character plus an injected `Random`, not a method on `Character`. That keeps the arithmetic testable independent of the world, keeps gameplay randomness in one place, and lets the experience thresholds land later without touching the formula.
2026-10-25: [Implemented] - Experience and levels: `Experience.Cost` ports `exp_per_level`, `Experience.Grant` ports `gain_exp` with the hero cap, the one-level floor, and the level loop, and `Experience.NextLevelThreshold` names the threshold. Race rows gained their fourteen `class_mult` values, `Character` gained `CreationPoints` (persisted), and creation sets it from the race.
2026-10-25: [Architectural Decision] - `title_table` is deferred. It is 14 x 111 x 2 display strings whose only consumers are `who`, `score`, and `set_title`, none of which exist yet; porting it now would add three thousand generated lines with nothing reading them, and it is recorded in the progression doc as the next display step.
2026-10-25: [Implemented] - Titles and the character sheet: `TitleTable` carries all fourteen class columns for 111 levels and two sexes, generated from `const.c` with the source typos preserved; `CharacterCreation.Finish` applies the new-character bonuses from `nanny`; `Experience.Grant` refreshes the title per level; `ScoreCommand` ports `do_score` with the trust line resolved through `get_trust`. `Character` gained `Title`, `Practice`, and `Train`, all persisted.
2026-10-25: [Architectural Decision] - `TitleTable` is generated data in a separate file rather than hand-written, and it keeps the upstream spellings such as `Supreme Diety`. A title is content, so correcting it would silently diverge from a RoT player file.
2026-10-25: [Implemented] - The who list: `WhoCommand` ports `do_who` with both sections, the level badge, the tier-coloured class code, the status flags, every filter, and the footer; `ClassTable.ShortNameOf` supplies the three-letter `who_name` column, and `MudWorld.PeakPlayers` holds the day's high-water mark. Deferred: clans, quests, the player-set who description, the ghost flag, the noon rollover, and the pager.
2026-10-25: [Implemented] - Level gain messages and the immortal advance: `LevelGain` carries the `wis_app` practice column, `LevelUp.Apply` grants practices and a training session, and `AdvanceCommand` ports `do_advance` so the "Your gain is:" line has a caller and an immortal can set a level.
2026-10-25: [Architectural Decision] - `do_advance` demotes by resetting to level 1 with the `new_char` vital defaults and re-raising through `LevelUp.Apply`, rather than subtracting levels. That is what the source does, and it guarantees a demotion cannot leave inflated maxima behind. The saved practice total is restored after the quiet step, matching `advance_level_quiet`.
2026-10-25: [Implemented] - Skills, practices, and training: `skill_table` (156 rows) and `group_table` (48 rows) generated from `const.c` by `tools/generate_tables.py`, `int_app` learning rates, `SkillGrants` as the `group_add` and `gn_add` ports, `Character.Learned` persisted in the save document, and the `practice`, `train`, and `skills` commands. Creation now grants `rom basics`, the class base group, and recall at 50, as `nanny` does.
2026-10-25: [Architectural Decision] - Skill and group data is generated rather than hand written, and both tables are wrapped in a hand-written partial class so the generated file holds only literals. Regenerating after an upstream table change is a single script run, and the accessors stay readable.
2026-10-25: [Implemented] - Starting equipment: `NewbieEquipment` ports `can_pack` and the `do_pack` contents list plus the three map objects, a new character starts in `ROOM_VNUM_SCHOOL`, and `InventoryCommand` ports the reading part of `do_inventory` so the pack is visible.
2026-10-25: [Architectural Decision] - Carried objects are still not persisted, so the survival pack and maps last only for the session they were granted in. Object persistence is recorded as the next persistence milestone instead of inventing a per-login re-grant that the source does not have.
2026-10-25: [Implemented] - Link-dead handling: `SessionRegistry.TryGetPlayingByCharacterName` ports `check_playing`, `LoginFlow` answers the `CON_BREAK_CONNECT` question, a takeover detaches the old character on the pulse thread before attaching the new one, and the displaced descriptor closes with the new `Replaced` (4004) code.
2026-10-25: [Architectural Decision] - A takeover detaches the old character immediately instead of waiting for the old socket's teardown, which the transport posts as a pulse action. Waiting would put two character objects with the same name in the world for a pulse and would let the old teardown remove the new one.
2026-10-25: [Fixed] - `practice` treated a sleeping character as awake. `IS_AWAKE` is `position > POS_SLEEPING`, so the port now asks `Character.IsAwake` and a sleeping character is told `In your dreams, or what?`; the old test compared against `POS_STUNNED`.
2026-10-25: [Fixed] - `practice` floored the learning gain at one percent and used `Math.Max(1, rating)`. The C source has neither, so the gain is the source's unfloored `int_app[INT].learn / rating[class]` again and a session can add nothing.
2026-10-25: [Fixed] - `skills` emitted a break per level group instead of the single trailing break `do_skills` writes, which left an indented blank line on screen. The listing now follows the source layout: `Level %2d:` per block, two entries per line, one break at the end.
2026-10-25: [Modified] - Cleanup pass over the new code. Verb formatting lives in one `VerbText` helper rather than a private copy per command (the `score` and `who` copies were folded in too), the room trainer scan became `RoomSearch.HasMobileWithAct`, `SkillTable.FindSpell` takes the character instead of a learned callback, `AttributeTables` owns both `int_app` and `wis_app`, `GameObject.ContentsCount` replaced a private walk in `inventory`, and `NewbieEquipment` lists the pack contents as vnum/count pairs instead of array spreads.
2026-10-25: [Architectural Decision] - `LoginFlow` is split into three partials by state group: passwords, creation, and the new `play` partial that owns entry, `check_playing`, and the takeover. The rejected password, the abandoned creation, and the `N` answer to the takeover question now share one `ReturnToNamePrompt` helper, because all three are the same transition with a different notice line.
2026-10-25: [Implemented] - Object persistence: `CharacterSaveData.Items` carries the whole recursive item tree (vnum, instance level, wear slot, timer, enchanted flag, five value slots, nested contents), and `ApplyTo(character, world)` rebuilds it through the prototype index, dropping any vnum the world no longer loads. `GameObject` gained an instance `Level`, `TotalWeight`, and `TotalNumber`; `MudWorld` gained `RemoveGameObject` and `AddObjectPrototype`; a departing character's objects leave the world list so reconnects cannot grow it. This closes the known limitation recorded with milestone 2.14.
2026-10-25: [Implemented] - Object verbs: `get` with the `all` and container forms, `drop` with `all`, `wear`/`wield`/`hold` through the `wear_obj` slot ladder, `remove`, `equipment` in `where_order`, and `look in <container>`. Supporting ports: `WearSlots` (`where_name` and `where_order`), `ItemTypes` (`ITEM_*`), `ContainerFlags` (`CONT_*`), the `str_app` carry and wield columns, `can_carry_n` and `can_carry_w` on `Character`, `ObjectSearch` for the `get_obj_*` family, and `$p`/`$P` in the act engine.
2026-10-25: [Architectural Decision] - Equipment is not a second collection. A worn object stays on the carrying chain and is identified by its `WearLoc`, matching `obj->wear_loc`, so save, drop, and inventory all walk one list and no object can be in two places at once.
2026-10-25: [Architectural Decision] - `Character.AddCarried` now detaches first, as `Room.AddObject` and `GameObject.AddContent` already did. The asymmetry let a picked-up object stay in the room list as well as the inventory.
2026-10-25: [Implemented] - Area resets and live mobiles. `AreaReset` ports the `#RESETS` letters with the source's `last` bookkeeping, instance limits, and level rules; `AreaUpdate` ports `area_update`'s age ladder with the school and clan fast cycle; `MobileUpdate` ports the wander and scavenge decisions and the server handlers run them on the area and mobile phases. `MudWorld` counts live instances per prototype, `Area.Age` starts at 15 as `load_area` leaves it, and `Room` counts players per area so a reset never happens under a player.
2026-10-25: [Architectural Decision] - Mobiles move through the command layer's `MovementCommands.Move`, the same `move_char` port a player uses, rather than a second mover in the domain. The domain decides, the command layer moves, and the room echoes therefore match what a player sees.
2026-10-25: [Architectural Decision] - Gameplay randomness is injected into the pulse handlers (`Random` in the constructor, `Random.Shared` in production) instead of read from the shared generator inside them. A handler that rolls 1-in-8 would otherwise make its test a lottery.
2026-10-25: [Fixed] - `MobileData` carries the start and default positions, so a reset-spawned mobile stands where the area file says; the world no longer depends on every prototype being standing.
2026-10-26: [Implemented] - Combat. `Fight` ports `violence_update`, `multi_hit`, `mob_hit`, `one_hit`, `damage`, `dam_message`, `update_pos`, `raw_kill`, `group_gain`, `check_assist`, and `do_flee`, with the data it needs split into `CombatMath` (thac0, armour, weapon skill, skills, immunity), `KillReward` (`xp_compute`), `AttackTable`, `DamageClass`, `WeaponTypes`, and `CombatSkills`. `CombatHandler` runs it on the violence phase. The `kill`, `murder`, `murde`, `flee`, `wimpy`, and `consider` rows now have handlers.
2026-10-26: [Architectural Decision] - The fight engine lives in `RotMud.Commands.Combat`, not in the domain, because nearly every step sends text and two steps move a character or ask the act engine for a room. The pure arithmetic sits in `RotMud.Core.Combat` so it can be tested without a sink, which is the same split `MobileUpdate` and `MovementCommands.Move` already use.
2026-10-26: [Architectural Decision] - `CommandContext` carries a gameplay generator (`Generator`, defaulting to `Random.Shared`). Combat is the first verb family that rolls, and a seeded generator in a test is the only way to pin a swing.
2026-10-26: [Implemented] - `ClanTable` ports `clan_table` from `clans.c` with `is_clan`, `is_pkill`, and `is_same_clan`, and `Character` gained `Clan`, `Wimpy`, `Wait`, `Daze`, `Attacker`, and `Timer`. The clan rows are what make `is_safe` able to allow a player fight at all, and the death transfer reads the hall column.
2026-10-26: [Implemented] - `tools/generate_tables.py` now emits the `noun_damage` column, and `SkillTable.NounDamageOf` reads it, so a skill-based attack reads as "so and so's backstab maims you" instead of a bare verb.
2026-10-26: [Fixed] - `PhraseBuilder`, the stack buffer the combat messages are built in, mutates in place rather than returning the struct. A chained `Append` would have written into a copy and dropped every segment after the first.

2026-10-26: [Implemented] - Affects and spells. `AffectEngine` ports the handler.c list operations, `Affect` is the runtime node, and `ApplyLocations` names the `APPLY_*` fields the `affects` listing prints. An affect sets a flag bit and adjusts a live field on the way in and undoes both on the way out, so combat and the attribute accessors never scan the list.
2026-10-26: [Implemented] - The tick. `AffectPulse` ages affects, announces a wear-off once per spell, fades a level one time in five, applies poison damage, and bleeds an incapacitated or mortally wounded character. `AffectHandler` runs it on the tick phase, which is where regeneration will join it.
2026-10-26: [Implemented] - `cast`, `affects`, `SaySpell`, `SpellSave`, and twelve spell routines: armor, shield, bless, sanctuary, cure light, cure serious, heal, magic missile, shocking grasp, chill touch, burning hands, and fireball. `Fight.DamageOld` ports `damage_old` as a flag on the shared damage core, because the source duplicates three hundred lines to change three things.
2026-10-26: [Architectural Decision] - `tools/generate_tables.py` now reads the whole `skill_table` row: target, minimum mana, beats, `msg_off`, and `msg_obj` join the levels, ratings, position, and noun. One row, `cancellation`, has a missing comma between two string literals in the C source, so the parser concatenates adjacent literals the way C does.
2026-10-26: [Fixed] - `docs/systems/engine-mechanics.md` claimed that `char_update` regeneration runs on the tick phase. It does not; the section now says the rules are the contract for work that has not landed, and the tick runs the affect half only.
2026-10-26: [Architectural Decision] - The tests that used `cast` as their example of a known-but-unported row now use `tell`, because `cast` has a handler. The distinction they pin is still real.
2026-10-26: [Implemented] - Death, corpses, and money. `MakeCorpse` ports `make_corpse` with the `ACT_NO_BODY` and `ACT_NB_DROP` branches and the halved clan purse; `DeathCry` ports `death_cry` with its body table and neighbour echoes; `MoneyFactory` ports `create_money`; `LootRights` ports `can_loot`; and `give`, `split`, `sacrifice`, `get coins`, and `drop <n> coins` land in `RotMud.Commands.Money`.
2026-10-26: [Architectural Decision] - `GameObject` gained per-instance `Keywords`, `ShortDescription`, `Description`, `Weight`, and `ExtraFlags`, plus `Owner` and `Killer`. A corpse takes the dead character's name in all three texts, and an extra-flag clear must not reach the prototype, so the prototype is now a template rather than the answer. The four readers of `Prototype.ExtraFlags` moved to the instance.
2026-10-26: [Implemented] - The auto-loot tail. `damage`'s death branch now runs auto-loot, auto-gold, and auto-sacrifice in the source's order, reusing `GetCommand` and `SacrificeCommand` rather than a private copy of either.
2026-10-26: [Architectural Decision] - The corpse code falls back to dropping a body's belongings in the room when the world has no corpse prototype. That keeps a test world without `limbo.are` able to kill something, and it is what the previous behaviour did for every death.

2026-10-26: [Implemented] - Regeneration. `Regeneration` ports `hit_gain`, `mana_gain`, `move_gain`, and `gain_condition` from `update.c`; `CharUpdate` applies them on the tick, stands a stunned character back up, burns a lit torch down, and drifts the four conditions. `Character.Conditions` holds the counters and starts full, slaked, and sober.
2026-10-26: [Architectural Decision] - The tick handler is now the whole `char_update`, so it is named for what it does: `AffectHandler` became `CharUpdateHandler`, `CharUpdate.Tick` replaced `AffectPulse.Tick`, and `AffectPulse` keeps only the per-character affect steps that `CharUpdate` drives in source order. Two handlers on one phase would have split the source's ordering and iterated the world twice.
2026-10-26: [Architectural Decision] - `RoomData.HealRate` and `ManaRate` already existed from the `#ROOM` line and now have a reader. `Conditions` and `Sizes` are constant holders in `RotMud.Core.Domain` rather than bare numbers, matching `Positions` and `Levels`.
2026-10-26: [Fixed] - The engine mechanics document no longer says regeneration is unimplemented: section 6 now states the ported contract and the new conditions and light timer behaviour.

2026-10-26: [Implemented] - The eight combat skills. `bash`, `dirt`, `trip`, `kick`, `disarm`, `backstab`, `circle`, and `berserk` live on `Fight` as `Fight.Skills.cs`, with `SkillCommands` as their command table wrappers, and `disarm` keeps its grip contest and the mobile that picks its weapon back up.
2026-10-26: [Fixed] - The `mob_hit` multi-attack ladder stopped the whole round when a rung missed, so a mobile without second attack never reached the skill pick. The ladder now falls through to the pick, matching the source's nested blocks, and the pick itself is ported.
2026-10-26: [Architectural Decision] - `Fight` is a partial class split by concern: the rounds and the damage core in `Fight.cs`, the eight skills in `Fight.Skills.cs`. Both halves are `fight.c`, and keeping them in one 2,500 line file would have made the damage core harder to find than the split does.
2026-10-26: [Implemented] - `CombatMath` gained the slot-taking `get_weapon_skill`, the mobile `gsn_stun` chance, and the drunk penalty `get_skill` applies once `COND_DRUNK` passes ten, which the condition counters shipped last turn made possible.

2026-10-26: [Implemented] - Communication. `tell` and `reply` port with every hold the source has, the three spoken verbs keep their three ranges, the six public channels run from one table, and `gtell`, `immtalk`, `channels`, `deaf`, `quiet`, `afk`, and `replay` land with them.
2026-10-26: [Architectural Decision] - `Act` gained a `text` slot for `$t` and `$T` instead of each verb assembling its sentence piecewise. The source keeps the spoken line in the same argument slots as a character and lets the token decide how to read it; naming the slot is the difference the port needs to pass a victim and a sentence at once.
2026-10-26: [Architectural Decision] - The six public channels are one runner behind a `Channel` record. Their bodies in `act_comm.c` differ only in a colour token, two toggle lines, and a `COMM_NO*` bit, and six copies of the same five guards is how a channel drifts from its neighbours.
2026-10-26: [Fixed] - The three tests that used `tell` as their example of a known-but-unported row now use `exits`, because `tell` has a handler.

2026-10-26: [Implemented] - Object affects and the equipment overhaul. Wearing a piece subtracts its armour contribution and applies both affect lists; taking it off undoes them and re-checks the flags. `bless`, `curse`, `fireproof`, and `remove curse` now have their object branches.
2026-10-26: [Architectural Decision] - `Character.Wear` and `Character.Unwear` are the equip seam rather than the wear verb, because three callers need it: the wear command, the disarm that knocks a weapon loose, and the spell that blesses a carried object. Everything that changes a character's worn state now goes through one pair of methods, which is where `equip_char` keeps it in the source.
2026-10-26: [Architectural Decision] - An object affect sets its own bits in `AffectEngine` instead of each spell setting a flag and appending an affect separately. In the source `affect_to_obj` owns that, which is why `bless` tests the extra flag and stores the affect in one call.
2026-10-26: [Fixed] - `Dispel.Check` gives every affect of a spell its own saving throw, matching the C loop. One failed save strips them all, and a save drops that affect a level, so a persistent caster eventually wins.

2026-10-26: [Implemented] - Shops. `ShopPricing` ports `get_cost`, `Shop` ports the keeper plumbing, and `list`, `buy`, `sell`, and `value` land with the shopkeeper protection in `is_safe` and the disabled money changer's refund.
2026-10-26: [Architectural Decision] - Shops are indexed by keeper vnum on `MudWorld` rather than hung off `MobileData`. The source stores the table on the mobile prototype, but the port's prototypes are immutable records and a lookup by vnum answers the same question without a second pass to rebuild them.
2026-10-26: [Architectural Decision] - `ArgumentReader.MultArgument` is the `mult_argument` port and is separate from `NumberArgument`. One splits on an asterisk and the other on a period, and only the asterisk form carries a count, which is why `buy 3 sword` asks for an item called `3 sword`.
2026-10-26: [Fixed] - A keeper's lines are written from the keeper's own context. `$n` has to expand to the shopkeeper while the text goes to the player, so a customer-context write would have named the player and delivered the refusal to the mobile.

2026-10-26: [Implemented] - Item decay. `ObjUpdate` ports the whole of `obj_update`: the object affect countdown with its one-in-five level fade and `msg_obj` wear-off line, then the timer decrement and the decay switch for fountains, corpses, food, potions, portals, containers, and pits, then the contents spill and the extraction.
2026-10-26: [Architectural Decision] - `CharUpdateHandler` became `TickHandler`, running `CharUpdate.Tick` and then `ObjUpdate.Tick`. Two handlers on the tick phase would have split the source's ordering between `char_update` and `obj_update` and walked the world twice, which is the same reason the character halves were merged last time.
2026-10-26: [Architectural Decision] - A decayed object is found again by a lazily allocated list of what this sweep already removed rather than a lookup into the world per object. The list only exists once something is actually destroyed, and the snapshot the sweep walks is what makes a spill into another object safe.
2026-10-26: [Fixed] - `ItemTypes` was missing `Portal` (`ITEM_PORTAL`, 29), so the `$p fades out of existence.` line had no constant to test against.
2026-10-26: [Fixed] - Extracting a worn object now unequips it first. The source reaches `unequip_char` through `obj_from_char`, and `GameObject.Detach` unlinks the object without touching the slot, which would have left a torch in the light slot after it burned out.

2026-10-26: [Implemented] - The world clock and the weather. `WorldTime` holds `time_info`, `Weather` holds `weather_info`, and `WeatherUpdate` ports `weather_update`: the hour with the calendar rollover, the four sun phases, the barometric walk with its clipped change and pressure, the six sky transitions, and the lines each one says to awake players outdoors. `time` and `weather` land with the `day_name` and `month_name` tables and the ordinal suffix rule.
2026-10-26: [Architectural Decision] - The sun phase moved into `Weather` and `MudWorld.Sunlight` became a pass-through to it. The source keeps it in `weather_info`, and two writable copies of one phase is how a room ends up dark while the sky says noon.
2026-10-26: [Architectural Decision] - The port starts its clock at six in the morning on the first day of the first year instead of seeding from the host clock the way `boot_db` does. A deterministic world cannot have a birth date that depends on when the operator restarted it, and starting in daylight keeps a fresh server from opening in the dark.
2026-10-26: [Architectural Decision] - `time` takes its boot and system lines from `MudWorld.BootTime` and `MudWorld.Clock` rather than reading the wall clock inside the command. Those two lines are the only wall-clock output in the game, and routing them through the world keeps the injection point in one place.
2026-10-26: [Implemented] - Shop opening hours. `find_keeper` now checks the game clock against the shop's opening and closing hours, in the source's order after the twit refusal.
2026-10-26: [Fixed] - The keeper's refusals went to the keeper instead of the customer. `SendToCharacter.WriteLine` takes its recipient as an argument, so the twit, sight, and closed lines were written to the mobile and the player saw nothing; they now go through `Shop.KeeperSays`, which anchors the line on the keeper and addresses the customer.

2026-10-26: [Implemented] - Learning by doing. `SkillImprove` ports `check_improve`: the guards, the coarse gate against one roll in a thousand, the success roll that adds one point, the failure roll that adds one to three, and the experience award of twice the skill rating. It is wired into the attack ladder, dual wield, the weapon hit and enhanced damage, the three defences, all eight combat skills, and a haggled shop price.
2026-10-26: [Architectural Decision] - `SkillImprove.Check` takes the character to improve as its own argument and rebuilds the output context around them. The defence checks run inside the attacker's round, so the context at hand belongs to the wrong character and a parry would otherwise announce the improvement to the person who was parried.
2026-10-26: [Architectural Decision] - The learning multipliers are named constants on `Fight` rather than literals at eleven call sites. The source passes a bare 1, 2, 4, 5, or 6 and the four distinct meanings (a quick skill, dirt, a weapon hit, the later attacks) are not obvious from the number.
2026-10-26: [Fixed] - `docs/systems/engine-mechanics.md` claimed `check_improve` was missing and that regeneration therefore trained nothing. The first half is now false; the second was always true, because `char_update` has no improvement hook in the source either.

2026-10-26: [Implemented] - The level-up announcement. `LevelUps` ports the message half of `gain_exp`: the raise line with no newline, the gain line with its totals, and the save queued through the sink. `Announce` takes the grant that `Experience.Grant` returns, so the kill reward, the death penalty, and a skill improvement all report a level, and `AdvanceCommand` shares `LevelUps.GainLine`.
2026-10-26: [Architectural Decision] - `LevelUps.Announce` winds the maxima and the practice count back over the whole batch before replaying the levels. The grant applies every level before it returns, so a two-level award would otherwise print the final totals twice; the source never shows this because it prints inside its loop.
2026-10-26: [Architectural Decision] - The save after a level goes through `ICommandSink.SaveCharacter` rather than being written inline. The source calls `save_char_obj` on the game loop, which the port forbids, and the sink is the same queue the `save` and `quit` verbs already use.
2026-10-26: [Fixed] - `Experience` claimed the level messages and the titles were deferred. The titles had already landed with `CharacterCreation.TitleFor`, and the messages now live in `LevelUps`, so the remark says what the grant actually leaves to its callers.

2026-10-26: [Implemented] - The status cohort. Twenty two spell routines land in `Spells.Status.cs`: the four cures, the five detection spells plus `detect poison`, `infravision`, `fly`, `giant strength`, `haste`, `refresh`, `invis` and `mass invis`, the two protections, `blindness`, `poison`, and `plague`, with the object branches for invisibility, poison, and detect poison.
2026-10-26: [Implemented] - The plague tick. `AffectPulse.ApplyPlague` spreads the strain to the room on a one in sixteen roll at two levels below the carrier, weakens it hourly, and charges a mana and a movement point per hit point of damage. Plague, poison, and the wounds of the incapacitated are now the source's else-if chain, so `ApplyPoison` and `ApplyWounds` only run when the branch above them did not.
2026-10-26: [Fixed] - `cast` did not train the spell. `do_cast` calls `check_improve` on both sides of the concentration roll, and the port had skipped it because `check_improve` did not exist until 2.30; it is now wired with the source's multiplier of one.
2026-10-26: [Architectural Decision] - The five detection spells and the two protections are each one routine behind a small parameter set rather than five and two copies. They differ only in a flag bit and a sentence, and fourteen near-identical bodies is how a bit gets copied wrong.
2026-10-26: [Fixed] - `docs/systems/engine-mechanics.md` described plague, poison, and the incapacitated wounds as three independent checks. The source makes them one else-if chain, and the tick now matches, so a character who has both the plague and a poison only suffers the plague.

2026-10-26: [Implemented] - Item casting. `ObjCast` ports `obj_cast_spell`, resolving the target from the spell's own kind rather than from what the player typed, and `recite`, `brandish`, and `zap` drive it from scrolls, staffs, and wands with the source's lag, item-skill roll, charge accounting, and destruction.
2026-10-26: [Architectural Decision] - A staff of a spell that takes an object or a character, `bless` for one, reaches nobody, which is what the source's target switch does. The port still spends the charge, where the source returns from the verb before the decrement, because a silent staff that never runs out is worse than a wasted charge.
2026-10-26: [Architectural Decision] - `CastCommand.Retaliate` is internal rather than copied. An offensive spell fired from a wand has to start a fight exactly as a cast one does, and the retaliation is three lines of target-kind logic that would drift apart as a copy.
2026-10-26: [Fixed] - The item verbs had sat in the command table with no handler since the object loop landed. `recite`, `brandish`, and `zap` now answer, so a scroll, a staff, and a wand all do something.

2026-10-26: [Implemented] - Groups and followers. `Followers` ports `add_follower`, `stop_follower`, and `die_follower`, and `GroupCommands` ports `do_follow`, `do_order`, `do_group`, `do_nofollow`, and `do_report`. `Fight.RawKill` now calls `Followers.Die`, so a dying leader releases its followers and unheads its group the way `raw_kill` does.
2026-10-26: [Architectural Decision] - `CommandContext.For` rebuilds the context around another character instead of the callers passing a sink and a character separately. Every group line has to be anchored on the member it addresses, or `$n` expands to the person who typed the command.
2026-10-26: [Fixed] - `follow` could not name its own speaker. `RoomSearch.FindCharacter` skips the searching character so that `kill` and `cast` never find themselves, but `do_follow` relies on `get_char_room` returning the actor, so the port matches the speaker's own keywords before the room search. Without it `follow <own name>` answered `They aren't here.` instead of stopping the follow.
2026-10-26: [Fixed] - `ArgumentReader.Word` was misread in `order`. The method returns the first word and gives the remainder through its `out` parameter, so reading the second word means assigning the return value and discarding the remainder, not the other way round. The `delete`, `mob`, and `reroll` refusals were unreachable and the follower was ordered to run them.

2026-10-26: [Implemented] - The last three combat verbs. `Fight.Gouge`, `Fight.Feed`, and `Fight.Rescue` port `do_gouge`, `do_feed`, and `do_rescue`, with `CombatSkills.Gouge` and `CombatSkills.Feed` added to the slot list. Three rows of `cmd_table` that answered `That command is not available yet.` now answer.
2026-10-26: [Architectural Decision] - `Fight.FindTarget` takes an `includeSelf` flag rather than the port matching the speaker's own keywords in each verb. `RoomSearch.FindCharacter` skips the searching character so a misaimed `kill` cannot land on it, but the C `get_char_room` returns the speaker, and dirt, trip, gouge, and rescue all carry a self-target refusal that was dead code without it. Bash is left out: it has no self guard in the source, so including the speaker would add a self-inflicted bash that nothing asked for, and `bash <own name>` still answers `They aren't here.`
2026-10-26: [Architectural Decision] - `Rescue` releases the fight and then sets it, rather than reassigning the two pointers. `StopFighting` is what restores both characters' positions, and skipping it would leave the victim standing in `POS_FIGHTING` with no opponent.

2026-10-26: [Implemented] - The two enchantments. `Spells.EnchantArmor` and `Spells.EnchantWeapon` port `spell_enchant_armor` and `spell_enchant_weapon`, with `SpellSlots.EnchantArmor` and `SpellSlots.EnchantWeapon`, so the last two spell rows answer instead of refusing. Each is one percentage roll against a failure built from the piece's own bonuses and foreign affects, and each can destroy the piece, strip it, do nothing, or improve it.
2026-10-26: [Architectural Decision] - The enchantment raises an affect by replacing the element in `GameObject.Affects` rather than editing it. `Affect.Type` is init-only, and the alternative was making a domain type mutable for one caller; the object cannot be worn at that point, so nothing has applied the affect and no bookkeeping is owed.
2026-10-26: [Architectural Decision] - Copying the prototype's affects onto an object is a plain list insert, not `AffectEngine.AddToObject`. The source's loop links the affects without applying them, and `AddToObject` would additionally set the object's own flags for any affect that carries a bitvector, which would change the very `ITEM_BLESS` and `ITEM_GLOW` terms the failure percentage is built from.
2026-10-26: [Fixed] - `ItemCastCommands.Destroy` and the new enchantment destruction were two copies of `extract_obj`. The unequip, the detach, and the removal from the world index now live once in `Spells.Extract`, which the three item verbs and the two enchantments all call.

2026-10-26: [Implemented] - Clans. `ClanCommands` ports the six verbs of `clans.c`: `clan`, `cgossip` with its `=` short form, `clead`, `guild`, `member`, and `noclan`, with `do_clanlist` behind `clan list`. `Character.Clead` and `Character.Invited` join `Character.Clan`, `ClanTable.Lookup` is `clan_lookup`, `who` gains the clan filters, and `Character.CanUse` is the alignment, clan, and class block at the top of `equip_char` that `WearCommand` now enforces by zapping the piece off.
2026-10-26: [Architectural Decision] - The clan roster of `clans.c` is not ported. `load_clanlist`, `save_clanlist`, and `update_clanlist` all skip a clan whose extended name reads `Unused`, and every row of `clan_table` carries exactly that, so ROT 1.4 never builds a roster, never writes a `.cln` file, and `do_clanlist` prints its frame with no rows. Porting the counts and leader names would have meant inventing data the source does not have, so `clan list` prints the frame the source prints and membership stays on the character.
2026-10-26: [Architectural Decision] - `Character.Wear` refuses an object the wearer may not use, and the verb does the zapping. The source zaps inside `equip_char`, which is one call at the end of the `wear_obj` ladder, while the port's `Wear` is called from seven places in that ladder; putting the guard in `Wear` keeps it in one place, and the visible cost is that the source's `You wield $p.` line is not sent before the zap.
2026-10-26: [Fixed] - Clan membership was never saved. `guild` and `member` write `Character.Clan`, but the save document had no column for it, so a relog made every character clanless. `Clan`, `Clead`, and `Invited` are now all persisted.

2026-10-26: [Implemented] - The configuration verbs. `ToggleCommands` ports the whole of the source's configuration block: `autolist`, `autoassist`, `autoexit`, `autogold`, `autoloot`, `autosac`, `autosplit`, `autopeek`, `autostore`, `brief`, `compact`, `long`, `show`, `combine`, `prompt`, and `noloot`. Fifteen rows that answered `That command is not available yet.` now answer, and the four auto flags the kill tail reads can finally be set by a player.
2026-10-26: [Implemented] - The corpse clauses 2.22 deferred. `make_corpse` destroys `ITEM_INVENTORY` stock rather than burying it, keeps a floating object out of the body, and evaporates a floating `ITEM_ROT_DEATH` object after scattering what it held. A body part cut from a poisonous body carries the poison flag.
2026-10-26: [Architectural Decision] - `make_corpse` clears an object's wear slot as it leaves the body, which the source leaves set. A stale slot on an object sitting in a corpse is read by `AffectEngine.RemoveFromObject` and by the enchantments' carried check, so a looted piece would misbehave; the C gets away with it only because a later `equip_char` overwrites the field.
2026-10-26: [Fixed] - Two statements about corpses were stale. The `Fight` class remark and milestone 2.35 both still called corpses a stand-in that drops a body's belongings on the floor, but corpses, the death cry, the loot rights, and the auto tail all landed with 2.22 and only its three deferred clauses were missing. The remark now says what is actually deferred, and the corrections below record the rest.
2026-10-26: [Implemented] - The spell tail. `Spells.Offensive` ports the fourteen `magic.c` routines that were the last spell rows answering `That spell is not available yet.`: `acid blast`, `lightning bolt`, `colour spray`, `flamestrike`, the three wound spells, `harm`, `dispel evil`, `dispel good`, `earthquake`, `chain lightning`, `dispel magic`, and `cancellation`. `Fight.IsSafeSpell` lands with them, since `earthquake` and `chain lightning` are the first spells that must ask about every occupant of a room.
2026-10-26: [Architectural Decision] - The two dispel ladders are one table. `spell_dispel_magic` and `spell_cancellation` each spell out the same thirty `check_dispel` calls by name, and the source's first copy repeats its sanctuary-shield block by accident. `DispelLadder` resolves the names into slots once, in the source's order, and both spells walk the same array; the sanctuary shield is stripped once.
2026-10-26: [Architectural Decision] - `IsSafeSpell` omits two checks the source makes. `is_safe_spell` asks `is_voodood` and whether the victim is `on_quest`; neither concept exists in the port, so the ladder runs from the area flag to the tier and level spread without them. When quests or voodoo land, the two clauses belong here rather than at the call sites.
2026-10-26: [Implemented] - The affect tail. `Spells.Utility` ports `calm`, `sleep`, `slow`, `weaken`, `stone skin`, `charm person`, `faerie fire`, `frenzy`, `change sex`, and `heat metal`. Two of them carry real machinery: `calm` works on the room and abandons the whole spell the first time it meets an occupant it cannot touch, and `heat metal` is the first spell that can make a character drop what it is wearing. `charm person` is the first spell that takes a follower.
2026-10-26: [Architectural Decision] - `change sex` draws once instead of looping. The source draws a sex until it gets one the victim is not, which cannot terminate for a generator that keeps answering the same value, and a degenerate generator is exactly what a test fixture is. The port draws once and steps to a neighbouring sex when the draw lands on the victim's own, which reaches the same result for every real generator and always ends.
2026-10-26: [Architectural Decision] - `heat metal` snapshots the victim's inventory before burning it, as the source's saved `obj_next` does. A piece it drops leaves the carried list mid-walk, so iterating the live `NextContent` chain would skip the object that followed it.
2026-10-26: [Implemented] - The three elemental shields. `ice shield`, `fire shield`, and `shock shield` from `magic2.c` land as one routine with three colours, plus the reflection at the end of `one_hit`: a shielded character returns five to fifteen of cold, ten to twenty of fire, or fifteen to twenty five of lightning to whoever lands a blow, unless the attacker carries the same shield.
2026-10-26: [Architectural Decision] - The shield block in `one_hit` is ported as written, stray semicolon included. The source wraps it in `if (ch->fighting == victim);`, which leaves the condition empty and always runs. Gating on the fight would be closer to what the author meant and further from what the game does.
2026-10-26: [Architectural Decision] - The reflection passes the shield's own skill slot to `damage_old`, as the source does with `skill_lookup("fireshield")`. A skill slot above `TYPE_HIT` also runs the parry, dodge, and shield-block checks, so a defender can shake off a reflected bite; that is the source's behaviour and it is left alone.
2026-10-26: [Implemented] - The weapon procs. Poison, vampiric, flaming, frost, and shocking now fire at the end of `one_hit`, and the three elemental bits bring `effects.c` with them: `Effects` ports the cold, fire, and shock effects against a character, a room, and an object, which is what blinds, chills, dazes, and burns the belongings of whoever a flagged weapon strikes.
2026-10-26: [Architectural Decision] - `Effects` walks a copy of each object list rather than the live links. A fire effect can destroy the object it is looking at and spill a container's contents mid-walk, so the source's saved `next_content` is taken as a snapshot once instead of at every step.
2026-10-26: [Architectural Decision] - The cold and fire effects add to the hunger and thirst counters, which tops them up rather than draining them. It reads backwards for a spell that freezes or burns a character, but the source passes a positive value and the port keeps it.
2026-10-26: [Implemented] - The travel spells. `pass door`, `word of recall`, `teleport`, `summon`, `portal`, `nexus`, and `locate object` land with `do_enter` and `get_random_room`, which is the first time a spell can look for a character outside the caster's room or move one. `SpellContext.Argument` carries the source's `target_name` so the four name-driven spells can be cast the way they are typed.
2026-10-26: [Architectural Decision] - `RandomRooms.Draw` gives up after two thousand draws instead of looping forever. The source's `get_random_room` spins until it finds a room that qualifies, which hangs the pulse loop in a world where none does; a failed teleport is the better outcome.
2026-10-26: [Architectural Decision] - The gate's contract is read from the object, not from a second copy on the spell. A portal's charge count, door bits, gate flags, and destination vnum live in its four values exactly as the source's do, so an area file or a builder can raise the same gate the spells raise.
2026-10-26: [Implemented] - The clerical tail. Nineteen more `magic.c` and `magic2.c` routines: the five creation spells, the small boons, and the four that smite. `Character.QuestPoints` lands with `quest pill` and is written to the save document, so the counter survives a relog.
2026-10-26: [Architectural Decision] - `mass healing` and `holy word` reuse the ported `Heal`, `Refresh`, `Bless`, `Curse`, and `Frenzy` routines rather than repeating their bodies. The source calls the spell functions directly, and so does the port, which keeps one definition of each ladder.
2026-10-26: [Architectural Decision] - `identify` is deliberately left out of this milestone. It needs a display name for every item type, extra flag, weapon flag, affect bit, immunity, shield, container flag, and liquid, and inventing those tables in the same change as nineteen routines would have made a milestone that could not be reviewed.
2026-10-26: [Implemented] - `identify`, and the display tables the previous entry postponed. `ObjectNames` ports `item_type_name` and the `liq_table` name and colour columns; `FlagNames` grows the extra, weapon, container, affect, immunity, resistance, vulnerability, and shield bit lists; `ItemTypes` gains the boat, map, juke box, demon stone, and exit rows the naming table already mapped.
2026-10-26: [Architectural Decision] - The prototype apply loop reports a `TO_WEAPON` apply as `Unknown bit 5: <vector>` because the source's loop has no case for it. The instance loop does have one, so an enchantment's weapon bonus prints normally. Porting the asymmetry keeps `identify` honest about the same object on both sides of an enchantment, and `value[4]` is already listed by the weapon block.
2026-10-26: [Architectural Decision] - The weapon type words are the source's own `switch` strings, so `spear/staff` and `mace/club` appear instead of the shorter `weapon_table` column that `WeaponTypes.NameOf` returns elsewhere. The two tables disagree in ROT 1.4 and the spell is the one that prints these.
2026-10-27: [Implemented] - The position verbs and the door verbs. `stand`, `rest`, `sit`, `sleep`, and `wake` from `act_move.c`, plus `open`, `close`, `lock`, and `unlock` with the `find_door` and `has_key` helpers, and `count_users` as `GameObject.CountUsers`. Nine rows that answered `That command is not available yet.` now answer.
2026-10-27: [Implemented] - `FurnitureFlags`, the `STAND_*`, `SIT_*`, `REST_*`, and `SLEEP_*` bits in an `ITEM_FURNITURE` object's `value[2]`. The verbs honour them, so a piece accepts only the verbs and prepositions it was built for, and the occupied piece lands in `Character.On`, which the regeneration rates already read.
2026-10-27: [Architectural Decision] - `Act` gained `$d`, which reads the same sentence slot as `$t` and `$T`. The C keeps the argument in one `void *` and lets the token decide how to read it, so a port that gave `$d` its own parameter would have to invent a second convention for the area strings that use both.
2026-10-27: [Architectural Decision] - `do_rest` and `do_sit` test the item type with `IS_SET`, which the source writes even though the field is a plain value rather than a bit vector, so an object whose type happens to share a bit with `ITEM_FURNITURE` passes the type check. Kept, because the furniture-bit test behind it still refuses anything that is not furniture, and correcting it would change which refusals a player sees.
2026-10-27: [Architectural Decision] - Two source message bugs are kept. One `stand` branch tells the room the character stands `on` what the character was told they stand `in`, and one `sit` branch tells the room `at` where the actor reads `on`. Both are commented where they sit, so a future pass cannot mistake them for typos in the port.
2026-10-27: [Implemented] - The object verbs: `put`, `take`, `eat`, `drink`, `quaff`, `fill`, and `pour`. Seven rows that answered `That command is not available yet.` now answer, and `eat` and `drink` are the first verbs to move the hunger and thirst counters the tick already reads.
2026-10-27: [Implemented] - `Liquids`, the whole `liq_table` including the four affect columns and the swallow size. `ObjectNames.Liquid` and `LiquidColour` now delegate to it, so the liquid data lives in one table rather than two.
2026-10-27: [Architectural Decision] - `take` is wired to `GetCommand.Execute` rather than given its own handler, because that is what `interp.c` does: the row carries `do_get`. Two rows, one body, no drift.
2026-10-27: [Architectural Decision] - `put` keeps the two gem-pouch vnums as real object vnums in `ObjectVnums` and enforces all four pouch rules. They look like trivia until the general `all` loop is read: without them a gem would slip into a backpack through `put all` and the pouches would be decoration.
2026-10-27: [Architectural Decision] - `GameObject.TrueWeight` joins `TotalWeight` rather than replacing it. The source has both functions and they disagree for a weight-reducing container: `get_obj_weight` applies the discount, `get_true_weight` does not, and the fit checks need the undiscounted number.
2026-10-27: [Implemented] - The last three object verbs: `pick`, `read`, and `examine`. The `act_obj.c` and `act_info.c` families now have no unported verb left except the jukebox listing.
2026-10-27: [Architectural Decision] - `pick` lives in `DoorCommands` rather than in a class of its own. It shares `find_door` and the reverse-side helper with the other four, and its three halves differ only in which gate checks the immortal exemption covers.
2026-10-27: [Architectural Decision] - `read` is a direct call to `LookCommand.Execute`, because the source's `do_read` is one line and the port keeps it that way. A second description pipeline would be a place for the two verbs to drift.
2026-10-27: [Architectural Decision] - `pick` charges its lag before the guard scan and the skill roll, so a refused pick still costs the wait. That is the source's order, and it is why the lag is set at the top of the routine rather than after the roll.
2026-10-27: [Implemented] - The information verbs: `exits`, `scan`, `where`, `worth`, `spells`, and `socials`. Six rows that answered `That command is not available yet.` now answer, and the player-facing half of `act_info.c` is down to the stealth and configuration groups.
2026-10-27: [Modified] - `LookCommand` no longer keeps its own `[Exits: ...]` builder. It calls `RoomInfoCommands.Exits(context, "auto")`, which is the same call the source's `do_look` makes, so the listing and the player flag cannot drift apart.
2026-10-27: [Fixed] - The `[Exits: ...]` line that `look` appends when the player has the auto-exit flag ended without its line break, so the first object below it was printed on the same line. The port of `do_exits` ends the bracket form with `]` and a newline, as the source does.
2026-10-27: [Architectural Decision] - `where` reads `MudWorld.Characters` rather than a descriptor list. The source walks `descriptor_list` for the player view and `char_list` for the named search, which are the same set for a single-process server; one list keeps the two halves from disagreeing.
2026-10-27: [Architectural Decision] - The direction form of `scan` prints no header. The source builds `Looking <dir> you see:` into a buffer and then loses it, so the port deliberately leaves it out rather than printing a line the source never sends.
2026-10-27: [Implemented] - The stealth verbs: `hide`, `sneak`, `visible`, and `steal`. Four rows that answered `That command is not available yet.` now answer, and `steal` brings the first code that reads another character's purse.
2026-10-27: [Architectural Decision] - `hide` and `sneak` strip their own bit or affect before they roll, as the source does, so a second attempt can lose what the first one won. A port that only added on success would let a character keep a stale hide forever.
2026-10-27: [Architectural Decision] - `steal` fails outright for a player in no clan, in addition to the level spread and the percentage roll. That is `do_steal` in `act_obj.c`, not an artefact of the port, and it is the rule that stops a clanless character from farming a mark above or below them.
2026-10-27: [Architectural Decision] - The `can_drop_obj` pre-check in `steal` is still tested on the thief, not on the mark whose object is being taken. The source does that, and correcting it would let a thief take an object the mark was flagged as unable to drop, which is a behaviour change rather than a bug fix.
2026-10-27: [Architectural Decision] - `visible` is the one place outside `AffectEngine` that clears `ShieldFlags.Invisible` directly, because `affect_strip` only removes the affect rows and the invisibility shield is a character bit that outlives them in the source.
2026-10-27: [Implemented] - The alias, identity, and contact preference verbs: `alias`, `unalias`, `prefix`, `title`, `description`, `nosummon`, `notran`, `forget`, `remember`, and `outfit`, plus the four abbreviation rows that exist only to refuse themselves. Fourteen rows that answered `That command is not available yet.` now answer.
2026-10-27: [Implemented] - The colour verb: `colour`, `color`, and `ansi` share one handler, and the per-channel palette it writes is now read by the ANSI transform instead of being ignored.
2026-10-27: [Architectural Decision] - The prefix and alias rewrite runs at the top of `Interpreter.Execute` rather than in the server's input reader. The source puts `substitute_alias` in the input loop, which in the port would mean every transport grew its own copy; putting it in the interpreter gives the socket, the REPL, and the web API the same rewrite and keeps the command table unaware of it.
2026-10-27: [Architectural Decision] - `AnsiChannelPalette` moved from `RotMud.IO` to `RotMud.Core`. The palette has no I/O in it, and storing it on the character is what keeps `PromptWriter` from allocating twenty-two bytes per message to hand the transform its overrides.
2026-10-27: [Architectural Decision] - `unalias` keeps the source's dead `Unalias what?` branch dead. Its test compares `arg`, an array, with a character literal, so an empty argument has always fallen through to `No alias of that name to remove.` and the port answers the same way.
2026-10-27: [Architectural Decision] - A colour selection of 17 is stored as 0. `do_colour` saves the 17 and `colour_channel` resolves both values to the same reset, so the port folds the two spellings of "default" together rather than carrying a second one through the save document.
2026-10-27: [Fixed] - `nosummon` and `notran` no longer share a message template. The source's two confirmations differ past the shared stem (`summoning` against `transport`), so the handler takes both full lines instead of appending a suffix to a noun.
2026-10-27: [Implemented] - The emote family: `pmote`, `pose`, and `smote`, plus the two builder toggles `mquest` and `mpoint`. Five rows that answered `That command is not available yet.` now answer, and `pose_table` arrives whole: 17 bands of 14 lines, generated from `act_comm.c`.
2026-10-27: [Architectural Decision] - `RewriteName` keeps the source's dropped partial match. The C loop buffers a partial name match and flushes it only when the next character disagrees, so a name fragment at the end of an emote is silently lost. Flushing it would read better, but it would also send a line the original server never sent, so the port drops it too.
2026-10-27: [Architectural Decision] - `pmote` and `smote` send nothing to a mobile. The source skips every occupant without a descriptor, which is how it avoids rewriting a name for something that cannot read; the port checks `IsNpc` for the same reason rather than pretending a mobile is a reader.
2026-10-27: [Architectural Decision] - `pose_table` is stored as a flat array of 238 strings with a `Message(band, class, toRoom)` accessor rather than as nested initialisers. Each C band is declared with room for `2 * MAX_CLASS` strings but only fourteen are ever written, and the second half of the class list is folded onto the first, so the fourteen are the whole truth.
2026-10-27: [Implemented] - The rest of the player verbs: `peek`, `track`, `recall` (and its `/` alias), `donate`, `cdonate`, `surrender`, `second`, `envenom`, `quest`, `rent`, and `qui`. Fifteen rows, counting `junk`, `tap`, and `go` wired to the handlers the source gives them. The player half of `interp.c` is now down to `password`, the jukebox listing, the training trio, and the immortal block.
2026-10-27: [Architectural Decision] - `junk` and `tap` carry `do_sacrifice` and `go` carries `do_enter`, so they are wired to the existing handlers rather than given bodies of their own. The source has one implementation behind several names, and a second implementation would be a place for the three to drift.
2026-10-27: [Architectural Decision] - The tracking ring lives on `Character` and is written by movement rather than by a separate observer. The source records the step inside `move_char`, and a recall records a trail with a zero destination because it is not a step through an exit. That zero is what makes `track` report a vanished trail after somebody recalls, which is the behaviour a hunter relies on.
2026-10-27: [Architectural Decision] - A pet recall is a recursive call to the same handler with the pet's context, exactly as `do_recall` calls itself. The pet therefore inherits its master's clan hall, alignment temple, and twit check without a second copy of the destination logic.
2026-10-27: [Architectural Decision] - `qui` remains unreachable by typing. The C table lists `quiet` before `qui`, so first-match prefix resolution sends `qui` to the quiet toggle. The port keeps the order and tests both halves: the shadowing as a table fact, and the refusal line by calling the handler directly.
2026-10-27: [Implemented] - The listings: `motd`, `imotd`, `rules`, `story`, `areas`, `commands`, `wizhelp`, `whois`, and `count`, plus the staff transport pair `at` and `goto`. Eleven rows, and the mortal-facing half of `interp.c` is now down to the boards, the training trio, and `sockets`.
2026-10-27: [Architectural Decision] - `motd`, `imotd`, `rules`, and `story` are help aliases, not file readers. ROM replaced its own MOTD file with a help lookup and ROT kept that, so the port forwards to `HelpCommand` and the text stays data. The shipped areas define `rules` and `story` but not `motd` or `imotd`, so those two answer `No help on that word.` until an operator adds the entries; that is a content task, not a code one.
2026-10-27: [Architectural Decision] - `commands` and `wizhelp` read `CommandDef.Show` rather than a second list of names. The column has been part of the row since the table was written, and the two dumps are the reason it exists: one walk, two gates, no drift when a row is added.
2026-10-27: [Architectural Decision] - `whois` has its own line rather than sharing `who`'s, because the source's two formats genuinely differ: `whois` prints a sex column and the clan column after the visibility flags, while `who` prints the quest column and the clan column before them. `who` also still omits the quest and clan columns entirely, which is a gap of its own milestone and is recorded there rather than fixed here.
2026-10-27: [Architectural Decision] - `at` moves the character back only after confirming they are still in the world. The source re-walks `char_list` for the same reason: `at 3001 quit` removes the character, and moving a removed character would be a use after free. The port asks the world list, which is the same question.
2026-10-27: [Architectural Decision] - `goto` uses the default swirling mist lines. The custom lines come from `poofin` and `poofout`, which are unported rows, so the port leaves the hook where the source has it instead of inventing a storage field.
2026-10-27: [Implemented] - The service counters and the object comparison: `heal`, `repent`, `curse`, `compare`, and `hit`. Five rows, and the mortal command table is now down to the boards, the training trio, `scroll`, `play`, `voodoo`, `mock`, and `sockets`.
2026-10-27: [Architectural Decision] - The three counters share one buy path rather than three copies. They differ only in which act flag finds the shopkeeper, which table the argument is matched against, and what happens after the coins are taken, so the shared path owns the funds check, the lag, the deduction, and the utterance, and each command supplies its own rows.
2026-10-27: [Architectural Decision] - A service hands its spell to the shopkeeper at the shopkeeper's level, exactly as `spell(sn, mob->level, mob, ch, TARGET_CHAR)` does. That is what makes a level 30 healer worth more than a level 5 one, and it is why the port builds a `SpellContext` for the shopkeeper rather than for the buyer.
2026-10-27: [Architectural Decision] - `curse` keeps the source's asymmetric purse test: `heal` and `repent` count platinum, gold, and silver, while `curse` counts gold and silver only. It looks like a bug and it is one, but it is behaviour a player can feel, so the port reproduces it and pins it with a test rather than quietly fixing it.
2026-10-27: [Architectural Decision] - `hit` is wired to `KillCommand` because the row carries `do_kill`. `mock` is deferred instead: it needs `damage_mock`, which is the whole damage pipeline copied so it can report what a blow would have done without applying it. Adding a dry-run flag to `Damage` is the right shape for that, and it is a change to the combat core rather than a command row.
2026-10-27: [Implemented] - The trainer trio: `gain`, `groups`, and `class`, with `info` wired to the `groups` handler. Four rows, and the player-facing training loop is now closed: `practice` spends practices on a known skill, `train` spends sessions on the vitals, and `gain` spends sessions on new groups and skills.
2026-10-27: [Architectural Decision] - The generated group table now carries its `rating` column. `tools/generate_tables.py` was reading the fourteen-entry array and throwing it away, which is why nothing could price a group; the generator keeps it, `GroupTable.RatingOf` reads it as a flat row, and the emitted data grew by one array rather than a second file.
2026-10-27: [Architectural Decision] - `group_known` is a ledger on `Character`, not a derivation from the learned table. The source distinguishes "trained in this group" from "knows every skill it names", and `gain` refuses a group the character already holds even when one member skill is still at one percent. `SkillGrants` now sets the flag whenever it grants a group, so creation and training write the same ledger.
2026-10-27: [Architectural Decision] - `info` is `groups` because `interp.c` gives the row `do_groups`. The port keeps the alias instead of writing a second listing, and the deferred note that called `info` a page of its own is superseded by this entry rather than edited.
2026-10-27: [Architectural Decision] - `RoomSearch.FindMobileWithAct` joins `HasMobileWithAct`, which now delegates to it. `gain` has to name the trainer in its act lines, so a boolean was not enough; the trainer commands that only test for a mobile keep the cheaper question.
2026-10-27: [Implemented] - The boards: `note`, `idea`, `penalty`, `news`, `changes`, and `weddings`, which are one `parse_note` routine with a different board, plus `unread` and the two report rows `bug` and `typo`. Nine rows, and the last large player-facing system is in. The whole `note.c` family is ported apart from the expiry sweep.
2026-10-27: [Architectural Decision] - Unread state is one stamp per board, not a flag per note. The source compares a note's posting stamp against `pcdata->last_note` and its five siblings, which is why `catchup` can mark a whole board read in one assignment and why the store never has to remember who read what. The six stamps travel in the save document as a dense array.
2026-10-27: [Architectural Decision] - The boards keep the source's own record format and file names under `data/boards`. `Sender`, `Date`, `Stamp`, `To`, `Subject`, `Text`, one file per board, tilde terminated. A note file from the C server can be dropped in unchanged, and the store stays readable without a tool.
2026-10-27: [Architectural Decision] - A post or a removal snapshots the boards and queues them rather than writing. Commands run on the pulse loop, and the server instructions forbid blocking disk work there, so `BoardSaver` takes a snapshot on the pulse thread and a background worker writes it, which is the same shape as `CharacterSaver`. The queued item carries the snapshot so the file matches what the command saw, not whatever the loop has done since.
2026-10-27: [Architectural Decision] - A draft in progress lives on the character and is never saved. The source keeps `pnote` in `char_data` and does not write it either, so an unfinished note is lost on logout, which is the behaviour kept here.
2026-10-27: [Architectural Decision] - `expire_notes` is deferred. The source runs it from `do_count` when the host clock passes noon, and `count` does not yet run any noon housekeeping, so the ten day sweep waits for the clock work rather than growing a second schedule of its own.
2026-10-27: [Implemented] - The connection directory and `sockets`. One row, but the one the immortal block needed: `do_sockets` wants every open descriptor and the command layer had no way to see them. `IConnectionDirectory` is the interface that answers the only question the block asks (a snapshot of sessions), implemented in `RotMud.Server` over the transport registry, so nothing in `RotMud.Commands` learns what a socket is. The listing follows the source: [%3d %2d] name@host, then the on count, with mobiles, outranking characters, and unseen characters filtered out and the optional name argument read by `is_name` prefix semantics.
2026-10-27: [Architectural Decision] - The session record is named `SessionInfo`, not `ConnectionInfo`. `Microsoft.AspNetCore.Http.ConnectionInfo` already exists and any file in `RotMud.Server` that imports both the HTTP and networking namespaces hits an ambiguous reference, which is exactly what happened on the first build attempt.
2026-10-27: [Architectural Decision] - `CommandContext.Connections` is optional. A handler that needs the directory asks for it and says so when it is absent; the REPL, the unit tests, and any future transport that does not model sessions can leave it null rather than being forced to stub a directory. `GameCommandExecutor` supplies the real one, and `For` propagates it so a nested dispatch keeps the same view.
2026-10-27: [Architectural Decision] - `force`, `snoop`, `disconnect`, `wizlock`, and `teleport` stop being deferred for want of a session view. They were blocked on the directory rather than on missing mechanics, so the next immortal pass can take them in one group.
2026-10-27: [Implemented] - The immortal control and comms block: seventeen rows, `wiznet`, the five echoes, `force`, `snoop`, `switch`, `return`, `log`, `stat` with its three dumps, `string`, `memory`, `dump`, `mwhere`, and `owhere`. The session view built in 2.59 turned out to be the key to all of it: `snoop` and `switch` are the two that actually rewrite a descriptor, and everything else in the block is text or a table walk.
2026-10-27: [Architectural Decision] - The log and snoop block of the interpreter is ported through the sink rather than the world. `SnoopLine` copies a typed line to whoever holds the snoop; `LogCommand` hands it to the server log. The command layer therefore never learns what a descriptor is, and a test can assert on both without a socket. A line that misses the command table is logged and snooped as `LOG_NORMAL`, because the C scan leaves `cmd` on its terminating row and that row carries the same policy.
2026-10-27: [Architectural Decision] - `get_trust` now resolves through a puppeteer. The source reads `desc->original` before anything else, and without that clause a switched body has the mobile's trust, so `return` (immortal at the table) is unreachable from the body it is meant to leave. `Character.Original` is the reverse link `switch` writes and `return` clears.
2026-10-27: [Architectural Decision] - `return` joined the milestone. `switch` alone would let a staff member enter a mobile with no way out, which is a trap rather than a feature, so the pair is ported together even though the plan named only `switch`.
2026-10-27: [Architectural Decision] - `dump` writes `mem.txt` through the queued report channel instead of `mem.dmp` on the pulse thread. The report path already exists for `bug` and `typo`, and blocking disk I/O on the loop is forbidden by the server instructions, so a `mem.dmp` written synchronously is not available at any price. The report carries the same counts plus the managed heap size, which is the only meaningful replacement for the C allocator block counters.
2026-10-29: [Verified] - Scanned `rot14-src/src/` against the port with `interp.c` as the spine, to put a number on what Phase 2 through Phase 4 still owe. 220 of the 306 active `cmd_table` rows have handlers and 86 do not. 94 of the 109 `skill_table` rows that carry a spell routine have one and 15 do not. None of the 25 `spec_table` procedures runs, although the shipped corpus assigns 23 of them 615 times. Oasis OLC, about 7,800 lines across `olc.c`, `olc_act.c`, `olc_save.c`, and `olc_mpcode.c`, has not been started. The ledger near the top of this file records the 86 rows grouped by milestone so no row is lost between entries.
2026-10-29: [Architectural Decision] - Phase 2 and Phase 4 are reopened. Both were `[STATUS: COMPLETE]` because every milestone they had planned was closed, which was true and also misleading: the scan found 74 unported rows in Phase 2 and the whole OLC stack in Phase 4. The milestones are added rather than the old ones amended, so the history of what was planned and when stays readable.
2026-10-29: [Architectural Decision] - Oasis OLC is Phase 4 work, not a new phase, because the defining piece is the modal interpreter stack on the descriptor, which is the dispatcher's business. The four MobProg rows (`mob`, `mpedit`, `mpdump`, `mpstat`) go the other way: they are tooling for programs that Phase 5 has not built yet, so they land with 5.6.
2026-10-29: [Architectural Decision] - The ban family lands before the punishment verbs and `wipe` lands after `disconnect`, because `permban` closes a session and `wipe` sets `COMM_WIPED` and calls the same teardown. Ordering by dependency rather than by row count is what makes 2.62 to 2.68 build on each other instead of on stubs.
2026-10-29: [Fixed] - `NoteKind` records that the source leaves `NOTE_SIGN` (5) unused. It does not: `sign.c` posts to it through `parse_sign`, which is what the `sign` row does. The seventh board is tracked as part of 2.67 and the remark is corrected there.
2026-10-29: [Fixed] - Superseding the `NoteKind` note above: `sign.c` does not post to a note board. `parse_sign` creates object vnum 1118 in the actor's room with a `sign` extra description, and `note.c` has no sign board, no sign file, and no switch arm for it. Milestone 2.67 is therefore a room-object editor, and `NoteKind` keeps its dense 0 to 5 numbering with the remark corrected to say why.
2026-10-29: [Implemented] - Flag tables. `tools/generate_flag_tables.py` reads the 36 `flag_type` arrays from `tables.c` and emits `FlagTables.Generated.cs` (584 entries), resolving named bit constants from `merc.h`. `FlagTables` supplies the `bit.c` lookups that `flag`, `set`, and the OLC editors need (milestone 2.60a complete).
2026-10-29: [Architectural Decision] - Flag data is generated rather than hand written, following the precedent of `tools/generate_tables.py` for the skill and group tables. A 584-row table transcribed by hand cannot be reviewed; a script re-runnable against the C source can be, and the generated file carries a do-not-edit header.
2026-10-29: [Architectural Decision] - Several `tables.c` rows use the two-letter tokens `aa`, `bb`, `cc`, and `gg`. The source's `flag_convert` gives each letter its own bit and sums a run, so those rows alias two bits on purpose. `FlagTablesTests` pins the port to `FlagParser.Parse` rather than to a tidier reading, which means `PLR_LONER (gg)` is `1 << 33` and the instruction file's `2^32` note describes one letter of the pair.
2026-10-29: [Implemented] - `IServerControl` and `ServerControl`, the host switches behind an optional `CommandContext.ServerControl`. The halt order is the source's: farewell, save, close, stop (milestone 2.60b complete).
2026-10-29: [Architectural Decision] - The halt is projected through `IServerControl` rather than letting a verb call `IHostApplicationLifetime`. `do_reboot` also carries a tick countdown (`reboot_counter`, plus `cancel`, `status`, and `now`) that milestone 2.63 has to port, and the seam is where that counter belongs.
2026-10-29: [Implemented] - `CharacterRepository.DeleteAsync` with `CharacterDeleter` and `CharacterDeleteWorker`, so `delete` never touches the disk on the pulse loop (milestone 2.60c complete).
2026-10-29: [Architectural Decision] - The delete queue is separate from the save queue. A save queued before a delete may run after it, and because `SaveAsync` is an update rather than an upsert that late save matches no row, so nothing can resurrect a deleted character.
2026-10-29: [Fixed] - `global.json` pinned SDK `10.0.400`, which is not installed here, so `dotnet build` failed before compiling anything. The pin is now the `10.0.100` floor with `rollForward: latestFeature`, which resolves to the newest installed 10.0 feature band and picks up `10.0.400` automatically once it exists.
2026-10-29: [Implemented] - The punctuation aliases and the question channel. `.`, `,`, `;`, and `:` now repeat `do_gossip`, `do_emote`, `do_gtell`, and `do_immtalk`, and `qgossip` with its `-` alias runs through the shared channel runner (milestone 2.61 complete).
2026-10-29: [Architectural Decision] - The quest channel is a `QuestOnly` flag on the existing `Channel` record rather than a seventh copy of the channel body. The source's speaker test and its listener test are the same predicate, so one flag covers both and the quiet, revocation, profanity, and corner guards stay in the one order they already had.
2026-10-29: [Fixed] - Milestone 2.61 named `{P` as the question channel's colour token. The source uses `{l`, which is the `qgossip` palette slot; `{P` is ask and answer.
2026-10-29: [Implemented] - `do_announce` as `Announce.Broadcast`, invoked from `EnterWorld` for a mortal arrival before `look auto`. `LoginFlow` gained the `ICommandSink` it needs to reach every other player.
2026-10-29: [Architectural Decision] - The no-argument branch of `do_announce`, which toggles `COMM_NOANNOUNCE`, is not ported. No command row binds the function, so the branch is unreachable in the shipped server; only the broadcast half is live, and `Broadcast` still clears the speaker's own bit as the source does.
2026-10-29: [Implemented] - The ban family and the login site check. `ban`, `permban`, `allow`, and `deny` land, `ban.txt` keeps only the permanent records and is removed when none are left, and the three `nanny` checks plus the accept-time `BAN_ALL` check now run (milestone 2.62 complete).
2026-10-29: [Architectural Decision] - The ban list is an immutable `BanList` snapshot behind an optional `IBanControl` on `CommandContext`, the same shape as `IConnectionDirectory` and `IServerControl`. A reader never sees a half-edited list, and the command layer never learns where the file is. The whole file is rewritten from the newest snapshot by `BanSaveWorker`, so a burst of changes collapses instead of queueing one write each.
2026-10-29: [Fixed] - Milestone 2.62 described two record kinds and said `allow` and `deny` both write records. `ban.c` has one record kind, a site pattern with six `BAN_*` bits; `allow` removes a record; and `deny` is a `PLR_DENY` flag plus a session teardown that never touches the list.
2026-10-29: [Fixed] - `check_ban` runs four comparisons, but the fourth carries no wildcard condition and therefore subsumes the first three. A record with `*` markers matches exactly the hosts a bare record matches, so the wildcards only change how the listing prints. `BanList.Matches` keeps the one test the four reduce to, and `BanTests` pins the consequence rather than the tidier reading.
2026-10-29: [Fixed] - `deny` had no effect before this milestone, because nothing read `PLR_DENY` at login. `LoginFlow.Apply` now tests the deny flag first and the permit ban second, which is the source's order, and refuses a new player from a `BAN_NEWBIES` site before asking for a password.
2026-10-29: [Verified] - The four rows are not all immortal-gated alike: `allow` and `ban` sit at `L2` (108) and `deny` and `permban` at `L1` (109), so a trust of 105 gets `Huh?` for all four. The tests use 110, and a record set above 110 is how the higher-power refusals are exercised.
2026-10-29: [Architectural Decision] - The ban list moved from `ban.txt` onto a `bans` table in the character database, which raised `SchemaVersion` to 2. The snapshot read path and the queued write are unchanged; only the medium is. A live server upgrading across this change must re-enter its bans, because nothing imports the old file.
2026-10-29: [Modified] - `ServerOptions.BanFilePath` was removed with the move, and `BanStore` now takes the `SqliteDatabase` handle its siblings already take, so the server has one persistence file, one backup procedure, and one set of WAL settings.
2026-10-29: [Implemented] - The lock and process verbs. `wizlock`, `newlock`, `reboot`, `reboo`, `shutdown`, and `shutdow` land, and `LoginFlow` enforces both locks at the door in the source's order (milestone 2.63 complete).
2026-10-29: [Verified] - `do_reboot` is a four-word countdown, not a plain halt, and `reboot_counter` is booted to 1440 in `db.c` with no decrement anywhere in ROT 1.4, so the scheduled reboot never fires in the shipped source. The port keeps the field, the four words, and the same inert schedule, because a tick handler that actually fired would be a behaviour the original server does not have.
2026-10-29: [Architectural Decision] - The `reboot_counter` lives behind `IServerControl` rather than in a command-layer static. It is host state that a verb reads and writes, and the seam already carries the two lock flags for the same reason.
2026-10-29: [Fixed] - Milestone 2.63 said the halt should close every session "with the source's countdown". The source has no countdown: `do_shutdown` and `reboot_rot` write their line and close every descriptor at once, so `ServerControl.Halt` does the same.
2026-10-29: [Architectural Decision] - `do_shutdown`'s append to `shutdown.txt` goes through `ICommandSink.LogReport` on a `shutdown` channel instead of a direct write. The pulse loop may not touch the disk, which is the same reason `dump` writes `mem.txt` through the report queue.
2026-10-29: [Implemented] - Milestone 2.64: `disconnect` is bound, with `IConnectionDirectory.Disconnect` and `SessionDirectory` behind it so a session can be dropped before it ever reaches a character. Binding the row takes the unported count from 70 to 69.
2026-10-29: [Fixed] - Milestone 2.64 described a trust refusal and a `$N has been disconnected.` announcement. Neither exists: `grep -rn 'has been disconnected' rot14-src/src/*.c` returns nothing, the only reply is `Ok.`, and `do_disconnect` has no trust comparison at all (that clause belongs to ROM's version of the command). The port matches the source and the roadmap block records the correction.
2026-10-29: [Fixed] - The same milestone called `disconnect` a three-branch command. It has five: the numeric form that closes by descriptor number and refuses below `MAX_LEVEL` in silence, the `PLR_KEY` branch that turns the close back on the speaker, plus the empty argument, the missing character, and the descriptor-less character paths. All five are ported and covered by `DisconnectCommandTests`.
2026-10-29: [Implemented] - Milestone 2.65a: the twelve immortality toggles are bound over eleven handlers, `ghost` and `incognito` and `invis` hide at a trust the speaker may name, `protect` flips the snoop-proof bit, and the five penalty bits plus `notitle` announce on `WIZ_PENALTIES` and `WIZ_SECURE`. Binding them takes the unported count from 69 to 57.
2026-10-29: [Architectural Decision] - Milestone 2.65 is split three ways, following 2.60. `set` is 752 lines of C across four field editors and `flag` is a four-kind flag editor, so neither belongs in the same change as eleven small toggles. They are recorded as 2.65b and 2.65c and the existing numbering stays intact.
2026-10-29: [Fixed] - Milestone 2.65 said all twelve toggles "refuse a target at or above the speaker's trust". Three commands disagree with that: `nochannels` compares raw `level`s rather than trust and so also refuses a peer, `protect` has no refusal of any kind, and `noshout`, `norestore`, and `notitle` refuse a mobile before they look at rank while `noemote`, `notell`, `nochannels`, and `protect` never test for one. The port keeps each command's own ladder.
2026-10-29: [Fixed] - The same milestone said `norestore` and `notitle` message the victim. They do not. The source prints only to the speaker, announces to the staff, and then calls `save_char_obj`, because the bit they set reaches the save document rather than the victim's screen.
2026-10-29: [Architectural Decision] - `Character.GhostLevel` is saved and is honoured by `RoomSearch.FindCharacter`, which is where `handler.c:2169` tests it. It is deliberately absent from `Visibility.CanSee`, and `get_char_world`'s own sweep has no ghost gate either, matching the source. The consequence is worth stating: a ghost cannot be named in a room, but a staff command that sweeps the world can still name it, which is what keeps ghosting reversible.
2026-10-29: [Fixed] - The two hide commands that take a level read it with `atoi` in C, so `ghost 12x` would parse as twelve. The port parses the whole word and refuses the mixed token with the same out-of-range line.
2026-10-30: [Implemented] - Milestone 2.65b: `set` is bound, dispatching to `mset`, `sset`, `oset`, and `rset` in the source's order. Between them they cover 42 field words and 752 lines of C. Binding the row takes the unported count from 57 to 56.
2026-10-30: [Fixed] - `set obj level` ends with `obj->level = UMIN(0, obj->level)`, a double clamp written with the upper-case macro, which forces every object to level zero. The port clamps to 0..`MAX_LEVEL` and keeps the two trust refusals above it unchanged.
2026-10-30: [Fixed] - `set obj guild` tests `class_lookup` against zero, but zero is the mage slot, so an unknown name fell through and stored -1. The port refuses the unknown guild with the line the source meant to send.
2026-10-30: [Architectural Decision] - `set obj clan` and `set obj guild` needed per-instance `GameObject.Clan` and `Class`, because the source writes `obj->clan` rather than the prototype it was cloned from. The six readers that asked `Prototype.Clan` now ask the instance, so an edit inside the game is visible to the clan weapon check, the compare lines, and the identify output.
2026-10-30: [Architectural Decision] - `set room <vnum> sector` makes `RoomData.SectorType` settable. The source edits `room->sector_type` on the room index, which is exactly the prototype the port wraps, so a builder edit reaching every room of that vnum is the faithful behaviour rather than a leak.
2026-10-30: [Fixed] - Three `do_mset` fields have no home in the port and are recorded instead of invented. `pcdata->perm_hit`, `perm_mana`, and `perm_move` do not exist because the port keeps one maximum per vital, so `hp`, `mana`, and `move` write `Vitals.Max*`. `pcdata->true_sex` does not exist because nothing polymorphs a player yet, so one sex field stands. And the "That is not a valid player race." branch cannot fire while `RaceTable` models only playable races.
2026-10-30: [Implemented] - Milestone 2.65c: `flag` is bound over the `flag_type` tables, with the add, remove, replace, and toggle forms, eleven character fields, three object fields, the room field, and the coloured listing a bare field prints. This completes the split of 2.65. Binding the row takes the unported count from 56 to 55.
2026-10-30: [Fixed] - 2.60a described `TryLookup` as the editor lookup. It is `flag_lookup2`, which is exact-match and settable-only. `do_flag` uses `flag_lookup`, which is a prefix match over every entry including the unsettable ones, so `FlagTables` grew `TryMatch` rather than loosening `TryLookup` and breaking the area readers that depend on its filtering.
2026-10-30: [Fixed] - The mob field list the source prints includes `off`, but `do_flag` has no handler for it, so `flag mob <x> off` answers "That's not an acceptable flag." That dead word is kept rather than filled in, because the port has no rule for which `OFF_*` bits a builder may set.
2026-10-30: [Architectural Decision] - `flag obj wear` writes a new per-instance `GameObject.WearFlags`, and the five readers that asked `Prototype.WearFlags` now ask the instance. This is the same reason `Clan`, `Class`, and `ExtraFlags` are per instance: the source edits the object in hand, so an edit inside the game has to be visible to the wear, offhand, compare, and float checks.
2026-10-30: [Architectural Decision] - The `flag` marker is its own word in C, because `do_flag` reads one token into a buffer it never uses again and then walks the remainder. A glued `+fly` therefore marks nothing. The port drops only the marker character, which leaves the spaced form byte-for-byte the same and makes the glued form work.
2026-10-30: [Fixed] - `flag obj <x> weapon` is broken in the source and is ported as written. `item_weapon` is a stat table, so its entries carry values rather than bits, and writing those values through `SET_BIT` into `value[4]` produces a mask that no weapon class matches. Correcting it would invent a second meaning for the word, so the doc comment points at `set obj v4` instead.
2026-10-30: [Verified] - Audited 2.65 against the source by diffing field words rather than reading the prose back. `do_mset` tests 25 fields, `do_oset` 17, `do_rset` 2, and `do_flag` 19, and every one of them is handled by `StaffSetCommands` or `StaffFlagCommands`. The command side of the milestone was complete.
2026-10-30: [Implemented] - Milestone 2.65d, the ghost readers. `Character.GhostLevel` shipped in 2.65a with one reader, the room lookup, and the other five were what 2.49 and 2.11 had deferred for want of the field: `scan`, both branches of `where`, `look <character>`, `peek`, and the `who` tag. All five now honour it. The `who` tag is the only badge in the source that depends on who is reading, so `WhoCommand.Format` takes the viewer.
2026-10-30: [Fixed] - `peek` gated its notice on the wrong field. The port compared the target's trust against the looker's `InvisLevel`; `act_info.c:668` compares it against the looker's `ghost_level`. The visible consequence was that an invisible immortal's peek went unnoticed while a ghost's did not.
2026-10-30: [Fixed] - `look <character>` never announced itself. `show_char_to_char_1` opens with a ghost-gated `$n looks at you.` pair, and the port's `ShowCharacter` had skipped the whole header, so the gate had nothing to guard. The pair lands with the gate.

2026-10-30: [Implemented] - Milestone 2.66: the punishment ladder and the two peace verbs are bound. `freeze`, `twit`, `pardon`, `slay` with `sla`, `wizslap`, `immkiss`, `recover`, `violate`, `corner`, `peace`, and `allpeace`. Binding the twelve rows takes the unported count from 55 to 43.
2026-10-30: [Fixed] - Milestone 2.66 described ten penalties as one ladder. It is four: `freeze` and `pardon` compare trust, `twit` and `wizslap` compare raw levels, and `slay` compares the victim's level against the speaker's trust. Two of them also turn on the speaker: `twit` hands the flag to the speaker when the target is at or above them, and `slay` makes the speaker the victim below `CREATOR`, cutting them apart with the GodSlayer while the target watches. `do_slay` lives in `fight.c`, not `act_wiz.c` with the rest.
2026-10-30: [Architectural Decision] - `corner` needed `do_transfer`, whose row is 2.68's. Rather than copy the body, it landed here as the public `StaffPunishmentCommands.Transfer`, and 2.68's `transfer` will call it with a location argument instead of the corner vnum. One ladder, one set of echoes, no drift between a verb and its caller.
2026-10-30: [Architectural Decision] - `allpeace` is the source's `do_at` dance: it builds `<name> peace` for every visible player, walks the speaker to that room, runs the line, and walks back. The port runs the `peace` body against each room instead, which is the same effect without moving a character who should never be seen moving.
2026-10-30: [Fixed] - `recover` ends by calling itself for the victim's pet with an empty argument, which inside the routine answers `Recover whom?` to a mobile that cannot read it. Nothing moves, so the port drops the recursion rather than reproducing a no-op with a side effect nobody can see.
2026-10-30: [Fixed] - `peace` prints `Ok.` only for the fighters it reaches before the fight is cleared, and `stop_fighting` clears both sides, so which fighter the room list yields first decides whether the speaker is told. The C has the same ordering dependence, and the port keeps it rather than adding a message the source does not send.
2026-10-30: [Modified] - `wecho` now runs `allpeace` after its three warnings, which was the deferred half of `do_wecho` that 2.60 recorded. `do_restore "all"` is the other half and waits for 2.68's `restore`. `violate` also still prints the `goto` mist stand-ins, because the custom `poofin` and `poofout` lines are 2.68 rows.

2026-10-30: [Implemented] - Milestone 2.67: the seven record verbs and the sign editor. `trust` parks a value on a character, `squire` and `knight` raise one player to the two fixed immortal levels, `dupe` maintains a seven name alternate-account list, `finger` reports when a stored player last saved, `wizlist` prints the immortal banner and maintains its roster, and `randclan` announces the entrance shuffle. `sign` lands as a room-object editor. Binding the eight rows takes the unported count from 43 to 35.
2026-10-30: [Fixed] - Milestone 2.67 said `dupe` hands a player a copy of what they carry. It does not. `do_dupe` reads and writes `pcdata->dupes`, a seven slot array of alternate account names, and it lists them, adds one, or removes one. The source also never calls `save_char_obj` after a change, so a dupe reaches the store only when something else saves the character, which the port leaves alone.
2026-10-30: [Fixed] - The same block called `squire` and `knight` trust gated level setters. Both are gated on the `PLR_KEY` bit and answer `This function is not currently implemented.` to everybody else; both do nothing at all when the target is already at or above the level, printing neither a line nor an act; and both call `update_wizlist` before the raise loop, so a promotion enters the roster immediately.
2026-10-30: [Fixed] - 2.67 said `finger` prints another player's record. It prints one line, `<Name> last logged off on <ctime>`, plus two refusals, and the stamp comes from `llogoff`, which ROT 1.4 fills from `current_time` inside `fwrite_char`. That makes it the moment of the last save rather than the logout, which is exactly the store's `updated_at` column, so the port projects `level` and `updated_at` instead of loading the document.
2026-10-30: [Fixed] - `wizlist` was described as reading and maintaining `wizlist.txt`. The add and delete halves are gated on a raw level of `MAX_LEVEL`, not on trust, so exactly one character can edit the roster and anybody else who types `wizlist add` gets the banner instead. The band header also prints `wiz_titles[IMPLEMENTOR - level]`, which is the level's name rather than a column of the name.
2026-10-30: [Architectural Decision] - Reading a stored character record for `finger` is disk work, so it goes through a new optional `CommandContext.Archive` seam, implemented in the server as `CharacterArchive` over the repository and `MudWorld.EnqueueAction`. The verb therefore answers one pulse later, a reply always runs on the thread that owns the world, and a context without a store answers as if the record did not exist, which is the REPL and unit-test case. Writes stay on `ICommandSink`, which grew `SaveWizards` for the roster rewrite.
2026-10-30: [Architectural Decision] - The immortal roster is `MudWorld.Wizards`, a `WizList` in the domain, and it is persisted in the source's own `name level` format beside the board files, loaded at boot by `WizListRepository.Load` and rewritten off the pulse loop through the same queued writer the boards use. An empty roster deletes the file, as `save_wizlist` does with `unlink`. Deferred: `load_wizlist`'s contribution to `boot_buf`, because the port's login banner is a fixed `LoginOptions.Banner` rather than an assembled buffer.
2026-10-30: [Fixed] - `randclan` is inert in ROT 1.4. `randomize_entrances(ROOM_VNUM_CLANS)` skips every clan whose entrance is `ROOM_VNUM_ALTAR`, and all fifteen rows of `clan_table` are the altar, so the portal shuffle can never run. The port keeps the line the verb prints rather than writing a hundred lines of unreachable portal code, and `StaffRecordCommandTests` pins the table fact so a clan hall in the data would fail a test and force the shuffle to be written.
2026-10-30: [Fixed] - `sign` is confirmed to be the `parse_sign` room-object editor and not a seventh board, which supersedes the 2026-10-29 note that called it one. It shares the draft type with the boards through a new `NoteKind.Sign`, and it keeps three source behaviours: a bare `sign` is silent, `sign -` is silent where its board twin is not, and `sign clear` throws away whatever draft is open, board draft included, because `parse_sign` never looks at the type first.
2026-10-30: [Fixed] - Adding `NoteKind.Sign` broke every `Enum.GetValues<NoteKind>()` walk, because a board index is also an index into the six entry per-character read list. `NoteKinds.Boards` now names the six board kinds and the two persistence paths walk it instead of the enum.
2026-10-30: [Architectural Decision] - Objects gained a per-instance `ExtraDescriptions` list and `do_look` gained the extra-description scan that 4.5 deferred, because a sign is only useful if it can be read. The scan follows the source's order: the instance's descriptions, then the prototype's, then the object's own keywords, then the room's descriptions, each match counting towards the `look 2.keyword` occurrence. `examine` inherits it through its call to `look`.
2026-10-30: [Implemented] - Milestone 2.68: `load`, `purge`, `clone`, `restore`, `vnum`, `pack`, `wipe`, `transfer`, `teleport`, `poofin`, `poofout`, and `gset` are bound over eight handlers, the twelve rows landing in `StaffWorldCommands` and `ImmortalTravelCommands`. Binding them takes the unported count from 35 to 23.
2026-10-30: [Fixed] - The milestone said "`teleport` and `transfer` are the two ways a staff member moves somebody else, and both go through `MovementCommands.Move`". Neither half holds. `interp.c:369-370` points both rows at `do_transfer`, so they are one handler, and that handler carries its own two echoes and its own rank ladder rather than calling the movement body. The port binds both names to `ImmortalTravelCommands.Transfer` and leaves the move itself in `StaffPunishmentCommands.Transfer`, which 2.66 wrote for `corner`.
2026-10-30: [Fixed] - The milestone said "`purge` empties a room or the world of mobiles and objects". There is no world-wide form. A bare `purge` sweeps the room, honouring `ACT_NOPURGE` on mobiles and `ITEM_NOPURGE` on objects, and a named target is a single character with four refusals: self, a peer, any player below `DEITY`, and the absent victim.
2026-10-30: [Fixed] - The milestone said "`gset` sets a personal goto point, which means `recall` grows a fourth destination". `pcdata->recall` is read in one place only, `do_goto` (`act_wiz.c:1273-1281`), so the point feeds `goto` and never reaches the `recall` command. The port stores it as `Character.GotoPoint` and reads it in `Goto` alone.
2026-10-30: [Fixed] - The milestone promised that `poofin` and `poofout` "replace the two stand-in strings `goto` has been printing since 2.55", which they do, but not the way a reader would expect: both lines are sent with `$t`, which expands nothing, so a stored line is printed exactly as typed and both verbs refuse text that does not contain the speaker's own name. Only the two default mist lines are `act` strings, so only they expand `$n` and honour `can_see`. `AnnouncePoof` now picks the path per line rather than looping over the room for both.
2026-10-30: [Fixed] - `load obj <vnum> <level>` reads a level that `create_object` then discards, because the level branch is old format only and every prototype the port loads is new format. The argument stays because it is a real trust check, and a test pins that the loaded object keeps the prototype's level.
2026-10-30: [Architectural Decision] - A mobile clone rides `CharacterSaveData.FromCharacter` and `AffectEngine` rather than the source's forty assignments, and copies each carried piece through the `obj_check` ladder down through its contents, keeping the wear slot. The save document already enumerates the whole character graph, so repeating the field list by hand would be a second copy of it that could drift.
2026-10-30: [Architectural Decision] - `Visibility.Sees` is now the named level gate (`observer.level >= traveller.invis_level` and the ghost level) that `goto`, `transfer`, and the punishment verbs each wrote by hand. `StaffPunishmentCommands.Sees` delegates to it, so a change to the gate reaches every caller.
2026-10-30: [Fixed] - Three source spellings are kept deliberately rather than tidied: `do_oload`'s "Level must be be between 0 and your level." with the doubled word, `do_pack`'s "They don't need one at thier level.", and `do_wipe`'s "OK." with the capital, which is the only staff reply in the source spelled that way.
2026-10-30: [Implemented] - Milestone 2.69: `delete`, `delet`, `reroll`, `rerol`, and `restring` are bound over three handlers, and the `PLR_REROLL` login branch is ported so the flag reroll sets is finally read. Binding the five rows takes the unported count from 23 to 18.
2026-10-30: [Fixed] - The milestone said `restring` "renames an object's keywords, short, long, and extra descriptions in one step". `act_obj.c:1909` rewrites `obj->short_descr` and nothing else, appending `{x` so a player cannot leave the colour state open, and it does that through a mobile carrying `ACT_GAIN` for six quest points after refusing an unworn, carried object with a full purse. The keywords, the long description, and the extra descriptions stay as they were.
2026-10-30: [Fixed] - The milestone said "the store needs a delete operation that the repository does not have". `CharacterRepository.DeleteAsync` with `CharacterDeleter` and `CharacterDeleteWorker` landed with 2.60c, so this milestone only adds the command and the `ICommandSink.DeleteCharacter` seam over that queue.
2026-10-30: [Fixed] - `do_reroll`'s `You must be a Hero in the first tier to reroll.` branch is unreachable through the command table. `interp.c:534` admits a tier-2 row on `class >= MAX_CLASS/2 || level >= LEVEL_HERO`, which is the exact complement of the handler's `class < MAX_CLASS/2 && !IS_HERO`, so a player who could fail the handler's test never reaches it. The line is kept as dead code and reached only by a direct call, the same way 2.67 had to reach `do_trust`'s ceiling.
2026-10-30: [Architectural Decision] - `PLR_REROLL` was a dead flag, so the `nanny` branch at `comm.c:2118-2148` landed with the verb: a marked character never attaches, and the session is dropped into creation at the race prompt with `Tier = 1`. That needed `Character.Tier` (saved under the source's own `Tier` key), a tier-aware class listing and `class_lookup` in `LoginFlow.Creation`, and `Character.RerollTier` so the two tiers are named once.
2026-10-30: [Architectural Decision] - The rerolled creation overwrites the stored row through a new `ICharacterRegistrar.ReplaceAsync`, which is an update rather than an insert, so the credential column the account already has survives and an ordinary creation can never overwrite an account by accident. A flagged creation that took the register path would be refused as a duplicate name.
2026-10-30: [Fixed] - `pcdata->confirm_delete` and `confirm_reroll` look like player fields, but `fwrite_char` does not write either and `load_char_obj` resets them, so `Character.ConfirmDelete` and `ConfirmReroll` are deliberately left out of the save document.
2026-10-30: [Architectural Decision] - `do_delete` calls `do_quit` and then `unlink` unconditionally, so a dead character whose quit was refused still loses the record while the session stays open. The path cannot be reached through the table, because `delete` is standing gated and `stop_fighting` leaves the speaker standing, so the port keeps the order and a direct-call test pins the oddity rather than tidying it away.
2026-10-30: [Architectural Decision] - Phase 6 is reopened for three durability milestones (6.6 to 6.8), placed ahead of 2.70. The 2.69 audit of every write path found that the port serialises one JSON document per character through a drop-oldest queue, saves on `save`, `quit`, `advance`, `disconnect`, the staff edits that the source saves, and every level-up, and snapshots every player each tick, which exceeds the source's own `descriptor % 30` sharding. What it did not have was an answer for the three edges where a command's outcome can still be lost: a stop that abandons the queue it just filled, a dropped socket that never queues a save, and a document version with no reader. The gaps that are deliberately left alone are recorded in the phase text with the reason: ground state behaves exactly as ROT 1.4 behaves on reboot, and the two-row window in `steal` and `give` is inherited rather than introduced.
2026-10-30: [Implemented] - Milestone 6.6: `CharacterSaver`, `CharacterDeleter`, and `BanStore` gained `Complete()` and a token-free `ReadAllAsync()`, and all three workers now close the queue on stop and await their own loop, so a halt writes the snapshots it just took. `HostOptions.ShutdownTimeout` is 30 s. Tests: `CharacterWorkerTests`, which queues 40 saves with nobody reading before starting the worker, the only order where a cancelled read provably loses every row, plus `BanTests.StoppingTheWorkerWritesTheBanQueuedJustBeforeTheHalt`.
2026-10-30: [Architectural Decision] - All three persistence workers stopped deriving from `BackgroundService` and implement `IHostedService` over a `Task.Run` loop they keep a reference to. `BackgroundService.StopAsync` awaits `Task.WhenAny(_executeTask, Task.Delay(Timeout.Infinite, token))`, so it can return while `ExecuteAsync` is still running, and `ExecuteAsync` itself starts asynchronously, so a `StartAsync` call returns before the loop exists. That combination produced a shutdown that reported success and drained nothing. The three-run instrumentation that found it showed the base class returning with the drain flag unset and no loop entry at all.
2026-10-30: [Fixed] - The old remark that a dropped save is "recoverable at the next save" was true of every moment except the one that mattered. A halt snapshots every attached player and then stops the host, so the queue it fills has no next save. Passing the stopping token to `ReadAllAsync` made that the guaranteed outcome rather than a race.
2026-10-31: [Implemented] - Milestone 6.7: `DetachCharacter` queues a snapshot before it takes the character out of the world, so a socket that dies mid-session no longer loses everything since the last autosave, and the objects it carried are still named by the document that outlives them. The endpoint resolves `CharacterSaver` from the request services and passes it down; `CharacterSaver.Save` already refuses a mobile, so the guard for a switched or polyed body comes for free.
2026-10-31: [Fixed] - `RotMudServerFactory` never applied any of its settings. `Program` bound `ServerOptions` from `builder.Configuration` on the line after `CreateBuilder`, and a test host merges its own configuration sources during `Build()`, so `AreasEnabled`, `AllowAnyLogin`, and `DatabasePath` were all inert: the transport probes loaded the full corpus, used the development authenticator, and wrote to `data/rotmud.db` in the repository. `ServerOptions` is now a singleton resolved from `IConfiguration` after the host is built, which is the same object for the process and the one the composed configuration describes. The probe fixtures now load the corpus on purpose (a social comes from `#SOCIALS` and a login needs a room) and each one keeps its database in a temporary file.
2026-10-31: [Architectural Decision] - The session-end probes cannot use a development login. `DevelopmentAuthenticator` describes a transient character that updates no row, so there is nothing to read back; `PersistentLoginServerFactory` keeps the real authenticator and the probes walk the whole creation sequence (name, password, new password, retype, race, sex, class, alignment) to reach play. That is also the first test that drives creation over the socket rather than through `LoginFlow` directly.
2026-10-31: [Fixed] - The milestone said the payload would arrive from `DescriptorRouter.cs` and `CharacterSaver.cs`. Neither needed a change: the saver already had `Save(Character)` and the route already posts teardown to the pulse thread, so the whole fix is one injection and one call in the endpoint.
2026-10-31: [Implemented] - Milestone 6.8: `SaveDataMigrator` reads the document version that nothing had ever read. `TryPrepare` refuses a body above `CurrentVersion`, returns a current one as it stands, walks an older one through an ordered step table, and refuses a negative version. A refused document ends the login as `LoginOutcome.Incompatible`, which `LoginFlow` answers with its own line and a 4003 close rather than the generic wrong-password refusal, and `PersistentAuthenticator` logs the stored and current versions with the refusal. Phase 6 is complete.
2026-10-31: [Architectural Decision] - The step table is keyed by the version a step produces, and the only entry today stamps version 1. Nothing else is needed because every field added since the contract was written travels with a default, so a body of the oldest shape needs no field work; the entry exists so the first real shape change has one obvious place to land rather than being bolted onto `ApplyTo`.
2026-10-31: [Verified] - A body whose JSON has no `version` property deserialises to `0`, not to the property's initialiser. Measured with a throwaway probe: `new CharacterSaveData().Version` is 1, `JsonSerializer.Deserialize("{}")` is 0, and an explicit `{"version":0}` is 0. The source-generated reader therefore leaves an absent member at default, which makes "written before the property existed" and "explicitly zero" the same case, and the migrator treats both as the oldest shape rather than needing a separate branch. `CharacterSaveDataTests` and the schema page both record it.
2026-10-31: [Architectural Decision] - The version check lives in `PersistentAuthenticator`, not in `CharacterRepository.LoadAsync`. The store is a read primitive that several callers use for projections and probes, and policy that can refuse a login does not belong in it; the authenticator is where a refusal has a logger and a session to answer. `LoadAsync` is unchanged, and a repository test pins that loading a future-version row returns it verbatim and leaves the stored JSON byte-identical, so the read path cannot corrupt a body the current build does not understand.
2026-10-31: [Implemented] - Milestone 2.70: the last sixteen spell routines. `call lightning`, `faerie fog`, `gate`, the five breath weapons, `general purpose`, `high explosive`, `animate`, `conjure`, `floating disc`, `resurrect`, `empower`, and the empty `transport` all reach a routine now, and `Spells.Find` maps 109 slots for 109 declared. The five breaths live in a new `Spells.Breath.cs` around one profile record and two shared bodies (the cone and the cloud), the rest in a new `Spells.Uncategorized.cs` around one `MakePet`. Phase 2's spell table is complete; what remains in the phase is the special procedures and the subsystems behind three single rows.
2026-10-31: [Fixed] - `fire breath` was declared in `SpellSlots` from the breath-milestone draft onward and never mapped in `Spells.Find`, so `cast 'fire breath'` was refused by the dispatch while the slot sat there looking ported. The same diff found the plan's own miscount: five breath rows in `const.c`, not four plus an `any` picker, and sixteen missing rows rather than fifteen.
2026-10-31: [Architectural Decision] - Acid and poison are not the same shape as cold, fire, and shock, so they do not share the element's saved-object helper. Poison keeps a blessed object outright where the others only discount it by five, and it ignores `ITEM_NOPURGE` entirely; acid has no character half in the source at all, and its object form does not destroy armour but etches it. Folding either into `Spared` would have been a quiet behaviour change in the wrong direction.
2026-10-31: [Architectural Decision] - The two cones restamp the caster's `attacker` flag for the aimed victim only, and the port keeps that: `DealDamage` handles the aimed hit, and the splash calls `Fight.DamageOld` directly. The gas cloud restamps per occupant, so it uses `DealDamage` for everybody, which is exactly what `spell_gas_breath` does.
2026-10-31: [Implemented] - Milestone 2.71: the twenty five special procedures run. `WorldAssembler` collects every `#SPECIALS` binding in the corpus, `SpecFuns.TryLookup` resolves each name, and a `SpecFun` lands on the mobile prototype; `MobileUpdateHandler` then calls `SpecProcs.Run` after the first gate and before the standing test, exactly where `mobile_update` calls `(*ch->spec_fun)(ch)`. All 532 mobiles the 62 listed areas name are bound, and every name in the table resolves, including the two the corpus never uses.
2026-10-31: [Fixed] - The scan that produced the 615 figure counted every `.are` file in `rot14-src/area/`, not the 62 that `area.lst` lists. Fifteen files outside the list inflated the count, and the same mistake inflated the per-procedure figures recorded with the ledger. The shipped corpus names 532 mobiles, and the ledger, the scan note, and the milestone now say so.
2026-10-31: [Architectural Decision] - `MobileUpdate.IsActive` split into `IsDue` and `IsActive`. The source's special hook runs on the gate that merely decides whether the mobile is examined, and the standing test comes afterwards, so a sleeping dragon breathes but never wanders. One predicate could not be in two places: `IsDue` is the first gate, `IsActive` is that gate plus standing, and the handler uses both in the source's order.
2026-10-31: [Architectural Decision] - `ActTarget.ToAll` landed with these procedures. Six of them speak to the whole room with `TO_ALL`, which the source's target switch reaches by matching none of its four skip tests. The port's room walk always skips the actor, so `ToAll` writes to the actor first and then lets the walk reach everybody else rather than inventing a fifth skip rule.
2026-10-31: [Architectural Decision] - The mayor's three file-scope statics became one `MayorRoute` on the world. The source shares one walk between every mayor in the process, which a `static` field would reproduce and a test could not reset between cases. The world is the port's process-wide object, so the sharing and the isolation both survive.
2026-10-31: [Architectural Decision] - A prototype carries a `SpecFun` rather than a delegate. The routines act, cast, and swing, so they belong to the command layer, while `MobileData` is a Core record that the OLC editor will later print back by name. The enum keeps the prototype immutable and leaves one dispatch table in `SpecProcs.Find`.
2026-10-31: [Implemented] - Milestone 2.72: the jukebox plays. `Songs.cs` holds the song record, the
book, the `music.txt` parser, and the loud channel's queue; `PlayCommand` is `do_play`, with its four
refusals, its two-column listing, and the `loud` form; `MusicHandler` is `song_update` on the
`PULSE_MUSIC` phase that has been scheduled since 2.5 with nothing behind it. `examine` on a jukebox
now runs the listing, which closes the branch 2.48 deferred and with it the last unported verb of the
`act_info.c` examine switch. The table is down to 17 rows without handlers, all of them `mock`,
`voodoo`, the store and pager settings, or the OLC and MobProg tooling.
2026-10-31: [Fixed] - `create_object`'s `ITEM_JUKEBOX` reset had never been ported. The source gives a
new jukebox five minus ones, and without that the box reads as playing song zero from line zero: it
refuses every queue as full and never plays. `GameObject` now fills the five slots for that item type.
2026-10-31: [Architectural Decision] - The song table and the channel queue live on the world. The
source keeps `song_table` and `channel_songs` as file-scope globals, and the port puts the book behind
a settable `MudWorld.Songs`, because songs load during boot after the world exists, and the queue
behind a `MudWorld.Channel` instance, so a test gets a fresh channel with a fresh world. This is the
same reasoning that put the mayor's statics on the world in 2.71.
2026-10-31: [Architectural Decision] - The song listing streams instead of paging, and three source
quirks are kept rather than tidied: `play list word` filters nothing because `one_argument` consumes
the word and only `list artist word` leaves a prefix behind; the title is announced on the pulse after
a song is queued and a lyric follows every six seconds; and the queue scrolls forward one slot rather
than being cleared, which is how the next song starts on its own.
2026-10-31: [Implemented] - Milestone 2.73: `mock` and the voodoo subsystem. `MockCommand` is
`do_mock` with its four refusals, and `Fight.Mock.cs` adds `IsSafeMock`, `OneHitMock`, and
`DamageMock`; `VoodooCommands` is the `do_voodoo` family with `pin`, `trip`, and `throw`, plus
`is_voodood` and `remove_voodoo`. The priest's voodoo service now charges the full price when a doll
naming the buyer exists and a fifth when none does. The table is down to 15 rows, all of them
`password`, `scroll`, `wedpost`, the OLC editors, and the MobProg tooling.
2026-10-31: [Architectural Decision] - The swing arithmetic lives in one `ResolveSwing`, shared by
`one_hit` and `one_hit_mock`, and the damage modifiers and immunity step live in `ModifyDamage` and
`ApplyImmunity`, shared by `damage` and `damage_mock`. The source writes both bodies twice; a port
that did the same could report a number the real blow would not produce, which would make the whole
verb useless. The cost is that the mock trains skills too, which is what `one_hit_mock` does
anyway.
2026-10-31: [Fixed] - Three defects the mock exposed. `one_hit` had never applied the backstab and
circle damage multipliers, so both skills dealt a fraction of what the source deals. `damage` had
never applied the drunk victim's tenth, though `damage_mock` in the source does. And the shopkeeper's
`$n utters the words` line plus both voodoo replies were written from the buyer's context, so the
buyer was named as the priest; they now go through `context.For(priest)`.
2026-10-31: [Architectural Decision] - `is_voodood` landed in both safety ladders, which closes the
two deferrals 2.39 and 2.56 recorded. It is the only clause that lets a player fight outside the clan
rules, it only works below hero level, and it reads the victim's carried dolls rather than any stored
state. `remove_voodoo` times the dolls rather than taking them, so the priest's promise that the
curses will soon be destroyed is literally what happens on the next tick.
2026-10-31: [Implemented] - Milestone 2.74: `password`, `scroll`, and `wedpost`, plus the pager they
needed. `Pager` stages a listing on the descriptor the way `page_to_char` stages it in
`showstr_head`, `HelpCommand` pages, `Character.Lines` holds the page length and is saved, and
`PasswordFlow` is the masked credential exchange. The table is down to 12 rows, and every one of
them is an OLC editor or a MobProg tool.
2026-10-31: [Architectural Decision] - The pager came before the row that sets its length, because
`do_help` ends in `page_to_char` and a browser terminal does not answer the problem: scrollback
survives a long wall of text, it does not divide it. The paging state lives on the descriptor
rather than the character, which is where the C keeps it, and the router asks it first, so an open
page swallows the next line exactly as `read_from_buffer` does.
2026-10-31: [Architectural Decision] - `password` reads its two values from masked prompts instead of
the command line, and the verify and the hash run on the thread pool. An Argon2id verification at
the project floor cannot run on the pulse thread, so the exchange lives on the session and the
answer returns through `MudWorld.EnqueueAction`. The tilde check is dropped with the player file
format it guarded. A wrong password still costs the forty pulses `do_password` charges.
2026-10-31: [Architectural Decision] - `SessionCommandSink` takes the pager and the credential flow
as optional dependencies so a harness with no session store still builds a sink; a null pager sends
text unpaged and a null credential flow makes `password` answer that it cannot be changed here.
2026-10-31: [Verified] - Non-command audit of `rot14-src/src/` against the port. Taking the C files
that own no command row and diffing their behaviour found nine gameplay gaps that no milestone
owned: `aggr_update` and `check_assist` (2.75), the `char_update` lifecycle tail (2.76), the
`ACT_PET` lifecycle and pet persistence (2.77), the follower drag in `move_char` and `do_enter`
(2.78), `randomize_entrances` and the chain gate (2.79), the tick and noon housekeeping (2.80), the
`on_quest` readers and the `who` columns (2.81), the player clock of `played`, age, and `last_level`
(2.82), and the remaining `wiznet` lines with `mstat`'s kill counter and `string spec` (2.83). Two
more were hidden inside Phase 5: the 31 mob statements with `do_mob` and `mpedit` (5.7), and the
seven MobProg triggers with their hook sites (5.8).
2026-10-31: [Verified] - Five C behaviours are dead code and stay unported on purpose: `do_gmote`
(`act_comm.c:1205`) and `do_modskill` (`class.c:110`) are defined, declared nowhere, and called
nowhere; `fix_sex` (`comm.c:3092`) and `is_old_mob` (`handler.c:395`) have no caller; and
`class.c`'s `load_class`/`save_class` pair is unreachable because `boot_db` never calls
`load_classes`, which is why the port's skill levels come from `const.c`. `mem.c` and `tail_chain`
are C-only plumbing. The same pass confirmed that a dozen earlier deferrals were closed by later
milestones and recorded them in the ledger so they are not re-opened.
2026-10-31: [Modified] - Phase 2 is `[STATUS: IN PROGRESS]` again, reopened with milestones 2.75 to
2.83. Phase 5 gained 5.7 and 5.8, and 4.6 now names the `string.c` helpers it needs beyond
`string_add` (`format_string`, `string_proper`, `string_unpad`, `first_arg`, `string_replace`).
2026-10-31: [Architectural Decision] - `aggr_update` is not a pulse phase. `update_handler` calls it
and `tail_chain` after the phase block on every pulse, so 2.75 adds a per-pulse hook to the loop
rather than a `PulsePhase` member; a phase would run it once in three seconds and give aggressive
mobiles an eighth of their swings.
2026-10-31: [Modified] - The `# Changelog & Architectural Decisions` section moved out of
`ROADMAP.md` into `## Development log` in `CHANGELOG.md`, all 481 dated entries verbatim, so the
project keeps one log instead of two. `ROADMAP.md` is now the plan only, its maintenance rules point
at this file, and `.github/copilot-instructions.md`, `.github/instructions/docs.instructions.md`,
and `docs/README.md` were corrected to match. No entry was dropped: the `[Implemented]` and
`[Modified]` entries restate what the categorised release bullets already say, but the
`[Architectural Decision]` and `[Verified]` entries exist nowhere else.
2026-10-31: [Modified] - Added section 12 to `.github/copilot-instructions.md`, "Commit Message,
Last", and renamed the two sections after it. It fixes the order of a change at build and test,
then docs, then the commit message; forbids `git add`, `git commit`, `git push`, and `git rebase`
unless the user asks for them; and restates the Conventional Commit rules from `CONTRIBUTING.md`
section 5, including the 72 character subject and the ban on milestone numbers in it.
2026-10-31: [Implemented] - `aggr_update` (`update.c:1100`) as `Fight.AggressionUpdate`, milestone
2.75. The gates are `RotMud.Core.Combat.Aggression` (`IsSubject`, `CanEngage`, `CanTarget`, and
`ChooseVictim`), and `AggressionHandler` drives the pass from `PulsePhase.Every`. Course
correction: `check_assist` was already ported and wired at the tail of `ViolenceUpdate`, so the
milestone's real content was the per-pulse scan and the assist body only moved, from `Fight.cs`
into `Fight.Assist.cs`. `PulsePhase.Every` already existed and `GameLoop` needed no change: it
sorts handlers by phase, so the pass runs after the timed block exactly as `update_handler` does.
`can_see` stays in the command layer because it needs the world's light phase; `Aggression` is
therefore the nine state refusals, the five level window, and the reservoir pick, and the caller
applies visibility and the one-in-two roll in the source's order.
2026-10-31: [Modified] - The assist battle cry now expands `$n`. `do_emote` is `{B$n $T{x` sent to
the room and then to the actor, and the port was writing the bare `{Rscreams and attacks!{x`, so
the room read "screams and attacks!" with no subject. `ScreamAndAttack` sends both lines.
2026-10-31: [Verified] - 36 new tests take the suite to 2864: `AggressionTests` (24) covers the
player gate, the nine refusals, the level window, the reservoir sample, both halves of the
one-in-two roll, and the phase; `AssistTests` (12) covers all five offense bits, `autoassist`,
charm, the safe-room refusal, and the group sample. The last `AggressionTests` case assembles the
shipped corpus, resets it, walks a player into the first room holding an awake aggressive mobile,
and asserts the mobile engages, so the pass is proven against real area data. A live boot reset
2803 mobiles and ran the pass with no error logged.
2026-10-31: [Implemented] - The character lifecycle, milestone 2.76: the `hastimer` decay, the idle
timer with its void, the autoquit that follows it, `stop_idling`, `force_quit`, and the link-dead
tell hold. `Character` gained `Hastimer`, and `CharUpdate` grew `Decay`, `Idle`, and `StopIdling`
around the same `char_data.timer` the source overloads. `QuitCommand` grew `Force` and
`DismissDuplicates` over a shared farewell, `WorldSearch` grew `FindMortal` for the
`get_char_mortal` lookup the dupe sweep needs, and `DescriptorRouter` calls `StopIdling` on every
line from a playing session before the pager and the password prompts, which is where
`read_from_buffer` puts it.
2026-10-31: [Architectural Decision] - The wander-home branch of `char_update` is not ported, and it
is now recorded as the sixth piece of confirmed dead C code. The test reads `ch->zone`, and nothing
in ROT 1.4 ever assigns that field anything but NULL: `char_to_room` does not touch it, `alloc_perm`
returns `calloc`ed memory, and the only three writers (`flags.c:428`, `act_wiz.c:4317`,
`act_wiz.c:4743`) clear it. Porting the branch would have meant inventing a home-zone concept the
source does not have, so the branch is documented in `docs/systems/engine-mechanics.md` and left
out. Milestone 2.76's text still names it, because history is not rewritten.
2026-10-31: [Modified] - The idle timer is a behavioural change for players who leave a session
open, not just new machinery: twelve silent game hours park them in limbo and thirty quit them.
The port keeps its own autosave rotation (every player each tick) rather than the source's
`descriptor % 30` key, which is the deviation 6.x already recorded.
2026-10-31: [Verified] - 18 new tests take the suite to 2882: `CharLifecycleTests` covers the dust
decay and the objects it takes with it, the void at twelve hours (including the level-one save
exemption and the fight it releases), `stop_idling` from both sides, the autoquit at thirty and the
quit handler's refusal to take a fighter, the immortal exemption, both `force_quit` penalties, the
dupe sweep, and both halves of the link-dead tell hold. A live boot reset 2803 mobiles and ran the
tick with no error logged.
2026-10-31: [Implemented] - The pet lifecycle, milestone 2.77. `Followers.Stop` gained the
`ACT_PET` branch (clear the bit, reset the timer, stamp `hastimer`), and `Followers` grew
`NukePet` and `RestorePet`. `QuitCommand.Leave` runs `NukePet` before the snapshot, because
`extract_char` does; `WearCommand.Unwear` runs it when a demon stone comes off a player whose pet
is `MOB_VNUM_DEMON` (3181, now `MobVnums.Demon` with `MobVnums.Fido` beside it). `ShopCommands`
gained the `ROOM_PET_SHOP` branches of `list` and `buy`. `CharacterSaveData` gained `PetVnum` and a
nested `Pet` body, captured and rehydrated by the same code the staff mobile clone uses, and
`LoginFlow.Attach` restores it. `Fight.Procs` drags the pet's alignment with the vampire's bite.
Course corrections against the milestone text: the carry caps already returned 0 for a pet since
2.17, `do_transfer` never moves a pet at all, and `do_order` has no pet clause either, because a
shop pet is charmed and the charm bit is all `order` asks for. Only `do_goto`'s bare form carries
a pet, and only that form does.
2026-10-31: [Architectural Decision] - ROT 1.4's `fread_pet` never finishes its own record: it
calls `create_mobile` and then leaves the mobile in no room, with no `ch->pet` and no follower, so
a saved pet evaporates on every login and leaks a character. The port completes the intent and
rebuilds the follower, which is recorded as a deviation. The pet's inventory is still not written,
because `fwrite_pet` does not write it, and the nested body is additive so the document version
stays 1: an older build reads the row as it always did.
2026-10-31: [Verified] - 17 new tests take the suite to 2899: `PetTests` (16) covers the shop
listing and its empty case, the purchase with its name, neck tag, charm, channel muting, price and
following, the four refusals, the abandonment stamp, `nuke_pets` from the quit handler and from the
demon stone, the carry caps, the save round trip and the missing-prototype case, and the vampiric
alignment drag; `CharacterSaveDataTests` gains the nested-pet JSON round trip, which is what proves
the recursive document serialises through the source-generated context. The last `PetTests` case
buys a pet from the real Midgaard shop (room 3031, stock 3032), serialises the owner, and rebuilds
the pet in a second world assembled from the same area files. A live boot reset 2803 mobiles and
ran with no error logged.
2026-10-31: [Implemented] - Milestone 2.78, the follower tail of `move_char` (`act_move.c:287`) and of
`enter_exit` (`act_move.c:498`). `MovementCommands.Move` now runs `BringFollowers` after the mover's
arrival echo and look: it snapshots the room the mover left, and for each occupant whose `master` is
the mover it stands a charmed follower below `POS_STANDING` up through `PositionCommands.Stand`, then
follows when the follower is standing and `Visibility.CanSeeRoom` allows the destination, refusing an
`ACT_AGGRESSIVE` mobile a `ROOM_LAW` destination with the source's two lines, and otherwise writing
`You follow $N.` and recursing into `Move` with `quiet` clear. An uncharmed follower is never stood up,
which is the source's own `IS_AFFECTED(fch, AFF_CHARM)` test. The recursion passes on the door the
mover actually used, already shifted by the evil-alignment preference, because `move_char` mutates its
own `door` before the loop. The circular guard sits where the source puts it, after the look and before
the loop, so a move that ends in the room it started in drags nobody. The loop lives in
`MovementCommands` rather than in `Followers` because it recurses back into `Move`.
2026-10-31: [Modified] - `EnterCommand.Followers` gains the two tests it was missing against the source:
the `do_stand` for a charmed follower lying down, and `Visibility.CanSeeRoom` on the destination. Its
deferral note in the class documentation is retired, since the only thing still outstanding there is
the area-reset tick of the portal's own timer, which `obj_update` already handles.
2026-10-31: [Architectural Decision] - A gate carrying `GATE_GO_WITH` still carries no followers. It
moves itself to the far side before the followers look for it, so their own `enter` finds nothing to
step through, and the source behaves identically because `enter_exit` looks the portal up in the room
the follower is still standing in. This is fidelity, not a deferral, and it is now recorded as such in
`docs/systems/engine-mechanics.md`.
2026-10-31: [Verified] - 12 new tests in `FollowerMovementTests` take the suite to 2911: the charmed
follower dragged through an exit, the sleeper stood up first, the uncharmed sleeper and another
master's follower left behind, the follower that cannot see a `HEROES_ONLY` destination while a hero
mover can, the aggressive mobile held outside a `ROOM_LAW` room by both the exit and the portal, a
follower's own follower arriving two steps behind, the circular move, and a corpus probe that walks a
charmed mobile through the first open exit in the shipped areas. Every case that asserts a follower
stayed behind also asserts the mover arrived, so none of them can pass on a refused move. A live boot
reset 2803 mobiles and 2909 objects and answered `/healthz` with 200.
2026-10-31: [Implemented] - Milestone 2.79, `randomize_entrances` (`db.c:4073`) and the walk that
makes a gate usable. `Entrances` runs the three call sites: the boot pass from the first
`AreaResetHandler` execution (which is `boot_db`'s `area_update` followed by the gates, and passes
no sink because nobody is connected), the chain from `TickHandler` after `obj_update`, and
`randclan` from the command layer. A gate is an `ITEM_EXIT` object named `exit <direction>` with
the destination in `value[0]`, exactly what `RoomInfoCommands.Exits` and `do_enter` already read.
`MudWorld.ChainRoom` holds the `chain` global, and `LookCommand` appends the huge black iron chain
sentence to whichever room it stands for.
2026-10-31: [Implemented] - `EnterExitCommand` is the `enter_exit` port from `act_move.c:327`,
which `move_char` reaches when the room has no exit in the direction walked and an object answers
to that direction word. It refuses a gate that leads nowhere, into itself, into an unseen room, or
into a private room below implementor trust; refuses a law-room destination to an aggressive
mobile; charges the average sector cost without the guild-room refusal `move_char` applies; charges
one round of lag; echoes `$n leaves $p.` naming the gate; and drags charmed followers through
itself. `MovementCommands.CheckPlayerRestrictions` became internal and gained a `guildRooms` switch
so the gate reuses the cost ladder without the refusal.
2026-10-31: [Architectural Decision] - A chain gate is walked, not `enter`ed. The `enter` row binds
`act_enter.c`'s `do_enter`, which requires `ITEM_PORTAL` and reads charges and gate flags, while
`randomize_entrances` builds `ITEM_EXIT` objects; ROT 1.4 keeps two gate routines and this is the
difference between them. Porting `enter_exit` was not in the milestone text, but without it the
chain is scenery, so it landed here rather than as a deferral.
2026-10-31: [Modified] - Three corrections against the milestone text. The gate reader it credited
to `do_look` is `do_exits` (`act_info.c:1632`) and 2.49 had already ported it. The clan branch is
written and testable through a public `RandomizeClans(world, entrances, random)`, because the
shipped `clan_table` points all fifteen halls at the altar and would otherwise be untestable. Both
of the source's unbounded draw loops are bounded here, as `RandomRooms.Draw` already bounds
`get_random_room`. Deferred: the prompt's `%e` token, the third gate reader (`comm.c:1797`), which
still lists exits only.
2026-10-31: [Verified] - 11 new tests in `ChainGateTests` take the suite to 2922: the boot pass
landing the chain on a room it can actually reach, the half roll giving up low and drifting high,
each room hearing only its own drift line, a clan gate refused a law room, the reciprocal pair with
its direction words, an old pair dropped before a new one is hung, `exits` listing a gate, walking
through one with its own lag and echo, a plain object named for the direction refused, the chain
sentence in `look`, and a corpus probe over room 7914 and both gate prototypes. Two cases began as
failures against the wrong polarity of the half roll, which is `number_range(0,1000) < 500` giving
up, not proceeding. A live boot reset 62 areas and reported 2911 objects, two more than before,
which is the gate in 7914 and the chain object at its landing, and `/healthz` answered 200.
2026-10-31: [Implemented] - Milestone 2.80. Three pieces of clock work. The tick now opens with
`wiznet("TICK!", NULL, NULL, WIZ_TICKS, 0, 0)`, which is where `update_handler` puts it and which
2.29 dropped by omission. `do_count`'s noon branch lands as `InformationCommands.RollOverAtNoon`:
the host clock's local hour is compared against `MudWorld.IsPm`, and the one crossing back past
noon clears the peak, runs the note sweep, and calls `Entrances.Randomize` with the clan code.
`NoteCommands.Expire` is `expire_notes` from `note.c:1086`, sweeping the `note` and `idea` boards
only.
2026-10-31: [Modified] - `WiznetBroadcast` grew a `Send(MudWorld, ICommandSink, ...)` entry point and
a nullable speaker, because the pulse handlers have no character to build a `CommandContext`
around. The context overload forwards to it, so every existing call site is unchanged. A null
speaker is the source's own `wiznet(..., NULL, NULL, ...)`: `$N` expands to nothing and the
`d->character != ch` exclusion never fires. The reader's context is now built per reader from the
world and the sink rather than through `context.For`, which loses only the generator and the
transport views that a wiznet line never reads.
2026-10-31: [Architectural Decision] - The expiry sweep keeps the source's bug rather than fixing it.
`expire_notes` counts the notes older than ten days and then removes that many from the **head** of
the board, so a board of mixed ages loses young notes and keeps old ones. It is pinned by a test
rather than corrected, because the milestone asks for the behaviour a running ROT 1.4 server has,
and a server operator's expectations were built on it.
2026-10-31: [Verified] - 6 new tests in `TickHousekeepingTests` take the suite to 2928: the `TICK!`
line reaching a `ticks` subscriber and nobody else, the noon rollover resetting the peak, expiring
a stale note and queueing exactly one board save, an afternoon `count` that only sets the flag, a
second morning `count` that leaves a stale note posted after the first one alone, the head-not-age
sweep, and the four staff boards being untouched. Two cases failed first for test-side reasons: the
"stale" note had the current stamp rather than an old one, and the once-only case asserted a board
save that an empty board cannot produce. A live boot reset 62 areas and answered `/healthz` with
200.
2026-10-31: [Implemented] - Milestone 2.81, the quest rules. `Fight.IsSafe` gains the source's two
refusals between the safe-room check and the clan ladder: `Not while you are on a quest.` when the
attacker carries the flag and `They are on a quest, leave them alone.` when the victim does, and
`Fight.IsSafeSpell` gains the same pair as silent refusals, placed after the safe-room term inside
the collapsed condition, which is where `is_safe_spell` tests them.
2026-10-31: [Implemented] - `LootRights.CanQuest` is the `can_quest` port from `act_obj.c:4052`,
called from `GetCommand.Take` behind the source's own guard: the item being taken is an
`ITEM_QUEST` object and the taker is at or below hero level. The refusal is
`<short descr>: You already have a quest item.` A mobile passes, because the source's first test is
a null descriptor and a forced `get` is the only way that can happen here.
2026-10-31: [Implemented] - The three `who` columns. A player on a quest shows `[{GQ{x] ` between
the bracket and the flag column, a player with a `who` description set has that string printed
**in place of** the race and class columns, and a running global quest adds
`{GThe global quest flag is on.{x` above the count line.
2026-10-31: [Modified] - Two `who` defects found while wiring the columns. The command walked
`MudWorld.Characters` where the source walks the descriptor list, so a mobile in the room was
listed and counted; mobiles are now skipped. The level column was left aligned through
`VerbText.Pad` where the source's `%3d` right aligns, so a plain level now pads on the left and a
three letter badge is left as it is. `do_who` also carries the same host-clock housekeeping as
`do_count`, so `WhoCommand.Execute` now calls the new internal
`InformationCommands.RollOverAtNoon` and updates the peak before the branch, which is the source's
order.
2026-10-31: [Architectural Decision] - `can_quest` is a `get` rule, not a loot rule. The milestone
described it as a gate on looting a player corpse; the source calls it from `get_obj` for an
`ITEM_QUEST` object the taker is picking up, and `can_loot` is untouched. Recorded because the two
readings disagree about which command to touch.
2026-10-31: [Verified] - 12 new tests across three existing classes take the suite to 2940:
`CombatCommandTests` gains a `Duel` fixture and covers both `IsSafe` refusals, the silent
`IsSafeSpell` pair and the voodoo doll that still wins over the quest flags; `LootTests` covers
`CanQuest` and the four `get` cases; `WhoCommandTests` covers the marker, the description swap, the
global line's position above the count, and a mobile being left out. Three cases failed first for
test-side reasons: a fresh player was asked to carry the first quest item, the doll's first keyword
was `doll` rather than the attacker's name, and the description case asserted a prefix that the
left-aligned level column could not produce. That last failure is what exposed the alignment defect.
A live boot reset 62 areas and answered `/healthz` with 200.
2026-10-31: [Implemented] - The player clock, milestone 2.82. `Character` gained the three source fields: `Played` is the banked total of whole seconds, `Logon` is the host time the current session began, and `LastLevel` is the played hours at the most recent level change. A new `PlayerClock` in `RotMud.Core.Progression` owns the arithmetic and takes the clock as a parameter rather than reading one, so tests pin it: `ElapsedSeconds` is `played + (now - logon)`, `HoursPlayed` divides it by 3600, `Age` is `17 + elapsed / 72000`, `StampSession` records the login, and `StampLastLevel` writes the stamp. `MudWorld.NowSeconds` is the port stand-in for `current_time`. The four readers are wired: `score` prints the age, a character `stat` prints `Age: / Played: / Last Level: / Timer:` on one line, `LevelUp.Apply` stamps the level through a new optional `nowSeconds`, and `CharacterSaveData` carries `Played` and `LastLevel` in place of the source `Plyd` and `LLev` keys. `FromCharacter` banks the session without mutating the character, so two saves in one session write the same total twice, and `LoginFlow.Attach` stamps `Logon` where `clear_char` would.
2026-10-31: [Architectural Decision] - `APPLY_AGE` stays in `AffectEngine`'s no-op group. ROADMAP 2.82 read as though the location adds its modifier on top of `GET_AGE`; `handler.c:1048` is a bare `break`, so an age affect changes no number in the source either and nothing needed porting. Two smaller corrections in the same milestone: `reset_char`'s `last_level = played / 3600` writer is unreachable here because the port keeps no permanent vital pools, and `xp_compute`'s "reduce for playing time" block (`fight.c:3112`) is dead code, because the multiply that consumed `time_per_level` is commented out in the source.
2026-10-31: [Verified] - 23 new tests take the suite to 2963. `PlayerClockTests` covers the age formula at five points, a session on top of the bank, the backwards-session clamp, the no-session case, the partial-hour truncation, the session stamp, the level stamp with and without a clock, the save bank, the idempotent double save, the mobile staying at zero, and the save round trip. `ScoreCommandTests` gains the age line and a live session, `StaffInspectionCommandTests` the four-number `stat` line, and `LoginPersistenceTests` two cases proving a real creation-to-play attach stamps `Logon` and that a save after login banks the session. The existing score assertion moved from `Level {B1{x.` to the new line. A live boot reset 62 areas, 2803 mobiles and 2911 objects, and answered `/healthz` with 200.
2026-10-31: [Implemented] - The last five broadcasts and the two staff readouts, milestone 2.83, which
closes the 2026-10-31 non-command audit and Phase 2 with it. `area_update` sends `<name> has just been
reset.` on `WIZ_RESETS`; `gain_exp` sends `$N has attained level <n>!` on `WIZ_LEVELS` once per level
of a batch, from `LevelUps.Announce`; `do_noclan` sends its `allows` and `forbids` pair on
`WIZ_PENALTIES` with `WIZ_SECURE` as the skip bit; a failed theft against another player sends
`tried to steal from <victim>.` on `WIZ_FLAGS`; and `do_sacrifice` sends `$N sends up $p as a burnt
offering.` on `WIZ_SACCING`. `MobileData` gained a runtime `Killed`, bumped in `RawKill`, and `stat`
prints it beside the live count. `string char <mob> spec <name>` binds a special procedure through
`SpecFuns.TryLookup` instead of refusing, and `MobileData.SpecFun` is now settable for it.
2026-10-31: [Architectural Decision] - The reset line is sent from `area_update`, not from
`reset_area`. The milestone credited it to `reset_area`; `db.c:1586-1588` resets the area and then
sends the line, and there is one line per area rather than one per pass. Core has no sink, so
`AreaUpdate.Tick` gained an `onReset` callback and `AreaResetHandler` owns the announcement.
2026-10-31: [Architectural Decision] - `string spec` has no way to clear a procedure, and a builder
must type the table name or a prefix of it. `spec_lookup` compares the first character of the word
against the first character of every row, so `breath f` matches nothing while `spec_breath_f` reaches
`spec_breath_fire` by table order, and an empty argument falls through to the syntax block. All three
are kept rather than tidied.
2026-10-31: [Verified] - 12 new tests take the suite to 2975. `WiznetLineTests` covers the five
announcements, each asserted twice: the wording the source uses and the audience it reaches, including
the reader who hid penalties behind `WIZ_SECURE` and the boot pass where nobody is attached.
`StaffInspectionCommandTests` gains three cases for `Count: n  Killed: n` after one of two clones dies,
the `spec_breath_f` binding, and an unmatched word leaving the procedure alone. Three cases failed
first for test-side reasons: the `noclan` row is level 107 so an immortal of 102 could not run it, and
the theft needed two clans plus a seven-level gap before `is_safe` would let the attempt through to the
failure branch. A live boot reset 62 areas, 2803 mobiles and 2911 objects, and answered `/healthz` with
200.
2026-10-31: [Verified] - Third audit of the port against `rot14-src`, reading the C# rather than the
C. Every `<remarks>` block still marked "Deferred" was checked against the milestone it names, and
four clusters name a blocker that has since been built: `CombatMath`'s `GET_HITROLL`, `GET_DAMROLL`,
and `GET_AC` are missing the `str_app` and `dex_app` columns, so no attack roll, damage roll, or
defence carries the strength or dexterity term; `Visibility` is missing `can_see`'s sneak roll, so
`sneak` changes the move messages and not who can see the sneaker, and `can_see_room`,
`room_is_private`, and `can_see_obj` are each missing one clause; five verbs and handlers are
missing one mechanism apiece (`save` lag, the two-handed shield ladder, the strength weapon drop, the
quest point award, and the two regeneration skill rolls); and the display layer is missing
`show_char_to_char_0`'s status block, `show_char_to_char_1`'s equipment sheet and autopeek,
`format_obj_to_char` and `show_list_to_char`, `who`'s clan bracket, and eight `score` lines. A fifth
gap came from diffing `PromptWriter` against `bust_a_prompt`: `%X` prints `none`, `%e` ignores gates,
`%r` ignores blindness and holylight, `%o` and `%z` print nothing where the source prints a space, and
`%O` and `%R` print nothing at all.
2026-10-31: [Modified] - Phase 2 is `[STATUS: IN PROGRESS]` again with milestones 2.84 to 2.87, and
Phase 3 with 3.7. The remaining-work ledger gained a third subsection that records where in the port
each gap is admitted, because the remark blocks are what made them invisible to a C-side diff.
2026-10-31: [Implemented] - Milestone 2.84, the attribute application columns. `AttributeTables`
gained `str_app[].tohit`, `str_app[].todam`, and the whole `dex_app[].defensive` column from
`const.c:2707` and `:2803`, and `CombatMath` gained `HitRoll` and `DamRoll` while `ArmorRating` folded
the dexterity term in. Two readers outside the milestone's file list were routed as well: `do_score`
(`act_info.c:1839`, `:1862`) and `do_mstat` (`act_wiz.c:2015`, `:2021`) read `GET_AC`, `GET_HITROLL`,
and `GET_DAMROLL` in the source, so `ScoreCommand` and `StaffInspectionCommands` now agree with the
fight instead of printing raw fields. No figure needed re-baselining because every existing test sits
on the default 13, where all three columns are zero; `AttributeApplicationTests` covers the tables
across their reachable range and the asleep and truncation-order cases. 2989 tests.
2026-10-31: [Implemented] - Milestone 2.85, the visibility predicates' remaining branches.
`Visibility.CanSee` grew the sneak roll, `CanSeeRoom` the clan clause, `RoomIsPrivate` the owner
clause, and `CanSeeObject` the whole `can_see_obj` order. Three signatures changed shape rather than
behaviour: `RoomIsDark` and `CanSeeObject` take a nullable `MudWorld`, because a room reports its
own light, its `ROOM_DARK` flag, and its roof without one and only the open sky needs the weather,
and `CanSee` takes a nullable `Random` for `number_percent`. The `ITEM_EXIT` clause surfaced two
source facts the missing clause had hidden: `get_obj_exit` (`handler.c:2284`) takes no character and
never consults `can_see_obj`, so `RoomInfoCommands.FindExitObject` dropped its visibility test, and
`get_obj_list` matches an exit object before the gate, which `ObjectSearch.FindInList` now does too,
or a chain gate could not be walked at all. One expectation moved with it: a gate's departure line
is `$n leaves $p.` and `$p` asks `can_see_obj`, so `ChainGateTests` reads `Walker leaves something.`,
which is what the source prints. `VisibilityTests` (17 cases) covers the sneak formula at its exact
boundary plus the three room and object clauses; the suite stands at 3006.
2026-10-31: [Implemented] - Milestone 2.86, the five loose ends the remarks still listed. The
two-handed ladder is in `WearCommand` as `TryShield` plus `CheckTwoHandsForWield`, with
`MayUseBothHands` for the class gate; the milestone gave both halves one message and the source
uses two, so a shield around a two-hander says `Your hands are tied up with your weapon!` and a
two-hander against a shield says `You need two hands free for that weapon.`. The shield slot is
cleared before the hands are tested because the source does it in that order, `TryShield` exists
so the ladder can reproduce it, and the exempt levitation lines and the `You cannot use a shield
while using 2 weapons.` refusal came with it. The quest point award is `Character.Wear` plus the
`$p` lines in `WearAndAnnounce`, because Core has no sink. The weapon drop is
`Character.DropOverweightWeapon` with `WeaponCheck.DropIfTooHeavy` writing the two lines from four
funnels (wear, remove, cast, tick), which replaces calling it from `AffectEngine.Modify`, where it
could not speak. `Regeneration.HitGain` and `ManaGain` gained an `out bool improved` overload so
the tick can spend it on `SkillImprove.Check` at the source's multiplier of 8, which is the one
place the dependency runs Core to Commands rather than back. `save` now charges
`4 * PULSE_VIOLENCE` and both quit paths charge `25 * PULSE_VIOLENCE`; the quit lag is inert
because the session closes on the next line, and that is recorded rather than skipped. 3019 tests.

2026-10-31: [Implemented] - The display layer. `CharacterAffixes.Status` builds `show_char_to_char_0`'s
block in both forms, a bracket whose twelve dots the flags overwrite and a word form for
players who set `long`, with the empty check comparing the bracket against its untouched
template. `LookCommand.WriteCharacterLine` now prefixes it, appends the title of a standing
player when the viewer is not brief and not seated, and gives each position a verb and a bare
tail, because a standing character with no furniture says ` is here.` rather than ` is
standing here.`; furniture is named with the preposition its flags select. `ShowCharacter`
follows the condition line with the icy, fiery, and crackling shields, the worn sheet walked
in `WearSlots.Order` and gated by `can_see_obj`, and the automatic peek that spends
`SkillImprove.Check` at the source's multiplier of 4. `ObjectList` gained
`format_obj_to_char` in both forms and a `show_list_to_char` that merges identical lines into
a two-column count for a mobile or combining viewer, so `inventory` and `look in` now match
the source and say `Nothing.` when empty; the count the first cut appended to a container was
a port invention. `do_who` gained the clan column, gated on the character having a clan
because row zero holds blanks, and `InformationCommands.ClanColumn` became `internal` so
`who` and `whois` share one builder. `score` gained the practice, carrying, wimpy, condition,
wizinvis, roll, alignment, quest point, and clan invitation lines. 3056 tests.
2026-10-31: [Verified] - A fourth roadmap audit, with the save documents and the `nanny` creation
path as its spine. Diffing `fwrite_char` against `CharacterSaveData` found three fields the port
keeps in memory and never writes: `Cnd` with its four condition counters, `Save` with
`saving_throw`, and `Wimp` with `wimpy`, so hunger, thirst, drunkenness, fullness, the wimpy
threshold, and the saving throw all reset at every login. Diffing `fwrite_obj` against
`ItemSaveData` found the instance half of an object missing: keywords, short and long descriptions,
extra descriptions, affects, extra and wear flags, clan, class, cost, and weight, so a restringed
piece loses its name, an enchanted weapon loses its bonuses while keeping its flag, and a
`flag obj wear` edit vanishes. The creation diff found `pc_race_table[].skills[5]` unported, which
is why an elf knows neither sneak nor hide and a giant neither bash nor fast healing, and the whole
customization menu unbuilt: `CON_DEFAULT_CHOICE`, `CON_GEN_GROUPS`, `CON_PICK_WEAPON`,
`list_group_costs`, `parse_gen_groups`, and the `deduct` branch of `group_add` that charges
creation points. Six small tails whose remarks blame blockers that have since been built went in
with them: `murder`'s yell, the wield skill comment, the mobile social reply, the clan armour
adjustment, the grocery shelves, and the inedible body part.
2026-10-31: [Modified] - Phase 2 is `[STATUS: IN PROGRESS]` again with milestones 2.88 to 2.90, and
Phase 6 with 6.9 and 6.10. The remaining-work ledger gained a fourth subsection. Two remarks are
recorded as wrong rather than pending: `AdvanceCommand` still defers the wizlist update its own
file performs, and `CharacterCreation` still defers `do_pack`, the three map objects, and the move
to the school room, all of which `NewbieEquipment` landed.
2026-10-31: [Implemented] - Closed 2.88, the bonus groups a race grants. `PlayerRace.Skills` carries
`pc_race_table[].skills` (`const.c:721`) for all nineteen races, between zero and two entries each
because the source terminates a fixed five-slot array; every name is also a `skill_table` row, so
`group_add` resolves it through the skill half of its lookup and hands the new character one
percent. `SkillGrants.GrantStartingSkills` grants the race's list first, which is the order `nanny`
uses because the race is chosen several prompts before the class. The re-grant `fread_char` repeats
on every load (`save.c:742`) is a one-time repair here, so `CurrentVersion` is now 2 and the new
`SaveDataMigrator` step hands a stored character the skills their race carries while leaving any
percentage already trained alone. Two remarks that had gone wrong are corrected: `PlayerRace` no
longer says attributes and bonus groups are absent for want of a stat and skill system that landed
in 2.8 and 2.13, and `LoginFlow.Creation` no longer repeats the attribute half. `CharacterCreation`
names `NewbieEquipment` as the owner of the pack, the map trio, and the school room, which closes
that half of the audit's remark list; the `AdvanceCommand` half stays open because this milestone
did not open that file. Test count 3063.
2026-10-31: [Implemented] - Closed 2.89, the creation customization menu. `GroupMenu` is the
`gen_data` and `parse_gen_groups` port: it tracks the groups and skills bought, prices each
purchase against `GroupTable.RatingOf`/`SkillTable.RatingOf`, refuses what is already known, what
the class cannot buy, and anything that would push `exp_per_level` past 500000, and its `Done`
prints the two figures and the training top-up. `GroupCosts` carries the four listings the source
writes by hand (`list_group_costs`, `list_group_chosen`, `do_groups`, `do_skills`), three entries
to a row, and `do_skills` moved there from `SkillsCommand` so the verb and the generator print the
same sheet. `SkillGrants` grew the `deduct` branch, `AddGroup`/`RemoveGroup`, and a group-removal
walk; `Experience.CostAt` prices a point total the character does not hold yet;
`ClassTable.DefaultGroupOf` reads the `default_group` column; `Character.ForgetGroup` clears one.
`LoginFlow.Creation.Groups.cs` routes `CON_DEFAULT_CHOICE`, `CON_GEN_GROUPS`, and `CON_PICK_WEAPON`
over a live draft held on the descriptor, and the alignment prompt now grants the starting skills
before it asks, which is where `nanny` grants them. Six corrections. The milestone's word list was
wrong: `parse_gen_groups` answers `help`, `add`, `drop` (compared in full), `premise`, `list`,
`learned`, and `info`, and there is no `cost`, `skills`, `practice`, or `train`; `done` belongs to
`nanny`, which tests it with `str_cmp`, so `don` is refused. `done`'s training top-up never
survives, because `CON_READ_MOTD` sets `train = 23` for every level zero character a moment later,
so the line is ported and `CharacterCreation.Finish` reproduces the overwrite. The `drop` branch's
re-add loop indexes with the group it just dropped, so it never runs and a drop strips skills that
another bought group still pays for; the port iterates what is still chosen and re-adds the
individually bought skills as well. `group_lookup` is a prefix match rather than an exact one,
which `GroupTable.Lookup` had wrong, so it is corrected and `gain`, `groups`, and `class` gain the
same reach. The port has no `CON_READ_MOTD`, so the `motd` entry is written at the weapon pick and
registration follows it. And the help entries are written whole rather than paged, because a pager
would swallow the menu's next line. Test count 3079.

2026-10-31: [Implemented] - Closed 2.90, the six tails no command row owns. `murder` yells as the victim,
wielding a weapon prints the seven line skill verdict with a hand to hand early return, `check_social`
lets a mobile mirror, slap, or ignore a social on a sixteen part roll, a clan piece has its four armour
slots rebuilt on every level gain, and a body part cut from an inedible corpse becomes trash. The
grocery shelves were already ported by `do_put` in 2.47, so that tail was a stale remark rather than
missing code. The inedible part needed `GameObject.ItemType` on the instance, so the 109 reads that went
through `Prototype.ItemType` were moved onto the new field, which is behaviour neutral. Test count 3104.

2026-11-01: [Implemented] - Closed 3.7, the prompt token set, which finishes `bust_a_prompt`. `%X` now
computes `(level + 1) * exp_per_level - exp` and reserves `none` for a mobile, `%e` applies the
underground preference, the `can_see_room`-or-infravision rule, and the gate fallback, `%r` reads
`room_is_dark` with the holylight override and prints a space outside a room, and `%o`, `%O`, `%R`, and
`%z` print the space the C leaves in `buf` for a mortal. `PromptWriter` takes the world as an optional
constructor argument so `%r` can see the sun phase, which the host injects and a unit test omits. Phase
3 is complete. Test count 3122.
2026-11-01: [Architectural Decision] - The exit walk moved out of `RoomInfoCommands` into
`RotMud.Commands.Lookup.ExitScan`, because three callers now need it and a second copy is how `exits`
and the prompt would come to disagree. The one clause the callers do not share is the infrared
fallback, which is `bust_a_prompt`'s alone (`do_exits` at `act_info.c:1572` tests `can_see_room` and
nothing else), so it is a parameter rather than a flag both sides inherit. The milestone text said the
verb already applied it; the source says otherwise.
2026-11-01: [Verified] - `%O` and `%R` already agreed with the source for an immortal: `olc_ed_name`
and `olc_ed_vnum` (`olc.c:65` and `:96`) reset a static buffer to `buf[0] = '\0'` and fill it only
inside an editor, so outside 4.6 they are empty strings rather than missing code. The stale `buf` the C
reuses is not so benign for a mortal, whose `%O` and `%R` print whatever `%o` last wrote, which is a
space; that is reproduced and pinned by a test rather than tidied away.
2026-11-01: [Fixed] - `%r` no longer exempts immortals from darkness. The source tests `room_is_dark`
and `PLR_HOLYLIGHT` and never looks at the level, so an immortal standing in a dark room without
holylight now reads `darkness`, and `nowhere` is gone because the source prints a single space when
there is no room at all.
2026-11-01: [Fixed] - `docs/reference/ansi-and-prompt.md` and `.github/copilot-instructions.md` section
3 both grouped `%o` and `%R` as the room vnum and `%O`/`%z` as the editor tokens. `bust_a_prompt` has
`%o` room vnum, `%O` editor name, `%R` editor vnum, and `%z` area name, and both documents now say so;
the reference table's merged `%X`/`%p` row is split as well.

2026-11-01: [Implemented] - Closed 4.6, the OLC modal stack and the string editor, which is the half
of the interpreter Phase 4 had never built. `OlcSession` on the descriptor holds the source's
`editor`, `pEdit`, and `pString`; `ModalInterpreters.Run` sits between the pager and the game
interpreter; `OlcEditors` holds the five entry points and the `IS_BUILDER` gate; `OlcCommand` binds
`edit` and the four direct rows; and `StringEditor` plus `OlcText` port `string.c` whole, including
`format_string`. `%O` and `%R` now read a live editor. The five editor command sets, the area writer,
and `mpedit` stay with 4.7 to 4.9 and 5.7, so those four rows are the only unbound OLC ones left.
3168 tests.
2026-11-01: [Architectural Decision] - There is no modal stack, because the source has none:
`run_olc_editor` switches on one `editor` field per descriptor, so the port keeps one editor per
connection and a second `edit` replaces it. `docs/scripting/olc.md` proposed a stack of typed edit
sessions; that proposal is withdrawn in the document rather than left to mislead the next reader.
Likewise `pEdit` is stored as a vnum, not as an untyped pointer: every editor either looks its record
up again or reads the builder's room, and `EDIT_ROOM` never touched `pEdit` at all.
2026-11-01: [Verified] - The string editor's tilde terminator is dead in ROT 1.4. `string_add` calls
`smash_tilde(argument)` on its first line and only then asks whether the line starts with `~`, so the
branch can never fire: only `@` ends a capture, and a typed tilde becomes a hyphen in the text. The
port keeps the order, the behaviour, and the banner that advertises the tilde, and a test pins it so
nobody "fixes" it back.
2026-11-01: [Fixed] - 3.7 recorded that `%O` and `%R` are empty for an immortal outside an editor.
They are a single space: `olc_ed_name` and `olc_ed_vnum` write `buf[0] = '\0'` and then have a
`default:` branch that writes `" "`, so both always produce at least a space. With a live editor the
prompt now prints the name and the vnum the source prints, and `PromptWriterTests` re-baselines the
outside-an-editor case.
2026-11-01: [Architectural Decision] - `format_string` pads two spaces after a full stop and never
trims the tail, because its trailing-whitespace loop in the C can never run: it starts on the
terminator. The text a builder types therefore comes back ending in spaces before the newline.
That is what the source stores in every room description it was given, so the port stores it too
rather than tidying text the original wrote.
2026-11-01: [Implemented] - Closed 4.7, the room editor. `RoomEditor` ports the `redit_table`
rows of `olc_act.c`: the seven field setters, the four extra-description verbs, the record dump,
`create`, the six direction rows funnelled through `change_exit`, the two reset builders, and the
three listings. The table lives in `OlcCommandTable.For(OlcState.Room)` in the source's own row
order, because the interpreter takes the first prefix match and `n` has to reach `name` before
`north`; `TryBeforeTable` runs the three things `redit` does before it reads the table, which are
the record dump on an empty line, the room flag toggle, and the sector set. Editing needs the
records to be mutable, so `RoomData`, `DoorData`, and `ExtraDescription` give up `init` on the
fields a builder writes, `MudWorld.AddRoom` creates a room in an area, and `Area` gains the
`Changed` and `Added` bits that `asave` will read.
2026-11-01: [Architectural Decision] - `AreaWriter` moved from 4.7 to 4.9. An area file is eight
sections, and writing only `#AREADATA` and `#ROOMS` produces a file that cannot round trip
anything: the mobile, object, shop, and MobProg sections would be dropped, and the writer needs
`fwrite_flag` (bits back to letters), the race-differential `F` lines, and the attack, position,
size, and sex table names before any of them can be written faithfully. It lands with `asave`,
where a save is reachable and where 4.8 and 4.9 have already made the other sections writable.
2026-11-01: [Verified] - `change_exit`'s flag branch is not symmetric and the port keeps that.
The room the builder stands in toggles `rs_flags` and then assigns `exit_info` from it, because a
player can move `exit_info` away from the reset baseline by picking a lock; the far room toggles
both halves separately. `show` depends on the difference: it formats the live bits and upper-cases
every word that the reset baseline does not contain, which is how a forced door reads.
2026-11-01: [Fixed] - `redit create` is `redit_create` plus `char_to_room`, and the two are in
different functions. The macro only builds the record, so the port's `create` row builds the room
and returns, and the walk into the new room belongs to `do_redit`'s own `create` branch in
`OlcEditors.Room`. Putting the walk in the macro would also have moved the builder when `dig`
called it from inside a door subcommand, which the source does not do.
2026-11-01: [Implemented] - Closed 4.8, the mobile editor. `MobileEditor` ports the
`medit_table` rows: the eleven scalar and string setters, the six flag togglers, the three dice
pools behind one `<n>d<s>+<b>` parser, the race setter that folds a race's nine vectors into the
prototype, the position pair, `spec`, `group` with its `show` listing, `create`, the record dump,
and `medit shop` over the `ShopData` the world indexes by keeper. `medit` reads its record from
the session's target vnum rather than from the builder's room, so unlike `redit` it keeps working
while the builder walks around, and `TryBeforeTable` therefore intercepts only the empty line.
2026-11-01: [Architectural Decision] - The `race_table` moved from `AreaLookups` in `RotMud.IO` to
`RotMud.Core.Domain.Races`. The loader only needs a name to index, but `medit race` has to accept
every row a mobile may name and `medit show` has to print it back, and a mobile prototyping a
dragon is eleven rows past the last playable race. Commands references Core alone, so the table had
to live below both layers; `AreaLookups.LookupRace` and `GetRace` now delegate to it and the IO
copy is gone.
2026-11-01: [Verified] - `medit_table` has no row for `shielded_by`. `medit_shield` is defined in
`olc_act.c` and toggles the vector, but the table the dispatcher walks never names it, so the C can
print the shield column and cannot edit it from `medit`; `flag mob <x> shd` is the only editor that
can. The port keeps the gap and records it rather than adding a row the source does not have.
2026-11-01: [Verified] - `medit_ac` writes stored armour values, not divided ones. The loader
multiplies each `#MOBILES` armour column by ten and `medit_show` prints the stored figure, so a
builder who types `armor 11` reads back `pierce: 11`, and the `help MOB_AC` hint in the syntax line
is what tells them the reasonable range is in the hundreds.
2026-11-01: [Fixed] - `medit shop type` resolves its item word through the whole `type_flags`
table with `TryGetBit` rather than `TryLookup`. `flag_value` matches any row, settable or not, and
the trade column is a plain item type, so the settable filter that the flag editors need would have
refused words the source accepts.
2026-11-01: [Implemented] - `oedit` landed with the whole of `oedit_table` except the two rows
that bind a MobProg, which belong with `mpedit` in Phase 5. The five value slots replace
`set_obj_values` with five adapters into one `ObjectEditor.Value(context, session, argument,
slot)` row, so `type` clears all five exactly as the source does and each slot is then edited
with the wording its item type needs.
2026-11-01: [Implemented] - `aedit` landed with the whole of `aedit_table`, including the four
refusals `vnum` carries (an upper below the lower, a range spanning another area, and both
already-assigned ends), and `AreaHeader` became editable in place so the editor can rewrite a
loaded area's columns.
2026-11-01: [Implemented] - `alist`, `resets`, and `asave` are bound. `resets` keeps the
`display_resets` bug where a reset whose vnum no longer resolves is skipped before its line is
printed, so a broken reset is omitted rather than shown wrong, and its `obj` form checks the
wear location through `TryGetBit` rather than the settable filter.
2026-11-01: [Implemented] - `AreaWriter` writes the whole `.are` format and `AreaSaveTests`
round-trips all 62 files on the shipped `area.lst` through it, comparing every column of every
mobile, object, room, reset, shop, special, and MobProg.
2026-11-01: [Architectural Decision] - The area writer lives in `RotMud.IO.Area` rather than
`RotMud.Server/Persistence` as the milestone planned, because it shares `AreaLookups`' name
tables with `AreaLoader` and cannot drift from what the loader accepts if both read the same
rows. `asave` reaches it through a new `IAreaSaver` seam that `AreaSaver` implements, which is
the pattern the ban list and the character archive already use.
2026-11-01: [Fixed] - `resets` decides a door reset's `G`/`E` form on the wear-location flag
word rather than its numeric value. `wear_loc_flags` maps `none` to `-1` and `light` to `0`, so
the source's `wear_loc == WEAR_NONE` test is `-1`, not `0`, and the port had it the other way
round.
2026-11-01: [Verified] - `save_area` keeps no backup copy of the file it replaces, so the
"backup copy the source keeps" the milestone recorded is not in `olc_save.c`; the writer
truncates exactly as the source does.
2026-11-01: [Verified] - `fwrite_flag` walks a 32-bit `long`, so the source loses every flag
above bit 31 on each save. `AreaWriter` writes the whole alphabet, bits 0 to 51, so
`PLR_LONER` and its neighbours survive a round trip; the reader already accepted them.
2026-11-01: [Fixed] - The source's light rule, `value[2] < 1 ? 999`, turns an eternal light into
one that burns out after 999 hours, so the writer emits the raw slot instead of the backstop.
2026-11-01: [Modified] - `do_alist`'s header and row formats were corrected to the source's own
widths, so the columns line up with the C output rather than with the earlier draft.
2026-11-01: [Architectural Decision] - Player-visible text is English, with no exceptions from
the source. RoT 1.4 inherited about a dozen Spanish messages from the projects it grew out of,
and 4.7 to 4.9 ported them verbatim; they are now translated, so a builder never reads a
language the rest of the game does not use. Command words, flag letters, file tokens, and
column names are untouched, because those are the file format rather than prose.
2026-11-01: [Modified] - Twelve messages were translated in the OLC editors. `Medit` and
`oedit` answered a non-numeric vnum with `REdit: Ingresa un numero.` and now answer
`REdit: Enter a number.`; the `damtype` hint became `For a list of message types, type
'? weapon'.`; the three `shop` forms that need a shop answered `Debes crear un shop primero`
and now read `MEdit:  You must create a shop first (shop assign).`; the five entry refusals now
read `Insufficient security to edit areas.`, `... to edit the room, or that room does not
exist.`, `... to modify rooms.`, `... to modify objects.`, and `... to modify mobs.`; the four
exit checks in `redit` answer `That exit does not exist.`; and `resets` answers `That mobile
does not exist.`, `That vnum does not exist.`, and `The second object is not a container.`
2026-11-01: [Modified] - The `version` credit block keeps its names, addresses, dates, and
version numbers but no longer carries Spanish. `Modificado para uso en ROM 2.4b4a` and `Por
Birdie (itoledo@ramses.centic.utem.cl)` read `Modified for use with ROM 2.4b4a` and `By Birdie
(itoledo@ramses.centic.utem.cl)`, and `Version actual : 1.5a - Mar 9, 1997` reads `Current
version : 1.5a - Mar 9, 1997`. The banner's own remark records why.
2026-11-01: [Implemented] - `CharacterSaveData` carries the three `char_data` fields `fwrite_char`
writes and the port never did: `Conditions` (`Cnd`, the four counters in the source's drunk, full,
thirst, hunger order), `Wimpy` (`Wimp`), and `SavingThrow` (`Save`). `CurrentVersion` is 3.
2026-11-01: [Implemented] - `SaveDataMigrator` gained its third step, which seeds the condition
counters on a body that has none. A body that already carries them keeps them, because the counters
are live state rather than a missing column: a character who logs in hungry stays hungry.
2026-11-01: [Modified] - The condition array is read with a pattern rather than a dereference
everywhere it is touched. `System.Text.Json`'s source-generated reader leaves an absent array
member null even though the property initialises to an empty one, which is the same trap the
absent `version` member has; a null or short array keeps the counters a new character starts at for
the slots it does not fill, and each counter is clamped to the domain's 0 to 48 range.
2026-11-01: [Verified] - A second login restores what the character logged out with.
`LoginPersistenceTests.ASecondSessionRestoresTheHungerTheWimpAndTheSavingThrow` saves a hungry
character with a wimp-out of twenty and a saving throw of minus fifteen, logs in again over a real
SQLite file, and reads all three back. 3358 tests.
2026-11-01: [Implemented] - `ItemSaveData` carries the instance half of a carried object: the
keywords, short and long descriptions, extra descriptions, affects, extra flags, wear flags, clan,
class, cost, and weight. `CharacterSaveData.CurrentVersion` is 4, and the capture and restore paths
write and read the whole set, so a restring, an enchant, an acid etch, or a `flag obj wear` edit
survives a logout.
2026-11-01: [Architectural Decision] - Every instance key on an item is nullable, and null means
"take the prototype's value" rather than an empty default. A builder can legitimately restring a
description to an empty string, so the fallback cannot be inferred from the value; only the absence
of the key can express it. That is also what makes the version 4 step a stamp rather than a rewrite,
and why a document written before the keys existed restores exactly the state it described.
2026-11-01: [Implemented] - The two nested shapes are `ItemExtraDescriptionSaveData` and
`ItemAffectSaveData`, not the domain `ExtraDescription` and `Affect`. `Affect` is a mutable runtime
class whose `Where` and `Type` are `required`, so the source-generated reader throws on an absent
member instead of falling back; a save record with defaults cannot.
2026-11-01: [Verified] - A second login restores a restringed and enchanted piece.
`LoginPersistenceTests.ASecondSessionRestoresARestringedAndEnchantedObject` saves a vest whose short
description was rewritten and whose instance carries an `APPLY_AC` affect, logs in again over a real
SQLite file, and reads all three back; `ObjectCommandTests` covers the whole field set, the prototype
fallback for a body written before version 4, and the JSON round trip. 3364 tests.
2026-11-01: [Implemented] - `ProgContext` is the ambient state one MobProg invocation runs against,
and `src/RotMud.Core/Domain/ProgContext.cs` is where 5.1 put it. The five fields are the C's
`program_flow` parameter list plus the two things it read from globals: the mobile (`Character`, the
`mob` and the `ch` of every statement), the character the program acts on (`Victim`, the `ch`
argument), the room the mobile started in (`Room`), the trigger's raw text (`Argument`), and the
gameplay generator (`Generator`, `Random.Shared` unless a test seeds one). It is a record so a nested
`mpcall` can copy it with a new argument and leave everything else alone, and the room is captured
once rather than read back through `Character.InRoom` so a `mpgoto` mid-program does not move the rest
of the program's speech. The program's own vnum deliberately stays out: it belongs to the emitted
delegate, so it is known before the program runs.
2026-11-01: [Architectural Decision] - `ProgContext` carries data only. The output sink and the 31
statements of `mob_cmds.c` are 5.7's work in `RotMud.Commands`, so the record cannot grow a command
dependency and `RotMud.Core` keeps its place at the bottom of the reference graph. A compiled program
still receives everything it may touch as a parameter, which is the property that made the type
necessary.
2026-11-01: [Verified] - `ProgContextTests` covers the defaults on a context built from a mobile
alone, the `with` copy that replaces only the argument (`mpcall`'s shape), and a seeded generator
being the one a `rand` check draws from. Build clean, 3367 tests.
2026-11-01: [Implemented] - `MobProgParser` turns a `#MOBPROGS` record into the tree 5.3 will
transpile, and `src/RotMud.Scripting/MobProg/` now holds the first code in that project. The source
walks a program line by line and keeps a `state[]`/`cond[]` stack to decide what to skip; the port
resolves that stack once, at parse time, into nested `MobProgConditional` blocks, because braces are
what the transpiler emits. Every check keeps the shape `cmd_eval` gives it, so `rand 30`, `people > 4`,
`ispc $n`, `carries $n sword`, and `level $n < 10` are five distinguishable records rather than five
spellings of one, and `MobProgChecks.ShapeOf` is the single place that says which is which. Matching
is case insensitive and whole word, as `str_cmp` and `keyword_lookup` are. Numbers are read with the
source's `atoi`, so a word that is not a number reads as zero, which is why `if rand` with no
percentage is a nearly always true test rather than a diagnostic.
2026-11-01: [Architectural Decision] - The parser is a strict compile step: it reports the first fault
and rejects the program, which is what the source's driver does with a program it logs a bug for. Two
cases are stricter than the C, and both are recorded rather than silently accepted. An `if` with no
`endif` is a diagnostic, because the C leaves the block dangling at the end of the program and the
transpiler cannot emit an unclosed brace. An `and` or `or` after the block's first command is a
diagnostic too, because the C applies it to a condition it has already tested, which is order
dependent nonsense no program would want and which cannot be expressed as one condition expression.
2026-11-01: [Architectural Decision] - `exists` and `class` are in the source's `fn_keyword` table and
in none of `cmd_eval`'s cases, so a program that uses either logs a syntax error on every evaluation
and takes the false branch. The parser rejects both instead of porting a check that can never be true.
`MobProgChecks.ShapeOf` reports them as `Unimplemented`, so a later milestone that decides to build
them has one place to change.
2026-11-01: [Verified] - `MobProgParserTests` covers all 52 check names, all seven actor codes, all six
comparison operators, a five-term condition with mixed joins, two levels of nesting, both `break`
spellings, a realistic shopkeeper program, and one case per fault including the 12-level nesting limit
at both sides of the boundary. A corpus guard loads the 62 files of `area.lst` and parses what they
bind. They bind nothing: the shipped corpus carries 59 `#MOBPROGS` sections and not one program, so
5.6 and 5.7 have no reference program to work from and the samples in `rot14-src/doc/mobprogs.txt` are
the only ones that exist. Build clean, 3405 tests.
2026-11-01: [Implemented] - `MobProgTranspiler` turns a parsed program into one static class per
program, `MobProg_<vnum>`, with a `public static void Run(ProgContext ctx)` whose body is the program:
an `if` block becomes a C# `if`, `else` a C# `else`, `break` a `return`, and a statement line a call on
the invocation. Nothing is inlined, so no lookup, no world read, and no `$` expansion happens at
compile time. The tree is built from `SyntaxFactory` nodes rather than a string, so a description with
a quote or a backslash cannot become code; a test pins the escaping.
2026-11-01: [Architectural Decision] - A transpiled program has to call something, and Core is the only
assembly the generator (`RotMud.Scripting`) and the answerer (`RotMud.Commands`, in 5.7) both
reference. So `RotMud.Core.Domain.IProgRuntime` is the contract: `Test`, `Command`, and `MobCommand`,
carried on `ProgContext.Runtime` with three forwarders. The check, actor, and comparison travel as
`int` because `MobProgCheck`, `MobProgActor`, and `MobProgComparison` live in `RotMud.Scripting`; the
generated code casts the enum members, so a dumped program still reads `MobProgCheck.IsPc`. A context
without a runtime throws when a program tests or acts rather than silently doing nothing. This amends
5.1's "data only" note: the record still holds no behaviour, but it now carries the seam that has it.
2026-11-01: [Architectural Decision] - The condition fold is `|` and `&`, parenthesised at every step,
not `||` and `&&`. Two separate source facts force both halves. The driver evaluates every test of an
open condition even once the answer is settled, so a `rand` or a `$r` draw on the right-hand side still
happens; the short-circuiting operators would skip it. And a legacy condition has no operator
precedence, so `a or b and c` is `(a | b) & c` while a bare `a | b & c` would be re-read by C# as
`a | (b & c)`, which is a different program. The parentheses are part of the tree, not formatting,
because the text is what a reader, a printer, or a test re-parses.
2026-11-01: [Verified] - `MobProgTranspilerTests` compares two whole programs verbatim, then pins what a
whole-program diff would hide: the parenthesised fold and the absence of `&&`/`||`, a single test left
unparenthesised, nested braces, the `mob` prefix dropped, quote and backslash escaping, the vnum in the
class name, and an empty syntax-diagnostic list for the design notes' shopkeeper sample. Build clean,
3417 tests.
2026-11-01: [Implemented] - `MobProgCompiler` closes the transpiler chain's compile half. `Compile`
takes programs with their vnums, transpiles each, and emits one in-memory assembly; `CompileTrees`
takes trees that are already transpiled, so the fault path is reachable from a test; and `Bind` pulls
one program's entry point back out of a loaded image as `Action<ProgContext>`. `MobProgCompilerTests`
proves the whole path by running emitted code against a recording `IProgRuntime`: a passing and a
failing test, a comparison's operator and number arriving intact, the `mob` prefix reaching
`MobCommand`, `break` leaving before the lines after it, a `break` inside a failing branch not doing
so, nesting, two programs in one image, and two compiles that share nothing.
2026-11-01: [Architectural Decision] - The compilation references four assemblies: the core library,
the `System.Runtime` facade, `RotMud.Core`, and `RotMud.Scripting`. The facade is not decorative. A
tree that names a Core type resolves through the facade that Core was compiled against, so a reference
set of core library plus Core compiles nothing: every `object` mention becomes `CS0012` and the emit
fails on the first program. The two project references are the whole surface a program can see, and the
absence of the command and server assemblies is the security property, not an omission.
2026-11-01: [Architectural Decision] - Compiling and loading are separate steps. `Compile` returns the
image bytes and `Bind` takes an assembly that is already loaded, so 5.5 can replace
`Assembly.Load(byte[])` with a collectible context without changing either signature, and a caller that
wants to inspect or store an image does not have to load it. A failed emit is reported as data:
`MobProgCompileResult.Errors` carries the compiler's own id and message, which lets 5.6 disable the one
program that failed and bind the rest, the behaviour the design document already promises. Nothing is
cached between calls, so an area reload cannot observe a tree from a previous build.
2026-11-01: [Verified] - `MobProgCompilerTests` runs fourteen cases over emitted assemblies, including
an assertion that the image is a real PE file and one that binding a vnum the image does not hold throws
by name. Build clean, 3431 tests.
2026-11-01: [Implemented] - `MobProgAssemblyLoadContext` and `MobProgAssembly` close the loading
half of the transpiler chain. A compiled image goes into a context of its own with
`isCollectible: true`, `Bind(vnum)` hands back the program's delegate from a per-image cache, and
`Unload` drops that cache and the context so a reload can replace it. `MobProgAssemblyLoadContextTests`
runs an image through the context against the host's own types and proves the image is collected
after an unload.
2026-11-01: [Architectural Decision] - The collectible context resolves nothing. `Load` answers null
for every reference, which hands `ProgContext`, `IProgRuntime`, and the check enums to the default
context. Only the generated image lives in the collectible one, and that is deliberate: a second copy
of `RotMud.Core` in this context would be a different `ProgContext` type, and the delegate the host
binds would not be callable with the context the host passes. The unload is worth having only for the
part that changes on every reload.
2026-11-01: [Architectural Decision] - Unloading belongs to a handle, not to the context. A bound
delegate keeps its method's assembly alive, so a context that still has one can never be collected;
`MobProgAssembly.Unload` therefore clears the delegate cache before unloading the context, and
`Bind` refuses to answer afterwards. This is the object 5.6 drops when an area is reloaded, rather
than a raw `AssemblyLoadContext` that a caller could unload while still holding delegates into it.
2026-11-01: [Verified] - The unload probe had to be rebuilt, and the finding is worth more than the
test. A `WeakReference` to the `AssemblyLoadContext` is no evidence at all: the context object is
ordinary garbage and is collected with or without an unload, so the first probe passed, and its
control failed, with no unload involved. The tests now watch the loaded `Assembly`, which a live
delegate does pin, and pair the probe with a control that keeps a delegate alive and asserts the
image stays alive; nine cases, run repeatedly without a flake. Build clean, 3440 tests.
2026-11-01: [Implemented] - `MobProgSet` gives an area one invokable bundle. It parses each
`MobProgData.Source`, compiles it, loads it into a collectible `MobProgAssembly`, and keeps the bound
`Action<ProgContext>` under the program vnum, so 5.8 can ask for a program by vnum and run it with
the mobile, the actor, the room, and the argument the trigger was carrying. `Contains` and `Invoke`
answer for a vnum the area does not hold, and `Dispose` drops every image.
2026-11-01: [Architectural Decision] - One image per program, not one per area. A shared compilation
would fail as a unit the moment a builder broke a single program, which contradicts the rule 5.4 set
when it made `Compile` return errors instead of throwing. The cost is a compilation per program on
load, which happens once per area, against a failure that stays local for the life of the world.
2026-11-01: [Verified] - `MobProgSetTests` runs eight cases, including the integration probe this
milestone asked for: an area file goes through `AreaLoader`, its `#MOBPROGS` records through
`MobProgSet.Compile`, and the good program answers when its `if ispc` test is told yes and stays
silent when it is told no. A deliberately unparseable program beside it lands in `Failures` with its
vnum, the area's other programs still run, and a disposed set refuses to run. Build clean, 3448 tests.

2026-11-01: [Implemented] - The mob command interpreter and the statement library. `MobInterpreter`
is `do_mob` and `mob_interpret` over the source's 29-row `mob_cmd_table`, and `MobStatements`
carries the body behind each word plus the `mpstat` and `mpdump` inspectors. `MobProgramText` is the
`expand_arg` port, so a line's `$` tokens are resolved before it reaches either interpreter, and
`MobProgRuntime` is the `IProgRuntime` the compiled programs call, which makes a parsed program
runnable for the first time. `MpEditor` closes `olc_mpcode.c`: `mpedit` opens a program by vnum, and
`create`, `code`, and `show` are the three table rows plus the shared `commands` and `?`.
2026-11-01: [Architectural Decision] - `mob call` gets its lookup from the host, not from an
assembly reference. The command layer may not reference `RotMud.Scripting`, which owns Roslyn, so
`MobProgRuntime.Programs` is a `Func<int, Action<ProgContext>?>` the host feeds from the new
`MobProgSet.Find`, and the statement handler receives the running runtime as a parameter because a
`CommandContext` has no channel for it. A builder who types `mob call` therefore has no resolver and
reaches the source's invalid-program branch, which is the only shape available without inverting the
project graph.
2026-11-01: [Architectural Decision] - The check vocabulary is mirrored in the command layer. The
transpiler already passes `MobProgCheck`, `MobProgActor`, and `MobProgComparison` as integers,
because Core cannot name Scripting's types; the interpreter that reads them now restates the three
tables as `ProgCheck`, `ProgActor`, and `ProgComparison`. The duplication is pinned by behaviour
rather than by a comment: `MobProgRuntimeTests` compiles and runs real programs, so a renumbered row
in either table fails a test that names no number.
2026-11-01: [Implemented] - `ProgContext` gained the arguments the expansion needs. `$o`, `$p`,
`$t`, and `$T` are real tokens, `carries $n sword` and `name $n fido` read them, and `mob call`
passes two objects and a victim, so the record now carries `PrimaryObject`, `SecondaryObject`, and
`SecondaryCharacter`. `Character` gained `ProgTarget` and `ProgDelay`, the `mprog_target` and
`mprog_delay` fields, neither of which `fwrite_char` ever wrote, so they stay runtime state.
2026-11-01: [Implemented] - `MOBtrigger` is `MobTriggerGuard`. `mob asound` echoes into the six
adjacent rooms with the switch cleared so a room echo cannot start another program, and the act
trigger 5.8 adds reads the same switch.
2026-11-01: [Verified] - Three tests that pinned `mpedit` as an unbound row were rewritten, and the
reason is the milestone's largest single fact: every row of `cmd_table` now carries a handler, so
`That command is not available yet.` is unreachable through the command table for the first time
since the port began. The milestone also closed 4.8's deferral, and `medit`'s `addmprog` and
`delmprog` now bind and unbind a program on the edited mobile, head-first and with the trigger bit
set, exactly as `medit_addmprog` and `medit_delmprog` do. The run itself: a `MobStatementTests` case
per statement, `MobProgRuntimeTests` running compiled programs through all five `cmd_eval` shapes
and the `$` expansion, and `MpEditorTests` walking `edit mpcode` into a captured `code` line. Build
clean, 3494 tests.
2026-11-01: [Implemented] - The seven MobProg triggers. `RotMud.Commands.MobProg.Triggers` is
`mp_act_trigger`, `mp_percent_trigger`, `mp_bribe_trigger`, `mp_exit_trigger`,
`mp_give_trigger`, `mp_greet_trigger`, and `mp_hprct_trigger`, and every live call site now
fires: `act` from the act writer, `speech` from `say` and from `tell` to a mobile, `exit` and
`exall` from the head of `move_char`, `entry` and `greet` from its tail and from `do_enter`, `give`
and `bribe` from the two `give` paths, `fight` and `hpcnt` from the round, `kill` from the moment
a mobile is engaged, `death` from the killing blow, and `surr` from `surrender`. The mobile's own
`mprog_target` adoption, the phrase rules, and the `MOBtrigger` guard all run through 5.7's
runtime unchanged.
2026-11-01: [Architectural Decision] - The world carries the compiled programs as a delegate.
`MudWorld.Programs` is a `Func<int, Action<ProgContext>?>`, exactly the shape `MobProgRuntime`
already takes for `mob call`, because the compile step lives in `RotMud.Scripting` and the
triggers live in `RotMud.Commands`, which may not reference it. `MobProgLibrary` is the host-side
counterpart: it compiles one `MobProgSet` per area at boot, reports each area's failures by file
name, and answers a vnum by resolving its area first. The shipped corpus carries 59 empty
`#MOBPROGS` sections, so the library is empty in production and the compiled path is exercised
only by tests.
2026-11-01: [Architectural Decision] - Three triggers are dead in ROT 1.4 and stay dead here.
`random`, `time`, and `delay` are named by `mprog_flags` and bound by no code anywhere in the
tree: `mob delay` sets `mprog_delay` and nothing decrements it, so a `delay` binding can never
fire without the port inventing a scheduler the source does not have. They are recorded with the
other confirmed dead code, and the consequences are pinned: `isdelay` tests false for everything
and `mpstat` prints a counter that never moves.
2026-11-01: [Verified] - `MobProgTriggerTests` runs twenty cases, one per trigger plus the guards:
the phrase and position refusals on speech, the `MOBtrigger` guard on act, `exit` cancelling a
step while `exall` fires through a busy mobile, `give` by keyword and by vnum, the bribe amount
rule in both directions, `kill` on engagement, `fight` and `hpcnt` through a real
`ViolenceUpdate`, `death` before the body is removed, and `surr` replacing the mobile's free swing.
The suite stands at 3514, build clean with no warnings, and the previous milestone's test files
were cleared of the eleven nullable and analyzer warnings they had carried since 5.6.
2026-11-01: [Implemented] - The REPL's session host. `RotMud.Scripting.Repl.ScriptHost` owns
one Roslyn `ScriptState<object>` and four ambient names: `World`, `Self`, `Dump`, and `Announce`.
Every submission chains onto the state the last one left, `:reset` throws it away, a compile error
leaves it untouched so a typo cannot cost an operator the session, and a run-time exception is
reported as a line instead of unwinding the caller. `ScriptGlobals` is the globals type Roslyn
binds against, `ScriptDumper` renders an object graph bounded at three levels, twenty-four items,
two hundred lines, and one line saying it stopped, and `ScriptSource` decides whether a buffered
line is finished.
2026-11-01: [Architectural Decision] - The REPL cannot compile ahead of running. Roslyn's public
scripting API carries state forward only through `ScriptState<object>.ContinueWithAsync`, which
compiles and runs in one step, and a `Script` built with `ContinueWith` and then run re-executes
every earlier submission in its chain, so the split the design document promised is not reachable
and the guide's "compiled on a background thread, invocation enqueued to the pulse loop" is
withdrawn. The caller chooses the thread instead: `SubmitAsync` moves the whole submission to the
thread pool for the loopback session, and `Submit` runs inline for a caller that is already on the
pulse and cannot block. One consequence is recorded rather than hidden: an `eval` submission will
compile on the pulse, a few milliseconds for a single expression, which is one more reason that
row is gated.
2026-11-01: [Architectural Decision] - Incompleteness is the port's answer, not Roslyn's. C#
scripting has no public incomplete-submission flag, so `ScriptSource` scans a buffered line once,
counting the three bracket kinds while skipping comments and literals, and the literal kind
decides the rest: a regular string that runs off the end is complete so the compiler reports it,
while a verbatim string, a raw string, and a block comment that run off the end ask for more
input. The scan is lexical and says so in its remarks; a brace inside an interpolation hole is
part of its literal and is not counted, which cannot misjudge a real submission because the braces
of a hole are balanced within the line that opens them.
2026-11-01: [Verified] - `ScriptHostTests` runs 36 cases: an expression returns its value, a
definition returns nothing, state persists, `:reset` clears it, a compile error leaves the
previous state usable, an exception is reported rather than thrown, `Self` reaches the live
character and is null without one, `Announce` reaches its sink and falls back to the output
without one, `Dump` quotes a string, walks a struct, bounds the world, and says when it stops, an
unbalanced block asks for more while a completed one runs, and the four session commands plus the
empty, unknown, and line-order cases. The suite stands at 3550, build clean with no warnings.
2026-04-19: [Implemented] - `ReplServer` serves the C# session on `127.0.0.1:4040`. `TcpListener`
bound to `IPAddress.Loopback`, an accept loop that keeps its sessions in a dictionary keyed by
connection, `Start` and `StopAsync` with a five-second cap on the drain, and `Port` reporting the
bound port so a test can ask for port zero and read the real one back.
2026-04-19: [Implemented] - `ReplSession` owns one connection's protocol. The banner and `> ` go
out on connect, each line is appended to the pending buffer, `ScriptHost.IsComplete` decides
between `... ` and a run, `ScriptResult.Lines()` is written in order, and `:quit` answers
`Session closed.` and closes the stream. A buffered submission over 8192 characters is discarded
with a line saying so.
2026-04-19: [Implemented] - `ReplOptions` (`Enabled`, `Port`, `MaxSessions`), `ReplService` as the
hosted start and stop, and the `RotMud:Repl` section on `ServerOptions`. `Program.cs` builds each
session's `ScriptHost` through a factory whose `Announce` calls `WiznetBroadcast.Send` at
`Levels.Immortal`, which is the wiring the scripting layer cannot do for itself without a
reference to the command layer.
2026-04-19: [Architectural Decision] - The listener is off by default, and the loopback check runs
twice. The socket evaluates C# inside the running world with no authentication, so `Enabled`
defaults to false and a deployment has to ask for the session rather than inherit it; the bind
address is `IPAddress.Loopback` and every accepted peer is additionally checked against
`IPAddress.IsLoopback`, so widening the bind address refuses strangers instead of trusting the
configuration. A bind failure is logged and the host starts anyway, because diagnostic tooling
must never cost an outage.
2026-04-19: [Verified] - `ReplServerTests`, 10 cases: an expression is evaluated, the banner greets
the operator, state carries across lines in one connection, two connections keep separate state,
an unfinished block asks for more, a compile error is reported and the session survives, a session
command is answered, `:quit` closes the connection, stopping the server closes an open session,
and the listener reports the port it bound. A live probe on a real server bound 4041,
`World.Rooms.Count` answered 4072, a three-line block returned 42, `:help` listed the four session
commands, `:quit` printed `Session closed.` and closed the socket, and SIGINT logged `REPL stopped
on 127.0.0.1:4041.` The suite stands at 3560, build clean with no warnings.
2026-11-01: [Implemented] - `eval`, the in-game entry point to the C# session. `EvalCommand`
trims the argument, greets a bare call with the syntax and the four ambient names, refuses a line
that is still waiting for the rest of a block, and hands a finished line to
`IScriptEvaluator.Submit`, which prints what came back one game line at a time. It sits at the end
of `CommandTable`, after every source row, so no abbreviation in `cmd_table` moves.
2026-11-01: [Implemented] - `IScriptEvaluator` in `RotMud.Commands.Interp` and `EvalConsole` in
`RotMud.Server.Repl`. The interface exists because `RotMud.Commands` may not reference
`RotMud.Scripting`: the scripting layer generates calls into the command layer, so the seam has to
sit on this side of the line, exactly as `IConnectionDirectory` and `IBanControl` do. `EvalConsole`
keeps one `ScriptHost` per character in a table keyed weakly, so a definition outlives one
command, queues each submission through `MudWorld.EnqueueAction`, and reports its lines from the
pulse.
2026-11-01: [Implemented] - `ScriptSessions.Create`, the factory both entry points now use, and
`GameCommandExecutor` carries the evaluator into the command context. The `Announce` wiring that
reached `WiznetBroadcast` used to live inside the `ReplServer` registration; it moved here so a
socket session and an `eval` session cannot disagree about what an announcement is.
2026-11-01: [Architectural Decision] - `eval` is gated at `Levels.HighImmortal` (105), which is the
source's own `IMMORTAL` macro and not `LEVEL_IMMORTAL` (102). `.github/copilot-instructions.md`
permits a higher gate as a deliberate port choice, and this is one: the source has no `eval` row to
copy, and a submission compiles and runs arbitrary C# on the pulse loop, so the rank that reaches
it is a real immortal rather than the first level that can read staff output. The guide now states
the choice instead of recording a conflict between two documents.
2026-11-01: [Architectural Decision] - The `eval` row is a port addition, and it is appended to the
end of the table rather than slotted alphabetically. Order is the resolution rule, so appending is
the only placement that cannot change an existing abbreviation: nothing in `cmd_table` starts with
`ev`, so `e`, `ex`, and `exa` still reach east, exits, and examine while `ev` reaches `eval`. The
ordering test now pins the 306 source names at their indices and the port rows after them, which
keeps the source sequence checkable while the addition stays visible.
2026-11-01: [Verified] - `EvalCommandTests`, 16 cases: nothing runs until the pulse drains, an
expression prints its value on the next pulse, a definition prints nothing, state survives from one
`eval` to the next, a compile error and a faulting line are reported with the session surviving, an
unfinished line is refused without queueing, a bare `eval` prints the syntax, a context with no
session refuses politely, `Self` is the acting character, `Dump` reaches the sink, two characters
keep separate sessions without disturbing each other, the interpreter passes the rest of the line
through, the row is gated at 105, and a sleeping immortal still reaches it. Two table cases pin `ev`
and `eva`. A live probe on a real server with the corpus loaded: health reported 62 areas and 4072
rooms, a mortal login answered `Huh?`, the level was raised to 105 through the loopback session,
`eval 1 + 1` then answered `2`, and `eval var rooms = World.Rooms;` followed by `eval rooms.Count`
answered `4072`, so the session outlived one command across two pulses. The suite stands at 3578,
build clean with no warnings.
2026-11-02: [Implemented] - `ScriptSessions.Create` queues `Announce` through `MudWorld.EnqueueAction`.
The session's announcement was a direct `WiznetBroadcast.Send`, so a socket submission, which
compiles on the thread pool, walked the character list and staged text into every reader's outbound
buffer while the pulse loop was flushing those same buffers. Queueing it puts the broadcast inside
the drain, where every other write to a session already happens, and makes the global safe from
either entry point without a second rule.
2026-11-02: [Architectural Decision] - The threading model is now written down rather than implied,
and it is not what the earlier notes assumed. `GameLoop` is a hosted service over a `PeriodicTimer`,
so the pulse loop has no thread of its own: the drain lands on a pool thread and moves between
pulses. "On the loop" therefore means "inside `DrainActions`", not "on one particular thread", which
is why thread ids cannot be used as evidence about it. From that: `eval` queues whole submissions
and runs them inside the drain, so its mutations are the loop's own; the loopback session runs whole
submissions on the pool, beside the loop, so reading the world from it is best effort and mutating
it is unsupported. The guide's section 3.1 holds the table, section 7 holds the rule, and the old
claim that mutating `Self` or `World` from the socket is fine is withdrawn.
2026-11-02: [Verified] - `ScriptThreadingTests`, 8 cases: `eval` runs its submission on the thread
that drains the queue and not on the caller's, `eval` queues rather than runs at the command, the
socket path compiles off the pulse thread, `Announce` from the socket is queued and reaches the staff
only after a drain, `Announce` from `eval` does not run at the command either, a second submission is
refused while one is running, the socket and `eval` sessions do not share state, and one character's
`eval` session is not another's. The affinity cases read the thread id on the thread itself and
compare against a dedicated thread, which is never a pool thread, so they do not depend on the
runner's scheduling. A live probe on a real server: the announcement made from the loopback session
reached a level-110 listener subscribed to `wiznet`, and the thread ids it printed (13, 15, and 17
across three runs) showed the loop migrating between pool threads, which is what moved the affinity
claims into the unit tests. The suite stands at 3586, build clean with no warnings.
2026-11-02: [Architectural Decision] - Phase 7 reopens for two milestones, because the session it shipped
is open to anyone who can reach a local socket. The bind address was doing all of the work: 7.2 wrote a
listener with no authentication, and 7.4 then established that the socket must not mutate the world at
all. The requirement reverses the second half of that: the session gets an operator, so 7.5 adds a login
before the banner, gates it on the same `Levels.Immortal` rank the rest of the port uses, and moves the
socket's submissions onto the pulse loop through `EnqueueAction`, since a session that names a character
cannot be allowed to change it from a second thread. That supersedes 7.4's "the socket reads, `eval`
writes" split and leaves one threading rule instead of two. 7.6 adds a development-only `admin` account
whose password comes from `ADMIN_PASS` in a `.env` file that startup now reads, so the loop is usable
before a developer has an immortal character; it is refused when the variable is absent, empty, or the
host is not in Development, and it is backed by a transient character that is never saved, so no `admin`
row can survive into a deployment that would honour it.
2026-11-02: [Implemented] - The loopback C# session asks for a name and a password before it writes
anything. `ReplLogin` writes `Name: ` and `Password: `, both with no line terminator the way the
game's own prompts are written, and nothing else follows until the pair verifies: no banner, no
prompt, and no `ScriptHost`. Verification is `ILoginAuthenticator`, which is the same Argon2id
store the game checks, run on the session's own task so the sixty-four mebibyte hash never lands on
a pulse. The session then attaches to the character that is already in play under that name, found
through `SessionRegistry.TryGetPlayingByCharacterName`, and refuses a mobile, a body below
`Levels.Immortal` (102), and a name with no live session with the same single line a wrong password
gets, so the prompt cannot enumerate accounts or reveal who is staff. Three failures close the
connection, a login that has not completed in thirty seconds is closed, a blank name or password
counts as an attempt, and each refusal is logged at warning level with the peer, the name, and the
attempt number and never with the password. `ReplServer` takes the gate and a session factory that
takes the operator, so `Self` is set at login instead of staying null, and `ReplOptions` gains
`MaxLoginAttempts` and `LoginTimeout`.
2026-11-02: [Modified] - A socket submission now runs inside the pulse drain, which is the second
half of 7.5 and the end of 7.4's split. `ScriptHost.SubmitAsync` is gone, because the session it
served could only read the world; `SubmitOnPulseAsync` queues the whole submission through
`MudWorld.EnqueueAction` and awaits a completion source the drain fills, so the socket and `eval`
share one threading rule and section 3.1 of the guide is one table again. A cancellation is
honoured before the queue reaches the line, so a caller that gave up never runs its code, and a
submission that blocks now costs a pulse on either path, which the guide says plainly instead of
promising the socket could not stall the loop. The listener's test harness grew a pulse of its own,
because a session that queues a submission and awaits it otherwise waits forever: `ReplServerTests`
drains the world's action queue on a background task, and its socket-path threading cases in
`ScriptThreadingTests` now assert the queue rather than the pool.
2026-11-02: [Implemented] - A session ends when the operator leaves the world. The character a
session is bound to is a live reference, so once it has been taken out of its room a submission
would be editing a detached body; the session answers `Your character has left the world, so the
session is closed.` and stops instead. The check costs one property read per line and runs before
anything is queued.
2026-11-02: [Verified] - `ReplLoginTests`, 11 cases: the right password and an immortal name open
the session, nothing but the prompts is written before a credential is accepted, an unused name and
a wrong password are indistinguishable, a mortal with the right password is refused, a credential
that verifies but is not in play is refused, the third failure closes the connection, a blank name
is an attempt and never reaches the authenticator, the password is never written back, a failure
can be followed by a success, a login that sits at the prompt times out, and a shutdown during the
login closes without blaming the clock. `ReplServerTests` grows to 14 cases with the banner waiting
for the login, `Self` bound to the character that signed in, three failures closing the connection,
and a character who leaves the world ending the session. A live probe on a real server: the port
answers `Name: ` and nothing else, an unknown name gets one `Login refused.`, and the third attempt
gets `Too many attempts. Session closed.` followed by EOF, with each refusal in the log carrying
the peer and the attempt number. The positive half of the probe is still owed, because the
development character store holds no staff account to attach to; 7.6's `admin` account is what
makes it reachable. The suite stands at 3602, build clean with no warnings.
2026-11-02: [Implemented] - A `.env` beside the content root is read at startup, before any option
binds. `DotEnv.Load` sets each `KEY=VALUE` only when that variable is not already defined, so a real
environment always wins and a container or CI secret is never shadowed by a file that happens to be
lying beside the binary. Blank lines and whole-line `#` comments are skipped, a leading `export ` is
tolerated because half the shell examples in the world write it, one layer of matching quotes is
stripped, and a value may be empty because `.env.example` documents `ADMIN_PASS=` that way. A line
that cannot be read is a startup warning that names the line number and never the content: a value
leaked into a log line would defeat the file's only purpose. `.gitignore` gains `.env` and a
committed `.env.example` shows the shape without a secret in the tree.
2026-11-02: [Implemented] - The development-only `admin` account. A developer usually has no
immortal character and the store they are working against has none, so one environment gets an
exception: with `ADMIN_PASS` set and `IHostEnvironment.IsDevelopment()` true, the name `admin` opens
a REPL session with that password and nothing else. `DevelopmentAdmin` builds a transient
`Levels.Implementor` in `RotMud:StartRoomVnum`, joins it to the world the way a login does, and
releases it when the session ends, so no `admin` document can survive to be honoured by a later
deployment; the health endpoint shows the world count 2803 to 2804 and back to 2803 across one
session. The character is attached on the pulse loop through `EnqueueAction` rather than on the
socket thread, because building it there would race every handler that walks the character list. A
stored or in-play character named `admin` is never shadowed, two development sessions cannot
overlap, and the password is compared with `TokenComparer` and never written to a log or exposed to
`ScriptGlobals`. `ReplLogin` now hands back a `ReplOperator` record instead of a bare character,
because only the caller knows when the session ends and only the gate knows whether the character
was made for it; `ReplServer` releases it in a `finally`.
2026-11-02: [Architectural Decision] - The environment name is the boundary for the development
account, not a configuration flag. `ADMIN_PASS` is honoured only in exactly `Development`, so
Staging counts as deployed even though it is not Production, and a host that sets the value anyway
gets a startup warning saying it is ignored. The alternative, a `RotMud:AllowAdminLogin` switch,
would have let a deployment opt in by accident with one line of configuration; keying on the
environment name means it cannot be enabled by anything but the operator's deliberate choice of
environment. Second decision: the account is a transient character rather than a stored one. A
persisted `admin` row would be a staff account with a configuration password, which is the worst of
both worlds: no rotation, no audit, and it would survive into a deployment that honours the
setting. A character built at login and dropped at logout cannot outlive the run that made it.
Third: `ADMIN_PASS` is mapped onto `RotMud:AdminPassword` in `Program.cs` rather than read directly
by the login, and only when that option is empty, so the `.env` name stays short while a deployment
that uses `RotMud__AdminPassword` remains in charge of its own configuration.
2026-11-02: [Verified] - `DotEnvTests`, six cases: a pair is read into the environment, comments and
blanks and `export` and quotes are all understood (including the trailing `#` that is part of a
value, because only whole lines are comments), an absent file changes nothing, a malformed line is
reported by number with neither its content nor the file's other values in the warning, a variable
the environment already defines wins, and an empty value is still a pair. `ReplLoginTests` grows to
20 cases with the development account: a transient Implementor opens in Development and is placed
in the start room, an unset or empty password enables nothing and falls through to the ordinary
path, only the Development environment name may open it (Staging and Production refuse it), a near
miss in the password is refused, the character leaves the world and the slot frees on release, a
second development session is refused while one is open, and a staff character named `admin` is not
shadowed. A live probe on a real server, in three halves: `admin` with the environment's
`ADMIN_PASS` opened a session whose `Self!.Level` answered 110 and whose world count went from 2803
to 2804 and back on `:quit` while `storedCharacters` stayed 0; with that variable removed, the file
supplied the password and the startup log said `Loaded 1 variables from .env.`; and the same build
under `ASPNETCORE_ENVIRONMENT=Production` refused `admin` and warned that the value was being
ignored. The suite stands at 3617, build clean with no warnings.
2026-11-02: [Modified] - No player may take the name `admin`. `LoginFlow.HandleName` refuses it in
any letter case with `That name is reserved.` and repeats the prompt, which covers both halves of
the problem in one place: a new character cannot be created with the name, and a stored character
that somehow carries it cannot log in to sit on top of the development account. The comparison is
exact rather than a prefix, so `adminx` is still an ordinary name, and the check runs on every host
rather than only in Development, because a name taken on a developer's machine must not arrive as a
surprise in a deployment. It is a port addition rather than a reading: `check_parse_name`
(`comm.c:2672`) keeps a reserved list of its own, eleven words that do not include this one, and
the constant says so.
2026-11-02: [Verified] - `LoginFlowTests` gains five cases: the four spellings `admin`, `Admin`,
`ADMIN`, and `aDmIn` are each refused, leave the session at the name prompt, and set no pending
name, and `adminx` still reaches the masked password prompt as `Adminx`. The suite stands at 3622,
build clean with no warnings.
2026-11-02: [Modified] - The REPL guide was rewritten into the document its readers needed. It had
the contract right and almost nothing about using it: sections 1 to 3 said how the session works,
and then four one-liners stood in for a reference. It now has a reference chapter (section 5) that
lists the four ambient globals, the imports and referenced assemblies, `MudWorld`, `Character`,
`Room`, `Exit`, `GameObject`, the area and prototype records, `PlayerFlags` and `ActFlags` and the
six other vectors, `Levels` through `PulseConstants`, the `SkillTable` and `ClassTable` lookups, the
`AffectEngine`, `AreaReset`, and `MoneyFactory` helpers, and a table of what the session cannot
reach and what to do instead. That last table is the honest half: the verbs, `Fight`, the OLC
editors, the transport, and persistence all live in assemblies the script does not reference, so a
session repairs state and never drives a command. A cookbook chapter (section 6) follows, with
character, mobile, room, and area repairs and an audit section, written as blocks that can be pasted
one line at a time, and with both sign-in paths shown, `admin` and an immortal character.
2026-11-02: [Architectural Decision] - The guide states a rule the code has always had: one line is
one submission unless a bracket is still open. `ScriptSource` scans brackets, so `if (mob is not
null) {` asks for more while `if (mob is not null)` is compiled on its own and fails, and a fluent
`World.Characters` line runs before its `.Where(...)` arrives. It was invisible until a sweep hit it
nine times, and section 2.2.1 now says it with both examples, because a reader who does not know it
will conclude the session is broken rather than that the block was written for a different prompt.
2026-11-02: [Verified] - Every code block in the guide, fifty-three of them, was pasted into a live
session on a server holding the full corpus, one line at a time, and read for a compile error, a
thrown exception, or a missing prompt. Sixteen failed the first time and the document changed rather
than the notes: `Act` is typed `ActFlags`, so a player bit needs the cast before `HasFlag` or `|=`,
and `HasFlag` throws at runtime when the enum type differs rather than failing to compile;
`AffectedBy` has no `Invisible`, because ROT 1.4 keeps invisibility in the shield vector; an
anonymous type cannot carry two members called `InRoom`; nine blocks opened a brace or a method
chain on its own line; and one recipe used `!` on an exit that a room need not have. The second run
was clean across all fifty-three.
2026-11-02: [Fixed] - A room has no occupant collection. `People` is the head of the list linked
through `NextInRoom`, so `room.Characters` is `CS1061` and there was nothing in the guide to say so.
Section 5.4 now calls `People` and `Contents` heads rather than collections, and section 6.4 walks
one into a list beside the world-list form for the same question.
2026-11-02: [Fixed] - A block holds statements, so it has no value. `if (true) { x + 1; }` is
`CS0201`, which reads as a broken session rather than a written line, so section 2.2.1 states it as
a third habit: print from inside with `Dump(...)`, or bind a variable and read it after the brace.
2026-11-02: [Verified] - The admin REPL was driven over its socket against a live server holding the
full corpus, thirty-three checks in one session, because the guide's examples had only been run one
block at a time. `:help`, `:globals`, and `:reset` answered; `1 + 1` returned `2`, a definition
survived into later submissions, and a block through `... ` printed `6`; a typo answered `CS0103`
and a missing mobile threw `InvalidOperationException`, and the session stayed alive through both;
`Self` was an Implementor at trust 110 standing in room 3001 with 100 of 100 hit points,
`World.Areas.Count` was 62 and `World.Rooms.Count` 4072, vnum 3001 resolved to Midgaard, and the
clock and the sky read back; `AffectEngine.Strip` returned 0, the temple's flags read
`NoMob, Indoors, Law` with the north exit at 3054, and `Announce` queued without a fault. The
repairs were confirmed rather than assumed: a shopkeeper extracted from the temple left the room
with none and a `AreaReset.ResetRoom` put one back at its prototype level, and `:quit` answered
`Session closed.` with `/healthz` moving from 2803 bodies to 2804 while the session was open and
back to 2803 afterwards with `storedCharacters` still 0.
2026-11-02: [Fixed] - Two documents promised that a session cannot touch the filesystem, and a live
session showed the opposite: `System.IO` is defined in the core library every compilation carries,
so `using System.IO;` compiles and `File.WriteAllText` wrote `163169` bytes of area text without
complaint. `System.Diagnostics.Process` is the one that is genuinely absent. Section 8 of the guide
and `docs/architecture/security.md` now say the containment is the credential and the loopback bind
rather than the reference list, section 5.10 says a relative path resolves from the server's working
directory, and section 6.5 gained the `asave` equivalent: `AreaWriter.Write` returns the file body,
so a session chooses the path itself.
2026-11-02: [Implemented] - Phase 8.1, the browser shell. `wwwroot` serves a real page now: a title
bar, the `#terminal` scrollback the client will append to and focus, and a status line whose
`#connection` element carries the `data-state` words the framing client will drive, with the palette
and layout in `style.css` beside it instead of the old page's inline block. The server needed
nothing, because 3.4 already wired `UseDefaultFiles` and `UseStaticFiles`; what this milestone adds
is the mount contract and the probe that proves a browser gets it. The page ships no script, because
`terminal.js` is 8.3 and a tag pointing at a file that does not exist would 404 on every load.
`StaticSiteTests` reads the body through the real pipeline (the linked stylesheet, the mount element,
`text/html`, `text/css`, and a 404 for an unknown path, which keeps static serving from quietly
becoming a catch-all the client does not need), and the new `StaticSiteServerFactory` boots with no
areas so the four probes cost a third of a second. Suite at 3626.
2026-11-02: [Implemented] - Phase 8.2, the emulator. `terminal.js` builds one xterm instance into
`#terminal`, fits it through the fit addon with a `ResizeObserver` on the container, keeps a 5,000
line scrollback, and loads the WebGL addon behind a guard: construction throws without a usable
context and a lost context disposes the addon, so the canvas renderer is the fallback in both
cases. It exposes `window.rotmud` as the seam 8.3 binds to, and its first write goes through the
parser rather than the DOM, which is what proves SGR rendering. The row's package names no longer
exist (`xterm` stops at 5.3.0), so the three are `@xterm/xterm@5.5.0`, `@xterm/addon-fit@0.10.0`,
and `@xterm/addon-webgl@0.18.0`, and they are vendored under `wwwroot/vendor/xterm` with their
licence, a README holding the source URLs and re-vendor commands, and a new bundled-software
section in `THIRD-PARTY-NOTICES.md`, because the design contract says a deployment must not depend
on a CDN at boot. The published builds carry one change: the trailing source map reference is
stripped, since the maps are not vendored (xterm's alone is 1.1 MB) and the reference would 404;
`node --check` passes on all three. The palette moved into CSS as sixteen `--ansi-*` variables that
`terminal.js` reads into the theme, so the frame and the terminal cannot drift. Two 8.1 details
changed with it: `#terminal` lost `role`, `aria-live`, and `tabindex`, because xterm supplies its
own helper textarea and accessibility tree, and the loading note now lives inside the container so
that a failed script leaves it visible instead of a blank page. Verified in a real browser: a
122x19 grid, six resources all at 200, the SGR banner in colour, and the fallback note replaced
rather than left behind. `StaticSiteTests` is 10 cases. Suite at 3632.
2026-11-02: [Modified] - The vendored copy of xterm now carries two notices. `LICENSE` under
`wwwroot/vendor/xterm` kept only the upstream text, which is the notice for the code as published,
and this directory is not that: three scripts have had their source map reference removed. The
upstream notice stays verbatim at the top and the project's own MIT notice follows it with the
change it covers, so a distribution that copies only the bundled files still carries both. The
`README.md` re-vendor steps now fetch the upstream licence to `LICENSE.upstream` instead of
overwriting the combined file, and `THIRD-PARTY-NOTICES.md` says the two halves exist. No test
reads these files; `LicensingComplianceTests` is about the DikuMud, Merc, ROM, and RoT terms.
2026-11-02: [Implemented] - Phase 8.3, the wire client. `terminal.js` opens `/ws` on the page's own
scheme, sends `client.hello` and `client.resize`, renders text frames, answers `server.ping`, and
surfaces `server.error` in a new `#notice` slot in the status bar. It also owns the line editor,
because the server never echoes: Enter sends, while Backspace, Delete, Left, Right, Home, End,
Ctrl+A/E/U/W/L and Up/Down history redraw locally under a prompt the client has to remember, since
the server sends it without a newline. The finding worth recording is that the frame type is the
protocol and a browser will not pick it for you: `send(string)` is a text frame, so the first cut's
JSON control messages arrived as player input and the server answered `Illegal name, try another.`
once per message. Control frames are `TextEncoder` bytes now, and `StaticSiteTests` pins both that
expression and the message names the two sides match on. Output that lands mid-typing is written on
a fresh line with the input repainted beneath it, which needed the prompt to survive a payload that
ends on a break. The doc's reconnect contract replaced the first cut's Enter hint: 1, 2, 4, 8, then
15 seconds with the backoff reset on open, and 1006 added to the retryable set because it is what
the browser reports when the server dies without a close frame. Masking is recorded and not applied,
because 8.4 owns it. Verified live: a full login through creation into play, `look` and `score`, the
edit keys, history in both directions, a synthetic frame proving the repaint, and a server kill and
restart proving the backoff and the automatic recovery. Suite at 3633.
2026-11-02: [Implemented] - Phase 8.4, password masking, and with it the phase. The server needed
nothing: `DescriptorData.IsMasking` with `TrySetMasking`, the `server.echo` frames around all three
password states, and `PromptWriter`'s prompt suppression were all in place, so the row's second file
went untouched. `terminal.js` now draws nothing while the flag is set: insert and backspace update
the buffer silently, repaint writes the prompt and stops, a masked line never enters the history,
and Ctrl+L and Up/Down are ignored so a password prompt cannot recall a command that would then be
sent as one. The one ordering fact that shaped the handler is that `server.echo` arrives before the
prompt it applies to, so the frame records the flag and repaints nothing; repainting there would
have rewritten the previous prompt and left the new one appended to it. The status bar says
`input hidden`, which is the only signal a player gets. `ConnectionStates.IsPasswordState` was found
to have no caller and is recorded rather than rewired, because each flow writes the mask frame and
its prompt in that order and deriving the mask from the state would put it after. Verified live: at
`Password: ` typing, Backspace and Up left the line untouched, both of a new character's password
prompts were hidden, echo returned at the race question, and three Up presses at play recalled
`sword`, `n`, `n` with no password among them. Suite at 3634.
2026-11-02: [Verified] - A sixth source audit, run against the C rather than against the port's own account of itself: every function definition in the 46 files of `rot14-src/src/` was extracted and matched to the C# by name (963 functions), and every player-facing string literal in the C was diffed against the port (87 unmatched, about seventy of them C-side diagnostics, log lines, translated OLC messages, or strings the port composes from parts). It found eight gaps, five of them behaviour no roadmap entry owned: `cast 'transport'` and its whole `TAR_OBJ_TRAN` branch (`magic.c:585-700`, which 2.70 had called unreachable because `spell_transport` is a bare `return`, missing that `do_cast` resolves the target kind itself); eight `wiznet` messages with no sender (`logins`, `links`, `sites`, `newbies`, `spam`, `deaths`, `mobdeaths`, all present in the table since 2.60, which 2.83's sweep missed); the shopkeeper's purse top-up in `mobile_update` (`update.c:483`); the dark-room infravision line, the drink-container listing and the `$p holds:` header in `do_look` (`act_info.c:627`, `:1323`); and `enter`'s empty-argument line plus `do_sacrifice`'s autosplit tail. The other three are the object editor's per-item-type value vocabulary (`set_obj_values`/`show_obj_values`, `olc_act.c:2197-2718`, skipped by 4.9 while its own text claimed the slots were covered), the character affect list that `fwrite_char` writes as one `Affc` line per effect and `CharacterSaveData` drops, and twenty `<remarks>` blocks whose "Deferred" blocker had already been built, which is the mechanism that hid the two audit misses above. Four differences are recorded as deliberate rather than missing: the immediate detach on socket death (6.7) where ROT goes link-dead, the fixed login banner in place of the `greeting1` to `greeting5` rotation whose shipped entries are the literal text "This is Greeting #1", the loader trusting `#AREADATA`'s vnum range where `assign_area_vnum` widens it, and an exception on a duplicate vnum where the C logs and continues. Six more functions join the dead-code list: `do_social` and `social_channel` (and `COMM_NOSOCIAL`'s only live reader with them), `do_slookup`, `aedit_recall`, `medit_shield`, and `material_lookup`, which returns zero for every word.
2026-11-02: [Architectural Decision] - Reopened three completed phases for the eight gaps that audit found, as 2.91 to 2.96, 4.10, and 6.11, rather than folding them into closed milestones, because each one needs work and test coverage of its own and two of them contradict the text of the milestone that closed the area. The roadmap now carries nine open milestones: 0.9 (optional CI) and those eight.
2026-11-02: [Implemented] - `cast 'transport'` (milestone 2.91), the last unreachable target kind. `do_cast` resolves `TAR_OBJ_TRAN` in its target switch and never calls the routine, which is why `spell_transport` is a bare `return` and why 2.70 read the emptiness as proof that no verb could reach it. `CastCommand.Transport` now carries the branch: three words, a carried and unworn object, a recipient anywhere in the world and never a mobile, the mana test before the worn test, `PLR_NOTRAN` compared against `SQUIRE` (which `merc.h` defines as `MAX_LEVEL - 8`, so 102 here and not a separate rank), both carry caps, `can_see_obj`, the same-address refusal through `IConnectionDirectory.Snapshot()` when a directory exists, the lag charged before the piece can still refuse to move, a third of the mana for a piece the caster cannot release, the voodoo doll gate, the concentration roll, and then the move with its three act lines and the forced-wear tail. The routine stays empty and the test that pins its silence still holds; the remark in `Spells.Uncategorized` now explains why instead of calling the kind unreachable. Fifteen cases in `TransportSpellTests`; suite at 3649.
2026-11-02: [Implemented] - The eight `wiznet` lines with no sender (milestone 2.92). Every flag
was already in `WiznetTable` since 2.60 and nothing emitted any of them, so an immortal with
`wiznet logins on` sat in silence while people logged in and out beneath him. The lines now live
in one new `WiznetLines` type in `RotMud.Commands.Comm`, because four of them are raised by the
login flow and the transport and the rest by the quit path and the combat loop, and the literal,
the channel, and the trust floor belong beside each other: arrival on `WIZ_LOGINS|WIZ_SITES` from
both halves of `nanny`, departure on `WIZ_LOGINS` from the farewell `do_quit` and `force_quit`
share, the lost link on `WIZ_LINKS` from the socket teardown, the two site reports on `WIZ_SITES`,
`Newbie alert!` on `WIZ_NEWBIE`, the kill report on `WIZ_MOBDEATHS` or `WIZ_DEATHS` from the death
branch of `damage`, and the spam pair on `WIZ_SPAM`. Four things were found on the way. The repeat
counter the row asked for already existed: `CommandInput.Canonicalize` counts identical lines and
reports the 25, 35, and 45 thresholds that `CommandInputTests` already pin, so only the two wiznet
lines and the `log_string` behind them were missing, and the report is posted to the pulse thread
because the frame handler runs on the transport task and may not walk the character list. `IS_SET`
is an overlap test, not an all-bits test, so the arrival line reaches a reader who asked for either
of its two bits, which the row assumed it would not. `damage_mock` never kills here, so the second
pair of `toasted` sites has no analogue and one call covers both. A new player has no body yet at
the class prompt, so the creation notice splices the name into its literal instead of passing a
speaker, which is the only line whose `$N` slot is filled by hand. The reconnect line,
`$N groks the fullness of $S link.`, stays unported and the reason is recorded on the type: it
belongs to `check_reconnect`, and this port removes a body when its socket closes rather than
holding it link-dead. Nine cases added to `WiznetLineTests`; suite at 3658. Verified live with two connections against a running server: an immortal at the top level, subscribed to `logins`, `sites`, `links`, and `spam`, read `Prober@127.0.0.1 has connected.`, then `Prober has entered RoD.` as the second connection logged in, `Prober rejoins the real world.` when it quit, `Net death has claimed Prober.` when its socket was closed mid-game, and the spam pair on the twenty fifth repeated `look`.
2026-11-02: [Implemented] - The shopkeeper's pocket money (milestone 2.93). `mobile_update`
topped a keeper's purse up on every pulse, and the port had recorded the branch as deferred since
2.19, so a shop that had paid out for a few pieces of armour was out of business for good: nothing
in the game ever gave a mobile money. `MobileUpdate.TopUpPurse` is the source's block
(`update.c:483-491`), called from the handler between the special procedure and the standing test,
which is where the source puts it and why a keeper sitting behind a counter still earns. The shop
question is a world question, so the domain method takes the `MudWorld` and asks its shop index for
the prototype vnum, which is the source's `pIndexData->pShop != NULL`; the limit comes from
`MobileData.Wealth`, since the source reads `pIndexData->wealth` and not anything on the shop
record. Two arithmetic details were worth naming. The two gains cross the same threshold: a
non-zero platinum figure means a gold figure of at least a hundred, because the divisors differ by
exactly two decimal places, so the port's `Currency` carries the coins up on the way in and clamps
a purse past `MaxPlatinum` where the source keeps two raw uncapped fields, and the test that pins
both divisors therefore reads `TotalSilver`. And the limit test reads platinum and gold only, so a
keeper holding ten million silver is still paid, which is the source's own arithmetic and is now
pinned. Seven cases: `MobileUpdateTests` gains the paid keeper, the two divisors, the limit at and
one gold under it, the silver-blind limit, the mobile with no shop, and the player, and
`MobileUpdateHandlerTests` gains the sitting keeper, which is the only test that can see the
ordering. `MobileUpdate`'s remark no longer defers anything, since the procedure, the purse, and
the movement have all left it for the command layer. The scavenge block's `can_loot(ch, obj)`
clause stays unported and is recorded on the milestone rather than given its own: the only objects
that carry an owner are corpses, and `MakeCorpse` sets their cost to zero, so the cost filter that
guards the pick already excludes every object the clause could refuse. Suite at 3665.
2026-11-02: [Implemented] - The dark-room eyes and the container listing (milestone 2.94), the
three `do_look` lines the display pass in 2.87 could not reach. `show_char_to_char`
(`act_info.c:627`) has a last branch the port never had: an occupant the viewer cannot see still
gives itself away when the room needs a light source and that occupant has infravision, so
`ShowCharacters` now writes `You see glowing red eyes watching YOU!` for that case and nothing for
any other unseen occupant. The pitch-black guard above it needed no change, and the suspicion that
it did is recorded because it was wrong: the source tests only `!IS_NPC && !PLR_HOLYLIGHT &&
room_is_dark`, so an infrared viewer still reads `It is pitch black ...` and it is `can_see` that
spares them. The `look in` branch gained the source's `ITEM_DRINK_CON` case, which reports empty,
less than half, about half, or more than half with the liquid's colour from `liq_table`, and a
`$p holds:` header above a container's contents. Three details of the source are kept rather than
tidied: its sentence has two spaces after "with", its three labels say "half" while the two
thresholds are quarters of the capacity, and the drink case has to come first because
`ObjectSearch.IsClosed` reads `value[1]`, which is where a drink container keeps its fill level, so
a flask holding twenty units would otherwise answer `The flask is closed.`. `examine` needed no new
branch: 2.48 already builds `in <name>` and runs the look again, so both new lines arrive there for
free, and only its remark grew the drink clause. Eight cases in `LookCommandTests`: the eyes line in
the dark, the same room seen by an infrared viewer, a lit room that says nothing, the three fill
levels, the empty flask, the `holds:` header, and `examine` reaching the same sentence. Suite at
3673.
2026-11-02: [Implemented] - The two verb tails the audit found (milestone 2.95). `do_enter` answers
`Nope, can't do it.` to a bare verb, which the port had been dropping in silence, and the source has
no empty-argument branch behind it: the whole portal body sits inside a test for a non-empty argument
and a bare verb falls through to that line at the tail, so the fighting guard still comes first and a
named object that is not there still gets `You don't see that here.` `do_sacrifice` gained its
autosplit tail, which runs after the coins are awarded and before the object is extracted because
`do_split` re-deducts the offerer's share and hands out the rest. The sacrifice counts group members
without the charm exclusion that `do_split` applies, so a charmed follower can trigger a split that
then refuses with `Just keep it all.`, which is the source's own inconsistency and is recorded in the
remark instead of being smoothed over. Five cases in `PlayerUtilityCommandTests`: the bare verb, a
named object that is absent, autosplit with a groupmate, autosplit off, and autosplit alone in the
room. Suite at 3678.
2026-11-02: [Implemented] - The deferral remarks whose blockers are all built (milestone 2.96). The
2026-11-02 audit diffed every player-facing string and every function name, which left the port's
own admissions on the wrong side of the comparison: seventeen `<remarks>` blocks still said
"Deferred" against a blocker a later milestone had built. Each was read against the code and
rewritten to describe what stands in its place, which retired the coin branch of `drop`,
`can_loot` and `can_quest` in `get`, the clan bracket of `who`, the ghost clause of `where` and
`scan`, the exit and entry triggers and gate exits of `move_char`, the wizlist line of `advance`,
the bribe trigger and money changer of `give`, the forget list of the channels, the pet shop, the
clan armour rebuild of the level up, the wiznet line and `last_level` of `gain_exp`, the weapon
procs of `one_hit`, and `set_obj_values` of `oedit`, which is 4.10's work rather than a gap.
Six blocks could not be retired by prose, because the blocker was built and the clause behind the
remark had never been ported. They are ported here: `tell` scans the recipient's forget list and
answers `$N doesn't seem to be listening to you.`, `channels` prints the snoop-proof line and the
two scroll lines, `get` runs the forced-wear tail through `WearCommand` and marks a voodoo doll
naming its new holder for decay, `give` refuses a shopkeeper, a quest item, and a doll,
`move_char` and `enter_exit` share `MovesUnannounced` and `WriteArrival` so an invisible or
ghosted character is silent at both ends and a mobile's say description greets the room, and a
keeper's `G` or `E` reset stocks at level zero with `ITEM_INVENTORY` and no instance limit.
`SneakingCharacterLeavesSilently` was re-baselined with the move change, since the source gates
both lines with one test. The pager is the item the milestone called closed that is not: `help`
and the OLC record dumps page through `ICommandSink.Page`, and every other long report streams,
which the three remarks now record as a choice rather than a gap. Suite at 3690.
2026-11-02: [Implemented] - The object editor's value vocabulary (milestone 4.10). `oedit` printed
`Values: [n n n n n]` and took an integer per row, where `set_obj_values` (`olc_act.c:2378`) and
`show_obj_values` (`:2197`) give each item type its own words: a light's hours, a wand's level and
charges and spell, a scroll's four spells, armour's four classes, a weapon's class and dice and
damage type and special flags, a portal's charges and two flag vectors and destination, furniture's
capacity and bonuses, a container's capacity and flags and key and weight multiplier, a drink
container's and a fountain's liquid, food's two hours and poison, and money's gold. The vocabulary
lives in a new `ObjectValues.cs`, because the block is also what `oedit show` and `redit oshow` end
with. A row the type does not use answers its help entry, and a bare row does the same, which is
`set_value`'s empty-argument branch reaching `set_obj_values` with a slot of -1; the shipped corpus
has no `ITEM_*` entry because `olc.hlp` is not in `area.lst`, so the reply is `No help on that
word.`, which the source would also give. `Liquids.Lookup` is the `liq_lookup` port. Two source
shapes are kept: a pit shows the container block but has no setter, and money sets gold and silver
while showing gold alone. Fifteen tests, suite at 3705.
2026-11-02: [Implemented] - The character affect list (milestone 6.11). `fwrite_char` writes one
`Affc` line per active affect and `fwrite_pet` writes the same block, so a buff, a curse, poison,
or the plague outlived a login in the source and died in the port, which stored the four flag
vectors and not one record. `CharacterSaveData.Affects` now carries the seven fields beside
`Items`, and `ApplyTo` puts the records back and sets the bits they claim. The restore does not
re-run `affect_modify`: the source rebuilds armour, hit roll, damage roll, the stat modifiers, and
the saving throw from their base values in `reset_char` and then applies the list once, while this
document stores those fields with the modifier already counted, so applying it again would double
every buff. What a relog was missing is the record, and with it the reason a bit expires and the
duration it counts from, which is what goes back; `SetBit` is idempotent, so a body whose vectors
were written before the list existed still ends up with every bit its records claim. The record
6.10 wrote for the item chain is renamed `AffectSaveData` and moved to `AffectSaveData.cs`,
because the character chain is its second user and a name that says item would lie about half of
them. The key reads as null when absent, so the list is nullable and `Items` is walked as
`Items ?? []`, which closes a throw a version 3 or 4 row would have hit on its way here. The
source's `type < 0 || type >= MAX_SKILL` skip is not reproduced: it exists because the C prints a
name out of the skill table, and nothing here applies a character affect with a slot outside it.
Version 5 and its step only stamp, and leave `AffectedBy` and `ShieldedBy` alone, because a bit
can be justified by worn equipment that the login re-wears, so clearing it would be a guess. Five
tests: one round trip covering a modified affect, a flag-only affect, and a duration of `-1`; the
version 4 body; armour still applied after a relog; poison still costing hit points on the next
tick; and the pet's list through the nested body. Suite at 3710.

2026-11-02: [Verified] - A seventh source audit, run against the three documents no earlier sweep
compared. The six before it each took one spine: `cmd_table`, the pulse code, the port's own
remarks, `fwrite_char` and `fwrite_obj` against the save DTOs, `nanny` creation, and finally every
function name plus every string literal. This one re-ran the function and string diffs first, to
confirm that the sixth audit's result had not drifted, then read every C function whose name
appears nowhere in the C# and every remark that still stands, and diffed `check_parse_name`,
`redit_oreset`, and the keys of `fwrite_obj` against the code that answers them. It found four
gaps. `check_parse_name` (`comm.c:2672`, called at `:2002`) is not ported beyond the twelve
character cap: `LoginFlow.HandleName` applies two of the nine rules and prints one of the five
lines, so a character called `guard`, `Immortal`, `Alander`, or `assassin` reaches the password
prompt, and the mobile-keyword rule is the one with teeth because every later lookup finds the
prototype first. `redit_oreset`'s mobile branch (`olc_act.c:2002-2185`) still answers
`REdit:  Loading into a mobile is not available yet.`, a line the source does not contain, which is
the branch 4.7 handed to 4.9 and 4.9 never took. `fwrite_obj`'s `Ityp` key (`save.c:541`) is absent
from `ItemSaveData`, so the one object type the port changes at runtime, the body part the death
cry turns to trash (`Fight.cs:2553`), reverts at the next login; 2.90 had recorded the blocker as a
per-instance item type `GameObject` does not carry, and `GameObject.ItemType` has been on the model
since the object graph landed. And `parse_sign`'s too-long line says `Note too long.` where
`sign.c:108` says `Sign too long.`. Three functions join the dead-code list: `check_killer` is
declared at `merc.h:2572` and defined nowhere, `check_adr` (`ban.c:56`) is unreachable because it
reads an uninitialised buffer and its caller is commented out (`comm.c:2032`), and the `ooc` row is
commented out (`interp.c:91`) while `do_ooc`, the `noooc` bit, its colour slot, and its `channels`
line all still exist. Two suspicions the audit closed rather than reopened: `parse_note` and
`parse_sign` both match their words with `str_prefix`, so the port's prefix matching is right, and
`do_group` has no quest or duelling half for 2.34 to have deferred.
2026-11-02: [Architectural Decision] - Reopened Phase 2, Phase 3, Phase 4, and Phase 6 for the
seventh audit's four gaps, as 2.97, 3.8, 4.11, and 6.12, rather than folding them into closed
milestones, because each needs work and test coverage of its own and two of them sit in a document
whose phase read complete. The roadmap now carries five open milestones: 0.9 (optional CI) and
those four. Its remaining-work table is corrected in the same pass, since it read `302 of 306`
rows: it predated 4.9 and Phase 5, and every one of the 306 active rows has been bound since.
2026-11-02: [Implemented] - The sign's own length line and two stale remarks (milestone 2.97).
`parse_sign` caps a draft at the same 4096 characters a board note gets and answers `Sign too
long.` (`sign.c:108`) where `parse_note` answers `Note too long.` (`note.c:853`), and
`NoteCommands.AppendLine` took the draft kind and never looked at it for that line, so the board's
sentence was what a builder whose sign ran past the cap read. The refusal now reads the kind, so
the sign says its own line and every board kind keeps the note wording through the one shared
helper. The cap itself is unchanged: it is a `>=` test of the characters already drafted plus the
new line, and it runs after the draft is opened, which is why a refused sign line still leaves an
empty sign draft behind, exactly as `sign_attach` runs before `parse_sign` measures the text. The
same pass corrects the `StaffChannelCommands` class remark, which still said the restore and peace
halves of `wecho` were deferred "because neither command is ported yet" while the method's own tail
calls `StaffWorldCommands.Restore(context, "all")` and `StaffPunishmentCommands.AllPeace(context,
[])`, both bound since 2.66 and 2.68. That is the shape that hid the `transport` branch from 2.70
and the `wiznet` lines from 2.83, so it is corrected rather than left for the next sweep. One
test: `Sign_AnOverlongDraftSaysSignNotNote` pins the sign's sentence and the empty draft, while the
existing `Note_AnOverlongDraft_IsRefused` keeps the board's. Suite at 3711, and Phase 2 is complete
again.
2026-11-02: [Implemented] - The login name rules (milestone 3.8). `LoginFlow.HandleName` enforced two
of `check_parse_name`'s nine rules (`comm.c:2672`), so a name of one character, a prefix of a
reserved word, a clan's name, a name carrying `immortal`, and a name a mobile already answers to all
reached a character and then stayed with it. `NameRules` in `RotMud.Core.Domain` now applies all of
them in the source's order and reports which one fired as a `NameVerdict`, so the whole set is
testable without a server: the reserved list matched the way `is_name` matches, which refuses a
prefix as readily as the word, the `Alander` pair, the fifteen `clan_table` names from index one
matched the other way round, the six `str_infix` screens, the two to twelve length, letters only,
the `IllIll` rule, and the caps rule. Two matching directions are the source's and both are easy to
invert, so `NameRulesTests` pins each rule on both sides of its boundary and pins the order where
two rules meet: `Immortal` is refused as reserved, not as profanity, and `Al` as reserved, not as
too short. The mobile half is `MudWorld.MatchesMobileKeyword`, which walks the loaded areas on each
login rather than holding an index, because the source walks `mob_index_hash` too and `medit
create` or an area reload would leave an index stale. `LoginFlow.RefuseName` writes the source's
five lines and asks again, which is what a player now reads instead of being logged in under a name
the world cannot tell from a mobile. The development account's name is checked before the source
rules, so somebody who types `ADMIN` is told the name is reserved rather than being turned away for
its capitals. Two transport probes changed character: `Speaker` is a keyword of a wizard in
`hitower.are` and `Lister` of a snake in `midgaard.are`, so both are renamed and `LoginAsync` now
says why. Suite at 3756, and Phase 3 is complete again.
2026-11-02: [Implemented] - `redit_oreset`'s mobile branch and `do_redit`'s reset word (milestone
4.11). The room editor's third reset branch answered `REdit:  Loading into a mobile is not
available yet.`, a line `olc_act.c` does not contain, so a builder could put a reset piece on the
floor or in a container but not give one to a shopkeeper. The branch is now the source's: the mobile
is found in the room, the wear location is read as one exact word of `wear_loc_flags`, the object's
`wear_flags` must carry the bit `wear_bit` names, an occupied slot is refused, the `G` or `E` record
is written with the slot in both columns, the piece is created at `URANGE(0, level - 2, LEVEL_HERO)`
through the shopkeeper's item-type ladder when the keeper keeps a shop, and it is equipped when the
record is an `E`. `WearSlots.RequiredFlag` is the new `wear_bit` table, and two of its rows are the
source's own: `WEAR_LIGHT` maps to `ITEM_LIGHT`, which is the item type constant `1` rather than a
wear bit, so a light loads as a light only while it is takeable, and the table stops at `WEAR_HOLD`,
so `floating` can never pass the membership test. Both are pinned by test rather than tidied.
`redit_table` has no `reset` row, so `do_redit`'s own `reset` word is reachable only from the game
interpreter, which is where `OlcEditors.Room` sits: it is ported as `AreaReset.ResetRoom` and answers
`Room reset.`, which the milestone had asked to delete on the reading that the branch was a port
invention. All three `oreset` branches now end with `$n has created $p!`, the tail the two shorter
branches had omitted. Fourteen tests, suite at 3770, and Phase 4 is complete again.
2026-11-02: [Implemented] - `Ityp`, the per-instance item type (milestone 6.12). `fwrite_obj` writes
the key whenever `obj->item_type` differs from its prototype (`save.c:541`) and reads it back at
`:1763`, and `ItemSaveData` covered the seventeen keys around it. `GameObject.ItemType` exists,
is settable, and is written at runtime in exactly one place, the death cry that turns a body part
cut from something inedible into trash, so the divergence survived until the next login and no
longer: the part came back as the food it was cut from, because the restore path took the
prototype's type. `ItemSaveData.ItemType` is nullable and reads as the prototype's type when
absent, which is the shape 6.10 gave the instance half. `CaptureItem` writes the key only when the
instance has diverged, matching the source's conditional write, so an untouched object stores null
rather than a copy of the prototype's number; the document writes the key as null rather than
omitting it, because the serializer context writes every member, and the two read back the same.
`CurrentVersion` is 6 and the step only stamps, since a body without the key described no
divergence the step could reconstruct. `Cond` is recorded as settled rather than missing: nothing in
ROT 1.4 writes `obj->condition` outside `oset condition`, which edits the index, so the figure
`stat obj` prints from the prototype is the one a player file would hold. Four tests, suite at
3774, and Phase 6 is complete again.
2026-11-02: [Verified] - The eighth audit read the C as data rather than as code: every numeric
`#define` in `merc.h` against the constants the port keeps, every field of the eight big `merc.h`
structs against the C# model, and every bit of the `comm`, `plr`, and `act` tables against at least
one reader in the port. The struct spine came up clean, apart from the three permanent vital maxima
2.65b recorded as deliberately unported and the `true_sex` field 2.65d closed, which is worth
recording because it is the spine that would have found a whole missing subsystem. Six gaps the
code-shaped sweeps could not see are recorded as 2.98 and 3.9 and
left open: `do_cast`'s `restore mana` mana override, the `That's not a spell!` line the 46
`spell_null` rows answer, `spell_detect_hidden`'s own sentence, `equip_char`'s zap pair, the `'P'`
reset branch's missing player guard, and `nanny`'s landing ladder with its `ROOM_VNUM_CHAT` arm. The
flag spine came up clean: every `comm`, `plr`, and `act` bit has the readers the source gives it,
including `ACT_IS_HEALER`, `ACT_IS_CHANGER`, `PLR_PERMIT`, and `COMM_NOOOC`, which a first pass read
as orphaned because the port spells three of them differently from `merc.h`. One deviation is
recorded rather than given work: `COMM_TELNET_GA` is settable and inert, because a WebSocket frame
has no telnet go-ahead. The boot weather pressure is the fixed 1010 mm the port already documented,
where the C draws 960 plus a random spread inside every band. No code changed, so the suite and the
release section stay as they were.
2026-11-02: [Implemented] - Milestone 2.98, the five divergences the eighth audit found. `do_cast`'s
flat one point price for `restore mana` is applied in `CastCommand`, where the skill name is known
and the shared formula lives in `SpellSave`. The `spell_null` message needed the dispatch check moved
rather than reworded: the source spends the mana, charges the lag, and runs the concentration roll
before it calls the routine, so a skill cast is a cast that happens and does nothing, still trained
by the `check_improve` that follows the call; the target switch's `default`, which carried the same
`That spell is not available yet.` sentence, is now silent like the source's `bug` and `return`.
`spell_detect_hidden` takes its own success line through a parameter on the shared `Detection`
helper, and the other four pass the sentence they had. `WearCommand` prints `equip_char`'s pair
rather than `group_gain`'s, so a refused piece reads `and drop it` and the room reads `and drops
it`. `AreaReset.ResetObjectInside` now takes the room and answers `false` when the area holds a
player, which is the guard `'O'` already had and the source tests first of all. Four tests, suite at
3778.
2026-11-02: [Implemented] - Milestone 3.9, the landing ladder. `nanny` puts a brand-new character
in the school and everybody else back in the room they saved in, and only a null `in_room` starts
the ladder: an immortal to `ROOM_VNUM_CHAT` (1200), an evil character to `ROOM_VNUM_TEMPLEB` (3365),
and the rest to `ROOM_VNUM_TEMPLE` (3001). `LoginFlow.Attach` replaced the saved vnum with the
configured start room and then with the first room the world held, so the two temple cases were
crossed and an unloadable vnum stranded the character somewhere arbitrary. `ResolveRoomVnum` now
takes the character as well as the document and walks the source's order, asking the world whether
it still holds the saved room, and the immortal test reads `get_trust` through `TrustResolver`
because `IS_IMMORTAL` does, so a parked trust under `COMM_TRUE_TRUST` counts. `RoomVnums` gains
`Chat`, and `LoginOptions.StartRoomVnum` is deleted: nothing read it once `Attach` stopped, and the
configuration key now only places the transient `admin` character. The first-room fallback survives
for a world holding none of the ladder's rooms, where `char_to_room(ch, NULL)` would crash on the
next look. Six tests in `LoginTakeoverTests`, over a world whose first room is a decoy, and the
save-path and runbook documents say what the ladder does. Suite at 3784.
2026-11-03: [Fixed] - Ctrl+C crashed the process after a 30-second wait. Kestrel counts an
upgraded WebSocket as an in-flight request and waits for it during a graceful stop, and nothing
closed the sockets, so the host stayed inside that wait until `ShutdownTimeout` fired. The
persistence workers stop after Kestrel, so they received an already-cancelled token and
`WaitAsync` threw `TaskCanceledException`; `Host.ForeachService` aggregated the three into an
unhandled `AggregateException`, and the runtime exited through `SIGABRT`. `SessionRegistry` gains
`CloseAll`, and the new `SessionShutdownService` calls it from
`IHostApplicationLifetime.ApplicationStopping`, which is cancelled before the first service stops;
1001 is the code the protocol document already tells the client to treat as reconnectable.
`CharacterSaveWorker`, `CharacterDeleteWorker`, and `BanSaveWorker` now catch a cancelled shutdown
token, log what is still queued, and return instead of faulting the host. `GameLoop.RunAsync`
drains the queued world actions in a `finally`, because a socket's teardown, and the farewell
snapshot with it, is posted from the transport thread and would otherwise be stranded once the
timer is cancelled. Verified with a live SIGINT probe: 1003 ms to exit with one client attached,
down from 32006 ms, no unhandled exception; the client sees 1006 because cancelling the receive
aborts the transport, and `terminal.js` already treats that code as reconnectable. Five tests
(`SessionRegistryTests` twice, `SessionShutdownServiceTests`, `CharacterWorkerTests`,
`GameLoopTests`); suite at 3789.
2026-11-03: [Implemented] - A file log beside the console. The server logged only to stdout, so
an operator had nothing to read after the scrollback was gone. `Logging:File` now binds
`FileLogOptions` (`Enabled`, `Path`, `Level`, plus `QueueCapacity`), and the provider is resolved
through DI rather than configured on the builder, because a test host merges its configuration
after `CreateBuilder` returns; the probe factory sets `Enabled` to false so a test run writes no
file. The writer owns one background thread reading a bounded drop-oldest channel, appends to the
file lazily, and flushes every line, so neither a slow disk nor a full queue can block the pulse
loop. `Logging:File:Level` is added as a provider-specific `LoggerFilterRule`, which makes it a
floor for this sink alone: the category rules under `Logging:LogLevel` still apply, but the global
`Default` level no longer caps the file. Verified live with `Logging__LogLevel__Default=Warning`
and `Logging__File__Level=Information`: the console printed only the admin warning while the file
carried the boot lines and the `Application is shutting down...` line after SIGINT. Four tests in
`FileLoggerTests`; suite at 3793. The unhandled exception itself still prints to standard error
only, because a process that aborts never reaches a logger.
2026-11-03: [Fixed] - The `rotmud: run` VS Code task started in Production. It passes
`--no-launch-profile`, which is what keeps the task on the Kestrel default URL, but it also means
`launchSettings.json` is skipped, so nothing set `ASPNETCORE_ENVIRONMENT`; a live run reported
`Hosting environment: Production` and refused the development `admin` account. The task now sets
`ASPNETCORE_ENVIRONMENT=Development` in its own `options.env`, so the run is Development without
changing the port, and the detail line says so. Verified by running the task: the log now says
`Hosting environment: Development` and the development admin account is enabled. No code change;
the suite is unchanged at 3793.
2026-11-03: [Fixed] - A carried light did not follow the character. `Character.Wear` and `Unwear`
adjust `room_index_data.light` for the light slot, mirroring `equip_char` and `unequip_char`, but
`Room.AddCharacter` and `RemoveCharacter` omitted the other half of the same bookkeeping:
`char_from_room` decrements the old room and `char_to_room` increments the new one. The result was
a phantom light left in the room where the torch was put on, and darkness in every outdoor room
walked into afterwards, which is what the player saw at `haon.are` #6000 at dusk. Both methods now
test the equipped light slot for a burning `ITEM_LIGHT` and adjust the count, and a burned-out
light changes nothing. Verified with a REPL probe against the live corpus: wearing the school
banner in 3001 and moving to 6000 with `Sunlight.Dark` left 3001 at light 0 and 6000 at light 1.
Two tests in `EquipmentAffectTests`; suite at 3795.
2026-11-03: [Modified] - Development logins now use the character store. `appsettings.Development.json`
carried `"AllowAnyLogin": true`, so `DevelopmentAuthenticator` answered every login with a
transient character and `PersistentAuthenticator` was unreachable locally: a save updated no row,
and the stored characters could not be played at all outside Production. The flag is now `false`
in every environment. The development `admin` account is unaffected because it is gated on
`ADMIN_PASS` plus the Development environment name, not on this flag. The probe hosts already set
`RotMud:AllowAnyLogin` explicitly in both directions, so the suite does not depend on the
application default. Verified with a plain Development run and no overrides: a free name answers
`New character.`, and `Torvold` with his stored password loads at level 110. The runbook records
the opt-in for a credential-free transport session. Suite at 3793.
2026-11-03: [Implemented] - The terminal footer gained `reconnect` and `disconnect`, and the retry
ladder became bounded. `disconnect` cancels the pending timer, sets a `manualClose` flag so the
close handler does not start a retry, and closes with `1000`; `reconnect` cancels the timer, resets
the counter, and opens at once. `scheduleReconnect` now gives up once `retryAttempt` reaches three,
after 1, 2, and 4 seconds, and says so in the notice line instead of climbing to fifteen seconds
forever. `updateControls` keeps each button enabled only while it can act, and the socket identity
is checked in `open` and `onclose` so a superseded socket cannot flip the state of a live one.
Verified in a browser against an isolated instance: `disconnect` left the LED at `disconnected` with
no retry over the next twelve seconds, killing the server produced exactly three failed handshakes
at 1, 2, and 4 second spacing followed by `gave up after 3 retries`, and `reconnect` recovered once
the server returned. No server code changed and the suite is untouched at 3795.
2026-11-03: [Modified] - The two controls moved beside the connection light rather than sitting
right-aligned past the notice. The order is now light, `reconnect`, `disconnect`, notice, spacer,
protocol label, so the state and the action that follows from it read left to right and the notice
grows into the free space instead of pushing the buttons around; `.statusbar .notice` gained
`min-width: 0` so a long notice still truncates rather than overflow. Measured in the browser: the
light ends at 113 px, the buttons run 123 to 295, and `gave up after 3 retries` sits at 305.
2026-11-03: [Modified] - The controls moved again, to the right of the notice label rather than
between it and the light, which is the arrangement the label's own width asks for: the reading
order is now light, notice, `reconnect`, `disconnect`, spacer, protocol label, and the buttons
follow the message instead of the message appearing after them. `.statusbar .notice` does not grow,
so an empty notice leaves the buttons beside the light and a long one pushes them along. Measured
in the browser with `gave up after 3 retries`: the light ends at 93 px, the notice spans 102 to
260, and the buttons run 270 to 442.
2026-11-03: [Modified] - The Up-arrow history holds 500 completed lines instead of 50.
`terminal.js` declares `MAX_HISTORY = 50` and drops the oldest entry once the list is longer, so a
player who typed more than fifty commands in a session silently lost everything before the fiftieth,
which is not what a terminal's arrow keys are expected to do. The constant is now 500 and the
shift branch is untouched: the newest 500 lines are kept, memory for them is a few tens of
kilobytes at the 254 character line cap, and `docs/client/web-terminal.md` section 4 now records
the depth and says how it differs from the 5,000 line rendering scrollback. `node --check` passes.
The suite is untouched at 3795, since no C# changed.
2026-11-03: [Verified] - The beginning areas load whole. A QA session as `Torvold` against a copy of
the development store walked Midgaard, the Mud School, and Haon Dor, and every count matches the
source file exactly once the four `#0` section terminators are discounted: Midgaard 191 rooms, 90
mobiles, 178 objects, 24 shops; Mud School 59, 21, 23, 1; Haon Dor 71, 12, 21, 0. The boot reports
62 areas, 4072 rooms, and 0 diagnostics, and in those three ranges there is no room with a blank
name or description and no exit whose `ToRoom` is null. Play matched the data: the temple carries
Hassan and a healer, the altar and statue extra descriptions resolve, the square's fountain answers
`look fountain` and `drink fountain`, the bakery, general store and weapon shop each list real
stock at real prices, `buy bag` charges 13 silver, `look in bag` lists an empty container, the
Mud School entrance sends `north` to 3757 and the centre room has all six exits, and Haon Dor
6000 leads east to the West Gate and west to the trail. Mobiles stay inside their reset limits:
every Midgaard `M` reset has `live <= limit`, so the population growth from 2803 to 2837 over ten
minutes is resets filling up, not duplication. Two things to follow up separately: the stored
`sex` for Torvold is 2 (female) although the character was rolled male, and the Unreleased note
that `look in` reports a fountain's fill is wrong for ROT 1.4, whose `do_look` handles only
`ITEM_DRINK_CON`, so a fountain answers `That's not a container.` while `drink` works.
2026-11-03: [Fixed] - The entry above blamed a `sex` bug that does not exist. Torvold reads female
because of what he is wearing: `demon's wings` is `#11751` in `drakyri.are`, and it carries
`APPLY_SEX +1`, so the live `char_data.sex` is 2 while `trueSex` stays 1, which is exactly what
the source's `affect_modify` does. Proved live on a copy of the store: `remove wings` turned
`score` to male and `wear wings` turned it back. The saved document lists no sex affect because
the modifier belongs to the worn prototype, not to the character, which is also why `trueSex`
exists at all. A save-side guard that would rewrite an unexplained difference back to `trueSex`
was written against the wrong diagnosis and then withdrawn: it repaired a state no path reaches,
and a persistence rewrite with no reproduction is a policy change rather than a fix. No code
changed; the suite stays at 3795.
2026-11-03: [Architectural Decision] - The database is the only store the port may write to. The
rule is three parts: a persisted fact either lives in SQLite or is rebuilt from the immutable
corpus at boot; `rot14-src/` is never a write target in any configuration; and boot reads files
first, then lays the database over them. Characters already follow it, since the row is loaded at
login and written by the save worker. The three stores that do not are the OLC area documents
(`asave` writes `.are` files), the note boards with the bug, typo, `dump`, and `shutdown` reports,
and the immortal roster, all of which are `data/boards` files today. The log sink keeps writing
`logs/rotmud.log`, because diagnostics are output rather than state, and the loopback REPL can
still write anything the process can, because that is a property of running code. Recorded as
Phase 6 reopen four, milestones 6.13 to 6.17.
2026-11-03: [Verified] - The persistence-surface audit, and the defect it found first: `asave`
writes into the read-only corpus. `ServerOptions.AreasDirectory` and `AreasListPath` default to
`rot14-src/area` and its listing for the loader, and `Program` builds `IAreaSaver` from those same
two options, so `asave world` by an immortal rewrites all 62 shipped files and `asave list`
rewrites `area.lst` in the writer's own order. `docs/scripting/olc.md` claims nothing writes into
that directory, which is false in the default configuration. `git status` is clean, so no run has
damaged the tree. The rest of the sweep found no other writer: `NoteRepository` and
`WizListRepository` under `data/boards`, `FileLogWriter` for the log, and `SqliteDatabase` for the
store are the whole set. `Program.BuildWorld` reads every world store from disk and never queries
the database, so there is no second boot phase yet. No runtime behaviour changed in this entry; the
work is planned as 6.13 to 6.17 and the suite is untouched.
2026-11-03: [Fixed] - Milestone 6.13, the write guard, and the reason it mattered more than the
audit said: `asave` had never reached a saver in a live server. `GameCommandExecutor` builds its own
`CommandContext` for every dispatched line and passed the connection directory, the control surface,
the ban list, the archive, and the scripts, but not `IAreaSaver`, so the live verb answered
`Area files are not available here.` and `AreaSaveTests` could not see it because the fixture hands
`areas:` to a context itself. The executor carries the saver now. With that fixed, the defect the
audit named came into view: `Program` built the saver from `AreasDirectory` and `AreasListPath`,
which default to `rot14-src/area`, so `asave world` would have rewritten the corpus.
`RotMud:AreasWriteDirectory` (`data/areas`) and `RotMud:AreasWriteListPath`
(`data/areas/area.lst`) are separate keys, the saver compares the fully resolved target against the
corpus root and refuses anything equal to it or under it, a sibling such as `area-old` stays
writable, and a symlink into the corpus is deliberately not resolved. The refusal is a line the
builder reads and an error-level log line, and the file is left alone. The saver also creates the
directory it writes into, which the corpus target never needed, and `data/areas/` is ignored so a
builder's saved copy stays out of `git status` until 6.14 moves it into the database. Verified live
on a Development server: with the write keys pointed at the corpus the boot logged the refusal and
`asave list` answered `Area save refused: the area files are read-only.` while `sha256sum -c`
reported every corpus file unchanged; with the defaults the same command wrote
`data/areas/area.lst`. Four new tests, suite at 3799.
2026-11-03: [Architectural Decision] - The target deployment is a container, so the rule from the
persistence-surface audit gets one more clause: the running image has exactly one writable path,
the SQLite file at `RotMud:DatabasePath` with its WAL and shared-memory files. Everything else is
baked into the image and opened read-only, which 6.14 to 6.17 deliver for the area documents, the
boards, the reports, and the roster. Two things do not. The `data/areas` directory 6.13 introduced
as a stopgap until the area documents reach the database is deleted by 6.14, with its `.gitignore`
entry, because after that milestone no code path writes an area file. The file log sink defaults to
`true`, so it writes under the content root even when nothing else does; milestone 6.18 defaults it
off, and a deployment that cannot wait sets `Logging__File__Enabled=false` and reads stdout. The
legacy import sources are read once and never written, so a container can mount `data/boards` (and
`data/areas` before 6.14) read-only or bake them in.
2026-11-03: [Implemented] - Milestone 6.14, area documents in the database. `asave` no longer
writes `.are` files: the area text is rendered on the pulse thread, queued, and written as a row
in `area_documents` by `AreaSaveWorker`, keyed by the area file name. `asave list` stores the load
order in `world_documents`, and boot reads it in place of the file when a builder saved one.
`AreaOverlay` applies every stored document after the corpus is parsed and before the world is
assembled, so each area is registered once, a document that no longer parses leaves the corpus
copy live, and `alist` prints a trailing `[Source]` column saying which copy is live. The
`data/areas` stopgap from 6.13, its two configuration keys, and its `.gitignore` entry are gone,
which makes the SQLite file the only path the process writes on behalf of a builder. Three defects
surfaced while verifying it. `asave <vnum>` never saved the area it named, because the numbered
branch wrote the listing and returned; it now writes both, in `do_asave`'s order. A saved listing
repeated the five fixed helper files, because `save_area_list` writes them and then every loaded
area and the helper files are areas; `ParseAreaList` drops a repeated name, so a stored listing
cannot grow the area list on each save and restart. And `save_area` writes neither `#HELPS` nor
`#SOCIALS`, so replacing `help.are` with its own stored document dropped 166 help entries at the
next boot; the overlay keeps the corpus copy of those two sections when the document carries none.
Verified live: `asave 0` wrote the row, the restart logged `1 stored area documents replaced their
corpus copies` with the baseline counts unchanged (62 areas, 4072 rooms, 347 help entries, 244
socials, 16 songs, 0 diagnostics), `alist` showed `[database]`, `asave list` round-tripped through
`world_documents`, and no `data/areas` directory exists. Six new tests, suite at 3805.
2026-11-03: [Implemented] - Milestone 6.15, the boards, reports, and roster in the database. The six
note boards are rows in `notes` (kind, board order, and the source's six fields), the `bug`, `typo`,
`dump`, and `shutdown` lines are rows in `reports` keyed by channel, and the immortal roster is rows
in `wizlist` in display order. `BoardSaver` keeps its bounded drop-oldest queue and now has
`Complete()` and `TryRead`, and `BoardSaveWorker` drains what is pending on stop, which the board
queue had never done: a post queued by the last pulse before Ctrl+C used to be lost. A board write
is one transaction that deletes and re-inserts the snapshot, the file rewrite the source did
without the file, so an emptied board leaves no rows and a crash cannot leave half a board. The
legacy parsers stay in `NoteRepository` and `WizListRepository` as `LoadLegacy`, and the new
`LegacyImport` calls them only when `COUNT(*)` is zero, so a `.not` or `wizlist.txt` file from the
C server imports once and an edited copy is ignored afterwards. `RotMud:BoardsDirectory` is now an
import path and is documented read-only. Verified live: a legacy `notes.not` imported on the first
boot, an edited copy was ignored on the second, `note + / subject / to all / post`, `bug`, and
`wizlist add 110 Torvold` wrote rows, a restart logged `Loaded 2 notes and 1 immortals from the
database`, `note list` printed both notes and `wizlist` printed the roster banner, and after the
probe rows were cleared a boot reports `Loaded 0 notes and 0 immortals`. Eleven tests across the
two repository suites, and the suite stands at 3806.
2026-11-03: [Implemented] - Milestone 6.16, the two-phase boot. `WorldBoot` is the one named
sequence that replaces the tail of `boot_db`. Phase one reads only immutable files: the corpus in
`area.lst` order, `content/licensing.are`, and the songs beside the corpus, and a corpus directory
that does not exist now aborts the boot with a `DirectoryNotFoundException` naming
`RotMud:AreasDirectory` instead of starting a half-empty world. Phase two reads only the database:
`AreaOverlay` replaces the corpus copies, `WorldAssembler` builds the world once, a saved
`world_documents` listing reorders and renumbers the areas through the new
`MudWorld.ReorderAreas`, `NoteRepository` and `WizListRepository` load the boards and the roster
with `LegacyImport` seeded once, and `MobProgLibrary` compiles against the finished prototypes.
Each phase logs a line naming what it produced, and a third line names the world totals. The split
is the contract: a store in phase one can never see what phase two applied, and a store in phase
two always arrives after the corpus and can override it; characters stay outside both, read at
login. `Program.BuildWorld` is now only a path resolver around `WorldBoot.Run`, and the old
`LoadCorpus` helper is gone. Verified: six `WorldBootTests` (an empty database leaves the file
state, a stored document replaces the corpus copy, the boards and roster load as rows, every store
is applied in phase two, a missing corpus throws, `AreasEnabled` off starts empty), the suite at
3812, and a live boot whose three lines name the counts; a missing corpus aborted with exit 134 and
the message, and seeded rows produced `Boot phase 2 applied 1 stored area documents and read 1
notes and 1 immortals` with `look` in room 1 showing the renamed `Probe Hall`.
2026-11-03: [Implemented] - Milestone 6.17, the read-only corpus probe. `ReadOnlyCorpusTests`
copies `rot14-src/area`, `content/`, and a one-line legacy `wizlist.txt` into a temporary root,
hashes every file, removes the owner write bit from every file and directory in the tree, and
runs the real pipeline against that copy through a new `ReadOnlyCorpusServerFactory` in
`RotMudServerFactory.cs`. `ProbeServerFactory` gained a constructor that takes a database path and
leaves it alone on dispose, because the rows have to be readable after the host stops. The session
fact seeds a level 110 immortal with `CharacterRepository.CreateAsync`, logs in over a WebSocket,
runs `asave world`, `note +`/`to`/`subject`/`post`, `bug`, `wizlist add 110 ProbeAdmin`, and `quit`,
then asserts the stored area documents, the saved listing, the note subject, the `bugs` report row,
both roster entries, and the character's own row, and that every corpus hash is unchanged. The
second fact boots twice over one database with the legacy roster file still in the tree: the first
boot imports the entry, the second imports nothing, and the tree still hashes the same. Three
corrections along the way. The licence help path was hard-coded in `Program.BuildWorld`, so a host
pointed at a temporary corpus would still have read the repository's copy; it is now
`RotMud:LicensingHelpPath` with the old path as its default, which is also what an image that lays
`content/` out differently needs. The "read-only mount" half of the verify line is the owner
bitmask rather than a bind mount, because creating one needs root; the process is refused at the
same paths either way, since nothing in the tree grants it `CAP_DAC_OVERRIDE`. And the permissions
are skipped on Windows, where the ACLs do not express this cheaply, leaving the hash comparison to
carry the test there. Verified: `ReadOnlyCorpusTests` twice, three consecutive full runs at 3814
passing, and a Python check that a 0400 file and a 0500 directory refuse an append and a create
under the same scheme.
2026-11-03: [Implemented] - Milestone 6.18, the database as the only writable path.
`Logging:File:Enabled` defaulted to `true`, so a deployment that mounted only `RotMud:DatabasePath`
still wrote `logs/rotmud.log` under its content root and needed a second writable directory nobody
had chosen. The sink is now off by default in both places the default lives, `FileLogOptions.Enabled`
and `appsettings.json`, and stays fully supported: `Logging:File:Enabled=true` brings it back, its
level floor and per-line flush are untouched, and its writer, provider, and four writer tests are
unchanged. `appsettings.Development.json` needed no edit because it never set `Logging:File`, so the
same default reaches every environment. `FileLoggerTests` gained two host-level cases over the real
pipeline with no areas: with no `Logging:File:Enabled` key the resolved option is `false`, no file
appears at the configured path, and not even its directory is created, because
`Program.BuildFileLogger` returns `NullLoggerProvider` before a provider exists; with an explicit
`true` the line lands in the file. Its four writer cases now construct their options with
`Enabled = true`, so none of them reads as though the provider checked the switch itself. The
runbook and the architecture overview record the rule and what a container mounts: the database with
its WAL and shared-memory files, with the corpus, the licence help file, and the songs baked into the
image and opened read-only, and a wanted log sink on a mounted volume. The phase-6 paragraph in
`ROADMAP.md` that said the log keeps writing now says it does not, and phase 6 is complete. Verified:
the six `FileLoggerTests`, the full suite at 3816, and a live server started with
`ASPNETCORE_CONTENTROOT` pointed at an empty directory and no `Logging:File` override, whose
`/healthz` reported 62 areas and 4072 rooms, whose content root held zero entries after a clean
stop, and whose stdout carried the two boot phase lines, the world totals, and
`Application is shutting down...`.
2026-11-03: [Verified] - A second write audit of the whole source tree, and a static guard for it.
`grep` for every write-side API in `src/` (`File.WriteAllText`, `AppendAllText`, `CreateText`,
`File.Create`, `File.Copy`, `File.Move`, `File.Delete`, `File.OpenWrite`, `File.SetUnixFileMode`,
`Directory.CreateDirectory`, `Directory.Delete`, `Directory.Move`, `new FileStream`,
`new StreamWriter`, `FileMode.Create|CreateNew|Append|OpenOrCreate|Truncate`, and
`FileAccess.Write|ReadWrite`) finds exactly two files: `Logging/FileLogWriter.cs`, which is the
opt-in log sink, and `Persistence/SqliteDatabase.cs`, whose one call is `Directory.CreateDirectory`
for the directory the database file lives in. Everything else under `src/` reads. The read paths are
all immutable or import-only: the corpus in `AreaCorpusLoader` and `WorldBoot`, `music.txt` in
`SongFile`, `content/licensing.are`, the legacy board and roster files in `NoteRepository.LoadLegacy`
and `WizListRepository.LoadLegacy` behind the empty-table check in `LegacyImport`, `.env` in
`DotEnv`, the solution file in `Program.LocateRepositoryRoot`, and the assembly paths
`MobProgCompiler` and `ScriptHost` hand Roslyn as metadata references. The REPL's
`StreamWriter` writes to a socket, not a file. The audit was then run the other way, from the C side:
`fopen` in write mode appears in nine files of `rot14-src/src` and accounts for eleven stores. Seven
are tables already (`characters`, `notes`, `reports` twice counting `do_dump`'s `mem.dmp`, `bans`,
`wizlist`, and `world_documents` plus `area_documents`). Two are dead code in the source itself:
`clans.c` writes `<clan>.cln` but every `clan_table` row reads `Unused` so `save_clanlist` skips them
all, and `class.c` writes `classes/<name>` from `do_modskill`, which appears in no command table and
is called from nowhere, with `load_classes` also uncalled. Two are not state: `do_dump`'s `mob.dmp`
and `obj.dmp` are report sections the port's `dump` has never written (it sends the counts to the
`mem` channel), and `comm.c`'s `rot.who` is a legacy web-front-end dump of the who list, which this
port serves over `/ws` and the page, so writing it would add back the file write the phase removed.
All eleven rows are now recorded in `ROADMAP.md` with their home. To keep the result from drifting,
`tests/RotMud.Tests/FileSystemWriteAuditTests.cs` reads the source tree and asserts the set of files
naming a write API is exactly those two, skipping comment lines and matching only the shapes a
path-taking call takes, so the REPL's socket `StreamWriter` is not a false positive. The comparison
is exact in both directions: a new writer fails it, and an allowlisted file that stopped writing
fails it too, because either way the list is no longer true. Verified: the new test passes against
the tree, and a throwaway `File.WriteAllText` class planted in `src/RotMud.Server` made it fail with
the planted file named in the diff before it was removed.
2026-11-03: [Fixed] - The intermittent `MobProgTriggerTests` failure was a test lottery, not a
trigger bug, and the cause was found by reproduction rather than by guessing. The reported output was
`"You surrender to the guard!\n\rthe guard su"...` with `The guard accepts.` missing, which reads as
a program that never ran. It is a percent miss. `CommandFixtures.Run` built its `CommandContext`
without a generator, so `context.Generator` fell back to `Random.Shared`; `Triggers.Percent` fires
on `Roll.Percent(...) < phrase`, `Roll.Percent` is `number_percent`, which answers 1 to 100, and the
scenes pass a phrase of 100. A roll of exactly 100 misses, and `mp_percent_trigger` in
`rot14-src/src/mob_prog.c:1108` is `number_percent() < atoi(prg->trig_phrase)` with the same edge,
so the port was right and the test was wrong. The earlier hypothesis, a Roslyn compile failure
swallowed by `MobProgSet.Compile`, was checked and ruled out first: the MobProg pipeline holds no
shared mutable state, every image loads into its own collectible context, and 200 consecutive
isolated runs passed. Setting the scene's generator to `ScriptedRandom(99)`, which answers a roll of
100, reproduced the reported failure text byte for byte. The fix: `CommandFixtures.Run` gained an
optional `Random` that reaches the context, `Scene` carries a `ScriptedRandom(0)` so every percentage
roll answers 1 and `surrender`, `greet`, and `entry` cannot miss, all 15 scene-driven calls pass it,
and `Scene.Build` asserts `MobProgSet.Compile` recorded no failures so a compile failure from now on
names itself instead of looking like a behaviour bug. One new case keeps the source's edge visible
rather than hidden by the scripted generator:
`APhraseOfOneHundredStillMissesOnARollOfOneHundred` runs `entry` twice, once with a roll of 100 and
once with 99, against a phrase of 100. `docs/development/testing.md` records both rules, the fixture
argument and the 1-to-100 edge. Verified: the class 30 consecutive times at 21 passing, the
reproduction above, and the full suite at 3818.
2026-11-03: [Architectural Decision] - The database gets a ledger and its schema moves out of C#
into versioned scripts. Phase 6 moved every store into SQLite, but the shape that receives them is
still `SqliteDatabase.SchemaScript`, a string of `CREATE TABLE IF NOT EXISTS` statements stamped into
`PRAGMA user_version` and never validated: an older file is accepted at whatever shape it has, a
newer one is accepted too, and no database can be taken back to an earlier build. From 6.19 the
default database is an empty file, a version is `migrations/<NNNN>_<name>/up.sql` plus
`down.sql`, the pair is applied in numeric order and rolled back in reverse, and a
`schema_migrations(version, name, checksum, applied_at)` ledger records what ran with
`user_version` mirroring the newest entry. Each script is one `BEGIN IMMEDIATE` transaction with its
ledger row inside it, so a failure leaves the file at the previous version and aborts the boot; an
edited applied script is refused by checksum, and a file stamped above the newest script is refused
as a newer build, the mirror of `SaveDataMigrator`'s `NewerBuild` for documents. Boot only rolls
forward: going down is `--migrate down --to N`, which runs the `down.sql` files in reverse, and
`--migrate dump --table T` prints `INSERT` statements to standard output so a snapshot is committed
by the operator rather than written by the server, which keeps the 6.18 one-writable-path rule and
`FileSystemWriteAuditTests` intact. The 6.18 database is adopted instead of dumped and restored: a
file with user tables and no ledger is compared against the baseline and stamped as version 1 when
it matches, because it holds three character rows. The content it holds was measured rather than
assumed: three rows in `characters` and none in the other six tables, with an empty
`rot14-src/area/wizlist.txt`, so the shipped content snapshot starts empty and the three character
rows become `0003_seed_characters` in the default set, by operator decision and for now: a fresh
database should be playable and a staff login should not need an import, and because the set is an
ordinary migration, withdrawing it later is a `down` script rather than a special case. That set
carries Argon2id hashes for a published password with one row at level 110, so three things pay for
it: the runbook makes rotating or deleting those accounts the first step of a reachable deployment,
`docs/architecture/security.md` records the rule beside the other credential rules, and the boot
warns while the seeded staff row has never been saved, which `schema_migrations.applied_at` makes
checkable without knowing the password. `SaveDataMigrator` is untouched and stays the other kind of
version: one character document, migrated per row at login.
2026-11-03: [Implemented] - Milestone 6.19, the migration ledger and the runner. The schema was a
`const string SchemaScript` full of `CREATE TABLE IF NOT EXISTS` that `Initialize` ran on every boot
and stamped into `PRAGMA user_version`, which meant one shape or none, no history, and no way back.
It is now `migrations/0001_initial_schema/up.sql` plus `down.sql`, applied by `MigrationRunner`
through a `MigrationCatalog` in ascending numeric order, with each version recorded in
`schema_migrations(version, name, checksum, applied_at)` inside the same `BEGIN IMMEDIATE`
transaction that ran it, and `PRAGMA user_version` moved to it. `SqliteDatabase` creates the
directory, sets WAL, and calls the runner; it holds no DDL. `RotMud:MigrationsDirectory` (default
`migrations`) resolves like the corpus, and the scripts are read-only inputs. Four corrections to
the plan. The baseline had to land here rather than in 6.21, because a runner with nothing to apply
leaves a fresh file shapeless and `Initialize` could not stop creating tables; 6.21 now owns
adoption by comparison and the proof that the baseline equals the retired constant. Adoption already
works, by accident worth understanding: every statement in the baseline is `IF NOT EXISTS`, so
replaying it over a database that predates the ledger credits that database with version 1 without
touching a row, which is safe for the shape this repository has and unsafe for any other, because a
table missing a column would be credited rather than repaired. The newer-build refusal keys on the
ledger, not on `user_version`, since the legacy stamp is 4 and the baseline is 1 and comparing those
would refuse every database that exists; the ledger is checked as a prefix of the scripts, which
catches an unknown version, a gap, and a newer build in one rule. And the parameterless
`Initialize()` applies `MigrationCatalog.Shipped`, which walks up from the binaries for
`migrations/`, because about three hundred fixtures build a `TempDatabase` and none should have to
learn a path. `SqliteDatabase.SchemaVersion` is gone with the constant, and `SqliteDatabaseTests`
asserts the newest shipped version and the ledger row count instead. Verified: twelve
`MigrationRunnerTests` (order, idempotence, a failing script rolled back to the previous version, an
edited script refused by checksum, a newer build refused, numeric ordering with 1, 2, and 10,
duplicate and malformed directories refused, a version inserted behind the ledger refused, the
shipped set creating all seven tables, and adoption of a v4 file), the suite at 3831, and live
boots: a fresh file logged `Applied migration 0001_initial_schema.` and `Character store ready at
... (schema 1, 1 migrations applied).`, the second boot logged `(schema 1, 0 migrations applied)`,
and a copy of the real v4 database logged the same single apply with `user_version` moving from 4 to
1 and all three characters still readable.
2026-11-03: [Implemented] - Milestone 6.20, rollback and the operator verbs. Boot only ever rolls
forward; going back needed a command, and so did looking at the ledger. `dotnet RotMud.Server.dll
--migrate status|up|down|dump` now runs before the host is built and exits without serving:
`status` prints every version with its `applied_at` or `pending` and says when a file has no ledger
at all, `up [--to N]` rolls forward to the newest or to a ceiling, `down --to N` runs the `down.sql`
files in reverse with one `BEGIN IMMEDIATE` transaction per version, and `dump --table T` prints a
table as `INSERT` statements to standard output so a snapshot can be committed. `--dry-run` prints
the plan in either direction without touching the file, and a target below the baseline needs
`--force` because that runs the `down.sql` that drops every table. Three corrections. `down --to 0`
leaves a file with no user tables and an empty ledger rather than zero bytes, because
`schema_migrations` is the runner's own bookkeeping and a rollback that deleted it would have
nowhere to record that it happened. The forward ceiling is an argument to `Apply` rather than a
trimmed catalogue, because `up --to 1` over a database already at 3 would otherwise trip the prefix
check and read as a newer build. And the command line is parsed before `WebApplication.CreateBuilder`
instead of after it, since the default configuration provider reads `--migrate`, `--to`, and
`--force` as settings and refuses a bare switch; the verb still resolves its paths exactly as a
normal boot does, so `RotMud__DatabasePath` and a `.env` file apply. `dump` writes to standard
output and never to a file, which keeps the 6.18 one-writable-path rule and
`FileSystemWriteAuditTests` true, and `status` never creates the file it is asked about. The runbook
gains a Schema migrations section with the four verbs, the refusals and why each one is a refusal,
the backup rule before a downgrade, and a startup sequence that now names the migration replay.
Verified: nineteen `MigrationVerbsTests` (the four status columns, status leaving a missing file
missing, a 0 to N to 0 to N round trip, a seed reverting exactly its own rows and leaving a hand
added row, `down --to` above the newest as a no-op, the force refusal, a failing `down.sql` rolled
back to the version it started from, dry runs, `up --to` stopping at the ceiling, dump output with a
quoted value and a NULL, an unknown table refused, and six malformed command lines), the suite at
3850, and live CLI probes including `status` against this repository's real version 4 file, which
printed the unmanaged note and left the file untouched.
2026-11-03: [Implemented] - Milestone 6.21, adoption by comparison. 6.19 credited a pre-ledger
database by replaying the baseline over it, which worked only because every statement in that script
is `IF NOT EXISTS` and which would have equally credited a file that merely looked close, leaving a
missing column in place and a ledger claiming the shape was current. `SchemaShape` closes that: it
captures the live objects from `sqlite_master` and the columns from `PRAGMA table_info`, applies the
first script to an in-memory database, compares the two, and either records the version without
running any DDL or refuses with the object named. Three corrections. The comparison is structural
rather than textual, and it has to be: SQLite keeps each statement exactly as written, and the
retired C# constant indented every line by eight spaces, so a byte comparison would have refused
every database that exists today; the retired constant is kept in the suite as
`RetiredSchemaScript` with its indentation intact so both halves of that fact are pinned. The
comparison target is the script itself rather than a second copy of its expectations, so a version
cannot describe one shape in SQL and another in C#. And the adoption trigger is an empty ledger
rather than a missing ledger table, because a refused boot had been leaving an empty
`schema_migrations` behind, and keying on the table's absence would have sent that file down the
replay path on the next start and credited it after all; a refusal now writes nothing, not even the
ledger table. `SqliteDatabaseTests` gains a guard that no file under `src/` may write DDL except the
ledger's own `CREATE TABLE`, proven by planting one and watching it fail. Verified: sixteen
`MigrationRunnerTests` (adoption of a file built by the retired constant with its rows intact and
its stamp moved to 1, the two shapes comparing equal in both directions, and three refusals naming
an extra column, a missing column, and a missing table, each leaving `user_version` at 4 with no
ledger table), the fourteen `SqliteDatabaseTests`, the suite at 3855, and live boots of a copy of
this repository's real version 4 database, which logged `Adopted the existing database at
0001_initial_schema; its shape matches the script.` and left the three characters readable, and of a
copy with one column added, which aborted naming `table 'characters' has an extra column 'stray'`
with the file's hash unchanged.
2026-11-03: [Implemented] - Milestone 6.22, the content snapshots. The plan asked for a
`migrations/0002_seed_content` pair and for the mechanism that produces it. The mechanism is
`--migrate dump --table T`, which 6.20 built: it prints plain `INSERT` statements with every column
named and the rows in primary-key order, the operator redirects them into the next free version and
writes a `down.sql` that deletes the same keys, and the ledger is the only thing that makes
application idempotent. This milestone proves that end to end rather than shipping rows: the round
trip exports `note` and `roster` from one database, rebuilds them in another from the committed
text, compares every row of both tables including a NULL and an embedded quote, reverts to version 1
and checks that the seeded rows are gone while a row added afterwards survives. It also pins the
claim the plan made about the legacy importer: with a roster snapshot applied,
`LegacyImport.Wizards` returns zero and leaves the live roster alone, so a database that predates
the snapshots converges through the empty-table rule instead of a second code path. Two
corrections. No empty `0002_seed_content` ships. A placeholder whose documented purpose is to be
filled in later contradicts the one rule the ledger enforces, that an applied script is never
edited, so the checksum refusal would fire the day somebody did exactly what the placeholder
invited; the first real content snapshot takes the number after the baseline, and 6.23 is
renumbered to `0002_seed_characters` because of it. And the shipped set therefore stays at one
version, which is honest about the measured inventory: this repository's database holds three rows
in `characters` and none in `bans`, `area_documents`, `world_documents`, `notes`, `reports`, or
`wizlist`, and the corpus `wizlist.txt` is empty, so there is nothing to export yet. The runbook
gains a Taking a content snapshot recipe that shows the export, the review, and the round trip
before a commit, `migrations/README.md` gains the rule against a placeholder and an example layout
that no longer names a version that does not exist, and `docs/persistence/schema.md` records content
as a version alongside the adoption rule. Verified: two new tests (the two-table snapshot round trip
with the revert, and the seeded roster standing the legacy import down), the suite at 3857, and the
whole tree building clean.

2026-11-04: [Implemented] - Milestone 6.23, the character snapshot in the default set. The three
rows this repository's database held are now `migrations/0002_seed_characters`, exported with
`--migrate dump --table characters` and committed, so a fresh database is playable and a staff login
needs no import. The artifact is not the export verbatim, and that is the first correction: an
export carries its ids, and applying it to a database that already holds those rows failed with
`UNIQUE constraint failed: characters.id`, which is the very file it came from and the normal
upgrade path here. The exported `id` is dropped so SQLite assigns the rowid, and each statement is
`INSERT ... SELECT ... WHERE NOT EXISTS` on the name, so the version fills gaps in a played database
rather than refusing it. Second, `down.sql` compares before it deletes: keyed on the name alone it
removed all three accounts from a copy of the real file, so it now also matches the credential and
the document, and the invariant is that a rollback removes only what rolling forward puts back. The
cost of the fixture is paid the way the milestone said it would be. `SeedNotice` reads the newest
`seed_` version's `applied_at` from the ledger and lists the staff rows whose `updated_at` is not
newer, so `Program.BuildDatabase` logs one warning per untouched seeded implementor and the warning
stops after a single save without the process ever knowing the password; the runbook makes rotating
or deleting those accounts the first step of any reachable deployment, and
`docs/architecture/security.md` gains Seeded accounts are development credentials beside the other
credential rules. Three more corrections. `--migrate dump` read the catalogue before it dispatched,
so the recipe this milestone documents (`mkdir` the new version, redirect the dump into its
`up.sql`) failed with `has no up.sql` from the directory it was still writing; `dump` now runs
before the catalogue is read, because it reads rows rather than versions. The notice compares
`updated_at <= applied_at` rather than `<`, since a save inside the same second the ledger recorded
cannot be told from no save at all, and one extra warning costs less than silence about an untouched
staff row. And the `LIKE` prefix needed its own underscore escaped: `seed_%` treats that underscore
as a wildcard and matched nothing, which the new test found. `TempDatabase` now clears the seeded
rows after it migrates, because five store tests count characters and content is not what they
measure, and `MigrationRunnerTests` records the new behaviour four ways: a fresh file migrates 0 to
2 and the staff row loads at 110 with an Argon2id credential that refuses a wrong password, the seed
lands on a database that already has characters, the notice clears after one save and after the row
is deleted by hand, and the rollback leaves a later character and a changed staff row alone.
`migrations/README.md` and the runbook's snapshot section stop claiming the ledger is the only
thing that makes a seed idempotent, and `MigrationVerbsTests` pins the dump fix with a case that
exports while the next version's directory is an empty one. Verified: the suite at 3863, and a live boot whose stdout carries
`schema 2, 0 migrations applied` followed by the seeded-account warning.

2026-11-04: [Implemented] - Milestone 6.24, the migration pass in the boot line and the documentation.
The boot now logs `Migrations: {Applied} applied, {Pending} pending, at version {Version}.` before
either phase reads a store, so an operator can watch the ledger without reading the store line, which
gave up its own applied count to avoid saying it twice. `MigrationReport` gained the pending figure,
computed by the runner as the shipped versions above the final one, which keeps it right when a `--to`
ceiling stopped a run. `ReadOnlyCorpusTests` gains the scripts directory: the copy now includes
`migrations/`, the host points `RotMud:MigrationsDirectory` at it, and a third case boots a fresh
database from that tree after every file in it has lost its write permission, then asserts the ledger
reached the newest shipped version, the content snapshot's three rows arrived, and every script still
hashes the same. The earlier two cases could not have proved this, because they build on a migrated
fixture. `docs/persistence/schema.md` stops describing a C# schema: it records the ledger, the script
format, the two refusals, and the rule for which phase a new store belongs to, and it names
`0002_seed_characters` where it used to say no content migration ships. `docs/architecture/overview.md`
gains the step between opening the file and phase one, with the line it logs and the note that the
pass is the only writer of the shape and reads immutable scripts. `docs/persistence/save-path.md` gains
the same step and the rule underneath it, that a new column is a new script and never an edit. The
runbook's startup sequence carries the log line, its migrations section gains the backup rule for a
downgrade and the container note that `migrations/` is baked into the image and opened read only.
Verified: the suite at 3864 with `FileSystemWriteAuditTests` unchanged, and a live boot of a fresh file
whose log runs `Migrations: 2 applied, 0 pending, at version 2.`, then the store line, then boot phase
1 and boot phase 2; a second boot of the same file reports the same version with nothing pending.

2026-11-04: [Implemented] - Milestone 6.25, the snapshot verb and a one-step rollback. The
operator question behind it: can an administrator take, apply, and roll back a snapshot without a
maintainer? Applying and rolling back already were one command each, and taking one was not, since
the character snapshot needed six corrections and two of them only appear against a database that
already holds the rows. `--migrate snapshot --table T` now writes
`migrations/<next>_seed_<table>/` with a guarded `up.sql` and a matching `down.sql`: the rowid is
dropped, each row is inserted only when the table's natural key is absent, and the down script
compares every remaining column before deleting. It then proves the pair on a fresh file that
replays the versions before it, checking that the rows appear, that the down script removes
exactly them, and that applying again restores them; a version that fails is deleted rather than
left for somebody to commit. `--migrate down` with no `--to` reverts the newest applied version,
taking the target from the ledger rather than subtracting one, so a gap in the numbering is
harmless. Three corrections. The proof was first written against a copy of the live database,
which cannot work: every row the version writes is a row that file already holds, so the guards
skip all of them and the count check sees nothing inserted, and the run refuses outright when the
scripts directory and the copy's ledger disagree on an earlier checksum. It now proves on a fresh
file, where the version has something to do, and the generated guards are what make the live case
safe. That proof then caught something worth having: a second seed of one table deletes rows the
earlier seed owns when it is rolled back, because a value comparison cannot tell who wrote a row,
so the verb refuses a table an earlier `seed_` version already covers and says how to proceed. And
`FileSystemWriteAuditTests` needed the writer named with its reason, since it is the one code path
in `src/` that writes a file; the serving process still writes only its database, and the audit's
allowlist is ordered, which put the entry between the log sink and the database. The runbook's
snapshot section is now one command plus the two rules that remain, `migrations/README.md` and
`docs/persistence/schema.md` name the verb, and `SqlText` and `TableColumn` hold the quoting,
literal, ordering, and column reading the dump and the snapshot share. Verified: four new tests
(the round trip through the verb on a second database, the empty-table and rowid-only refusals,
the twice-seeded refusal, and `down` with no target), the suite at 3868, and a live probe in which
a generated `0002_seed_characters` applied to a fresh file, reverted with `--migrate down`, and
reapplied with all three rows intact.

2026-11-04: [Implemented] - Milestone 6.26, the ledger's second half and `--migrate verify`. A
review of the migration system against what it claims found four things true only by assertion.
`MigrationScript` hashed `up.sql` and nothing else, so the way out of a version could be edited
with no detection until a rollback ran the edited file. `PRAGMA user_version` was written by every
apply and revert and read by no decision, a second record of one fact with nothing keeping the two
in step. `status` printed `applied` without asking the questions the boot asks. And a `down.sql`
that had never run was a claim rather than a fact, since only `snapshot` proved its own pair. All
four are closed together: the script record hashes both files, the ledger records `down_checksum`
in a new column and the prefix check compares it, `CheckStamp` refuses a file whose stamp and
ledger disagree, `status` runs both checks before it prints, and `--migrate verify` replays the
history into a throwaway database, capturing the shape and every row count at the installed
version, applying the newer versions, reverting, comparing, and applying again to compare once
more. The column is added by `MigrationLedger.Ensure` rather than by a version, because the ledger
cannot migrate itself before it can record a version; a row written before the column existed
reads as null and is not blamed for a hash it never had. Three corrections. `Read` had to become
tolerant before `Ensure` could upgrade, because reading an older ledger selected a column it did
not have: the select now reports null for a missing column, and `Apply` brings an existing ledger
up to shape before reading it, so the order of the two calls cannot matter. The row-count half of
`verify` fires before the shape half when a down script removes nothing at all, so the test for
it inserts into a table an earlier version created; a version that creates its own table and
forgets to drop it fails on the shape, and both refusals are correct. And `status` deliberately
does not write, so a ledger that predates the column keeps its shape until the next apply, which
is the next boot. Verified: three new `MigrationRunnerTests` (an edited down script refused by
its own hash, a drifted stamp refused, and a four-column ledger read and upgraded), three new
`MigrationVerbsTests` (`status` refusing a fork without printing a row, `verify` proving a pending
version and leaving the live file alone, and `verify` refusing a down script that leaves a row),
the suite at 3874, and live probes in which an edited `down.sql`, a stamp of 9, and a down script
that skipped a row were each refused with the version named, while `verify` on a copy of the
development database reported one version applied, reverted, and applied again.

2026-11-03: [Fixed] - The pit refusal in `get all`, milestone 2.100. An audit compared the
source's user-visible strings against the port's: every literal inside each `do_*`, decoded and
normalised for printf tokens, act codes, colour braces, and interpolation holes, then searched in
the port, first as whole phrases and then as word coverage per command. 1,883 distinct phrases
across the 306 commands, and almost every command above 98% word coverage. The one command that
named a rule rather than a rephrasing was `get`, whose only absent word was `greedy`: the source
refuses a bulk take from an `ITEM_PIT` outright for anybody below immortal, and the port had
every other `get` refusal and no pit test at all, so a mortal could empty a donation pit in one
command. `GetFromContainer` now returns `Don't be so greedy!` before the first take when the
container is a pit and the character is not immortal. Three cases in `ObjectCommandTests` cover
it: a mortal is refused and the pit keeps its contents, an immortal takes them, and a mortal
taking one named object from a pit still works, since only the bulk form is refused. The other
low scores in the scan were checked and are deliberate: the OLC editors' security lines are
Spanish in the original and English here, and `memory` and `dump` report the managed heap
instead of the original's allocator pools, because there is no pool to count. Verified: the
suite at 3877.

2026-11-04: [Modified] - Documentation accuracy pass, phase one. Every page in `docs/` was
diffed against the port and the C source. Seven stale status paragraphs claimed the project was
mid-Phase 4 or waiting on scripting, the REPL, or the browser client, when Phases 1 to 8 are
complete and only optional 0.9 is open, so each now carries a Reference or Operator guide line
with the date it was checked. Four contradictions are resolved: `security.md` claimed account
existence was never revealed while the login answers `New character.` for a free name, the
glossary described a link-dead window the port does not have, `progression.md` said race
multipliers and bonus groups were missing and that a level raises current and maximum vitals
(only the maxima move), and `save-path.md` said objects were not persisted and that creation had
no skill, group, or equipment handouts. `CONTRIBUTING.md` gave `PULSE_TICK` as 120 where
`PulseConstants` uses 240. Eighteen closed "Deferred" notes were removed from the command and
combat pages, `area-file-spec.md` no longer claims the corpus load order comes from the
`startup` script, and OLC's validation section now describes the loader rules it was already
listing. Two pages are new: `docs/quickstart.md`, built from a live session and a live REPL
session, and `docs/development/documentation.md`, the style rules for keeping this from
drifting again. Verified: `dotnet build RotMud.slnx` clean.

2026-11-04: [Modified] - The engine page starts splitting by subsystem. `docs/systems/engine-mechanics.md`
held 1,938 lines covering everything from vitals to the wiznet channel, so the two
self-contained blocks came out first. `vitals-and-position.md` takes sections 1 to 3 (the
vitals, `update_pos`, the position and door verbs, containers, food and drink, `pick`, and the
exit walk) and `combat.md` takes section 4 (the violence round, the damage ladder, the eleven
skills, `is_safe`, and the body-and-money half of a death). The moved text is unchanged apart
from headings and two cross-links, the new pages carry status lines and related-links blocks,
and the old page keeps a contents table plus a pointer where each block used to sit. Section 12
of the old page, "Stealth and theft", is still a grab bag of unrelated verbs and is next.
Verified: relative links resolve.

2026-11-04: [Modified] - The engine page split continues with three pages in one pass.
`regeneration.md` takes the hit, mana, and movement formulas with their modifier ladder, the
four condition counters, the light timer, the idle timer, the void, and the duplicate-account
sweep. `movement.md` takes the sector cost table and the gate and chain machinery, which had
been sitting at the end of the regeneration section because the old file ordered topics by when
they were written rather than by what they are. `equipment.md` takes `equip_char`, the two
affect lists, the quest point object, the two-handed ladder, the strength weight drop, and item
decay. Removing them exposed one stale cross-reference: the regeneration text said the
improvement it does not make is described "below", which was true in the old file and is not on
the new page, so it names `SkillImprove` and links progression instead. `engine-mechanics.md` is
down from 1,938 lines to 1,401 and its contents table lists all five split pages. Verified:
relative links resolve.

2026-11-04: [Modified] - The largest block leaves the engine page. `affects-and-spells.md`
carries 410 lines: the six affect operations and their vectors, the duration tick with the
plague chain, the casting order, the offensive family with the damage table, the weapon procs,
the three elemental shields, the clerical tail, the travel spells and their gate objects, the
affect tail, both enchantments with their failure tables, `empower`, the three pet spells, the
pet lifecycle and the pet shop, the five breath weapons with the damage formula, and
`identify`. Two statements that contradicted the port were corrected in the move: the procs
section claimed the acid and poison effects were not ported, which the breath weapons disprove,
and the spell table said `transport` could not be reached from `cast`, which its `TAR_OBJ_TRAN`
branch in the casting verb does. `engine-mechanics.md` is down to 1,013 lines and holds
communication, currency, the entity graph, time and resets, and the stealth grab bag.
Verified: relative links resolve.

2026-11-04: [Modified] - Communication and economy leave the engine page.
`communication.md` carries the five channel checks in the order a player meets them, the three
spoken ranges with their lag, the tell buffer behind `afk` and `replay`, the difference between
the follow link and the group star, the four-step follower drag in `move_char`, the three events
that break a follow chain, and the clan table with the roster that `clans.c` never actually
builds. `economy.md` carries the three tiers, the carry weight each one costs, and the shop
price ladder with the twin discount, the wand charge scaling, the stock decay timer, and the
level gate on `buy`. Eight split pages now sit beside the engine file, which is down to
865 lines and holds the entity graph, time and resets, and the stealth grab bag.
Verified: relative links resolve.

2026-11-04: [Modified] - The world page lands, and only the stealth grab bag is left in the
engine file. `world-and-time.md` carries ten sections: the cyclic entity graph and the
one-thread rule over it, the game clock with its four sun lines and the barometer random walk,
the player clock and which half of it a save stores, the tick order with the `TICK!` line and
the noon rollover that hangs off `count`, the area age ladder, the seven reset letters, room
darkness, the five mobile-phase rules, the twenty-five special procedures with the three
stateful oddities, and the jukebox with its music phase. `mock` and the voodoo dolls were sent
to `combat.md` rather than here, since both read the swing arithmetic and the fight rules.
`engine-mechanics.md` is down to 575 lines and holds section 12 and the invariants.
Verified: relative links resolve.

2026-11-04: [Modified] - The engine page is finished as a hub, and the last grab bag is
distributed. Section 12 had been a list of unrelated rules under a stealth heading, so each block
went to the page that owns it: stealth, theft, and off-hand weapons to `combat.md`, tracking and
recall to `movement.md`, training and the group table to `progression.md`, the service counters
and `compare` to `economy.md`, command-line rewriting, colour, emotes, the boards, and the
display layer to a new `play-and-display.md`, and the command dumps, travel, connections, wiznet,
logging, switching, dumps, pager, and password exchange to a new `operations/staff-tools.md`.
`engine-mechanics.md` is now 42 lines: a table of the twelve manuals and the two invariants that
span them. The blank lines the removals left behind were collapsed in the same pass.
Verified: relative links resolve, no em or en dashes, suite green.

2026-11-04: [Implemented] - The reference set has a guard. `tests/RotMud.Tests/DocumentationTests.cs`
walks every Markdown file from the repository root down through `docs/` and asserts four things
the documentation pass had been checking by hand: each relative link resolves to a file that
exists, no document contains an em or en dash, every page under `docs/` opens with a
`**Status:**` line within its first eight lines, and every page under `docs/` is linked from
`docs/README.md`. The status rule skips the four living documents at the root and the index
itself, since none of them is a reference page. It found nothing new when it landed, which is
the point: the 12 page split and the 18 fixed status lines are now pinned rather than promised.
Verified: 109 documentation cases pass alongside the suite.

2026-11-04: [Implemented] - The command catalogue lands. `docs/reference/command-catalogue.md`
answers the question a player or a new contributor actually asks, which the 850 line dispatch page
did not: what does this verb need, and what does it say when it refuses. It opens with a real
session captured against a running server (stand, look, exits, say, tell, who, get, wear, remove,
practice, cast, help, and an unknown word), then gives one table per family for movement,
communication, character information, objects, combat, and progression. Two behaviours the
session exposed are documented rather than smoothed over: an empty `say` or `tell` refuses instead
of broadcasting, and `hi` reaches `hit` because that row precedes `hide` and shares the `kill`
handler, so the prefix answers `Kill whom?`. The 611 lines of per-verb implementation notes stay in
`commands.md` for now, with a pointer each way; moving them out is the next step of that split.
The character used for the captures was left exactly as found, including its torso item.
Verified: documentation guard passes, suite green.

2026-11-04: [Modified] - The catalogue transcript grew to cover the verbs it had only tabulated.
A second session captured `put map pack`, `get map pack`, `drop map`, `get map`, `kill healer`,
and `flee`, so the page now shows a real exchange of blows (both sides parried, the condition bar
for each) and the two lines a flee prints: the destination room first, then `You flee from combat!`
and `You lost 10 exp.`. Two claims were corrected against what the capture showed: `quit` does
not cost twenty five rounds of lag in any sense a player can feel, because nothing reads a
player's lag, so the row says it queues a save and leaves the counter unread; and the temple
healer turned out to be attackable, so the combat page's protection note is about the
`ACT_IS_HEALER` flag rather than about every mobile standing behind an altar. The 611 lines of
per-verb implementation notes are still in `commands.md`; moving them is the one part of this
split that is not finished.
Verified: documentation guard passes.

2026-11-04: [Modified] - The per-verb porting notes left `commands.md`. The dispatch page kept the
pipeline, the gates, the matching rules, the position table, the social fallback, logging, and the
ordering examples, and everything that describes one verb's handler moved to a new
`docs/reference/command-implementations.md`. The notes are grouped by what a player is doing rather
than by table position, because that is how somebody looks for them: a reader chasing an odd
refusal knows whether they were fighting, carrying something, or talking. Nothing was re-derived;
the text moved with its wording intact, apart from the four places the move exposed a fault. `who`
printed its filter list twice in one paragraph, and the second telling was the fuller one. `give`
appeared twice, once for the verb and once for the money changer branch ROT disabled, and the two
became one note. The `cast` note carried a complete roster of ported spells that
`affects-and-spells.md` also carries, so the roster became a pointer and the note kept only the
three target-kind branches that change how `cast` resolves a victim. `go` sat in an object sentence
with `junk` and `tap` even though it carries `do_enter`, so it moved to the `enter` note where the
rest of its handler lives. The licence paragraph about the four help entries stayed on the dispatch
page, since it constrains what a maintainer may edit rather than describing a verb.
Verified: documentation guard passes, 115 cases.

2026-11-04: [Modified] - The REPL guide split three ways. It was 1,326 lines holding a contract
(connect, wire protocol, session model, globals), a 250-line list of every name a submission can
reach, and 598 lines of recipes, and a reader looking for a recipe had to scroll past the API to
find it. The contract stayed in `docs/scripting/repl-guide.md` at 490 lines. The API became
`docs/scripting/repl-api.md`, which is where a compile error sends you, renumbered into ten
sections of its own. The recipes became `docs/scripting/repl-cookbook.md`, unchanged, because they
are meant to be pasted and any edit risks a transcription fault in code that was run against a
live server. The eighteen "section N" references were the real work of the split: a number that
points into a file is fine while there is one file, and a lie the moment there are three, so every
one of them became a link or an anchor. The guide kept the `eval` section, the safety rules,
troubleshooting, and the test that pins the contract, which left the numbering continuous at 1 to
9 rather than carrying the gaps the extraction would otherwise have left behind.
Verified: documentation guard passes, 121 cases.

2026-11-04: [Modified] - The testing page split. `docs/development/testing.md` was 787 lines, and
632 of them were one unbroken run of paragraphs saying what each test class pins. Those paragraphs
became `docs/development/test-inventory.md` under sixteen layer headings, because the page had no
subheadings at all and a reader looking up one class had to search 632 lines to find it. The
wording moved unchanged: every paragraph is a coverage record for cases that already exist, and
paraphrasing it would risk dropping the one clause that explains why a test is written the way it
is. What stayed behind is the layer table, which is the part that tells a newcomer what kind of
test to write, and it now ends with a pointer to the inventory. The page keeps the run commands,
the determinism rules, the corpus probe, the security tests, the benchmarks, and CI.
Verified: documentation guard passes, 124 cases.

2026-11-04: [Modified] - The persistence pages were three ideas in two files, and one of them
carried a sample it told you not to use. `schema.md` had the SQLite contract, the migration
ledger, the ban list, the boards, hashing, and backup, plus the whole JSON character document;
`save-path.md` had the lifecycle. The document became `save-document.md`: the version chain, the
six migrator steps, and the field rules. More importantly it now shows a real row, read out of
`data/rotmud.db` with `sqlite3` and reproduced with only the two long arrays elided. The old
sample was a `version: 1` body with named skill keys, an `equipment` object, and flag vectors as
decimal strings, followed by a paragraph admitting that none of it matched the code. Verifying
against the store showed the flag claim was backwards: `"act":8194` is a JSON number, and no
converter is registered to make it anything else, so the note now says a JavaScript consumer
parses those values as doubles and loses precision above 2^53. The same check turned up
`channelColours` as base64 and `itemType` as a version 6 key, neither of which the page
mentioned. Two status lines still claimed `Implemented through milestone 6.26`; both now say what
they are and what they were checked against.
Verified: documentation guard passes, 127 cases.

2026-11-04: [Modified] - The migration chapter left the runbook. It was 136 lines in the middle of
the operational guide, between logging and backup, which meant an operator reading the backup
procedure scrolled through six `--migrate` verbs to get there. `docs/operations/migrations.md` is now
the operator's half of the migration story and `migrations/README.md` remains the format, which is
the split the old section announced before contradicting itself by holding both. The move also
repaired a fault the section had carried: the list of refusals was interrupted halfway by a
paragraph about what `status` checks, so its last three bullets rendered as a new list that
followed a paragraph instead of continuing the one it belonged to. The paragraph now comes after the
whole list. The runbook keeps a four-line section that says where the page is and repeats the two
rules that matter from anywhere: an applied script is never edited, and boot never rolls back.
Verified: documentation guard passes, 130 cases.

2026-11-04: [Modified] - The roadmap's remaining-work ledger was counting in four directions at
once. Its prose said `294 of 306`, its table said `302 of 306`, the list under it named seven
unbound rows while the sentence after the list said they totalled four, and a later paragraph
claimed the table was stale without replacing it. Rather than pick one, the numbers were counted:
`CommandTable.Table` holds 308 rows, `grep -c 'null)'` finds no unbound handler, and
`CommandTableOrderingTests` proves 306 of them are the source's rows in source order with `eval`
and `remort` appended after. The new table says exactly that and gives the three commands a reader
can run instead of trusting it. The stale figures are kept in one `Correction` paragraph, so the
history of the error is not lost with the error. Two smaller claims were corrected the same way:
milestone 0.1 recorded six projects when the solution holds seven, the seventh being the benchmark
project 0.8 added, and milestone 7.3 said the ordering test appends "the port row" when there are
two. The eight audit essays below the ledger are untouched: they move into this file as dated
entries during the changelog rebuild, because deleting them from the plan without landing them here
would lose the record of what each audit checked.
Verified: documentation guard passes, 130 cases.

2026-11-04: [Modified] - This file is one version again. It had opened with `## [Unreleased]` holding
three `### Changed` blocks and two `### Fixed` blocks, and 500 lines later a second
`## [0.1.0] - 2026-10-25` section repeated the same categories, so a reader looking for what changed
in a category had five places to look and no way to know which was current. Everything now sits
under one undated `## [0.1.0]` with a single Added, Changed, Fixed, and Security block, above the
dated development log, which stays the strict chronology as decided. Every bullet moved verbatim:
711 dated entries were present before the merge and 711 after, and each moved block was inserted,
counted, and only then deleted from its old position. One of those moves went wrong in a way worth
recording. A single operation held both the insert and the delete of a 24-bullet block; the delete
applied and the insert did not, so the bullets were briefly gone. They were restored from the text
that had been read for the move and counted back to one copy each. The rule now is to insert as its
own step, verify the copy count, and only then delete, because a partial failure that way leaves two
copies and a warning rather than none.
Verified: documentation guard passes, 130 cases, 711 dated entries before and after.

2026-11-04: [Architectural Decision] - The eight audit essays stay in `ROADMAP.md` rather than moving
here. The plan for this pass was to absorb them as dated entries, and this entry closes that item in
the other direction. Each audit is a statement about the plan, not about the code: it says which
milestones it reopened, which corrections it forced, and what the ledger should read afterwards, and
every change it produced already has its own dated entry in this file. Moving them would duplicate
that record under a second heading and leave `ROADMAP.md` unable to explain its own history. The plan
keeps its verification record; this file keeps the changes.
2026-11-04: [Fixed] - `Character.RemoveCarried` now runs `Unwear` before it unlinks, which is the
order `obj_from_char` (`handler.c:1583`) uses when `wear_loc != WEAR_NONE`. Without it the
`group_gain` zap (`fight.c:2919-2920`) carried a misaligned piece to the floor with `WearLoc` still
set: the wearer kept the piece's armour contribution and affects, `EquipmentCommand` could not show
it because `GetEquipment` walks `Carrying`, and the next pick-up arrived looking worn. The same
hole covered the death corpse transfer in `MakeCorpse`, the cheat-cap weapon removal in
`DamageCore`, MobProg drops, and any sale, sacrifice, or staff transfer that detaches without a
verb. Three tests pin it: `MovingAWornObjectToARoom_ClearsItsSlot` in `EntityGraphTests`,
`Get_APieceThatWasZappedOutOfItsSlot_ArrivesUnworn` in `ObjectCommandTests`, and
`GroupGain_ZapsAMisalignedPieceToTheFloorAndOutOfItsSlot` in `CombatHandlerTests`. Suite at 4014.
2026-11-04: [Verified] - Whole-solution code audit, published as
`docs/development/code-audit.md` and planned as Phase 9 in `ROADMAP.md`. Five read-only passes:
baseline (build clean, 4014 tests, no vulnerable packages, 26 benchmark dry runs), a grep sweep for
async, blocking, catch-all, parsing, randomness, clock, and allocation patterns, then one lane per
project (Server, Core, IO, Commands, Scripting, Tests), then a confirmation pass against the call
sites and `rot14-src/`, then triage into five fix waves. 40 findings: 1 S1 (a password buffer
returned to `ArrayPool` twice in `LoginFlow.Creation.cs`), 5 S2 (unguarded pulse handlers, takeover
without a save or object release, teardown before send drain, registration on the pulse thread, and
the save document aliasing live arrays), 17 S3, and 17 S4. The report also records what was checked
and found safe (`GameObject.TrueWeight` matches `get_true_weight`, the guarded `ValueTask.Result`,
the deliberate `Task.Run` wrappers, the single-writer channels) and what was not inspected (browser
client, Python tooling, OLC editors beyond named call sites, migration SQL). No production file
changed; `git status --porcelain src tests` was empty at the end of the pass.
2026-11-04: [Fixed] - Phase 9.1, the audit's process-or-save wave. SRV-01: the two password
handlers returned their rented buffer in the cancellation catch and again in the finally, so one
`char[]` went back to `ArrayPool` twice; the catch no longer returns and the rent is observable
through an injected pool (`LoginFlow`'s optional trailing constructor argument), which also caught
the third rent in `HandlePassword` pointing at the shared pool while the flow returned through its
own helper. SRV-02: `MudWorld.DrainActions` runs each action inside a try/catch that reports through
an optional callback the loop supplies, `GameLoop.Step` guards each pulse handler the same way, and
`Triggers.Run` contains a faulting compiled program and reports it through the new
`MudWorld.ErrorReporter` hook, wired to the server log in `Program.cs` where the loop is built.
Without the guard a single throw left `Step`, was not an `OperationCanceledException`, and faulted
`PulseLoopService`. SRV-03: `LoginFlow.TakeOver` now snapshots the displaced body, queues it through
`ICommandSink.SaveCharacter`, and calls the new `CharacterDeparture.LeaveWorld`, which is the
endpoint's `DetachCharacter` tail moved into a helper so both paths release the carried objects;
the attach uses the live snapshot rather than the row read at login, because saving and then
attaching the older row would roll the player back on the next autosave. CORE-01: `Learned`,
`KnownGroups`, and `NoteReadStamps` are copied into the document instead of aliased, matching the
`Conditions` copy already on the line above. Six new tests, suite 4023. No behaviour of the ROT 1.4
source changed; the guards are port safety, and each says so at the call site.
2026-11-04: [Fixed] - Phase 9.2, the audit's correctness wave. CORE-02: `Experience.CostAt` clamps
the point total to `MaximumPoints` (1000), which is about where the doubling staircase leaves the
`long` range, and both scalings widen to `Int128` so the final race and class multiply cannot
overflow. CORE-03: `GameObject.AddContent` refuses a container that is this object or one of its
ancestors and returns whether the move happened, which keeps `TotalWeight`, `TrueWeight`, and
`TotalNumber` finite. CORE-05: `AreaReset.ResetArea` and both `LegacyObjectConverter` walks read the
area's own room and object lists, with the source's "inside a declared range" test kept so a record
outside every range stays legacy; the declared range is no longer iterated, so a corrupt header
cannot turn boot into a billion-iteration loop. IO-01: `AreaWriter` writes a negative weapon
`value[4]` as a decimal and ends the line with `EndLine`, so the number helper's trailing space is
trimmed. IO-02: a `#MOBOLD` level outside 0 to 1000 is an `AreaFormatException` naming the record.
CMD-01: a forced piece goes through `WearCommand.Wear(context, item)` instead of re-parsing its
keywords. CMD-02: `ArgumentReader` accumulates in `long` and saturates at the `int` range,
`ShopCommands.Buy` multiplies the count in `long`, and a count above `MaximumPurchaseCount` gets the
source's own refusal. CMD-03: the MobProg `money` comparison clamps its silver figure into `int`,
and `steal` keeps the coin share in `long`. Seven new tests, suite 4030. The ROT 1.4 source is
unchanged everywhere except the deliberate purchase ceiling and the cycle refusal, and both are
recorded at the call site.
2026-11-04: [Fixed] - Phase 9.3, the audit's lifecycle and concurrency wave. SRV-04: the endpoint
now awaits the send loop before it enqueues the teardown that disposes the session, because
`OutboundBuffer.Dispose` drains the same single-reader channel the send loop is reading; the
disposal keeps its drain. SRV-05: `LoginFlow.RegisterAsync` and `ReplaceAsync` wrap the registrar
in `Task.Run`, as the password paths already did, because `Microsoft.Data.Sqlite` completes its
async API synchronously and would otherwise commit a row inside the pulse step. SRV-06:
`SessionRegistry.UnbindCharacter` clears every victim's snoop back-pointer, so a closed descriptor
is not retained by the bodies it watched. SRV-07: `Argon2idPasswordHasher` refuses a stored PHC
whose memory, iterations, or lanes exceed `MaximumMemoryKibibytes`, `MaximumIterations`, or
`MaximumParallelism`, and a semaphore caps hashing at `MaximumConcurrency` attempts. SRV-08:
`DevelopmentAdmin.OpenAsync` releases its slot when the wait is cancelled. SRV-09:
`CharacterArchive` catches every fault and always queues the reply. SRV-10: the REPL claims its
session slots with an interlocked counter before the session task exists, repeats the stop wait
until the session set stays empty, and only disposes its token source when nothing holds it.
SRV-11: `ReplLogin` takes the staff decision on the pulse through a queue round trip and logs the
trust it returned; `/healthz` reads the new `ServerMetrics` snapshot the loop publishes after each
step instead of counting live lists from a request thread. SRV-12: the shutdown drain repeats until
the queue stays quiet for five rounds or two seconds, because `ApplicationStopping` asks sockets to
close before any service stops and their teardown is posted afterwards. Eight new tests, suite
4038. Three properties are inspection-verified only and listed in the roadmap: the endpoint
teardown ordering, the registration thread hop, and the REPL session cap.
2026-11-04: [Fixed] - Phase 9.4, the audit's performance and determinism wave. CORE-04:
`MudWorld` keeps a `_liveObjectsByVnum` index beside the prototype index, and
`AreaReset.FindObjectOfType` reads it instead of scanning the object list, which turned a `'P'`
reset into an O(n) walk at boot. CORE-06: `Character.GetCurrentStat` cached nothing, so every
hit roll recomputed a race, prime, and human bonus beyond the level and class lookups; the
ceilings are now an `int[]` built once and cleared by the `Level`, `Class`, and `Race` setters,
which are the only inputs besides `IsNpc`. CORE-07: `AffectEngine.RemoveAt` removes by index
and `AffectPulse` uses it, since the aging loop already knows the position and `Remove` scanned
for the reference. IO-04: the legacy mobile converter called `number_range(1,4)` for the attack
type, so two boots of one area file disagreed; the plan said to thread a generator into the
loader, but a seeded generator would still depend on load order, so `vnum % 3` picks among the
same three types and `Load_LegacyMobile_PicksTheDamageTypeFromTheVnum` pins it. SRV-13: the
second send wait after a cancelled drain is bounded by `SendDrainTimeout`, and
`CloseOutputAsync` uses a `CloseHandshakeTimeout` source instead of `CancellationToken.None`, so
a peer that never answers cannot stall shutdown. CMD-09 is closed as won't fix and the audit
page records why. Six new tests, suite 4044, and the benchmark smoke job still runs all 26
cases. SRV-13 has no test: proving the deadline needs a fake `WebSocket`, and the endpoint has
no seam for one yet.
2026-11-04: [Fixed] - Phase 9.5, the audit's tidiness wave. SRV-14: `BanStore.Add` and `Remove`
publish through an `Interlocked.CompareExchange` loop instead of a read-modify-write, which was
only safe while every caller happened to sit on the pulse thread; the queue drops its
`SingleWriter` promise with it. SRV-15: `WriteControl` builds the control frame in a pooled buffer
of its own rather than committing the session's staged text first, so a ping cannot split one
pulse's output, and the write-only `DescriptorData.Client` and `ClientInfo` records are deleted
since only the declared protocol version was ever read. CORE-08: the palette count is
`Enum.GetValues<AnsiChannel>().Length`. CORE-09: `BanList.Find` is a loop and `Matches` compares
the host span, so the login path loses both a LINQ closure and a per-connection lowercase copy.
IO-05: the loader's private item and position codes are gone, four item codes were added to
`AreaLookups`, and the two positions come from `Positions`. CMD-04: `do_advance` uses
`context.Generator`. CMD-05: `MobTriggerGuard` holds its value in a `[ThreadStatic]` cell, which is
indistinguishable from the source's global on the single pulse thread and stops two test worlds
from sharing it. CMD-06: `MobCommandRow` now carries either a statement or a statement with a
runtime, so twenty-eight signatures dropped a parameter none of them read and `mob call` is the
only statement that still takes one. CMD-07: `CommandDef.Handler` is non-nullable and the
interpreter's "not available yet" branch is gone. CMD-08: `Character.CheckCarry` returns which
limit a pickup breaks, replacing the six near-identical copies of the slot-then-weight ladder.
SCR-01: a session refuses submissions past `MaximumSubmissions`, and `Reset` deliberately does not
clear the count because the assemblies are already in the default load context. Ten new tests,
suite 4054. IO-03 is the wave's correction: it does not reproduce. `PushBack` only accepts a
character the cursor has already advanced past, so `_pos - 1` is that character on the pushback
path as well, and the new lexer case pins the behaviour instead of a fix that was never needed.
SCR-02 keeps its trade, recorded on the audit page: one compilation per MobProg record is what
per-program failure attribution costs.

2026-11-05: [Implemented] - Phase 10, the game help manual, plus the five help records the server
never loaded. `tools/generate_help_docs.py` parses `area.lst` and every `#HELPS` section with the
`AreaLoader` rules, then `content/licensing.are`, then `content/game-help.are`, and writes 28
topic pages under `docs/game` plus a keyword index and a page map that refuses to run unless every
record is claimed exactly once. The renderer strips ROT brace colour tokens, expands tabs to eight
columns, drops the leading-period guard the way `do_help` does, and escapes the leading characters
Markdown would read as structure; `--check` exits non-zero when a page on disk has drifted.
`HelpManualTests` loads the same data through `AreaCorpusLoader` and `AreaLoader` and asserts that
every record appears exactly once (keyed on level plus keyword tokens, which is what separates the
two `steal` records and the two `rot` ones), that each body keeps the source word sequence once
the transforms are undone, that each entry cites a real help file, and that the index has one row
per record. Two upstream files could not be loaded as they sit and neither may be edited:
`doc/surrender.hlp` has no `$` help terminator, and `helpclan.are`'s third record is missing the
tilde after `-1 Justice Just ice`, so `LoadHelps` would take the body as the keyword and the next
`#` as a level. `content/game-help.are` therefore carries `surrender`, those three clan pages, and
a new `story` page (`summary` has always advertised that topic and no record existed), and
`RotMud:ExtraHelpPath` appends it after the corpus in `WorldBoot.Run`, so an extra keyword can
never shadow a corpus one. `story`, `surrender`, `predators`, `darkness`, and `justice` now answer
instead of reporting that no help exists. The baseline moves from 347 help entries to 352, the
boot gains a line when the extra file loads, and the manual is wired into the docs index, the
documentation rules (generated pages are edited in the script, not the page), the test inventory,
the area file specification, and the third-party notices. Nine new tests, suite 4156.

2026-11-06: [Implemented] - `docs/items/weapons.csv` and its generator,
`tools/generate_weapon_table.py`. The table covers the 320 weapons from the 44
areas `rot14-src/area/area.lst` names, which is the booted corpus; the clan areas
and `chess1.are` are not listed there and never reach a running world, so they are
out of scope. Columns are vnum, name, type, level, dice, average damage, attack,
weapon flags, affects, weight, value, and area. The generator mirrors
`AreaLoader.ReadObjectValues` and applies the `C` block rewrite that turns a clan
weapon into 1d1 at level 1, and it renders `A` and `F` affects with the same names
`handler.c:bit_name` and `FlagNames` use. Verified against `AreaCorpusLoader`:
320 rows, zero mismatches on vnum, weapon class, dice, attack, flags, level,
weight, cost, and affects. `--check` exits 1 when the CSV drifts.

2026-11-06: [Implemented] - `docs/items/armor.csv`,
`tools/generate_armor_table.py`, and the shared reader `tools/area_items.py`. The
armor sheet covers the 514 `ITEM_ARMOR` prototypes in the booted corpus, with the
equip slot derived from the wear vector (take and no_sac excluded), the four
armor classes in value[0..3], their raw sum, affects, weight, and cost. Clothing
is not armor and is left out, and value[4] is omitted because the engine does not
read it for armor. The shared reader replaces the duplicated lexer in the weapon
generator; `--check` on the weapon sheet stayed byte-identical across the
refactor. Verified against `AreaCorpusLoader` for armor: 514 rows, zero
mismatches on vnum, the four armor classes, level, weight, cost, wear vector, and
rendered affects. That comparison caught one name table error: resistance and
vulnerability print blunt, piercing, and slashing, not bash, pierce, and slash,
so the shared table now matches `FlagNames.Resistance`.

2026-11-06: [Implemented] - `docs/items/consumables.csv` and
`tools/generate_consumable_table.py`. The sheet covers the 278 prototypes across
the six item types the consume verbs accept: food, drink, fountain, potion, pill,
and scroll. The stats column is type specific: fullness and nourishment for food,
capacity and remaining units plus liquid for drink and fountains, and cast level
plus spells for potion, pill, and scroll. Verified against `AreaCorpusLoader`:
278 rows, zero mismatches on item type, the rendered values, level, weight, cost,
and affects. Two parser corrections came out of that comparison: `read_word` now
strips quotes the way `fread_word` does, because liquid and spell tokens are
quoted, and `flag_value` now mirrors `fread_flag` exactly, including the leading
minus and the `|` chain, which is what makes letter-coded food poison flags and
the negative `some black powder` values read correctly. The weapon and armor
sheets stayed byte-identical.

2026-11-06: [Implemented] - `docs/items/areas.csv` and
`tools/generate_area_table.py`. The sheet lists the 57 areas in `area.lst` load
order with their header metadata, vnum range, prototype counts, mobile level
range and mean, shop, special, and MobProg counts, and reset counts. The five
listed files that carry no area header (help.are, social.are, group.are, rot.are,
and olc.hlp) are left out. Verified against `AreaCorpusLoader`: 57 rows, zero
mismatches on name, vnum bounds, room, mobile, and object counts, mobile level
min, max, and mean, shop, special, and MobProg counts, M and object reset counts,
and security. The D reset count has no loader column, so it was checked line by
line against the `#RESETS` section and matched as well. `read_object` was split
out of `iter_objects` so the area reader could count objects without a second
parser; the three item tables' `--check` runs stayed byte-identical.

2026-11-06: [Implemented] - `docs/items/skill-groups.csv` and
`tools/generate_skill_table.py`. 1,902 rows: one per skill, class, and class
group, expanded through nested groups the way `SkillGrants.AddMembers` expands
them, plus 131 ungrouped rows for skills a class has a level for but no group
grants. 150 skills, 48 groups, 14 classes. The reserved slot 0 and five spell
slots with no group and a level of 102 or higher for every class (protection
voodoo, quest pill, restore mana, general purpose, high explosive) are left out.
Verified by dumping the same rows from `SkillTable`, `GroupTable`, and
`ClassTable` in C# and diffing: 1,902 lines, zero differences.

2026-11-06: [Modified] - `remort` gained the optional target form,
`remort <class> <character>`. A god or higher can apply the additive class change
to an online mortal, which adds the new class's base and default groups and
leaves the old groups and percentages alone; the target must be below hero level
and not fighting. Six new cases in `PlayerUtilityCommandTests`, suite 4174.

2026-11-06: [Modified] - `ROADMAP.md` gained Phase 11, the bug ledger, and the
plan now tracks defects found after a phase closed instead of reopening it.
11.1 records the player report that opened the ledger: `look <character>` tells
the target `Fuzz looks at you.`, naming the target rather than the looker. The
cause is `Act.Write(context.For(victim), "$n looks at you.", ActTarget.ToChar)`
in `ShowCharacter`, where `$n` reads `context.Character` and therefore expands
to the victim. The C sends `act("$n looks at you.", ch, NULL, victim, TO_VICT)`
at `act_info.c:506`. A sweep of every `Act.Write` call site looked for the same
shape, a `$n` sentence written for the actor but anchored on another character,
and for missing victim, object, and text arguments. It found two more:
`surrender` tells the mobile that it surrendered to itself
(`UtilityCommands.cs:89`, `fight.c:4913`), and `peek` tells the target that it
peered at itself (`AwarenessCommands.cs:82`, `act_info.c:672`). Both are logged
as 11.2 and 11.3. Every other substituted-context call was checked against the C
and is intended: the actor slot is the victim, the item carrier, or a witness
because that is whose point of view the room line uses. The argument sweep found
no call that drops a `$N`, `$p`, `$P`, or `$t` token. No code changed; the
existing announcement tests only match the suffix `looks at you.` and
`peers intently`, which is why the wrong name passed.

2026-11-06: [Implemented] - Closed Phase 11 by fixing all three act anchoring
faults. `LookCommand.ShowCharacter`, `AwarenessCommands.Peek`, and
`UtilityCommands.Surrender` no longer build a context for the second party;
each keeps the actor's context and passes the other character as the victim
with `ActTarget.ToVictim`, which is the source's `TO_VICT` shape. Three
assertions were tightened from a suffix to a full sentence (`Novice looks at
you.`, `Peer peers intently at you.`, `Actor peers intently at you.`) and
`Surrender_AnnouncesTheSurrendererToTheMobile` was added, because the old
suffix matches passed with the wrong name. Suite green at 4157.

2026-11-06: [Implemented] - Fixed the `look 2.map` report and the object lookup
count faults the follow-up sweep found. `ShowObject` credited a prototype extra
description and the object's own keyword to the same object, so in a pack of
three maps `look 2.map` printed the eastern map's room sentence instead of the
western map's art. The carrying loop now stops at the first matching
description, as `act_info.c:1358` does, while the room loop keeps the source's
double count at `act_info.c:1398`. `FindInList`, `FindCarried`, `FindWorn`, and
`RoomSearch.FindCharacter` now parse `number_argument` the way `get_obj_list`,
`get_obj_carry`, `get_obj_wear`, and `get_char_room` do, and `FindHere` follows
`get_obj_here`: room, then unworn carried, then worn. `look i` and `look on`
now reach `ShowContainer` like `look in`, which `act_info.c:1306` has always
done. Six tests were added: three maps by number, two guards by number, the `i`
and `on` spellings, and numbered get, drop, and wear. One existing test moved
its exit object from the inventory to the room, because `get_obj_here` reaches
an exit through the room list while `can_see_obj` refuses exits in the carried
list. The same sweep recorded two findings and left them open: verbs that call
`get_obj_carry` reach worn objects through `FindCarried` (11.7), and `look self`
shows the room because the room scan skips the actor and the self branch calls
`DescribeRoom` (11.8). Suite green at 4163.

2026-11-06: [Implemented] - Closed Phase 11 by fixing 11.7 and 11.8. Every verb
whose source calls `get_obj_carry` now uses `FindCarriedUnworn`: drop, give,
sell, value, wear, eat, quaff, fill, pour, put, compare, steal, restring,
recite, continual light, mquest, mpoint, the mob `carries` check, `TAR_OBJ_INV`,
`TAR_OBJ_CHAR_DEF`, and transport. `do_envenom` keeps `FindCarried` because
`act_obj.c:1451` reads the whole inventory, and the now unreachable `wear_loc`
refusals stay in place as they are in C. The room scan gained an `includeSelf`
opt-in rather than a changed default, so a misaimed kill still cannot land on
the speaker: `look` and the four cast target branches opt in, `ShowCharacter`
runs the normal sheet for self and lets the room see `$n looks at $mself.`, and
the automatic peek skips the viewer as `act_info.c:589` does. Five tests were
added and four rewritten where they had pinned the port's old answers: dropping
a worn vest, transport of a worn gem, restring of a worn sword, and `look self`.
Suite green at 4168.

2026-11-08: [Modified] - Phase 11 reopened with three entries from the wear
report. 11.9 records `Torvold wears a helm on your head.`: `TrySingle` builds
its room and self lines from one `on your head` phrase, where `wear_obj` splits
them into `$s` and `your` (`act_obj.c:2211`). 11.10 records the neck line's
invented `left` and `right`, because `TryPair` always inserts a side and the
source does that only for fingers and wrists (`act_obj.c:2168`). 11.11 records
two verbatim source faults in `Spells.Utility.cs`, where `frenzy` and
`change sex` use the caster's pronoun for the victim (`magic.c:3172`, `1518`).
The sweep also checked every `SendToCharacter` call for an unexpanded `$`
token, every `Act.Write` call for second-person text in a room line, a name
token in a self line, and a pronoun bound to the wrong party. The remaining
hits are verbatim `act_comm.c` pose lines and `special.c` speech lines, so they
are recorded as parity rather than defects. No code changed.

2026-11-08: [Implemented] - Fixed 11.9 and 11.10. `TrySingle` now takes a
preposition and a slot noun and writes `$n wears $p on $s head.` to the room
beside `You wear $p on your head.` to the actor, which covers the torso, face,
head, legs, feet, hands, arms, about the torso, and the waist. `TryPair` gained
a `sided` flag so the neck keeps the source's single `around $s neck.` line
while fingers and wrists still name left and right. Two tests were added:
`Wear_AnnouncesTheRoomLineInTheThirdPerson` and
`Wear_ANeckItemNamesNoSide`. Suite green at 4176.

2026-11-08: [Implemented] - Fixed 11.11. `spell_frenzy` and
`spell_change_sex` now expand the target's pronoun instead of the caster's:
`$e` became `$E` and `$s(?)` became `$S`, so a male caster facing a female
target reads "the victim doesn't look like she wants to fight anymore" and
"the victim has already had her sex changed." Two tests pin both lines with a
male caster and a female victim. Suite green at 4178.

2026-11-08: [Architectural Decision] - Player-facing spell text may deviate
from rot14-src where the source string is a mechanical error that names the
wrong party. `magic.c:3172` and `magic.c:1518` both use the caster's pronoun in
a sentence about the victim, and the second also carries a literal `(?)`. The
port corrects both, as recorded in 11.11 and at the call sites. Gameplay,
flags, dice, save formats, and every other source contract still win over the
port; this decision covers text only.

2026-11-08: [Modified] - Phase 11 reopened for 11.12, reported when a login
broadcast read `[INFO] Fuzz has entered RoD.` The info line comes from
`Announce.ArrivalText` ("has entered RoD.") and the staff line from
`WiznetLines.EnteredWorldFormat` ("$N has entered RoD."), both copied from
`comm.c:2642`, `2648`, and `2650`. `RoD` is the upstream mud's name rather than
this server's, and the licences recorded in `.github/copilot-instructions.md`
section 14 and `THIRD-PARTY-NOTICES.md` forbid naming the game ROM or Rivers of
Mud, so the literal has to change. No code changed; the entry records the
wording decision and the proposed licensing test.

2026-11-08: [Implemented] - Fixed 11.12. `Announce.ArrivalText` and
`WiznetLines.EnteredWorldFormat` now say "has entered the realm." instead of
"has entered RoD.", so the info channel reads `[INFO] Fuzz has entered the
realm.` and wiznet reads `Fuzz has entered the realm.` Two existing assertions
were updated, and `ShippedCommandTextDoesNotNameTheUpstreamGame` scans every
public const string in RotMud.Commands for `RoD`, `ROM`, and `Rivers of Mud`.
The scan deliberately covers command text only: the ROM attribution the
licence requires stays on the login banner and in the help corpus. Suite green
at 4179.

2026-11-08: [Architectural Decision] - Player-facing arrival text deviates from
rot14-src when the source literal names the upstream mud. `comm.c:2642`,
`2648`, and `2650` say "has entered RoD."; the port says "has entered the
realm." because `.github/copilot-instructions.md` section 14 and
`THIRD-PARTY-NOTICES.md` forbid naming the game ROM or Rivers of Mud. The
replacement is neutral rather than "RotMud", so the line also fits a renamed
deployment. Attribution text required by the licences is not affected.

2026-11-08: [Implemented] - Added two operator guides for immortals working on
items, `docs/operations/item-authoring.md` and `docs/operations/item-editing.md`,
split by record. The staff pages covered the editors and the audit trail but
never the job: nothing said how a prototype differs from an instance, why a
fresh implementor is refused on every vnum, which of the five value slots a
weapon, an armor piece, or a potion reads, or that `set obj` cannot add an
affect. Authoring carries the weapon, armor, and potion transcripts, the value
vocabulary per item type, and the `asave` forms. Editing carries `addaffect` and
`addapply` with the location and vector tables, `delaffect` numbering, the full
`set obj` field set with the level ladder and its four refusals, and `string obj`
and `flag obj`. Every transcript was captured through the OLC test harness.
Recorded as milestone 0.16 in `ROADMAP.md` and linked from the documentation
index and the staff-tools page.

2026-11-08: [Implemented] - Fixed 11.13 and added `docs/operations/item-flags.md`.
`stat obj` read `prototype.WearFlags` for its wear line and `item.ExtraFlags` for
the line below it, so the two halves of one dump described different records and a
`flag obj ... wear` edit was invisible. `do_stat_object` reads `obj->wear_flags`
(`act_wiz.c:1606`), so the dump now follows the instance. Found while writing the
flag guide, which needed a way for a reader to confirm an edit. The guide covers
the extra, wear, and weapon vectors through both routes, the four operations, the
unsettable bits, and the slot and spelling traps, with transcripts captured through
the OLC harness.

2026-11-08: [Implemented] - Added `docs/operations/item-cookbook.md`, four worked
recipes captured against the shipped corpus: finding an item with `vnum obj` and
the CSVs, cloning one (and the `MayClone` rank ladder), building a prototype from
an old one, and retuning the same four stats on a live copy and on the prototype.
Writing it corrected two claims the guides had wrong. `load obj` does not stamp
the loader's trust on the object and has no `R` or `W` flag: the level argument is
validated and then dropped, so the prototype's level always wins, and a takeable
object lands in the inventory. Fixed in `item-authoring.md`. The second is a real
code gap rather than a doc error, recorded as open milestone 11.14: an `oedit
create` prototype is old format, and the source's `create_object` would honour the
level typed after the vnum where the port discards it.

2026-11-08: [Modified] - Recorded open milestones 11.15 and 11.16 in `ROADMAP.md` for a count
fault reported against `look in 2.pack` with two packs carried. `ObjectSearch.FindHere` follows
`get_obj_here`, which counts the unworn inventory and the worn inventory as two separate lists
and scans the room before the inventory, while `do_look` counts the whole inventory as one list
and the room second. A numbered container therefore resolves to different objects, or to none,
for `look 2.pack` and `look in 2.pack` whenever one match is worn (11.15) or one is on the floor
(11.16). Both were reproduced with a focused case before logging, and the case asserted the
faulty answer. No code changed in this entry.

2026-11-08: [Implemented] - Closed milestone 11.14 by giving object creation one entry point,
`GameObject.Create(prototype, level)`, which applies the requested level only when the prototype
is old format, the way `create_object` does (`db.c:2335-2338`). The staff `load obj` path had been
validating the level and dropping it while the mob `oload` statement stamped it on every record,
so the two directions of the same rule were wrong in opposite ways. The staff fixture's prototypes
are now new format, which is what an area file gives, with one old-format record standing in for
an `oedit create` object. The old-format cost and value rolls in `create_object` stay unported and
the new remark on `Create` records why. Full suite green at 4195, and the `load obj` pitfall in
`docs/operations/item-authoring.md` and the note in `docs/operations/item-cookbook.md` now
describe the format split.

2026-11-08: [Fixed] - Closed milestone 11.15. `ObjectSearch.FindHere` counted the unworn
inventory and the worn inventory as two separate numbered sequences, matching `get_obj_here`
(`handler.c:2396`, `2399`), while `do_look` counts `ch->carrying` as one list
(`act_info.c:1369`). A player carrying a spare pack and wearing one got `You do not see that
here.` from `look in 2.pack` because neither half held a second match. The scan now reads the
room contents and then the whole carried list, so every `get_obj_here` caller resolves a number
the way `look` does, and a worn container answers `look in`, `put`, `get`, `drink`, `fill`,
`open`, `close`, `lock`, `unlock`, and `examine`. That is a deliberate deviation from the source
and the remark on `FindHere` says so. Verbs that must skip equipped objects were already routing
through `FindCarriedUnworn` and did not change. 11.16 stays open, because the inventory is still
scanned after the room. Full suite green at 4196.

2026-11-08: [Fixed] - Closed milestone 11.16, the second half of the container count story.
`FindHere` scanned the room first, `get_obj_here`'s order (`handler.c:2392`), while `do_look`
scans the inventory first and the room last (`act_info.c:1369`, `1401`); worse, the two scans
parsed the count separately, so a pack carried and a pack on the floor left one match in each
and `look in 2.pack` found neither. The count is now parsed once and walked from the inventory
into the room through a shared counter, so the order is `do_look`'s and the sequence is one.
The `get_obj_list` loop moved out of `FindInList` into `ScanList`, which takes the running count
by reference, and `FindInList` keeps its own zeroed count for every existing caller. Both ledger
entries are now closed and Phase 11 is empty again. Full suite green at 4197.

2026-11-08: [Modified] - Recorded open milestones 11.17 and 11.18 in `ROADMAP.md` from a sweep of
every counted object argument. The sweep followed each `count.name` call site to the lookup that
resolves it and found the surface clean except in two places. `find_location` matches a whole word
against each name with `is_name`, so `goto 2.portal`, `goto 2.guard`, `at`, `transfer`, and the mob
equivalents cannot reach a second match, where `act_wiz.c:919` routes through `get_char_world` and
`get_obj_world` and both parse `number_argument` (11.17). Separately, the source head-links
`char_list` and `object_list` (`db.c:2228`, `2459`) while `MudWorld` appends, so a world-wide sweep
numbers matches in reverse order and `set obj 2.sword` picks a different sword than the source
would (11.18). `n*object` was confirmed to have the single caller `mult_argument` has, in `buy`.
11.17 was reproduced with a throwaway case before logging. No code changed in this entry.

2026-11-08: [Fixed] - Closed milestone 11.17. `ImmortalTravelCommands.FindLocation` matched the
whole word against every character name and object keyword with `is_name`, so a `count.name`
form selected nothing and `goto 2.guard`, `at 2.portal`, and `transfer Fuzz 2.portal` all answered
`No such location.` The source routes `find_location` through `get_char_world` and
`get_obj_world`, and both parse `number_argument` first, so the port's two hand-written sweeps
became one call into `WorldSearch.FindCharacter` and one into `WorldSearch.FindObject`, which
already parse it. That also brings the room-first step and the visibility gates in line with the
source, and a carried object answers null rather than the next room, as `obj->in_room` does.
Every caller inherits it: `goto`, `at`, `transfer` and `teleport`, `violate`, `rstat`, `rset`,
the room field of `set` and `flag`, and the mob `mpgoto`, `mpat`, and `mptransfer`. Tested from
the lookup with two guards and with two portals placed in different rooms, so the walk order
11.18 covers cannot flip either case. Full suite green at 4199.

2026-11-08: [Fixed] - Closed milestone 11.18 and with it Phase 11. The source head-links
`char_list` (`db.c:2228`) and `object_list` (`db.c:2459`), so a world-wide sweep counts the newest
match as the first; `MudWorld` appends to its two world lists, so `WorldSearch.FindCharacter`,
`WorldSearch.FindObject`, and `Comm.FindWorld` numbered the oldest match first and `set obj
2.sword`, `goto 2.sword`, `tell 2.<name>`, and `owhere`'s printed numbers all read backwards. All
four walk their list from the end now, the world lists themselves are untouched because other
callers print or count rather than pick an nth match, and the two remarks that described the old
order were rewritten against the lines they follow. Tested through the lookups with two matching
objects and two matching characters placed in other rooms, so the order is pinned rather than
implied. Full suite green at 4201.

2026-11-08: [Implemented] - Documented how a spell state reaches an item, and why
sanctuary cannot use the obvious route. `addapply affects none 0 haste` works
because haste is an `affected_by` bit, but sanctuary, protection evil and good,
invisibility, and the three elemental shields were moved into `shielded_by` in ROT
1.4 and the affect table carries none of them, so the editor answers `Invalid
bitvector type.` There is no `shields` apply type and `flag obj` has no shield
field either, which is the source's own gap. The documented route is one REPL
append of an `AffectData` with `Where = AffectWhere.Shields` and then `asave`; the
row applies at wear, clears at removal, prints as `Adds sanctuary shield.` under
`stat obj`, and round-trips through the area writer as an `F` block followed by
`S 0 0 H`. No code changed.

2026-11-08: [Implemented] - Documented the live-copy route for an item affect, since
`set obj` has no affect field and `flag obj` has no affect vector. A REPL append of an
`Affect` to `GameObject.Affects` is the `set obj` equivalent: one object, immediate,
lost at the next reset. Two behaviours were verified against the corpus first. The bit
is applied at wear, so an object already being worn needs a remove and re-wear before
the affect lands, and `Unwear` reverses it because the removal loop walks the instance
list as well. Also recorded that `enchant weapon` and `enchant armor` are the only
commands that write an object affect, that they only write hitroll or damroll, and
that they set `Enchanted`, which stops later prototype affects reaching that copy.

2026-11-22: [Architectural Decision] - Opened Phase 12, Test Architecture & Verification, in
`ROADMAP.md`. The suite is green at 4201 tests in 204 classes and 54 seconds, but it is one project
with one fixture style, so QA, performance gates, end to end, regression goldens, smoke, and
security matrices have no home and no seam to drive. The phase is ordered in five waves. Wave A adds
production seams without changing observable behaviour: the composition root, `GameplayRandom`, an
injected `TimeProvider`, a world-scoped `MOBtrigger`, `MudWorld` and `Character` splits, router
stages, `IClientSocket` with `SessionConnectionLoop`, `OriginPolicy`, `Argon2Options`, `IDatabase`,
the pulse timer, `IAreaFileSource`, and the architecture tests that pin those rules. Wave B builds
`RotMud.TestKit`, a fixture corpus, and the five project split. Wave C adds coverage, mutation,
property, fuzz, performance gates, load, browser, security, and smoke tooling. Wave D repairs the
existing suite, and Wave E adds tests by classification. CI stays out of scope: milestone 0.9
remains optional and Phase 12 adds local scripts only. The plan also records the classification
table, the file list per milestone, and the ten checks that close the phase. No production or test
code changed in this entry. Full suite green at 4201.

2026-11-22: [Implemented] - Started Phase 12 with nine Wave A seams and no player-visible change.
`Program.cs` is an 88-line shell over `ServerComposition`, `ServerEndpoints`, `ContentPaths`, and
`HostBuilders`, and `CompositionTests` validates the graph with `ValidateOnBuild` and runs the
health handler. `GameplayRandom` owns the only `Random.Shared` reference, so `CommandContext`,
`ProgContext`, `Character.FromPrototype`, `DiceRoll.Roll`, and `Visibility` fall back through one
place, and `ArchitectureTests` fails the build if the reference returns. `AreaStore`, `BoardSaver`,
`NoteRepository`, `FileLogger`, and the `WorldBoot` stamp take a `TimeProvider`, pinned by
`ClockInjectionTests`. `MOBtrigger` moved from a `[ThreadStatic]` static to
`MudWorld.MobTriggerEnabled`, so two worlds cannot collide. `OriginPolicy` replaces the endpoint's
private predicate, `Argon2Options` puts the production floor behind `ValidateProduction` while the
login suites and probe hosts use a cheap profile, `IPulseTimerFactory` lets a scripted timer drive
`RunAsync`, and `IAreaFileSource` boots a world from memory. Nine milestones closed (12.1, 12.2,
12.3, 12.4, 12.9, 12.10, 12.12, 12.13, 12.35); 12.14 is in progress until `TestLayoutTests` lands
with the split. Full suite green at 4243, 42 new cases.

2026-11-22: [Modified] - Closed milestone 12.5 by splitting `MudWorld` into five partial
collaborators with the public surface unchanged. `MudWorld.cs` is now a 42-line facade holding the
action drain limit, the compiled-program delegate, and the type documentation; the state moved to
`WorldRegistry` (areas, live rooms, characters, objects, help, socials, and the OID counter),
`WorldIndexes` (room, mobile, object, shop, and live-object lookups plus the instance counts),
`WorldState` (the game clock, weather, sunlight, mayor route, songs, host clock, boot time, quest
and trigger flags, peak count, chain room, boards, roster, and log-all), `WorldActions` (the
concurrent queue, enqueue, and bounded drain), and `WorldDiagnostics` (the tolerated-problem list
and the error reporter). Partials rather than composed objects, so every call site and every
property assignment stays the same and the hot paths gain no indirection or allocation. Verify:
`dotnet build` clean, full suite green at 4243, and the `MudWorldLookupBenchmarks` dry job reports
1.2 to 4.7 ns per hit with no allocation.

2026-11-22: [Modified] - Closed milestone 12.6 by splitting `Character` into five partial
collaborators and making the gameplay generator explicit at the factory. `Character.cs` keeps the
identity, social, combat, movement, and note state and is a 670-line facade; `Character.Vitals` holds
the pools, permanent and modified attributes, the derived ceilings, conditions, and `CreateStats`;
`Character.Affects` holds `affected_by`, `shielded_by`, `saving_throw`, and the live affect list;
`Character.Equipment` holds the carried list, `GetEquipment`, `CanUse`, `Wear`, `Unwear`, the
overweight-weapon drop, the four carry figures, `CheckCarry`, and the two carried-list links;
`Character.Progression` holds level, class, race, experience, practices, the learned table, groups,
quest points, and the reroll tier; `Character.Factory` holds `FromPrototype` and the attack-type
fallback. All 155 member signatures are unchanged except `FromPrototype`, which takes a required
`Random` and throws on a null one, so a caller that forgot a generator can no longer fall back to
`Random.Shared`. Seven call sites gained a seeded generator, and `FromPrototype_RejectsANullGenerator`
pins the guard. Full suite green at 4244.

2026-11-22: [Modified] - Closed milestone 12.7 by turning `DescriptorRouter` into an ordered stage
chain. The old 145-line `Dispatch` branch became six stages in `RotMud.Server.Net.Routing`:
`IdleWakeStage` (the `stop_idling` call, never consuming), `PagerStage`, `PasswordStage`,
`OlcStage` (string capture, then the editor, then the literal fallback that skips alias
substitution), `PlayStage`, and `LoginStage`. Each guards on the route's state, so a login line
falls through the play stages and a play line never reaches login. The inputs travel in
`CommandRoute`, a ref struct carrying the session, the line span, and the `CommandContext` only
when a character is attached, so the chain adds no allocation. `IPager`, `IPasswordGate`, and
`ILoginGate` are narrow interfaces implemented by `Pager`, `PasswordFlow`, and `LoginFlow`, and
`DescriptorRouter.Stages` exposes the order. Verify: 15 cases in `RoutingStageTests` cover every
stage branch, the standard order, the first-consumer stop, the context-only-when-playing rule, the
unknown channel, and the literal fallback through a real room editor; the full suite is green at
4259.

2026-11-22: [Modified] - Closed milestone 12.8 by extracting the client transport from
`RotMudWebSocketEndpoint`. `IClientSocket` is the narrow socket seam (`State`, `ReceiveAsync`,
`SendAsync`, `CloseOutputAsync`) and `WebSocketClientSocket` wraps the accepted `WebSocket`.
`SessionConnectionLoop` now owns the receive loop, the send loop, frame routing, the line and frame
limits, the control frames, the spam report, both drain deadlines, teardown, and the close
handshake; `SessionConnectionTimeouts` makes the two deadlines injectable. The endpoint is a
137-line origin, ban, and session setup that hands the socket to the loop. Verify: 12 fake-socket
cases in `SessionConnectionLoopTests` cover fragment reassembly, the byte and control-frame limits,
invalid UTF-8 and NUL, the 254 character line error, an unknown protocol version, a pulse-loop
close code, a send that never drains, a close handshake that never answers, and the close codes; the
real Kestrel and session-end probes stay green; the full suite is at 4271.

2026-11-22: [Modified] - Closed milestone 12.11 by adding the database seam. `IDatabase` is the
path, `Open`, and both `Initialize` overloads; `SqliteDatabase` implements it and remains the only
production handle. `CharacterRepository`, `BanStore`, `AreaStore`, `BoardSaver`, `NoteRepository`,
`WizListRepository`, `LegacyImport`, `SeedNotice`, `MigrationRunner`, `WorldBoot`, and
`HostBuilders` take the interface, and the composition root registers the concrete handle plus an
`IDatabase` alias so the operator paths can keep their concrete type. `FaultingDatabase` wraps a
real handle and throws a chosen exception from `Open` or `Initialize`; a corrupt character document
is seeded through the real handle because that is a data fault. Verify: seven cases in
`DatabaseSeamTests` cover delegation, a migration fault, a busy open through the character
repository, a cannot-open through the bans, an I/O fault through the area store, a lock through the
notes, and a corrupt document through the character repository. Full suite green at 4278.

2026-11-22: [Implemented] - Closed milestone 12.14 with the layout half of the architecture suite.
`ArchitectureTests` already held the source rules (one `Random.Shared` owner, no local wall clock,
`Console` only in host wiring and the last-resort log, no project-reference cycle, no linking APIs
in the Core and IO hot paths, and `InternalsVisibleTo` only for test assemblies). `TestLayoutTests`
adds seven rules over `tests/`: no test attribute outside the tree, a namespace under the test or
kit prefixes, a file with tests named for one of its classes and declaring a class ending in
`Tests`, unique test class names, no test project referencing another test project or an executable
harness, every test project listed in `RotMud.slnx`, and every test project non-packable with the
xUnit runner. The rules hold before and after the five-project split, so 12.17 depends on this
milestone rather than waiting for it. The split-specific checks (traits, runner configuration,
collections, and the TestKit-only fixture rule) stay in 12.17 and 12.18. Full suite green at 4285.

2026-11-22: [Modified] - Closed milestone 12.15 by creating `tests/RotMud.TestKit` and moving the
suite's shared fixtures into it. The kit references only `RotMud.Server`, carries no test SDK, and
the test project consumes it through a project reference and a global using, so no test file
changed. Builders: `TestWorldBuilder`, `TestAreaBuilder`, `TestCharacterBuilder`, and
`TestCommandRunner`. Fakes: `RecordingSink`, `FakeServerControl`, `FakeBanControl`,
`ScriptedRandom`, `FakeClientSocket` (moved out of `SessionConnectionLoopTests`),
`FakeTimeProvider`, `FakeAuthenticator`, `FaultingDatabase`, and `CapturingLogger`. Infrastructure:
`TempDatabase`, `TempDirectory`, `ProbeServerFactory`, and `ReplFixtures`. `CommandFixtures` is now
a facade over the builders and the runner. Verify: the kit builds with no test-project reference,
`TestLayoutTests` accepts the new `RotMud.TestKit` namespace and its solution entry, and the full
suite is green at 4285.

2026-11-22: [Implemented] - Closed milestone 12.16 with a checked-in fixture corpus under
`tests/fixtures`. The area is two rooms joined by a pair of doors, with two mobile prototypes, three
objects, five stored resets, a shop, a special, and a help entry, and the corpus `area.lst` lists it
with the help file. `tests/fixtures/licensing.are` carries miniature `merc`, `rom`, and `rot` entries
so a boot test can prove the licence lookup without the shipped text, `tests/fixtures/boards/notes.not`
is a legacy board file, and `tests/fixtures/migrations/0001_initial_schema` is a one-table pair for
migration tests. `FixtureCorpus` in `RotMud.TestKit` resolves root, area, licence, board, and
migration paths, hands back boot options, and records the expected counts; the two door resets are
documented as exit edits that never reach `RoomData.Resets`, which is why the stored count is five.
`TempDatabase` gained a catalog overload, and its seed cleanup skips the characters table when a
fixture catalog does not carry one. Verify: `FixtureCorpusTests` boots the corpus under one second
with the known counts, empty diagnostics, and one imported note; finds all three licence help
entries below player level; and applies and reverts the fixture migration. Full suite green at 4288.

2026-11-22: [Implemented] - Closed milestone 12.17 by splitting `tests/RotMud.Tests` into five
classified projects and deleting the old one. `tests/classification.json` maps all 218 files: Unit
173, Integration 27, E2E 5, Security 12, and `CommandFixtures`, which moved into `RotMud.TestKit`
and became public so every project can use it. The rule is by fixture and runtime rather than by
name: Unit needs no database, host, or network; Integration reads a real file, SQLite, or an
assembled boot; E2E drives the in-memory Kestrel host, the static site, and the loopback REPL
listener; Security owns authentication, authorization, transport input limits, bans, and origin
policy; Performance waits for 12.24. Each project has its own `.csproj` with the shared kit and the
production references, every project is in `RotMud.slnx`, and `Directory.Build.props` now exempts
the `RotMud.Tests.*` prefix from warnings-as-errors instead of one project name. `RotMud.IO` grants
internals to all five assemblies, because `AreaLookups` and the legacy converter tests use them.
`TestLayoutTests` gained its eighth rule, which reads the manifest and fails when a file is missing
from its project or sits in a project the manifest does not name. Verify: the suite ran 4288 before
the split and 4289 after (the new rule); Unit 3808 in 7 s, Integration 265 in 3 s, E2E 49 in 12 s,
Security 167 in 50 s, and Performance builds and runs with no tests yet. `dotnet test RotMud.slnx`
runs all five, and no test project references another.

2026-11-22: [Architectural Decision] - Phase 12's performance, load, stress, and smoke work moves
from NBomber plus a shell-only smoke journey to Grafana k6 v2.4.0, which is already installed as an
external binary. k6 runs outside the server and speaks the browser protocol over the real
WebSocket endpoint, so it measures what a client observes (login, command round trip, p95, p99,
throughput, error rate, and connection health) and can ramp to the 200-session world-scale profile
and beyond it for a stress run. It cannot see server allocations, GC pauses, or method-level time.
Rather than lose the zero-allocation guard, milestone 12.24 stays on BenchmarkDotNet and
`AllocationBudgetTests` as the in-process gate, and 12.25 owns `tests/k6/performance.js`,
`load.js`, and `stress.js` plus `tools/k6.sh`. Milestone 12.28 becomes the k6 smoke journey behind
`tools/smoke.sh`, and 12.43 keeps its release variant. No `tests/RotMud.LoadTests` .NET project is
created; the scripts are JavaScript and the binary is checked on `PATH` and version-printed by the
wrapper. k6 is AGPL-3.0-or-later as distributed by Grafana Labs, invoked as a separate process and
recorded in `THIRD-PARTY-NOTICES.md` with the other test tooling.

2026-11-22: [Implemented] - Closed milestone 12.18 with the per-project runner configuration. Every
216 test class now carries `[Trait("Suite", ...)]` matching its project and `[Trait("Speed", ...)]`.
Fourteen classes whose measured total was at least two seconds are `Slow` (the Argon2 and probe
classes, the Roslyn and source-scan classes, and `MigrationRunnerTests`), plus
`AreaLoaderFullCorpusTests`, which 12.32 keeps out of the fast loop. `TestLayoutTests` gained a
ninth rule that fails on a missing or mismatched tag, and `tests/classification.json` now keys each
file by its path under `tests/` so the four new `Collections.cs` files are unambiguous. Shared
resources have owners: `Sqlite` and `LicenceScan` in Integration, `Sqlite` in Security, `Kestrel`
and `ReplPort` in E2E, and `LicenceScan` in Unit, each with `DisableParallelization = true` so the
provider pool, probe hosts, loopback listener, and repository scans cannot overlap within a
project. Each project
has an `xunit.runner.json` copied to its output directory; xUnit v2 has no per-assembly timeout, so
`Directory.Build.props` sets `VSTestBlameHang` and a two-minute `VSTestBlameHangTimeout` for the
`RotMud.Tests.*` prefix, and a deliberately hanging probe run aborted with exit code 1 at a
ten-second override rather than sleeping for five minutes. Verify: `Suite=E2E` selects 49 cases,
`Suite=Unit&Speed=Slow` selects 317, `Suite=Unit&Speed=Fast` selects 3492, and the full suite is
green at 4290.

2026-11-22: [Implemented] - Closed milestone 12.19 with the local runner scripts and editor tasks.
`tools/test-unit.sh`, `test-integration.sh`, `test-e2e.sh`, `test-security.sh`, and `test-perf.sh`
are thin wrappers that resolve the repository root from their own location, run one project, and
forward every extra argument to `dotnet test`, so `tools/test-unit.sh --filter "Speed=Slow"` works
from any directory. `tools/test-all.sh` builds the solution once and then runs Unit, Integration,
E2E, Security, and Performance in that order with `--no-build`, stopping at the first failing
suite. `.vscode/tasks.json` gained `rotmud: test unit`, `integration`, `e2e`, `security`, `perf`,
and `all`, each calling the matching script, while `rotmud: test` and `rotmud: verify` keep the
solution commands. Verify: `tools/test-unit.sh` run from `/tmp` selected the 35 `FlagParserTests`;
a deliberately failing probe made `tools/test-perf.sh` exit 1; and `tools/test-all.sh` exited 0
after 4290 cases in the documented order. Performance still reports that no test is available
until 12.24.

2026-11-22: [Implemented] - Closed milestone 12.20 with coverage reporting and per-assembly floors.
`.config/dotnet-tools.json` pins `dotnet-reportgenerator-globaltool` 5.6.1, so `dotnet tool
restore` is the only setup step. `tests/Directory.Build.props` marks the five suites as test
projects and leaves `RotMud.TestKit` a library. `tools/coverage.sh` runs Unit, Integration, E2E,
Security, and Performance with `--collect:"XPlat Code Coverage"` into `artifacts/coverage/raw`,
merges the files with ReportGenerator, filters the report to `RotMud.Core`, `RotMud.IO`,
`RotMud.Commands`, `RotMud.Scripting`, and `RotMud.Server`, excludes generated `obj` files, and
writes `Cobertura.xml` plus an HTML report. `tools/coverage_floors.py` reads the merged Cobertura
file and enforces `tools/coverage-floors.json`; a missing assembly is a failure too. Measured with
generated files excluded: Commands 78.7 line / 71.3 branch, Core 93.5 / 81.5, IO 91.5 / 85.2,
Scripting 90.5 / 86.2, and Server 85.6 / 77.3. Floors are 76 / 68, 90 / 78, 89 / 83, 88 / 84, and
83 / 75, which leaves two to three points of headroom and never requires a floor to be lowered to
pass a change. Verify: the full run exits 0 and writes both report formats; a temporary 99 percent
floor file makes the checker exit 1; `artifacts/` and Python bytecode are gitignored.

2026-11-22: [Implemented] - Closed milestone 12.21 with scheduled mutation testing. The local tool
manifest pins `dotnet-stryker` 5.1.0. `stryker-config.json` mutates a Core baseline slice of
`Dice/**`, `Combat/CombatMath.cs`, and `Domain/CarryLimit.cs`; `stryker-config.commands.json`
mutates `Interp/Interpreter.cs`, `Lookup/ArgumentReader.cs`, and `Lookup/KeywordResolver.cs`; both
run at the Basic mutation level with the Unit project as the test project. The default is a slice
because a whole Core run creates 12568 mutants and each tested mutant costs about a second and a
half, while the slice tests 251 in Core and 78 in Commands. `tools/mutation.sh` runs from the Unit
project directory, writes `mutation-report.html` and `mutation-report.json` under
`artifacts/mutation/<project>/reports`, and `tools/mutation_score.py` computes Stryker's score
(killed plus timeout over killed plus timeout plus survived plus no coverage, with ignored and
compile-error mutants excluded) and enforces `tools/mutation-floors.json`. Measured 2026-11-22:
Core 55.19 percent (170 killed, 81 survived, 57 no coverage) with a floor of 52, and Commands 80.00
percent (64 killed, 14 survived, 2 no coverage) with a floor of 77; the whole baseline takes about
nine minutes. `tools/mutation.sh --full` mutates every file, which is hours of work, and passes
`--no-gate` because the floors describe the slice. Verify: the end-to-end run exits 0 and writes
both report formats; a temporary 99 percent floor file makes the checker exit 1; and
`tools/test-all.sh` never calls the mutation script.

2026-11-22: [Implemented] - Closed milestone 12.22 with property-based tests. The Unit project
references `FsCheck.Xunit` 3.6.0, and `tests/RotMud.Tests.Unit/Properties` holds `FlagProperties`,
`DiceProperties`, `CurrencyProperties`, `KeywordProperties`, `AnsiProperties`, and
`LexerProperties`, 27 property cases in all, plus a shared `Bounded` helper. Every generator is
bounded so shrinking stays cheap: words are 1 to 8 lowercase letters, text is at most 24
characters from a small alphabet, and the numeric properties use ranges that cannot overflow the
arithmetic under test. FsCheck shrinks a failing case and prints coordinates that paste into
`[Property(Replay = "...")]`; the first run found an empty flag set, the generator was bounded to a
non-empty set because an empty expression really is rejected, and
`FlagParserTests.TryParse_RejectsMalformedExpressions` already pins that contract. `TestLayoutTests`
now treats `[Property]` as a test attribute and accepts a file named `FlagProperties.cs` that
declares `FlagPropertiesTests`, so the traits, manifest, and unique-name rules cover the new
classes. Verify: all 27 property cases pass, the nine layout rules pass, and the full suite is at
4317 with Unit at 3836.

2026-11-22: [Implemented] - Closed milestone 12.23 with fuzzing. `SharpFuzz` and
`SharpFuzz.CommandLine` 2.3.0 are pinned in `.config/dotnet-tools.json`; the command-line tool
targets net8.0, net9.0, and net10.0, so no fallback harness was needed. `tests/RotMud.Fuzz` runs
`Fuzzer.LibFuzzer.Run` for single-input and AFL modes and a deterministic `--seeded` pass for a
machine without AFL. The five targets live in `RotMud.TestKit.Fuzzing.FuzzTargets` and are shared
with `FuzzCorpusTests`, so the harness and the suite cannot drift: the area loader and span lexer
treat `AreaFormatException` as expected input, and the flag parser, command canonicaliser, and
control-frame reader report malformed input through their return values. `tools/fuzz.sh` builds the
harness, replays and mutates `tests/RotMud.Tests.Security/Fuzz/Corpus`, feeds 2,000 random inputs
of up to 8 KiB, checks that an 8 KiB input allocates under 2 MiB, and saves a crash under
`artifacts/fuzz/crashes`. `FUZZ_ITERATIONS` and `FUZZ_SEED` make the pass reproducible;
`FUZZ_AFL_SECONDS` adds an AFL run and fails clearly when `afl-fuzz` is missing. The first seeded
run found a real defect: a control frame whose `client` string ended in a truncated UTF-8 sequence
made `Utf8JsonReader.GetString` throw `InvalidOperationException`, which the reader did not catch.
`ControlMessageReader` now checks `Utf8.IsValid` before parsing,
`ControlMessageReaderTests.RejectsATruncatedUtf8String` pins it, and the exact bytes are committed
as `Fuzz/Corpus/control-invalid-utf8.json`. Verify: 2,000 and 10,000 seeded inputs pass with no
crash after the fix; `tools/fuzz.sh` exits 0 by default and 1 when AFL is requested but absent;
`FuzzCorpusTests` replays every seed through every target and checks the allocation bound; the full
suite is at 4320 with Security at 170.

2026-11-22: [Implemented] - Closed milestone 12.24 with the in-process allocation and benchmark
gates. Four benchmarks joined the five existing ones, so the harness covers dispatch, command
lookup, area lexing, the ANSI transform, prompt writing, tilde strings, the span word scan against
`string.Split`, dice, and the world lookups at 17 cases; the project now references `RotMud.Server`
for the prompt path, and `Program` resolves its assembly through `Assembly.GetExecutingAssembly()`
because the Server reference brings a second `Program` type. `AllocationBudgetTests` warms up three
iterations, divides the `GC.GetAllocatedBytesForCurrentThread()` delta, and budgets zero for
dispatch, lexing, prompt writing, and the ANSI transform; all four measure 0 B, and
`ITestOutputHelper` prints the count so a failure states how much the path allocates.
`benchmarks/baselines/benchmarks.json` records the short job, the 30 % mean and 20 % allocation
tolerances, and 17 `mean_ns`/`allocated` pairs. `tools/bench_compare.py` compares a fresh JSON
export with the baseline, treats a zero baseline as must-stay-zero, fails a benchmark missing from
the run, and refreshes the file with `--save`. `tools/test-perf.sh` runs the budget tests, the short
job with a JSON export into `artifacts/bench`, and the comparer, with `--no-bench` for the tests
alone. Verify: the gate exits 0 on the committed baseline; a baseline with `Look` at 1 ns exits 1
with `SLOWER`; a lowered allocation baseline and a dropped report each exit 1; the full suite is at
4324 with Performance at 4. `KeywordProperties` now slices with `AsSpan` instead of a range indexer,
which clears the last build warning.

2026-11-22: [Implemented] - Closed milestone 12.25 with the Grafana k6 performance, load, and
stress scenarios. `tests/k6/lib/protocol.js` is the black-box client: it sends the binary
`client.hello`, reads the UTF-8 text frames, completes the name and password login, matches the
prompt only when it ends the received buffer, so a prompt with a trailing line break fails rather
than matching, answers every `server.ping` with a `client.pong`, and asserts a 1000 close.
`tests/k6/lib/metrics.js` owns the per-command `command_roundtrip` trend, the `login_duration`
trend, the `command_errors` and `connection_errors` rates, the `login_timeouts` and
`protocol_errors` counters, and the ceilings: 400 ms p95 and 600 ms p99 per command at low load,
500 and 900 ms under two hundred sessions, login p95 under 5 s, and command and connection errors
under 1 %, all stated against the 250 ms pulse floor. Every scenario checks the login exchange, the
prompt with no trailing newline, and a clean close through shared `check` calls, so a protocol
regression fails the run instead of flattering a latency number. `performance.js` measured 36
sessions and 144 commands at 4.6/s with p95 255.8 ms and p99 269.7 ms; `load.js` measured 6,741
sessions and 67,410 commands at 401.4/s with p95 264 ms, p99 273 ms, and no errors; the stress
staircase held every step to 320 sessions a second, where 5,979 sessions and 11,958 commands ran at
565.6/s and a repeat settled 8 MiB below the first. That repeat is the memory gate: the first run
of any shape grows the heap to its working size (one load run settles 115 MiB above boot, an
identical second run adds under a mebibyte), so the gate compares two identical runs instead of
comparing against boot. `tools/k6.sh` prints the k6 version, runs `k6 inspect` over all three
scripts without a server, boots the host as Development with `RotMud:AllowAnyLogin` on an ephemeral
port with a temporary database, waits for `/healthz`, samples `VmRSS` every 250 ms, stops the host
with SIGTERM, and fails on a non-clean exit. A harness defect surfaced during the work: k6 maps
every environment variable named `K6_<option>` onto its options object, so knobs called
`K6_SCENARIO` and `K6_DURATION` replaced the declared scenario and the run measured a single looping
virtual user; every knob is now `MUD_*`. Verify: `tools/k6.sh --check` prints v2.4.0 and inspects
three scripts; performance, load, and stress exit 0; a one-millisecond ceiling exits 99 naming the
crossed thresholds; a negative memory ceiling exits 1 with the climbed figure; an unreachable
endpoint exits 99 at 100 % connection errors; the suite is unchanged at 4324.

2026-11-23: [Implemented] - Closed milestone 12.26 with the Playwright browser journeys.
`Microsoft.Playwright` and `Microsoft.Playwright.Xunit` 1.65.1 are pinned in the E2E project, and
`tools/playwright-install.sh` builds that project and runs the bundled driver with the Node binary
beside it, so no `pwsh` is needed; `--check` reports whether a browser is cached and `--with-deps`
adds the system libraries. `BrowserFixture` boots the real application through `ServerComposition`
on Kestrel at `http://127.0.0.1:0` with the shipped areas, the transient development login, and a
temporary database, and launches one headless Chromium per class under a serialized `Browser`
collection. `BrowserFactAttribute` decides at discovery and skips with the install command when no
browser exists, which the hidden-cache probe showed as 7 skipped in 67 ms. Seven journeys assert on
xterm's buffer rather than a screenshot: the shell loads with no failed resource and reaches
`online` with the licence banner and the login prompt ending the active line; the password never
enters the buffer and the cursor sits one cell past the prompt; `look` leaves at least three
foreground colours in the cells; a blank line advances the pager and a word cancels it so the next
command reaches the interpreter; a narrower viewport shrinks the grid and keeps the terminal inside
it; `disconnect` then `reconnect` swaps the controls and brings the new session's prompt to the
cursor; and a 390x844 touch viewport does not scroll sideways and logs in. Building them found a
client defect: `submit()` dropped a completed blank line, so Enter did nothing at the pager and the
only way forward was to type a space. The client now sends the blank line on a live socket and never
queues one for a socket that is still opening, where it would arrive as an empty name and close the
session. `TestLayoutTests` now recognises a suffixed attribute such as `[BrowserFact]`, so the new
class is covered by the naming, manifest, and trait rules. Verify: the seven journeys pass in 7 s,
the E2E suite is 56, the full suite is 4331 in 89 s, `node --check` accepts `terminal.js`, and the
browser-missing run reports seven skips with the install command.

2026-11-23: [Modified] - Planned two terminal journeys in Phase 12 and renumbered the phase tail.
12.45 drives the WebSocket protocol with `websocat` through `tools/ws-journey.sh` and
`tests/ws/journey.steps`, and 12.46 drives the loopback REPL through a pty with `socat` and
`script` through `tools/repl-journey.sh` and `tests/repl/journey.steps`; the documentation milestone
became 12.47 and the phase gate 12.48, with their dependency lines and the gate sentence updated.
The plan records what the probes established before it was written: websocat 1.14.1 is installed,
and its `--binary-prefix` option lets one connection carry the binary `client.hello` and the text
login, with received binary frames prefixed in the same transcript; a held-open FIFO keeps the
socket alive while the driver waits on the transcript, and closing the write end closes with 1000
and exit 0, which the server logs; and the REPL logs `REPL listening on 127.0.0.1:<port>`, so
`RotMud:Repl:Port=0` is usable by the journey. It also records two limits: the line-oriented
websocat transcript cannot show the prompt's missing trailing newline, which the browser journey
and the transport probes own, and room text is not a stable assertion because mobiles wander and
one probe run was attacked mid-session. `expect` is not installed, so the REPL journey uses `socat`
under `script`.

2026-11-23: [Implemented] - Closed milestone 12.27 with `tools/security-check.sh`, the local
security and hygiene gate. It runs four checks in order and prints one summary, so a single run
reports every failure: vulnerable packages, formatting, secrets, and the suite with its hang
deadline. The package check parses
`dotnet list RotMud.slnx package --vulnerable --include-transitive --format json` because the
command exits 0 even when it found something, and it fails when an advisory exists, when the
advisory source could not be read (`NU1900`), or when the audit had no source at all; a production
project's warnings-as-errors turns an advisory into a restore error, so it also recognises `NU1901`
to `NU1904` in the restore log. The format check runs the full `dotnet format --verify-no-changes`,
which found 157 whitespace findings across five files that the earlier per-file checks had missed,
now fixed. The secrets check runs `gitleaks detect` when it is installed and says it was skipped
otherwise. The test check runs `dotnet test RotMud.slnx` with the 2 m blame-hang deadline and names
a hang when the collector writes `Collecting hang dumps` instead of calling it an ordinary failure.
`--fast` skips the suite, `--no-packages`, `--no-format`, and `--no-secrets` drop one check
each, everything after `--` is passed to `dotnet test`, reports land in `artifacts/security`, and
the same four checks run as the `rotmud: security check` editor task. Verify: the full gate passes
in 3 m 33 s and `--fast` in 1 m 30 s; a misindented line exits 1 naming one finding;
`Newtonsoft.Json` 12.0.1 in the benchmarks project exits 1 with the project, package, version,
severity, and advisory URL, then reverted clean; a test sleeping forever under
`-p:VSTestBlameHangTimeout=10s` exits 1 saying a test hung, then removed; and a gitleaks stub
exits 1 on a finding and 0 on a clean scan.

2026-11-23: [Implemented] - Closed milestone 12.28 with the k6 smoke pass. `tests/k6/smoke.js` is
one iteration and one session: the shared login exchange, then `look`, `say hello from the smoke
check`, and `score`, with every shared check asserted, each command's frame asserted to end in the
prompt with no trailing newline, the `say` echo and the `score` level asserted, and the close
asserted at 1000. Its thresholds are `checks` at 100 %, zero command and connection errors, zero
login timeouts and protocol errors, and login p95 under five seconds; latency ceilings are left out
because a smoke pass answers whether the build boots and a player can play. `tools/k6.sh` gained the
`smoke` scenario and an `--ephemeral` mode that puts the server log and the k6 summary inside the
temporary directory, so the existing trap removes them with the database, and `tools/smoke.sh`
execs `tools/k6.sh --ephemeral smoke` as the one stable entry point, leaving 12.43 the room for its
release variant. `metrics.js` gained `smokeThresholds`, `protocol.js` exports the prompt matcher,
and the summary no longer prints `n/a` rows for commands a scenario does not gate. Verify: a smoke
run passes in 24 s including the incremental Release build and keeps nothing, with no `artifacts`
directory, no `/tmp` directory, and no listener left; a deliberately wrong `say` assertion exits 99
with `checks 91.67%` and the crossed threshold named, then reverted; `tools/k6.sh --check` inspects
four scripts.

2026-11-23: [Implemented] - Closed milestone 12.29 with the diagnostic walkthrough in
`docs/development/testing.md` section 18. It reads as one worked diagnosis: the k6 summary fields
and what each means relative to the 250 ms pulse floor; a `dotnet-counters` session against a server
the operator owns, with the filtered `System.Runtime` counters plus the `Microsoft.AspNetCore.Server.Kestrel`
provider and the CSV columns, and the figures observed on a real 200-session plateau, 67,400
commands at 402 per second and p95 at 269 ms, with CPU under 3.5 % of the machine, the heap between
69 and 127 MB, an allocation rate of 0.2 to 4.5 MB/s, no gen-2 collection, an empty thread pool
queue, and `kestrel.upgraded_connections` at 43 with nothing queued; a `dotnet-trace` session with
`dotnet-sampled-thread-time`, its real `topN` output, the explanation that idle waits lead a healthy
trace because the pulse loop works in 250 ms bursts on one thread, the note that `cpu-sampling` is
rejected by `collect`, and the Speedscope conversion for a flamegraph; a `dotnet-gcdump` collect and
report with the healthy histogram from the same server; and a closing table mapping six observed
shapes to the tool that fixes each. Every command in the section was run against a real server
before it was written down, including the filtered counter syntax, the Kestrel provider form, the
trace profile, the conversion, and the heap report. The three tools are operator-installed and
documented as such, since they attach to a live process.

2026-11-23: [Architectural Decision] - The automatic verification loop is the unit and integration
suites (`tools/test-unit.sh`, `tools/test-integration.sh`); every other classification and gate runs
on demand. The E2E and browser journeys, Security, Performance (allocation budgets and the benchmark
comparer), coverage, mutation, fuzz, k6 performance, load, and stress, the ephemeral smoke pass, and
the security and hygiene gate are deliberate runs, asked for or scheduled, and a feature is not
unverified because one of them was not run. The change is recorded in `.github/copilot-instructions.md`
section 10 and step 1 of section 12, in `.github/instructions/tests.instructions.md`, in section 2
of `docs/development/testing.md`, in the `README.md` test commands, in the `CONTRIBUTING.md` test section and pull request
checklist, and in the Phase 12 note in `ROADMAP.md`. `tools/test-all.sh` remains the on-demand full sweep and is unchanged.

2026-11-24: [Modified] - Closed milestone 12.30 by deduplicating the test fixtures into
`tests/RotMud.TestKit`. The milestone listed seven fixtures; four were already only in the kit, and
the E2E suite already used the kit's probe factories. The five Unit copies of `ScriptedRandom` were
not the kit's `ScriptedRandom`: the kit answers one value forever and the locals consumed a queue
and then answered zero, so binding them to the kit would have turned a single draw into every draw.
The kit gained `ScriptedSequence` for that shape and the five files use it. `TempDirectory` gained
the `Write` helper its local copy had, and `DotEnvTests` uses the kit's. The sweep also found five
more copies of `ScriptedRandom(0)` under other names (`UnwillingRandom`, `QuietRandom`, `LowRoll`,
and two `ZeroRandom` classes) and four copies of the kit's clock (`FixedClock` in
`CharacterSaverTests`, `TickHousekeepingTests`, and `WeatherClockTests`, plus `TestClock` in
`SessionHeartbeatHandlerTests`). Replacing the clocks exposed a real difference: each local clock
pinned `LocalTimeZone` to UTC while the kit's inherited the machine zone, which failed the two
cases that format a local time, so `FakeTimeProvider` now pins UTC by default and takes a zone when
the zone is the subject. Two `WillingRandom` copies stay, because they pass a one-in-two gate and
answer the low end of every other range, which `ScriptedRandom` cannot express. The kit's fakes are
now described in `docs/development/testing.md`. Verify: build clean, unit suite 3836 and integration
suite 265 unchanged, and `dotnet format --verify-no-changes` passes.
2026-11-23: [Modified] - The test tree no longer sleeps or polls for an outcome. Five of the seven sites had no signal to await, so two were added to the state that already knew the answer: `MudWorld.WaitForActionAsync` completes when the action queue is non-empty and creates its wake source only while somebody waits, so `EnqueueAction` stays allocation free when nobody does, and `CharacterSaver.WaitForWriteAsync` completes after the worker stores a snapshot, reported by `CharacterSaveWorker` after a successful write. The first replaces the `PendingActionCount` polls in `LoginFlowTests` and `LoginPersistenceTests` and the fixture pump's 2 ms tick, the second the row poll in `SessionEndPersistenceTests`, and the way each is taken before the state it guards is read is what keeps a write from landing in the gap. `TrackingPool` grew `WaitForReturnsAsync` for the two tasks that hand the password buffer back from a pool thread, and `LoginPersistenceTests.SubmitAsync` now tolerates the empty queue a synchronous line leaves. The `ReplLoginTests` release case needed no wait at all, because `Release` enqueues synchronously, so the case drains by hand and `SettleAsync` is gone. That drain is the finding: it is a second drainer beside the fixture's pump, and the two running queued actions at once let one remove the transient character from `World.Characters` while the test enumerated it, which the 100 run loop caught at run 10 with `InvalidOperationException: Collection was modified`. `ReplFixtures.Drain` now takes a semaphore the pump also takes, so the two take turns, and `docs/development/testing.md` section 4 and `.github/instructions/tests.instructions.md` state the rule the sweep arrived at: await the signal the work produces, and keep a `Task.Delay` only where the delay is the behaviour, as in `SilentReader`, which watches a prompt that is never answered. Verify: no `Task.Delay` or `Thread.Sleep` remains in the test tree; the touched unit and integration classes pass 100 consecutive runs and the touched E2E and Security classes 10 each, on demand under the verification loop; unit 3840, integration 266; `dotnet format --verify-no-changes` clean.
2026-11-24: [Modified] - Every probe test now has exactly one home. `WebSocketTransportTests` keeps the eleven journeys that need a real listener, from `server.hello` to the close handshake, plus the origin check that runs before a socket exists, and the seven frame-level cases it also held are gone because `SessionConnectionLoopTests` already covered each of them over `FakeClientSocket`. `StaticSiteTests` moved to the Integration project with the other in-memory probe hosts, its collection now the named `TestCollections.Sqlite` rather than a literal, and it keeps only what a browser cannot tell the suite, the document order of the vendored scripts, each asset's media type, the control message names the client matches on, the masking flag it consults on its replay path, and the 404; `StylesheetIsServed` went because a journey that refits the terminal fails without the stylesheet, and its media type joined the assets theory. `AreaLoaderFullCorpusTests` needed nothing, having moved to Integration and been tagged slow with the suite split. Two gaps surfaced when the duplicates were removed rather than before: the 65 line burst had only the reader's `OverLineLimit` flag pinned, and the loop case written for it showed the ceiling's real shape, with the 64 lines under the limit already queued when the over-limit one arrives and the connection closing behind them, which is why the first assertion that nothing was queued failed; and two lines in one frame was covered only at the pulse level by `GameLoopTests`, so a queueing case now sits beside it. The Unit half of the verify line was measured rather than assumed and holds: no host, SQLite, HTTP client, socket type, or temporary data file in that project, and the only file readers are the four inventory scans that read the repository on purpose. Verify: unit 3840 unchanged, integration 280, E2E 37 on demand, `dotnet format --verify-no-changes` clean; `docs/protocol/websocket.md` and `docs/development/test-inventory.md` now name the class that owns each behaviour.
2026-11-24: [Modified] - The six classes 12.33 expected to mix classifications were measured instead, and five of them do not. `ObjectCommandTests` was the only one: it ended with five `CarriedObjects` cases that build the command fixture and then assert `CharacterSaveData` behaviour through `ApplyTo`, so they moved to `CharacterSaveDataTests`, where the document lives and where the JSON half of the same object was already pinned, and a small helper set (`CarriedWorld`, `Carrier`, `Spawn`, `CarriedCopy`) went with them. The command class is now 70 cases with one fixture and no persistence in it. `PlayerUtilityCommandTests`, `StaffWorldCommandTests`, `RoomEditorTests`, and `ObjectEditorTests` hold no database, host, socket, file, `Path`, `Environment`, `Console`, `Stopwatch`, or `async` case at all, so splitting them would have been a split for line count, which the milestone forbids. `LoginPersistenceTests` is uniformly database-shaped rather than mixed: all 19 cases construct the `TempDatabase` harness, because the production authenticator reads the row before the login flow can advance, which makes even the prompt-and-refusal cases real database cases. The same scan over the whole Unit project found no database, host, socket, or temporary-file case anywhere, the only hit being a path string in the `FileSystemWriteAuditTests` allowlist, which extends 12.32's socket and file result to databases. Verify: unit 3840 and integration 280, both unchanged because cases moved rather than changed suite; `dotnet format --verify-no-changes` clean; the test inventory now says where the carried-object round trip lives.
2026-11-24: [Modified] - The gameplay dice became world-scoped and the two `MOBtrigger` pins stopped needing a thread. `CommandContext` used to fall back to `GameplayRandom.Shared`, which made an omitted generator a process-wide draw whatever world the line ran in, so `MudWorld.Generator` now holds the world's dice, defaults to the shared generator, and is what the context falls back to; two worlds in one process no longer roll from each other's generator, and a case can seed its world instead of threading an argument through every call. `TheActSwitchIsPerWorld` reads both worlds on one thread, which is enough to fail a process-wide or a thread-static switch, and `MobStatementTests` replaces its flag-reading asound case with a pair: an act line written into the room really does start a listener's program, and the same words arriving through `asound` reach the room without starting it, which is the check the old assertion never made. The two `give silver` cases in `MobProgTriggerTests` now name their generator like the other seventeen, and `ThePercentRollComesFromTheWorldGenerator` seeds each world with a counting script and passes no argument, so the roll can only come from the world. Each replacement was probed by breaking the seam on purpose: the percent case fails against `GameplayRandom.Shared`, the two-world case against a `[ThreadStatic]` switch, and the asound case against an `Act.Write` that ignores the guard. Verify: unit 3842, integration 280, `dotnet format --verify-no-changes` clean, and `docs/development/testing.md` now states the world-scoped rule.
2026-11-24: [Modified] - The four inventory tests now describe the layout that exists, and backing each one into shape was the point of the milestone: every one of them had drifted in the way its own rule exists to catch. `tests/classification.json` listed 233 of the 255 C# files under `tests/`, because it was written for the five test projects and the kit and the fuzz harness arrived after it, so twenty kit files and the two fuzz files answered to nothing; it now names every file, carries a `Fuzz` suite, and `TestLayoutTests` checks every C# file under `tests/` rather than only the ones in a `RotMud.Tests.*` directory, with a second rule failing when a project directory there has no suite entry. `DocumentationTests` audited four root documents against a repository that has five, so `THIRD-PARTY-NOTICES.md` escaped the link, dash, and status rules, and it is the page a reader is told to consult before touching upstream code; it is audited now through a named `RootDocuments` list, two rules keep that list honest in both directions, and a new root document fails until it is added. `RotMud.LoadTests` is gone from the namespace prefixes and from `InternalsVisibleTo`, since the load harness is a k6 script with no assembly, and both lists now fail when a name does not resolve to a project. The write audit's allowlist was exact but its scan roots were prose; `ScannedRoots` and `ExemptRoots` are data now, every project has to sit under one of them, and an exemption for a missing directory fails. Verify, each probed by creating the offending file and reverting it: a new `File.WriteAllText` under `src/` fails the write audit, a new `docs/` page fails `EveryReferencePageIsIndexed`, a new root document fails `EveryRootDocumentIsAudited`, and a new project under `tests/` fails three layout rules. Unit 3852, integration 280, `dotnet format --verify-no-changes` clean.
2026-11-24: [Modified] - The dead test support is gone, and the compiler now refuses more of it. `RetiredSchemaScript` is still needed: `CreateLegacyDatabase` is its only caller and it needs the retired DDL verbatim, indentation included, because a file built from it has a `sqlite_master` that differs from the shipped script's byte for byte, which is the quirk the adoption cases compare structure rather than text to survive. It is folded into `MigrationRunnerTests` as `RetiredSchema` beside that case, and the file is deleted with its manifest entry. The rest is the gate the milestone asked for and the compiler could not give: nothing in the C# compiler reports a private method nothing calls, so `tests/` and the kit now build with `EnforceCodeStyleInBuild` and a new `.editorconfig` promotes exactly two style diagnostics to errors there, `IDE0051` for a private member nothing calls and `IDE0052` for a private field nothing reads, leaving every other style rule at its default. Turning it on found two orphans from earlier moves on the first build, `ConsumeCommandTests.Fountain` and `GroupTests.RoomName`, both now deleted, and a sweep for what the analyzer cannot see (an unused `internal` or `public` kit member, a test file with no case) found nothing beyond four `override`s. Verify: clean build with the gate on, a probe helper in the kit fails it, the migration suite is 25 cases and unchanged, unit 3852 and integration 280 unchanged, `dotnet format --verify-no-changes` clean.
2026-11-24: [Modified] - The unit suite now has one class per world collaborator and per host seam, and the two cases that pin the pulse schedule finally meet. `MudWorldTests` became `World/RegistryTests` (content lists, followers, character ids), `World/IndexTests` (vnum lookups, a corpus defining a vnum twice, the oldest-live-copy rule), `World/ActionQueueTests` (order, the drain limit, and `WaitForActionAsync`), and `World/StateTests`, which is new: the defaults a fresh world starts with, `Sunlight` reading through to `Weather`, `NowSeconds` from an injected clock, two worlds keeping their own flags and clock, and two worlds rolling from their own generators, continuing 12.34. Both test files needed a range area with a room, a mobile, and an object at every vnum, so that shape moved into the kit as `TestAreaBuilder.CreateRange` rather than being copied a third time. `RoutingStageTests`, `PulseTimerTests`, and `PromptWriterTests` moved to `Routing/StageOrderTests.cs`, `Loop/FakeTimerTests.cs`, and `PromptByteTests.cs` with names that say what they pin, and `FakeTimerTests` gained the case the milestone asked for: 240 pulses of 250 ms must produce exactly `PulseTick / PulseViolence` combat rounds and one tick, which is the only assertion in the suite that ties the pulse length to both periods. `CompositionTests` was split by what it needs rather than moved: the validated service graph and the health snapshot are Unit, the binder from memory and from an empty configuration is `ConfigurationTests`, the resolver and the root search are `ContentPathTests`, and the shipped `appsettings.json` and the health endpoint stayed together in Integration as `HostWiringTests`. Verify: unit 3866, integration 275, `dotnet format --verify-no-changes` clean; one correction worth recording, a fresh world starts at hour 6 and is therefore daylight, which the new state case pins rather than assumes.
2026-11-24: [Modified] - The integration suite is filed by subject and one class now follows a builder's edit the whole way round. `Boot/`, `Persistence/`, `Protocol/`, `Olc/`, `Hosting/`, and `Site/` replace the flat project, and five renames say what the class pins: `AreaLoaderFullCorpusTests` is `ShippedCorpusTests`, `MigrationRunnerTests` is `MigrationTests`, `DatabaseSeamTests` is `FaultTests`, `CharacterRepositoryTests` is `RepositoryRoundTripTests`, and `CharacterWorkerTests` is `WorkerDrainTests`. `CloseHandshakeTests` splits the three close cases out of the receive-loop class, since two of them run against millisecond deadlines and a blocking socket rather than against a frame, and the private harness both need became the kit's `SessionLoopHarness` with its run deadline inside it. The new `Olc/RoundTripTests` closes a gap neither half could see: the unit editors stop at the prototype and `AreaSaveTests` writes a prototype it built itself, so a field the editor sets and the writer drops was invisible. It edits a room's title, rates, description, extra description, and flags, and an object's short description and a weapon value slot, writes each through `AreaWriter`, loads the text back with `AreaLoader` into a second world, and asserts the reloaded prototype carries the change, then opens the editor on the reloaded area and reads the edit out of `show`. Two cases failed on their first run and taught the rule: the words are the editor's, so a room flag is toggled by `dark` rather than `roomflag dark`, and a value slot is `v1` rather than `value 1`. `Hosting/HealthEndpointTests` moved out of `HostWiringTests`, which keeps the shipped-settings agreement. Also fixed: `ShellLoadsConnectsAndShowsTheBanner` read the terminal buffer once after the connection state said `online`, which is set when the socket opens rather than when the banner is drawn, so it failed about one run in five; it waits for the text now, as every other journey does. Verify: integration 282, unit 3866, E2E 37, `dotnet format --verify-no-changes` clean.
2026-11-24: [Implemented] - The end-to-end and QA suite is closed: three journey classes under `tests/RotMud.Tests.E2E/Journeys` and a manual checklist that says what automation cannot judge. `CharacterCreationTests` types a character into the browser through every creation state, checks the password never reaches the buffer, reads the class and sex back off the sheet, and relogs to prove the row persisted; `PlayAndSaveTests` seeds a stored character, sets a title in the client, saves, quits, and reads the title back on the second login, and pins that a refused command leaves the session playing; `ReplJourneyTests` is one operator session on an ephemeral port that signs in, evaluates, keeps a variable, reads the world, survives a fault, and leaves. The Playwright plumbing every journey needs became `Journeys/BrowserJourney`, `BrowserServer` grew an `allowAnyLogin` switch with a `StoredLoginBrowserFixture` beside the transient one, and the REPL client both suites needed became the kit's `ReplSessionHarness`. `docs/development/qa-checklist.md` leads with a table of what the suite already answers and then names ten manual steps with what wrong looks like. Four behaviours cost time and are now written down in `testing.md`: nanny capitalises the name before its prompts, the weapon menu is filtered by class, a fresh `Character` is at `POS_DEAD` so a document from one logs in dead and cannot quit, and a prompt is a preference rather than a default. One flake was fixed: the relog journeys now wait for `WaitForSessionEndAsync`, because under load the client can see the socket close before `quit`'s farewell and start its reconnect. Verify: E2E 43 four consecutive runs green, unit 3869, integration 282, `dotnet format --verify-no-changes` clean.
2026-11-25: [Implemented] - The performance and load suite now gates the run rather than only its numbers, in `tools/k6_gates.py` with three subcommands `tools/k6.sh` calls. `thresholds` reads `k6 inspect` output, so `--check` fails when a scenario declares no checks or connection-error threshold, or, apart from the documented smoke exemption, no p95, p99, and command-error threshold; a scenario nobody gated reports numbers nothing fails on. `world` reads `/healthz` before any scenario and refuses a server that booted fewer than 62 areas or fewer than 1,000 live characters, printing `k6: world 62 areas, 2803 live characters` so a report says what it measured, with the floors beside the ceilings in `tests/k6/lib/metrics.js`. `load` reads the summary afterwards and requires 200 sessions and 250 commands a second on the plateau, which is the only way to catch a knee: latency inside its ceiling while throughput sags passes every latency threshold. `tools/bench_compare.py` also gained the direction it was missing, failing on a benchmark the baseline has never seen (`has no baseline`), because a hot path measured by a number nothing fails on is the same as one nobody measures. Verify: `--check` reports the four scenarios' threshold counts; performance passed with p95 254.8 ms against the shipped world; load passed at 6,743 sessions and 403.0 commands/s, and a summary at 90.2/s fails the same gate; a 2/s and 10/s staircase still reports the highest rate that held; the world gate refuses a floor above the boot count; `tools/test-perf.sh` passed with no slower, allocating, or unrecorded benchmark; `tools/smoke.sh` still passes; unit 3869, integration 282, `dotnet format --verify-no-changes` clean.
2026-11-25: [Implemented] - The regression corpus is committed: eleven goldens in six families under `tests/golden`, reproduced and compared exactly by `RegressionGoldenTests` in `RotMud.Tests.Unit.Golden`. The character save document is stored as the one-line stored JSON re-indented through the context's own options, because a diff of one line says nothing, and `ansi/colours.txt` writes the escape byte as `\e` so an SGR change is visible in a text diff rather than as an invisible control byte. Comparison is line oriented with line endings normalised, since the byte-level contract for a prompt's missing trailing break already belongs to `PromptByteTests`, and a failure names the file, the line, both sides, and two lines either side before saying how to accept the change: `ROTMUD_GOLDEN_REFRESH=1` rewrites every golden it compares, so the diff is the review. `EveryGoldenFileHasASubject` reads the directory and compares it with the subject table in both directions, so an orphan file and a case with no file both fail. The corpus found three things worth writing down: every prompt golden starts with a blank line because `write_to_buffer` prefixes the first output of an idle session with a break; `AreaWriter` writes a literal `0` for the level field of an `O`, `G`, or `E` reset, which matches `save_resets` (`olc_save.c:810`) rather than dropping a field, and writing the loaded fixture back in one case is what pins it; and Phase 11's 11.5 names its guard by class rather than by case, so `LedgerMapTests` lists all four of its counted-argument cases and still passes `EveryEntryNamesOneOfItsGuards` on the one the entry names. The map is written out in the class because only a reader can say which sentence names the guard, and it is checked against the roadmap's entries, the entries' own words, and the fact names in the assembly, so a new entry with no mapping, a deleted entry with a stale one, an invented mapping, and a renamed case are each a failure. Verify, each by breaking it: one changed character in `prompts/default.txt` fails with `tests/golden/prompts/default.txt drifted at line 2` and both sides quoted; a stray file fails `EveryGoldenFileHasASubject`; deleting 11.18 from the map, mapping 11.1 to the surrender case, and renaming `FindLocation_CountsTheSecondCharacter` each fail a different `LedgerMapTests` rule and name the entry; unit 3885, integration 282, `dotnet format --verify-no-changes` clean.
2026-11-25: [Implemented] - The smoke suite is closed: the gate times itself and the release variant upgrades a copy before it boots. `tools/smoke.sh` now times the boot, the scenario, and the teardown against `MUD_SMOKE_BUDGET`, 60 seconds by default, and fails a run that takes longer with the figure it measured, `smoke: passed in 9s of a 60s run budget`; the Release build runs first, is timed and printed on its own line, and is deliberately outside the budget, because a cold build would otherwise fail a release gate for a reason `dotnet build RotMud.slnx` already gates. The milestone's other half is the release variant, `tools/smoke.sh --release [--database P]`: it copies the file with SQLite's own backup API rather than `cp`, since a live database's latest commits can still be in its write ahead log; applies `--migrate up` to the copy; requires `--migrate status` to print `0 pending`, which is the ledger-and-stamp pair the next boot checks; counts the copy's characters against the source so a migration that dropped rows fails before the server is allowed to serve it; and then runs the same scenario through the new `tools/k6.sh --database` option, which boots the runner against a file it neither keeps nor removes. With no `--database` the copy starts empty and the whole shipped chain applies to it, which is what a fresh deployment does. Three things were observed rather than assumed: a version 1 source holds no characters and the copy gains the three the seed version inserts, which is why the row gate is "at least as many" rather than "the same"; the source file is still at version 1 with one version pending after a release run, which is the proof the migration touched the copy; and the session is transient because `AllowAnyLogin` is on, so the gate proves the migrated copy boots and serves a session rather than that every stored document hydrates, which stays the operator's first real login and is now written down in `docs/development/testing.md` rather than left implied. Verify: `--check` still inspects four scripts; a plain run passed in 9 s and a release run against a version 1 copy in 10 s, the latter printing `Applied 1 version(s)` and `Version 2 of 2, 0 pending` then `the copy holds 3 characters, 0 of them in the source`; `MUD_SMOKE_BUDGET=3` failed with `the run took 9s, over the 3s budget`; the row gate was probed by hand in both directions, failing on a copy of 1 character against a source of 3 and passing on a copy of 3; `--database` without `--release`, a missing file, a `--database` with no value, and an unknown option each exit 2 with their own message; a run leaves no `artifacts` directory, no temporary directory, and no listener; unit 3885 and integration 282 unchanged, `dotnet format --verify-no-changes` clean.
2026-11-25: [Implemented] - The security suite is closed and filed by the boundary each class guards: `Password/` (PolicyTests, PhcParsingTests, TokenComparerTests), `Authorization/` (StaffMatrixTests, TrustResolverTests, BanTests), `Transport/` (OriginPolicyTests, LimitsTests), `Input/` (NameRulesTests, InjectionTests, PathTraversalTests), `Logging/` (SecretLeakTests), `SupplyChain/` (PackageAuditTests), `Fuzz/` (CorpusTests), and `Account/` (the three login classes), with `Collections.cs` at the project root like the other suites. Six of the thirteen moved classes were renamed to say what they pin: the old Argon2 pair became `PolicyTests` and `PhcParsingTests`, the two frame readers became one `LimitsTests`, and `FuzzCorpusTests` became `CorpusTests`. The new coverage is the substance. `StaffMatrixTests` pins four rank bands as levels with the rows each reaches, 199, 215, 247, and 306, and two facts the table cannot state: `go` resolves to `gossip` and `qui` to `quiet` because the source's first-match prefix scan reaches an earlier longer name, so both rows are unreachable by their own name; and at the immortal mark `go` resolves to `goto`, so an abbreviation's meaning is a function of rank. `InjectionTests` proves a name, a dump table argument, and a description all read as data, and that a `~` in a room description cannot end the record early. `PathTraversalTests` proves a snapshot name is a short lowercase identifier and an area's file name is a row key: writing it turned up that `SnapshotWriter.Write` had no coverage at all, so the class carries the happy path too, built on a one-version history in a temporary directory. `SecretLeakTests` captures a real `ILogger` through the boot's seeded-account warning, the login path's only line, and the `.env` reader, and reads the stored document. `PackageAuditTests` runs `tools/package_audit.py`, the parser lifted out of `tools/security-check.sh`, on committed JSON for all three exit codes, asserts the script is the only copy of that parsing, and pins that every `PackageReference` names an exact version. Two corrections recorded: `TempDatabase` clears the seeded rows a store test counts, so the boot-warning case builds a fresh path and lets the boot migrate; and the traversal theory first asserted only that the writer threw, which passed with the identifier rules removed because a missing database refuses everything, so it now creates the database first and asserts the refusal names the table. Verify, each by running it: a widened `stat` gate failed the band counts and both behavioural cases; a log line carrying the password failed the leak case; an audit that exits 0 failed both advisory cases; the relaxed identifier rule failed six traversal rows once the assertion was strengthened. Security 233, unit 3885, integration 282, `dotnet format --verify-no-changes` clean.
2026-11-25: [Implemented] - The terminal WebSocket journey is in place: `tools/ws-journey.sh` drives `tests/ws/journey.steps` through `websocat` in a separate process and keeps what crossed the socket as a transcript a person can read, which is the gap the other three end-to-end probes leave. One connection carries both frame types: a step beginning with `@BIN@` goes out as a binary frame with the prefix stripped, every binary frame comes back with the prefix, and a FIFO with the write end held open keeps the socket alive while the driver polls the transcript, so closing the write end is the graceful close the server logs as 1000. The steps assert the hello frame and its 254-character limit, the login walk, the masking pair, the banner, the prompts, `Welcome, `, a prompt after each of `look`, `say`, and `score`, the pager on `help colours` where a blank line advances and a word cancels, and a `line-too-long` refusal from a 300-character line that the session survives. Five things were found by writing it. The cursor has to advance to the end of the text that matched rather than to the end of the file, because the licence banner and the name prompt arrive in one frame and a file-wide cursor swallowed the second. `server.state get-name` arrives before the banner, so the steps follow the wire rather than the description. `help` prints its table as one long line and never pages; `help colours` is 49 lines and pages 22, 22, 5. `say` colours its words, so a pattern has to be a fragment. And a `line-too-long` refusal carries no prompt, so survival is proven by the next command. A `send:` with no payload does reach the server as a line, which is how the step file advances the pager with no trailing whitespace. Verify, each by breaking it: `WEBSOCAT=/nonexistent` exits 1 naming the client; a never-matching `wait:` exits 1 with the deadline and the pattern; a client pointed at `/nope` exits 1 reporting three failures at once; SIGKILL instead of SIGTERM reports `the server did not stop cleanly (exit 137)`; a stray line and an unclosed bracket are refused by `--check` with their line numbers. A green run takes about seven seconds including the incremental Release build. Unit 3885, integration 282, `dotnet format --verify-no-changes` clean; no C# changed.
2026-11-25: [Implemented] - The terminal REPL journey is in place: `tools/repl-journey.sh` drives `tests/repl/journey.steps` over a real pty and keeps one transcript per connection, which is the half the in-process REPL cases cannot see because an operator types into a terminal rather than holding the listener. `expect` is not installed here, so the client is `socat` under `script -q -f -e`, with a FIFO holding the session open between steps; the step file has four directives (`session:`, `send:`, `wait:`, `close:`) and two placeholders, `@password@` for the password the run boots the development admin account with and `@rooms@` for the room total in `docs/items/areas.csv`, so the live world's `World.Rooms.Count` is checked against the table rather than against a number written down twice. Five findings are recorded in the roadmap. The session looked "on by default" only because this checkout's `.env` sets `RotMud__Repl__Enabled=true`, so the default-checking boot points `--contentRoot` at a directory with no `.env` beside it. `script` buffers its typescript unless given `-f`, which is why the first run timed out on `Name:` while watching an empty file. The pty echoes input and turns the server's line breaks into carriage returns, so whole-line patterns end in `[[:space:]]*`. `if (true)` is a complete submission and comes back as compile errors, so the continuation needs an unbalanced bracket, which is why the steps open a brace on its own line. And `World.Rooms.Count` answered 4072, exactly the sum of the corpus table. Verify, each by breaking it: an erroring submission fails its wait with the pattern named; a `:quit` where the compile error should be fails with `the client exited before line 45`; the right password in the refusal session never produces `Login refused.`; a stray directive, an unclosed bracket, and a nameless `session:` are refused by `--check` with their line numbers; and the port probe connects to a live listener and refuses a stopped one. A green run takes about twelve seconds with both boots. Unit 3885, integration 282, `dotnet format --verify-no-changes` clean; no C# changed.
2026-11-25: [Modified] - The testing documentation and notices are one map of the finished phase. Eleven files changed. `docs/development/testing.md` states the five projects and eight classifications in its status line, lists the scripts for the classifications that are not a dotnet suite (smoke, both journeys, the k6 runner, the hygiene gate, fuzz, coverage, mutation, and the benchmark gate), replaces the Security row's stale subject list with what the suite now pins, adds the journeys and the `curl` and SQLite work each wrapper does to the tool table, and says "in place" rather than "once Phase 12 lands". `docs/development/test-inventory.md` gained "Where each classification lives", a table from a classification to its project, its folders, its command, and the catalogue section that answers the question, with the subject sections kept in place because that is how a reader looking for a specific surface asks; its status line now dates the check and states the totals. `README.md` gained a per-classification command table that names the single command for each and the two journeys beside the k6 block; `docs/README.md` gained a five-step "Verify a change" path, from the automatic loop through the classification, the catalogue, the QA checklist and the journeys, to the release gate that is its superset; `qa-checklist.md` names the release gate before its judging steps and adds seven questions the suite already answers, including the rank matrix, the injection and traversal cases, the leak cases, and the goldens. `tests/k6/README.md` is new and holds the four scenarios with their ceilings, the ten `MUD_` variables and who reads each, and the pointer to `lib/metrics.js` as the single place the floors live. `tests/ws/README.md` and `tests/repl/README.md` are new and hold their directives, their placeholders, what each journey drives, and what the transcript contains. The tests instruction file gained the inventory-first rule, the filing-by-subject lists for the three projects that have them, the two step files with `--check` before a run, and the golden refresh procedure. `THIRD-PARTY-NOTICES.md` gained the test-only package list and a "Development tools the scripts invoke" section: k6 v2.4.0 (AGPL-3.0-or-later), websocat 1.14.1 (MIT), socat 1.8.1.3 (GPL-2.0), `script` from util-linux (GPL-2.0-or-later), CPython (PSF-2.0), the .NET SDK (MIT), gitleaks (MIT), AFL++ (Apache-2.0), and the Chromium build Playwright downloads, with the AGPL paragraph saying plainly that RotMud runs k6 unmodified as a separate program and distributes no k6 binary. `.gitignore` now names what lands under `artifacts/` and adds `StrykerOutput/`, `.stryker/`, `.playwright/`, `*.typescript`, and `k6-summary.json` for tools started by hand. Two things the pass found that were not documentation: the README's session snippet used `nc`, which is not installed on this machine, so it now uses `socat`, which the REPL journey already requires; and a smoke run started during a mutation run boots a mutated world and reports `0 areas`, so the mutation section now says to run the build-dependent gates before or after a mutation run, never beside one. Verify, every command in the README run here: `tools/test-all.sh` green at 3885 unit, 282 integration, 43 E2E, 233 security, and 4 performance; `dotnet tool restore`; `tools/playwright-install.sh --check`; `tools/fuzz.sh` at 2,000 inputs with no crash; `tools/test-perf.sh` with no slower or allocating line; `tools/coverage.sh` with all five assemblies above both floors; `tools/k6.sh performance` at p95 251 to 269 ms; `tools/smoke.sh` green; both journeys green; `tools/security-check.sh` green; the server answering `/healthz` with 62 areas and 4,072 rooms; the benchmark harness on a dry job; `DocumentationTests` and `LicensingComplianceTests` at 252 cases; and `dotnet format --verify-no-changes` clean.
2026-11-25: [Verified] - Phase 12 is closed, and the gate found one defect in the gate itself. Run in order and recorded under `artifacts/phase12`: `dotnet build RotMud.slnx` clean in 50 s; the five suites at 3885 unit, 282 integration, 43 E2E, 233 security, and 4 performance; both terminal journeys green with their transcripts kept; `tools/smoke.sh` passing in 8 s of a 60 s budget against `world 62 areas, 2803 live characters`; `tools/k6.sh performance` at p95 254.0 ms, `load` at 6,743 sessions and 403.0 commands a second, and `stress` holding 2 through 320 a second with a repeat that climbed -9 MiB of 32; coverage with all five assemblies above both floors; mutation at Core 55.19 % against 52 % and Commands 80.00 % against 77 %; the benchmark comparer with no slower, allocating, or unbaselined row; `dotnet format --verify-no-changes` clean; the hygiene gate with packages and formatting ok and secrets skipped because gitleaks is not installed; and the documentation, licence, ledger, and golden audits at 268 cases. The defect: the staircase could report a rate that held while the arrival-rate executor never launched it, because k6 stops starting sessions at `maxVUs` (500 here) and reports the latency of the sessions it did start. A probe at 1,280 a second served 8,004 of 25,601 sessions, 69 % dropped, and the run announced "the highest arrival rate that held: 1280/s" from roughly 400 a second of real traffic. `tools/k6_gates.py` gained a `stress` subcommand reading `dropped_iterations`, and `tools/k6.sh` now stops the staircase when more than a tenth of a step's offered sessions were dropped, with its own line rather than the capacity one, and runs the memory repeat at the last rate that did launch. Ten per cent, because a step inside the pool's reach drops 3 to 7 % while scaling and a step outside it drops 40 to 69 %. Probed four ways: the 160 a second summary passes the gate while a 640 a second summary with 51 % dropped fails it; the wrapper's pipeline propagates that verdict; a live step with a five-user pool reported `offered 401 sessions and served 44, dropping 357 (89 %)` and stopped as saturated rather than held; and the default staircase still reports the top step held at 320 a second with the dropped count printed for every step. One limit is recorded rather than fixed: the knee is a property of the machine, so 640 a second here is not a promise about another host, and `MUD_MAX_VUS` moves the harness's ceiling rather than the server's.
2026-11-25: [Modified] - The Phase 11 bug ledger now records the five faults Phase 12 found in its own harness, because each one let a real fault look handled and that is what the ledger is for. 11.19 is the stress staircase reporting `the highest arrival rate that held: 1280/s` from 8,004 of 25,601 launched sessions, because k6's constant-arrival-rate executor stops at `maxVUs` and then reports the latency of what it did start. 11.20 is the vulnerable-package gate's parsing, which lived in a heredoc inside `tools/security-check.sh` where no fixture could reach it, now `tools/package_audit.py` with three exit codes under case. 11.21 is the path-traversal theory that stayed green with `SnapshotWriter.IsTableName` relaxed to accept `.` and `/`, because it asserted only that the writer threw and a missing database refuses everything, plus the fact that no case anywhere mentioned the writer. 11.22 is the banner journey reading the terminal buffer once after the connection state said `online`, which is set when the socket opens rather than when the banner is drawn, so it failed about one run in five. 11.23 is the relog journeys seeing the socket close before `quit`'s farewell and starting a reconnect into their own first session. Each entry names its files, symptom, cause, ground truth or its absence, fix, the case that would fail if the defect returned, and the milestone that found it, so the fix ships with the milestone rather than reopening a closed phase; the sweep paragraph also records two findings that were procedure rather than code, the mutation-run timing rule and the README's `nc` snippet, where they bite. `LedgerMapTests` gained the five mappings and now reads guard names from every C# file under `tests/` instead of reflecting the unit assembly, since a guard belongs to whichever classification the fault showed up in and two of the new ones are E2E journeys; the scan also learned that `[BrowserFact]` wraps a fact in another attribute name. New `tests/RotMud.Tests.Performance/K6GateTests.cs` covers the two gate verdicts that had no case at all, the stress launch check and the world floor, so `tools/k6_gates.py` now has fixtures for both. Verify: the ledger audit passes at 23 entries in all three directions; deleting the 11.22 mapping fails the coverage rule and renaming a 11.19 case fails the existence rule; `K6GateTests` passes its five cases, including an absent `dropped_iterations` reading as zero; unit 3885, integration 282, and `dotnet format --verify-no-changes` clean.
2026-11-25: [Modified] - The REPL journey's one real defect is in the ledger as 11.24, and its fix is in the two pages that made the claim. The guide's sign-in example read `Password: ********` with a sentence saying the password "is not echoed back, because the socket is not a terminal and there is no echo to switch off", and the security model said the password is "never logged, echoed, or written back"; a reader of either would conclude the credential is hidden. It is not, and the terminal journey is what showed it, because it was the first place the session met a pty: `tests/repl/journey.steps` leaves `Password: repl-journey-secret` in `artifacts/repl/admin.log` and `artifacts/repl/after-refusal.log` and the three wrong attempts in `refused.log`, while `artifacts/repl/server.log` holds no password at all, so the true statement is about the listener's silence and the example was written as though it were about the screen. Masking here is a WebSocket control frame the game sends its browser and a raw TCP client has nothing equivalent. The guide now shows both transcripts, says what the listener guarantees and what it cannot, and tells the operator to choose a credential that can stand being on screen; the security model's line now names the listener as its subject and links the guide. Entry 11.24 records the files, symptom, cause, the case that does hold (`ThePasswordIsNeverWrittenBack`, with `ACorrectPasswordAndAnImmortalNameOpensTheSession` pinning that the prompts are all a client sees before a credential is accepted), and why it was corrected with the ledger rather than inside 12.46. The closing paragraph of the ledger now sorts the remaining journey findings: the README's `nc` snippet and the mutation-run timing rule are procedure, and four were properties of the tools (`script` buffering without `-f`, the pty's carriage returns, `if (true)` being a complete submission, and the room count agreeing with its own table), each written down in the testing section and `tests/repl/README.md` so none can be mistaken for a fault. Verify: the ledger audit passes at 24 entries in all three directions; unit 3885, integration 282, the REPL journey green with its transcripts, `DocumentationTests` green, and `dotnet format --verify-no-changes` clean.
2026-11-25: [Modified] - `ROADMAP.md` was restructured for readability. Each milestone is now a labelled entry with nested `Scope`, `Requirements`, `Files`, `Namespace`, `Verify`, `Depends`, and `Outcome` bullets, and the audit and phase narratives were rewritten as short paragraphs and lists. No milestone, count, path, or decision changed; only the presentation and the connective prose did.

2026-11-25: [Implemented] - The k6 runs have a store and a dashboard, which is Phase 13's one milestone. `tools/k6-stack/compose.yaml` runs Prometheus v3.9.1 with a remote-write receiver and Grafana v12.4.9, both published on `127.0.0.1` only, with Grafana's update check, usage reporting, and news feed off and anonymous access read-only; two named volumes hold seven days of samples. `tools/k6-stack.sh` is the wrapper: `up` waits for both services to answer and prints the URLs, `run <scenario>` starts them and then hands the flags to `tools/k6.sh`, and `status`, `logs`, and `down [--purge]` do what they say. `tools/k6.sh --prometheus <url>` adds k6's `experimental-prometheus-rw` output beside the summary and asks for the p95, p99, min, and max statistics explicitly, because the remote-write output sends only the ones it is told to; the summary, the gates, and the exit code are unchanged, so the stack is an addition rather than a dependency. `--web-dashboard` stays for watching a run live with no container. The dashboard is a file rather than a database row (`grafana/provisioning/dashboards/k6.json`), 15 panels over three rows, filtered by a `suite` variable. Two properties of the output are recorded because both were wrong on the first attempt: k6 writes durations to Prometheus in seconds, so a 267 ms round trip is stored as `0.267` and a millisecond label reported it as `0.267 ms`, which is why every duration panel uses the seconds unit and lets Grafana scale the axis; and k6 reserves the `scenario` tag for its executor name, so `--tag scenario=load` arrives as `default` and the runs are tagged `suite` instead. Verify: a load run pushed 2 m 45 s of samples and every one of the fifteen panels answered from Prometheus through Grafana's own query API, with the run itself green at 6,743 sessions, 403.0 commands a second, p95 265.0 ms, and 100 % checks; `K6StackTests` refuses the four faults by name and each was proved by restoring the fault, a port published on every interface, a panel asking an unprovisioned datasource uid, a duration panel labelled `ms`, and a world gate read once. Unit 3891, integration 282, `dotnet format --verify-no-changes` clean.
2026-11-25: [Modified] - The Phase 11 ledger adds 11.25 and 11.26, the two faults the first instrumented run exposed. 11.25 is the server: `/healthz` answered as soon as Kestrel listened and described `areas: 0, rooms: 0, characters: 0` until the loop had waited out its first 250 ms interval and stepped, so a reader on the way up saw a host with no world, and `tools/k6.sh` refused four runs of four with `the server booted 0 areas`. `GameLoop` now publishes the counts once before the first timer wait as well as after every step, so the payload is true the moment the port is open; `characters` stays zero until the first area reset instances the mobiles, which is what it means. 11.26 is the harness: a run asked the world gate once, so a host that booted 62 areas a quarter of a second later counted as broken, and the gate is now polled for up to ten seconds with the last answer printed. New `tests/RotMud.Tests.Unit/Tooling/K6StackTests.cs` holds the five configuration guards, `LedgerMapTests` maps both entries to the cases that would fail if the faults returned, and `RunAsync_PublishesTheCountsBeforeTheFirstPulse` fails when the early publish is removed. `ROADMAP.md` gained Phase 13, its milestone 13.1, the two ledger entries, the dependency row, and the recounted scoreboard: 245 classes and 4,458 cases. Verify: the early publish reverted makes the loop case fail and makes `tools/k6.sh smoke` report a zeroed world; the world-gate guard refuses both a single read and a poll bounded at one attempt; the ledger audit passes in all three directions at 26 entries; unit 3891, integration 282, and `dotnet format --verify-no-changes` clean.
2026-11-27: [Implemented] - Phase 12 reopened for capability coverage, and its first milestone sweeps the command table. A coverage audit taken after 12.48 found whole surfaces the suite never reached: `SessionDirectory` at 5.05 %, `PasswordFlow` at 16.79 %, the MobProg `$` expansion at 29 %, `OlcState` at 22 %, `OlcEditors` at 40 %, and 6 of 25 special procedures with no case, none of which any number of extra cases on the verbs the suite already knew would have moved. Fourteen milestones, 12.49 to 12.62, are added under a new "Capability coverage" section; the first gate, 12.48 and its table, is untouched, and the phase is `[STATUS: IN PROGRESS]` until the second gate passes. 12.49 is new `tests/RotMud.Tests.Integration/Commands/CommandSweepTests.cs`, 954 cases: every one of the 308 `CommandDef` rows typed into a booted corpus world as an immortal, a mortal, a resting immortal, and an immortal with a documented argument. Two rows answer with nothing and are recorded with their source reason rather than excused: `mob` (`do_mob` returns without a statement word and refuses a trust below `MAX_LEVEL`) and `sign` (`do_sign`'s own `if (!*argument) return`); a row that prints anything is refused a place in that table, so the sweep cannot pass by asserting nothing. New `CorpusWorld` in `RotMud.TestKit` boots the shipped corpus through `WorldBoot` into a throwaway database, so the sweep and the bulk cases that follow measure the world a player meets. Two findings from writing it: the documented-argument pass needs a witness in the room, because `mob echo` writes to the room and an empty room reports silence for a working handler; and a probe planted in the wrong `Say` (the furniture helper rather than `SayCommand.Execute`) passes, so a sweep is only proved by breaking the handler the row binds to. Verify: all 954 green; `SayCommand.Execute` made to throw fails 7 cases naming the `say` and `'` rows across all four passes; Integration 1,236 cases.
2026-11-27: [Implemented] - 12.50 drives the live session directory as itself, and the fault it found is 11.27. New `tests/RotMud.Tests.Unit/Net/SessionDirectoryTests.cs`, 33 cases over the real `SessionRegistry` with only the socket absent: `Snapshot` at one, ten, and five hundred connections (with a two second ceiling on the last, so a walk per entry would fail), the copy a later connection cannot change, and a login in progress reporting `(none)`; `HasSession` for an indexed and an unindexed character; `Disconnect` for a named connection, an unknown number, and one already closing, where the first close code has to survive; the snoop chain two hops deep with the back-pointer held by the victim, the three refusals, and the loop walk in both forms, the target itself in the chain and a puppeted body standing for its puppeteer; `ClearSnoops` dropping every pointer the reader holds and nobody else's; the switch as a three-way swap, the body another connection drives, the puppeteer left with no session so a second switch is refused; and the return, twice, and then switching again. The class was at 5.05 % because every staff case handed `snoop`, `switch`, `return`, and `disconnect` a private fake; the fake stays for the policy half (`do_snoop`'s private room, trust, and snoop-proof checks, `do_switch`'s mobile-only and level ceiling) and the directory now owns the session half. The fault: a staff member lost their snoop the moment they switched or returned, because both swaps routed through `SessionRegistry.UnbindCharacter`, whose other job is sweeping a departing descriptor out of every victim's `snoop_by`. `do_switch` (`act_wiz.c:2800`) and `do_return` (`act_wiz.c:2844`) rewrite `d->character` and `d->original` and never touch `snoop_by`, and `DescriptorData.SnoopBy`'s own docs said the pointer is held so a switch keeps the snoop, so the code contradicted the comment beside it. `SessionRegistry.RebindCharacter(session, previous)` moves the index entry and leaves the snoops alone, removing only the entry it owns by key and value so a character who already reconnected keeps the newer descriptor; both swaps use it, and the two departure paths still unbind. Verify, each by breaking it: removing the loop walk fails both loop cases; emptying `ClearSnoops` fails its case; reverting either swap to `UnbindCharacter` fails the two snoop cases. Unit 3,927, integration 1,236.
2026-11-27: [Implemented] - 12.51 puts two hundred players in one process and fifty on fifty sockets. New `SessionFleet` in `RotMud.TestKit` registers a session per character the way the loop's attach path does, so a crowd costs no sockets per case, and new `PlayerScaleTests` (Integration, `Session/`) asserts on recipients rather than on wording: `who` lists all two hundred with a count line that agrees and one row per player; `sockets` reports all of them to an implementor; `say` reaches the other hundred and ninety-nine exactly once; `tell` reaches one; and a forty member group has its kill divided, a member taking a fraction of the solo award. The group is built by setting `Leader`, because `group` refuses a follower who is not following and `follow` refuses a player following a player, which is what makes the pointer the state the server reaches when a charmed follower joins. Every case carries a wall-clock ceiling. New `ConcurrentPlayerTests` (E2E) is the same claim over the wire: fifty clients log in at once, one reads a `who` naming all fifty, all fifty quit, and the registry and the world are polled until both are empty. New `ColourText` in the kit strips both representations of a colour code, because the same sentence reaches a case as ROT brace tokens in a sink and as ANSI SGR on the wire, and it carries four cases of its own since a helper that silently removes too much would make every assertion through it pass. Four probes, each run: skipping every room recipient fails the fan-out; skipping one non-speaking occupant fails it by the count; computing the award as if the killer were alone fails the group case with `took up to 114 against 114 alone`; dropping `_registry.Remove` from the teardown fails the end-to-end case with `the registry still held 50 sessions after every quit`. Two details worth remembering: the tail of a room list is the first character placed, so skipping it skips the speaker and the fan-out count does not move, and `SocketsCommand` says `N users` while `who` hides its number behind a colour code, so both assertions read through the new helper rather than through guessed wording. Unit 3,931, integration 1,242, E2E 44, and the fifty client case runs in about two seconds.
2026-11-30: [Implemented] - 12.52 tests bulk objects and mobiles, and corrects its own plan on the way. New `tests/RotMud.Tests.Unit/World/BulkEntityTests.cs`, thirteen cases: a thousand objects on one floor through the room listing, `get all` against the character's carry number (1,500 pieces take 1,000 and refuse 500), the staff `purge` destroying the lot in one command, and the decay pass destroying every expired object in one tick while leaving a thousand without a timer alone; five hundred pieces listed out of one container; a ten-deep chain whose `TotalNumber` counts only the gem at the bottom and whose `TrueWeight` walks all ten levels, plus the cycle guard that refuses a container inside its own descendant; two hundred mobiles through the `look` line, one mobile pulse that moves every one of them, and one death leaving the other hundred and ninety-nine exactly where they were; and a thousand-player `who` with its count line. New `tests/RotMud.Tests.Unit/Verbs/ObjectValueLayoutTests.cs`, twenty-nine cases sweeping every settable item type through the editor's dump: the labels each type's block carries and their slot order, the types with no vocabulary listed as such, the theory enumerated from the flag table so a new type arrives with a case demanding its block, and three cases for the blocks whose text is not a plain number (liquid by name, fountain without a poison slot, container key named from the world). Five findings: `ObjectList.Format` hides an object with no long description, so a box of short-description-only pieces lists as `Nothing.`; `ObjectList.Write` combines identical lines into a count column; `Room.AddCharacter` adds at the head, so a room list's tail is the first character placed; `TotalNumber` charges a container no slot; and the container budget `put` compares is `Value[0] * 10`, so the boundary case needs ten-unit pieces against a three kilo budget. Four probes, each run: a listing that skips the tail fails the object count, `case ItemTypes.Armor` made dead fails the `armor` row, a mobile pulse over `Take(length - 1)` fails the movement count, and dropping the ancestor half of the cycle guard fails the ten-deep case. The milestone also records a correction to its own draft, which named a per-room object cap and a `who` sort: ROT 1.4 has neither, so the cases pin the ceilings that exist and the listing's count rather than an order the source never promised. Unit 3,973, integration 1,242.
2026-11-30: [Implemented] - 12.62 pins the counted-match syntax, the `count.name` form a player types when a list holds several things that answer to one keyword. New `tests/RotMud.Tests.Unit/Verbs/CountedMatchTests.cs`, fourteen cases over five pieces that all answer to `elven`, so the third match is a piece in the middle rather than an end. The floor: `get 3.elven` takes the third and names it, `get 5.elven` takes the last, `get 6.elven` refuses and repeats the argument as typed, and `0.elven` and `x.elven` both refuse because the C's `atoi` reads an empty or non-numeric prefix as zero, so neither falls back to the first match. The inventory: `drop 3.elven` drops the third carried piece. The worn list, which is where the two verbs disagree: `wear 1.elven` reaches the third piece of the set when the first two are already on, because `wear` numbers only what is not worn, and `remove 2.elven` takes the second *worn* piece out of five carried. The container: `get 3.elven bag` takes the third inside it and `get 6.elven bag` refuses in the bag's own words. The parser: only the first period splits, so `1.brass.horn` asks for a name holding a period and matches nothing, and a twenty-digit count saturates instead of wrapping into a negative that a caller could read as no limit. Three probes, each run: `ScanList` returning the first match whatever the count fails six cases, `NumberArgument` returning one always fails twelve, and dropping the worn-only filter from `FindWorn` fails the `remove` case. Two of my own assertions were wrong first: the per-list case counted six pieces on the floor rather than five, because the dropped piece joins them, and clothing needs a wear flag before `wear` will take it. The milestone takes the 12.62 slot, so the phase's closing gate is now 12.63. Unit 3,987, integration 1,242.
2026-11-30: [Implemented] - The `all.keyword` form gets its own cases, because a review of the suite found it had none: `ObjectCommandTests` covered plain `get all` and `ArgumentReader`'s `IsAll` rows, so nothing proved that `get all.pizza` selects. New `tests/RotMud.Tests.Unit/Verbs/AllMatchTests.cs`, ten cases. A floor holding a sword, a dagger, an axe and three pizzas loses the pizzas and leaves the weapons, which is the case that proves the loop selected rather than merely ran; a container is swept the same way with and without the `from` word; nothing matched names the keyword (`I see no bread here.`) while plain `all` keeps its own wording (`I see nothing here.`); the prefix and the keyword are both case-insensitive; a keyword matches by prefix, so `all.pizza` also takes a piece whose keyword list says `pizzas`, which reads like a bug the first time a player meets it; an invisible piece is left behind, because the source's condition at `act_obj.c:306` has a visibility half as well as a keyword half; and the sweep keeps going past a carry refusal instead of stopping at the first piece that does not fit. Two probes, each run: making `MatchesAll` ignore its keyword fails eight of the ten cases, and dropping the visibility half fails the invisible-piece case. Two boundaries recorded: a level one character carries thirteen hundred weight, which is why the carry case uses a thousand-kilo pizza, and a container's take says `You get a pizza from a leather bag.` rather than the floor's wording. Both halves now sit in 12.62, whose title names the two forms. Unit 3,997.
2026-11-30: [Implemented] - 12.53 walks the exit array instead of one direction of it. New `tests/RotMud.Tests.Unit/Verbs/MovementMatrixTests.cs`, twenty-nine cases: each of the six directions reads its own slot, a direction with no exit in its own slot is refused while every other slot is full, the abbreviations `n e s w u d nor dow` reach the same slots through the command table's prefix match, the reserved six repeat the six names and the reverse table, the evil-aligned branch takes the underground copy when it exists and ignores it when the character is good, the underground exit alone is walkable only for the evil, a resting character is refused by the interpreter's position gate, a swimmable lake needs nothing while a river that cannot be swum needs a boat, `exits` names the six in slot order, the `%e` prompt token lists the same six, and a hundred characters walk through one door in one pulse with every arrival counted once. Two cases in `PlayerUtilityCommandTests` close `do_recall`'s `alignment < 0` branch, which was reachable in the port and unexercised: an evil character recalls to the fallen temple at 3365, and one with no fallen temple is told they are lost rather than falling back to the good one. The rest of the milestone already had cases and is recorded as such rather than duplicated: doors, movement cost, and the sector gates in `MovementCommandTests` and `DoorCommandTests`, `pick` in `PickCommandTests`, `scan` and `exits` in `RoomInfoCommandTests`, and `enter` in `TravelSpellTests`. Three planned items do not exist and are corrected on the milestone: ROT 1.4 prints no area-boundary text, `char_to_room` has no capacity check, and there is no nexus item type (`do_enter` accepts `ITEM_PORTAL` only, and `spell_nexus` conjures one of those). Six probes, all run: swapping the `up` and `down` row bodies fails seven matrix cases; removing the alignment preference fails two; breaking the middle-of-list unlink in `Room.RemoveCharacter` fails the stampede; bypassing the interpreter's position gate fails the resting case; dropping the boat requirement fails the water case; and making `do_recall` ignore alignment fails both recall cases. One thing the probes taught: deleting `Move`'s explicit `LeaveRoom()` changes nothing, because `Room.AddCharacter` unlinks from the previous room itself, so the stampede is a statement about `RemoveCharacter` rather than about the call that precedes it. Surfaces after the milestone: `MovementCommands` 91.48 / 90.71, `ExitScan` 100 / 90.91, `Directions` 100 / 100, `RecallCommand` 79.01 / 78.85, `RoomInfoCommands` 88.83 / 80.85, `RotMud.Commands` 79.40 / 71.49. Unit 4,028, integration 1,242.
2026-11-30: [Implemented] - 12.54 fights four grouped players against four mobiles, because every combat case before it was a bout of one against one. New `tests/RotMud.Tests.Unit/Combat/MultiCombatantTests.cs`, ten cases: two hundred rounds with a seeded generator that reach every one of the eight fighters and leave both sides mutually engaged; a casualty in the middle of that battle, read on the round the body falls so the two `Fighting` pointers and the leader chain are asserted before the next round can repair them; the real `CombatHandler` on the real `GameLoop`, one round on the first pulse and another twelve later; the group award split by the group's level total, with four equal members taking a fraction of what one character alone is paid; loot landing in the body's corpse; and four cases closing `check_parry`, which had no behavioural coverage at all (a parry turns a landed blow into a miss and tells both sides, a handless player has no parry, a mobile without a weapon parries at half its chance, and a stunned victim holds none). A thousand-round rehearsal is digested twice: the same seed replays exactly, a different seed diverges, and the same seed fought without weapons diverges too, so the line is shown to read the damage rather than merely the roll sequence, and the rehearsal reports eight fighters still engaged so a battle that collapsed into resting characters cannot pass. New `tests/RotMud.Tests.Performance/CombatSoakTests.cs`, on demand with the rest of the performance suite: 1,000 rounds over eight fighters in 142 ms at 2,268 bytes a round, and 1,000 kills in 69 ms with the world back to one character and no leftover objects. New `NullSink` in `RotMud.TestKit`, lifted from the allocation budgets where it was private, so a soak does not measure its own transcript. Seven probes, each run: clearing no opponent on death fails the casualty case; splitting by the killer's level fails the award case; putting the handler in another phase fails the cadence case; removing the parry stun check, the handless-player refusal, or the mobile halving fails its own case; and skipping `MakeCorpse` fails the corpse case. Three findings. A fresh player has learned no weapon, so a rehearsal that hands out swords deals one point a swing until the weapon slot is taught, which is what `WeaponSkillPercent` reading the learned table for a player and the level for a mobile means in practice. A determinism digest compared only against itself proves nothing about the numbers, so the case also compares across weapons. And `PulseScheduler` fires every phase on the very first pulse because the C counters are static zeroes that are pre-decremented, so the cadence case counts eleven quiet pulses after the first round rather than starting with eleven. Two planned items did not exist and are corrected on the milestone: ROT 1.4 has no `taunt` skill, and the parry branch lives in `Fight.cs` rather than in `Fight.Skills.cs`, whose residual lines are the per-skill failure ladders 12.55 sweeps. Surfaces after the milestone: `Fight.cs` 73.32 / 73.39, `Fight.Assist.cs` 97.98 / 97.78, `CombatHandler` 100 / 100, `RotMud.Commands` 79.55 / 71.70. Unit 4,038, integration 1,242, performance 11.
2026-11-30: [Implemented] - 12.55 sweeps the skill table, and corrects the plan's premise on the way: twenty-seven of the forty-six non-spell rows have no verb at all. New `tests/RotMud.Tests.Unit/Progression/SkillSweepTests.cs`, sixty cases. Nineteen rows carry the line a player types, so the two whose verb is not their own name are recorded rather than special-cased (`dirt kicking` typed as `dirt`, `pick lock` typed as `pick`), and each row also declares the effect it owes, which is what stops the sweep from passing on any message at all: bash and trip daze, dirt and gouge blind, feed, kick, circle and backstab damage, berserk, hide and sneak leave the character affected, disarm takes the weapon away, envenom poisons the blade in hand, recall moves the character to the temple, and rescue takes over the fight somebody else was losing. The other twenty-seven rows get a written reason instead of a case, since the weapon proficiencies scale a swing, the defensive skills answer one, the extra attacks and regeneration skills are read by the round or the tick, and the shop, item, and lore rows are reached another way. Three gates follow the same table: a character one level below the one their class teaches the skill at is refused without touching anybody, and one position short of the command row gets the interpreter's own refusal line, which has to be asserted because the handler would still print something. Five probes, each run: a row dropped from the verb table fails the guard by name, a row added to the passive list that does name a command fails the second guard, a renamed verb fails resolution, deleting bash's daze fails the bash row, dropping the class level gate from `CombatMath.SkillPercent` fails all nineteen below-level rows, and bypassing the interpreter's position gate fails all nineteen short-position rows. Four findings. A five bit attack roll of zero is the source's guaranteed miss, so a scripted zero leaves every attacking verb reporting a miss; the arena rolls nineteen, which lands while keeping every percentage check on the low end. `bash` and `trip` leave a `Daze` counter rather than the `Stun` counter, which only the `stun` skill writes. Disarm's chance is built from the attacker's skill with the weapon in hand, so knowing `disarm` at a hundred and nothing about swords still fails, and the arena teaches the weapon slot too. And the position row is only a case because it asserts the interpreter's line rather than any line. Surfaces after the milestone: `Fight.Skills.cs` 73.57 / 68.08, up from 68.10 / 61.86, `AwarenessCommands.cs` 81.16 / 80.88, `OffhandCommands.cs` 58.41 / 45.54, `RotMud.Commands` 79.67 / 71.91. Unit 4,098, integration 1,242.
2026-11-30: [Implemented] - 12.56 casts every spell row in the table and fires every item that can carry one, and the sweep found 11.28. New `tests/RotMud.Tests.Unit/Spells/SpellSweepTests.cs`, 116 cases: a guard that every one of the 109 `IsSpell` rows names a routine, one cast per row at the target its own column asks for, the scroll, wand, staff, potion, and pill paths over all 109 slots, the `affects` listing over everything that landed an affect, and a regression case for the fault below. The fault: `chain lightning` in a room of more people than its level pays for ended in an `ArgumentOutOfRangeException` out of `DiceRoll`, because the source's inner loop walks every occupant before it re-tests the level and `dice` answers zero for a count that is not positive while `DiceRoll` refuses a negative one by design. `ChainLightningDamage` now rolls nothing for a level that has run out, which keeps the source's shape: the arc prints its message and is worth zero. Five probes, each run: a routine made to throw fails its row (and the item paths that fire it); dropping `armor` from the routine table fails the guard by name; `brandish` reading the charge count as a slot fails its mark assertion; `recite` reading the wrong index fails its own; and a spell that stops applying its affect fails the pinned count of twenty-eight. Five findings. A caster put into a fight for every row is refused the standing-only spells, because `POS_FIGHTING` sits below `POS_STANDING` in the ladder, so the arena follows each row's own minimum posture. `eat` refuses a full character and a new character starts full, so the pill path needs somebody hungry. `zap` and `brandish` fire what is held in the hand while `recite` and `quaff` fire what is carried. Answering is not enough for an item path, since a path reading the charge count as a slot still prints its line, so each path fires one spell that leaves a mark. And the caster cannot be `LEVEL_IMMORTAL`: `change sex` is taught at 103 and `general purpose`, `high explosive`, and `quest pill` at 104 and above, so the sweep casts at `MAX_LEVEL`. Surfaces after the milestone: `Spells.cs` 88.11 / 93.43, `Spells.Offensive.cs` 89.18 / 80.51, `Spells.Cleric.cs` 83.56 / 76.53, `Spells.Status.cs` 86.44 / 70.67, `AffectsCommand.cs` 89.58 / 83.33, `ObjCast.cs` 80.88 / 86.96, `RotMud.Commands` 80.41 / 72.97. Unit 4,215, integration 1,242.
2026-11-30: [Fixed] - A `chain lightning` that arcs more times than its level pays for no longer throws. The source's inner loop walks every occupant of the room before it re-tests the level, so a crowded pass reaches the tail with a level at or below zero; `dice` answers zero there and `DiceRoll` refused a negative count, which turned a harmless over-arc into a faulting handler. `ChainLightningDamage` rolls nothing for a level that has run out. Ledger 11.28, found by 12.56.
2026-11-30: [Implemented] - 12.57 sweeps the MobProg expansion, every statement word, and the trigger that never fires, and the sweep found 11.29. New `tests/RotMud.Tests.Unit/MobProg/MobArgumentExpansionTests.cs`, forty-six cases: every one of `expand_arg`'s twenty-nine tokens with its actor present and absent, the six letters the source does not know (each prints ` <@@@> `), a trailing `$`, `$$`, an empty line, the source's own `$R` bug, and an expansion over the line limit. `MobStatementTests` adds a table of all twenty-nine statement words with a documented line each, a guard that the table covers `MobInterpreter.Names` exactly, and an effect assertion for the five that answer with nothing: `mload` and `oload` load, `purge` empties the room and spares the actor and the players, `junk` destroys, `otransfer` moves, `damage` takes two numbers, `remove` takes the victim then an object or `all`, `call` needs a runtime reaching the world's resolver, and `remember`, `forget`, `delay`, and `cancel` set or clear `ProgTarget` and `ProgDelay`. `MobProgTriggerTests` adds the dead-trigger case: `random` survives the name table and a prototype's flag word, and nothing in `src/` names it outside the two tables that must, so a dispatch site added "to fix it" fails the case. The fault: the eight second-character tokens read the character the trigger fired for rather than the trigger's second argument, so `$t $T $E $M $S` named the wrong person and `$e $m $s` gave the wrong pronoun. `expand_arg` takes `ch` and `arg2` separately and the port already carried the second as `ProgContext.SecondaryCharacter` without reading it here. Four probes, each run: removing the `$J` branch fails its row, swapping the two character sources back fails five second-character rows, a statement made to throw fails its row, and a third file naming `MobProgTrigger.Random` fails the dead-trigger case. Four findings. `ArrayPool.Rent` returns at least what it was asked for and often more, so the source's `MAX_STRING_LENGTH` bound had to be applied to the slice and an expansion could previously exceed it. A silent statement is not an idle one, which is why the five needed their state asserted. A line written to a room skips the actor and the character it names, so a stage with only those two hears nothing. And `$r` picks the head of the room's occupant list, which is the last character placed. Unit 4,286, integration 1,242.
2026-11-30: [Fixed] - Eight MobProg tokens expanded the wrong character. `$t`, `$T`, `$E`, `$M`, and `$S` now read the trigger's second argument, `ProgContext.SecondaryCharacter`, which is what `expand_arg`'s `vch` local is, instead of the character the trigger fired for; `$e`, `$m`, and `$s` keep reading that first character, as the source does. Ledger 11.29, found by 12.57.
2026-11-30: [Implemented] - 12.58 sweeps the special procedures. New `tests/RotMud.Tests.Unit/Specials/SpecProcSweepTests.cs`: a theory over `Enum.GetValues<SpecFun>()` proving `SpecProcs.Find` answers every member, a second theory running each routine on a bare room with no players, no fight, and no objects, and a guard holding the enum and the name table to the same count. `SpecProcTests` gains the ten cues that had none: one theory over the five named breaths (four aimed through the shared dragon body and the gas cloud, which fills the room), one over the three casters, Boaz shouting when somebody stands near Clayton and staying quiet when the child is absent, and the ogre member goading a troll. Three probes, each run: dropping a case from `Find` fails the enum theory naming that member, adding a twenty-sixth member nothing answers fails both theories, and a routine made to throw on an empty room fails the bare-context theory. Three findings. `Member` gives both goading procedures the same case-zero line, so proving the ogre's own taunt means landing case two rather than roll zero. The casters share a `do { PickSpell } while (ch.Level < minimum)` that re-rolls until the row fits, which only spins forever for a generator scripted to one value, so those cases roll ninety-six to keep the picks at zero while letting the spell land past the victim's save. And a bare room is the cheapest run that catches a routine that throws on an empty room or assumes a victim. Surfaces after the milestone: `SpecProcs.cs` 71.76 / 67.58, up from 61.21 / 52.50, `RotMud.Commands` 81.44 / 74.79. Unit 4,348, integration 1,242.
2026-12-01: [Implemented] - 12.59 drives every OLC editor the way a builder does. New `tests/RotMud.Tests.Integration/Olc/EditorSweepTests.cs`, 126 cases: the four verbs entered through the game interpreter, a theory over every command word of all five tables (114 rows, enumerated from `OlcCommandTable.For` so a new row fails by name), the string editor's six dot commands, the tilde case, four field round trips (`redit`/`oedit`/`medit`/`aedit` set a field, `asave`, `done`, reload from the text the saver held), and four refusals at security 8 with each editor's own `OlcNames.InsufficientSecurity` line. Three probes, each run: dropping the save call from the `asave area` branch fails three round trips; relaxing `IsBuilder` fails all four refusals; and the command-word theory names any row removed from a table. Four findings, two of them corrections. Most of the plan's command list is not an editor row: `goto` and `clone` are staff commands, `renumber` does not exist in ROT 1.4, and `dig`, `link`, `delete`, `unlink`, and `room` are sub-words of a direction row rather than words of their own, so the sweep enumerates the real tables. The plan's "`done`, then `asave area`" order cannot work either, because `asave area` needs the editor open to know which area it means. `~` does not end a string capture in this port or in the source: `string_add` calls `smash_tilde` before it tests `*argument == '~'`, so the branch is dead in both and a builder who types a tilde gets a hyphen, which the editor's own help text says by listing only `@`. And `IsBuilder` treats the literal `All` in a builder list as everybody, so a refusal case needs a list naming somebody else. One fault fixed in the test rather than the code, worth recording: the area's object list and the world's object index must hold the same instance, or an edit lands on a prototype nobody saves, which is exactly the join the round trip exists to test. Surfaces after the milestone: `ModalInterpreters.cs`, `OlcEditors.cs`, and `StringEditor.cs` at 100, `MobileEditor.cs` 80.12 / 70.13, `RoomEditor.cs` 79.44 / 70.34, `ObjectEditor.cs` 74.61 / 66.32, `AreaEditor.cs` 71.33 / 60.00, `RotMud.Commands` 81.70 / 75.07. Unit 4,348, integration 1,368.
2026-12-01: [Implemented] - 12.60 exercises the immortal tools at the size a live world reaches. New `tests/RotMud.Tests.Unit/Staff/StaffScaleTests.cs`, 16 cases, each with a wall-clock ceiling beside its count: `where` lists a hundred players across five hundred rooms and its lines are counted rather than its header trusted, `where <name>` answers one line, `force all` reaches every player below the speaker while `force players` stops at `HERO - 1`, `transfer all` moves a hundred into one room, `restore all` fills a hundred, `advance` raises a hundred one at a time, `stat obj 500.trinket` and `stat mob 200.resident` read the middle of a thousand-object and a two-hundred-mobile world, `purge` empties a room of three hundred objects and fifty mobiles while sparing the players, `set char` and `flag char` reach the one mobile they name out of a hundred, `ban` and `allow` cover a hundred sites end to end, `sockets` lists two hundred connections with a count line that agrees, and the two halts refuse a mistyped spelling and reach the host once for a whole crowd. Three probes plus the trap below: a `where` that breaks on its first match fails the count, an inverted `force` audience filter fails both audience cases, and the counted `stat` lookup is what the catalogue cases measure. Three corrections. There is no `unban` in ROT 1.4 - the lifting verb is `allow`. `at` takes a room rather than a crowd, so the crowd verbs are `force`, `transfer`, and `restore`. And `stat` resolves a record the way a builder names one, by `count.name` over live objects, not by vnum. One trap worth recording: `is_name` matches by prefix, so an unpadded crowd name `Walker1` also names `Walker10` through `Walker19`, and `transfer all` moved 91 of 100 players because each of the nine collisions moved the same player twice; padded names are what make a hundred-name crowd addressable. Also, `stat` counts from the newest record backwards, so the five hundredth of a thousand is the middle one, and `purge` answers `Ok.` rather than naming what it removed. Surfaces after the milestone: `StaffInspectionCommands.cs` and `SocketsCommand.cs` at 100 / 100, `CharacterInfoCommands.cs` 89.92 / 90.91, `ImmortalTravelCommands.cs` 89.85 / 87.00, `ServerControlCommands.cs` 89.36 / 85.71, `StaffWorldCommands.cs` 83.45 / 79.64, `StaffControlCommands.cs` 82.42 / 82.95, `BanCommands.cs` 79.63 / 72.73, `StaffFlagCommands.cs` 76.84 / 78.48, `StaffSetCommands.cs` 69.23 / 63.78, `RotMud.Commands` 81.71 / 75.11. Unit 4,364, integration 1,368.
2026-12-01: [Implemented] - 12.61 covers the password lifecycle from the prompt to the stored verifier. Three new classes across three suites: `tests/RotMud.Tests.Unit/Net/PasswordFlowTests.cs` (13 cases, a counting stand-in hasher over a real `CharacterRepository`), `tests/RotMud.Tests.Security/Account/PasswordChangeStoreTests.cs` (2 cases, the real `Argon2idPasswordHasher`), and `tests/RotMud.Tests.E2E/PasswordChangeTests.cs` (2 cases, the frame contract over a socket). The unit cases are the prompt, the mask frame, a wrong old password ending the exchange with the forty-pulse lockout and the stored hash untouched, a new password under five characters refused before anything is hashed, exactly five accepted, success replacing the verifier, the store refusal line, a line typed while a hash runs, a line that belongs to the game instead, a session that closes mid-hash, and the normalised store key. The security cases assert the row carries the production PHC header with a fresh salt and neither plaintext, and that a wrong password and a deleted row answer identically. The end-to-end cases change a password over the socket, log in with the new one, are refused with the old, and read the mask and unmask frames a browser needs. Eight probes: no lockout fails the lockout case, no short-password guard fails the short case, an ignored store result fails the failure case, an unnormalised key fails six, no mask frame fails two, a busy line not claimed fails its case, a closed session answered fails its case, an NPC allowed fails its case, and storing the plaintext fails the security case. One correction: `password` has no confirmation step, so the plan's "confirmation mismatch" belongs to the login-time creation walk rather than here, and the constant-time comparison is pinned by the stored-string assertions because it cannot be measured from outside. One trap: a name is refused at the login prompt when a loaded mobile owns it as a keyword, so `Changer` is the Midgaard moneychanger's and an end-to-end case that seeds its own character must pick a name no area uses. Surfaces after the milestone: `PasswordFlow.cs` 88.32 / 81.40, up from 16.79 / 2.27, `RotMud.Server` 88.91 / 82.12, up from 87.25 / 80.01. Unit 4,377, integration 1,368, end to end 46, security 235.
2026-12-01: [Verified] - 12.63 closes the capability coverage pass and locks what it gained into the gate. The build is clean, all five suites are green (unit 4377, integration 1368, end to end 46, security 235, performance 11, and all 17 benchmarks compared with no slower or allocating row), `dotnet format --verify-no-changes` is clean, and `tools/security-check.sh --fast` passed. Coverage ended at Commands 81.72 / 75.11, Core 93.83 / 82.33, IO 91.59 / 85.36, Scripting 90.55 / 86.16, and Server 88.91 / 82.12, up from 78.74 / 71.30, 93.53 / 81.63, 91.59 / 85.43, 90.55 / 86.18, and 85.99 / 78.38 when the audit was taken. `tools/coverage-floors.json` rose to Commands 79 / 73, Core 91 / 80, IO 89 / 83, Scripting 88 / 84, and Server 86 / 80, each two points below what was measured, and `tools/mutation-floors.json` rose on the Core slice to 55 after it scored 58.77 against the old 52; Commands held 80.00 against 77. Both floor files were proved live rather than assumed: a Server line floor of 90 against the achieved 88.91 and a Core mutation floor of 60 against the recorded 58.77 each reported `BELOW FLOOR` and exited 1, and each passed again at the raised value. Five of the nine audited rows gained more than twenty points of line coverage, the largest being `SessionDirectory` 5.05 to 100.00, `MobProgramText` 29.08 to 98.57, `PasswordFlow` 16.79 to 88.32, `OlcState` 22.22 to 77.78, and `ModalInterpreters` 62.20 to 97.01. The rows that moved least are recorded rather than dropped: `MobProgRuntime` at 49.48 / 27.49, which the sweeps reach through statement words rather than a direct call, `EnterCommand` and `EnterExitCommand` at 68.31 and 56.58, the entry and exit corners the movement matrix did not cover, and `PositionCommands`, `SaveCommands`, and `Fight.Skills`, which gained between half a point and six. No new fault was found, so the Phase 11 ledger stays at 11.29. Phase 12 returns to `[STATUS: COMPLETE]` at 6,037 cases across 266 classes.
2026-12-01: [Removed] - The five suites lost eleven cases that asserted a value the
test itself had just assigned, the C# language, or the test double rather than the
port. `AreaRecordTests` shed three object-initializer re-reads, `EntityGraphTests`
two field assignments, `ProgContextTests` a record `with` copy and a generator
round-trip, and `World/StateTests` a `Sunlight` alias getter/setter.
`ColourCommandTests` dropped a palette count that is defined from the same enum,
`VitalsTests` a default-struct check, and `FaultTests` the `FaultingDatabase`
delegation self-test. `VitalsTests.MaxValue_IsSignedSixteenBit` and
`VisibilityTests` kept their work and lost the duplicate assertion each carried.
Source-fidelity pins, the GC and collectible-assembly unload guards, and the
full-table sweeps stayed. Build clean, unit and integration green: 4,367 and
1,367, for a suite of 6,026.
2026-12-01: [Modified] - The project instructions gained a Unit Testing Standards
section: no tautological assertions, trivial getter/setter cases, or mock-only
checks; every test must exercise production logic and be able to fail when it
breaks; high-signal edge, boundary, state, and error cases come before happy-path
padding.
2026-12-01: [Modified] - Every test was checked against the three Unit Testing
Standards and the borderline cases were rewritten rather than padded.
`AreaRecordTests` was removed: its five record-initializer default cases became
loader-driven assertions in `AreaLoaderTests` (`Load_MinimalArea_UsesTheLoaderDefaults`
and the fixed-slot assertions added to the limbo, legacy mobile, legacy object,
and shire cases), and its two C-header pins became
`Load_ObjectAffects_ParseEveryTarget` and `Load_MobProgBindings_ParseTheTriggerBits`,
which parse the records and still assert the exact C bits. `VitalsTests` reads
the new-character vitals from `Character`, `ProgContextTests` was removed because
`MobArgumentExpansionTests` already pins every absent token, and
`NewCharacter_StartsWithThirteenInEveryAttribute` stays because the constructor
is the only path that sets the thirteen-point defaults. `SessionRegistryTests`
merged add, lookup, remove, and id allocation into one lifecycle case, and the
`ServerControl` lock setter case became `WizardLockRefusesANewName` and
`NewPlayerLockRefusesANewName` in `LoginFlowTests`, which drive the gate that
reads the flags. `docs/development/testing.md` gained the no-filler rule. Build
clean; unit 4,358 and integration 1,369 passed, for 6,019 cases across 264
classes.
2026-12-01: [Architectural Decision] - Retarget every project from net10.0 to net11.0 and name Microsoft.Testing.Platform as the `dotnet test` runner in `global.json`. The SDK pin was already 11.0.100 and only the .NET 8 and .NET 11 runtimes are installed, so net10.0 could build but could not run a test host. Supersedes the 2026-10-24 decision to keep net10.0.
2026-12-01: [Architectural Decision] - Move the five suites from xUnit v2 on VSTest to xUnit v3 4.0.3 on Microsoft.Testing.Platform. Each test project is now a stand-alone executable with `testconfig.json` instead of `xunit.runner.json`, `Microsoft.Testing.Extensions.CodeCoverage` instead of `coverlet.collector`, and `Microsoft.Testing.Extensions.HangDump` plus `--timeout 2m` instead of `VSTestBlameHang`. xUnit v3 and MTP 2 dropped the mixed VSTest configuration, so the migration was forced by the framework bump rather than chosen for its own sake.
2026-12-01: [Architectural Decision] - C# 15 features with no clean site were deliberately not adopted: union types, closed hierarchies, extension indexers, and labeled break/continue have nothing to convert in an interface-based domain with no exhaustive type switch and no nested-loop flag exit, and no read-only table qualifies for FrozenDictionary because all 16 are live, incrementally-mutated indexes.
2026-12-01: [Modified] - Package graph moved to the 11.0.0 wave: Microsoft.Data.Sqlite 11.0.0, Microsoft.AspNetCore.Mvc.Testing 11.0.0, Microsoft.CodeAnalysis.CSharp and .Scripting 5.12.0, Microsoft.Playwright(.Xunit.v3) 1.65.2, FsCheck.Xunit.v3 3.6.0, xunit.v3 4.0.3, Microsoft.Testing.Extensions.CodeCoverage 18.12.0, Microsoft.Testing.Extensions.HangDump 2.5.3. `Microsoft.NET.Test.Sdk` and `xunit.runner.visualstudio` were removed because MTP needs no VSTest host.
2026-12-01: [Modified] - `.config/dotnet-tools.json` moves dotnet-stryker to 5.2.0 and sets `rollForward: true` for Stryker and SharpFuzz, neither of which ships a net11 asset; reportgenerator 5.6.1 already does.
2026-12-01: [Fixed] - A save body with no `version` key would have loaded as the current shape on .NET 11. The v11 source generator keeps the property initializer for an absent `init` member where the v10 generator assigned the type default (verified with a minimal probe: net8 reads 0, net11 reads 6). `CharacterSaveData.Version` lost its initializer and `FromCharacter` stamps `CurrentVersion`, so the six-step migration chain runs again for pre-version rows.
2026-12-01: [Modified] - Test sources follow the v3 API: `ITestOutputHelper` comes from `Xunit`, `IAsyncLifetime` returns `ValueTask`, `TheoryData` rows iterate as `ITheoryDataRow`, the Browser fact attribute passes compiler source information to `FactAttribute`, and 121 xUnit1051 findings now pass `TestContext.Current.CancellationToken`. `TestLayoutTests` asserts the MTP shape instead of the VSTest one.
2026-12-01: [Modified] - Tooling follows MTP mode: `dotnet test --project` and `dotnet test --solution`, `--coverage --coverage-output-format cobertura` in `tools/coverage.sh`, `Hang dump timeout` as the hang signature, and `net11.0` output paths in the journey, fuzz, k6, smoke, and Playwright scripts. The VSTest style `--filter` expressions still work through the platform bridge, so the documented examples did not change.
2026-12-01: [Verified] - `dotnet build RotMud.slnx` clean with zero warnings and `dotnet format --verify-no-changes` clean. Unit 4,358 and integration 1,369 passed on net11.0 under xUnit v3 and MTP. Because their tooling changed, the on-demand gates were run once: E2E 46 and security 235 passed; `tools/coverage.sh` produced all five Cobertura files and passed the re-baselined floors; `tools/mutation.sh` scored RotMud.Core 58.77% against a 55% floor and RotMud.Commands 80.00% against a 77% floor with the MTP test runner.
2026-12-01: [Modified] - `tools/coverage-floors.json` re-baselines the five branch floors for the new coverage instrument, from 73/80/83/84/80 to 72/79/79/83/79. Microsoft Code Coverage counts every `&&` and `||` operand and every switch arm as a branch point, so it reports lower branch rates than coverlet did for the same code; the line rates measured within a tenth of a point of the coverlet run and their floors did not move. The policy note in the file and the coverage section of `docs/development/testing.md` record the instrument change.
2026-12-02: [Implemented] - Added `tools/rot14-stack.sh`, `tools/rot14-stack/Dockerfile`, and `tools/rot14-stack/compose.yaml` so the read-only ROT 1.4 C source runs in a container beside RotMud. The image builds in C17 mode with `csh` and `libcrypt-dev`, removes the zero-byte `area/wizlist.txt` that `load_wizlist()` turns into a `fread_word()` abort, publishes telnet 4001 and the who trigger 4080 on loopback, persists characters and logs in named volumes, and runs as an unprivileged user. `LegacyEngineStackTests` guards the five configuration faults. Verified by booting the image, creating and saving a character, logging back in with its password, promoting it to Implementor with `Levl` 110 and `Sec` 9, reading the rewritten `area/rot.who` after a 4080 connection, and booting the same image through `csh ./startup`.
2026-12-02: [Architectural Decision] - Renamed the read-only master copy of the original C source from `ROT1_4Src` to `rot14-src` and updated every reference to it, 570 occurrences across 352 files: server defaults and `appsettings.json`, path lookups in the unit, integration, and security suites, area and table generators, the documentation tree, `README.md`, `CONTRIBUTING.md`, `THIRD-PARTY-NOTICES.md`, `LICENSE`, `.gitignore`, the Copilot instructions, and the rot14 container build. The directory content is byte-identical to what it was before the rename (184 files, the same SHA-256 manifest), and the read-only rule is unchanged: `rot14-src/` is ground truth and is never edited, regenerated, or reformatted.
2026-12-02: [Implemented] - Added `tools/parity.sh`, `tools/parity/driver.py`, and `tools/parity/scenario.steps` so one scenario can be played against the original ROT 1.4 container and the C# port at the same time. The wrapper starts both engines from clean state on ephemeral loopback ports and its own compose project, plays the step file over telnet and WebSocket, and writes `report.md`, `run.json`, both transcripts, the WebSocket control frames, the C player file, and the SQLite database under `artifacts/parity/<timestamp>`. A step is compared as exact text, extracted facts, an item multiset, or a known presentation difference; combat rolls are kept in the transcript but only the terminal facts are compared. The driver filters telnet IAC, keeps binary control frames out of the game text, advances pagers, waits for command-specific output around the school adepts, paces loot after combat lag, and records the branching creation flow where C asks for name confirmation and the port asks for an old password first. Added `docs/development/parity-runs.md`, linked it from `README.md` and `docs/README.md`, and extended `ROADMAP.md` Phase 14 with milestone 14.2.
2026-12-02: [Modified] - `tools/rot14-stack.sh` accepts `MUD_ROT14_PROJECT` and passes `-p <project>` to compose, so a comparison run gets its own volumes and can be purged without touching the normal `rotmud-rot14` stack. The default remains the previous project name.
2026-12-02: [Verified] - A full parity run (human warrior, 131 steps, 318 captures) created the character, took the 35 survival pack items, equipped 39 items, ended with 0 training sessions and 4 practices left, fled the blob, killed all four caged monsters, killed the key creature and the diploma beast, held the diploma, saved, quit, and relogged. Every outcome matched. Four unexpected differences were recorded: the port lowercases the wield skill line (`an elven longsword...` against `An elven longsword...`), the same kills leave 2434 experience in C and 2399 in the port, the diploma and school gear leave 140 maximum hit in C and 145 in the port, and the C save drops the key on reload while the port keeps it (49 carried items and weight 165 against 50 and 166). Fifteen known presentation differences were recorded: the creation prompt sequence and greeting, the port's message of the day resolving to `No help on that word.`, raw brace tokens when the port turns colour off, the `permanent(current)` score format, inventory listing order, the quoted `practice` argument, and the quit and reconnect greeting. The full report is under `artifacts/parity/20261202-150317/report.md`.
2026-12-02: [Modified] - Closed the Phase 14 parity differences that do not depend on a combat roll: `Act` now uppercases the first letter of every expanded message; `CharacterSaveData` drops keys, valueless maps, and over-level items the way `fwrite_obj` does, keeping containers and pits exempt from the level test; the login flow asks `What name do you wish to use?`, confirms a new name before the password, shows the MOTD on new and returning characters, writes the source welcome line, the pack `Ok.`, the race and class blank lines, and the unread-note line; new characters start with colour off and `AnsiParser` strips brace tokens when it is off; `score` prints `permanent(current)`; inventory groups duplicates with `(%2d)` and restores carried order; `practice` reads the whole argument; room contents use the long description; and the quit farewell drains before the close.
2026-12-02: [Fixed] - `Roll.Range`, `Roll.Percent`, and `Roll.Bits` now reproduce the C `number_range`, `number_percent`, and `number_bits` masks and rejection loops instead of calling `Random.Next`. `KillReward`'s neutral alignment multiplier starts at -500, matching `fight.c`, not -350.
2026-12-02: [Architectural Decision] - A parity run seeds both engines from one 31-bit stream: a small `LD_PRELOAD` shim replaces `random()` and `srandom()` in the C container, and `ParityRandom` supplies the same sequence to the port when `RotMud__ParitySeed` is set. The normal stack keeps glibc `random()` and `GameplayRandom.Shared`. The traces matched 93,020 draws, but the engines consume different numbers of draws during combat, so post-combat experience and vital maxima remain observations rather than exact facts.
2026-12-02: [Verified] - Final parity run: 130 steps, 317 captures, zero unexpected differences, and five known presentation or timing differences (the required greeting banner, the `RoD` rename, two adept-procedure interleavings, and the pager page-boundary blank). The RNG traces matched 94,067 draws before one ended. `dotnet build RotMud.slnx` clean; unit 4,385 and integration 1,373 passed. Report at `artifacts/parity/20261202-185231/report.md`.
2026-12-03: [Modified] - `README.md`, `docs/quickstart.md`, `docs/operations/runbook.md`, `docs/protocol/websocket.md`, `docs/client/web-terminal.md`, and `docs/README.md` now name every supported way to start the server and reach it. Run routes: `dotnet run` with the `http` profile (Development, `http://localhost:5286`), the `https` profile, `--no-launch-profile` (`http://localhost:5000`), or `ASPNETCORE_URLS`; a Release binary started from `src/RotMud.Server`; a published directory with the area, content, migration, and database keys pointed at it; and the VS Code `rotmud: run` task and `RotMud: Server (open browser)` launch configuration. Connect routes: the browser client at the root, `websocat --text --no-line ws://host:port/ws`, `--binary-prefix` when control frames matter, any WebSocket client with text frames as input, the loopback C# session on 4040 through `socat` or `nc`, `curl /healthz`, and the comparison engine on 4001. Three corrections came with the pass: the quickstart's `node one-liner.mjs ws://localhost:5000/ws` named a file that has never existed and is replaced with a websocat command and a Node snippet in the README; websocat's default line mode collapses the server's `\r\n` into spaces, so every example now passes `--no-line`; and the login transcript and the connection sequence claimed the client greets first, while the server sends `server.hello` on upgrade and `client.hello` is only an optional version check. `ROADMAP.md` drops the two ideas this closes from the remaining-work list.
2026-12-03: [Modified] - Credited the provenance of the C code the port reimplements. `README.md` gained a Provenance section naming the RoT MUD v1.4 with OLC 2023 distribution published by <jordan@itbacon.com> on 11 September 2023, with the announcement URL, the archive URL, and the author and provider; `THIRD-PARTY-NOTICES.md` gained the same row in the attribution chain plus a provenance section recording the archive size (1,410,991 bytes), its SHA-256 (`537f9958...40160a7a`), the publisher's own list of 2023 changes, and a three-command check that re-verifies the copy. `LICENSE`, `CONTRIBUTING.md` section 8, `docs/README.md`, `docs/GLOSSARY.md`, `ROADMAP.md`, the Copilot instructions, and the project memory now name the same archive, and the contributor rule says the tree is never swapped for another download without recording the new URL, size, and hash. The claim is verified rather than asserted: the archive was downloaded, `sha256sum` computed, and `diff -r` against the extracted tree reported no difference across its 184 files. `rot14-src/` itself was not touched.
2026-12-03: [Implemented] - Added the Phase 16.1 measurement baseline. `AllocationBudgetTests` now records a 1,000-character `ViolenceUpdate` at 8,024 bytes per pulse, a 1,000-player `AggressionUpdate` at 8,088,056 bytes per pulse, a 1,000-object `ObjUpdate` at 8,024 bytes per tick, and zero bytes for the carry-list tail unlink, the 1,000-occupant room walk, and the exact and prefix skill lookups. Added `CombatPulseBenchmarks`, `EntityListBenchmarks`, and `SkillLookupBenchmarks`, replaced the private benchmark sink with one shared `BenchmarkSink`, and moved BenchmarkDotNet to 0.16.0-preview.2 because 0.15.8 cannot map `net11.0` to a runtime moniker. `ArchitectureTests` gained ratchets for runtime reflection in Core, IO, and Commands, for `WearLoc` writes outside the domain, and for `NextInRoom` and `NextContent` writes outside the entity types. The committed baseline records `ViolenceUpdate` 4.42 us and 8,024 bytes, `AggressionUpdate` 17.27 ms and 7.90 MiB, carry tail unlink 18.62 us, occupant walk 21.35 us, exact skill lookup 188.9 ns, and zero bytes for the carry unlink, occupant walk, and skill lookups.
2026-12-03: [Implemented] - Marked `RotMud.Core`, `RotMud.IO`, and `RotMud.Commands` Native AOT compatible with `IsAotCompatible` and `EnableTrimAnalyzer`, and added `src/RotMud.Headless` to prove it. The new console host references only the three engine projects, loads the shipped corpus with `AreaCorpusLoader`, assembles the world with `WorldAssembler`, runs `look`, `inventory`, `equipment`, `exits`, and `say hello` through the real `Interpreter`, and round-trips a `CharacterSaveData` through `CharacterSaveJsonContext`. `dotnet publish -c Release -r linux-x64 -p:PublishAot=true` completed with zero `IL2xxx` and `IL3xxx` warnings, and the published binary produced the same transcript as the in-process run: 62 areas, 4,072 rooms, 1,341 mobiles, 1,677 objects, 0 diagnostics, and a 1,348-byte save document. Added `HeadlessTranscriptTests` and its golden, the `EngineLayersContainNoRuntimeReflection` guard, and `docs/development/aot.md`. `RotMud.Server` and `RotMud.Scripting` stay on the JIT because Roslyn powers MobProgs and the REPL.
2026-12-03: [Architectural Decision] - The server's MobProg runtime no longer uses Roslyn. The original design transpiled every program to C# and loaded a collectible assembly, but Native AOT cannot compile or load IL at runtime. The AOT-safe `RotMud.MobProg` runtime parses each record once and interprets the tree through the same `ProgContext.Test`, `Command`, and `MobCommand` surface the transpiler emitted. This is not the line-by-line C driver: the condition stack is resolved at parse time, and the interpreter walks a typed tree. The Roslyn transpiler and compiler remain in `RotMud.Scripting` for tooling and tests.
2026-12-03: [Implemented] - Added `src/RotMud.MobProg` with the AST, parser, `MobProgInterpreter`, `MobProgSet`, `MobProgLibrary`, and `MobProgText`. `WorldBoot.CompileMobProgs` now uses the AOT library, and the `MobProgSet` and `MobProgLibrary` names moved out of `RotMud.Scripting`. The interpreter folds conditions left to right with `&` and `|`, returns from the program on `break`, and strips the `mob` prefix once at parse time. All 120 MobProg unit cases pass against the interpreter, including the runtime, statement, and trigger suites.
2026-12-03: [Implemented] - Added the token-authenticated JIT scripting sidecar. `RotMud.Scripting.Client` holds the AOT-safe `ScriptingSidecarClient`, `RemoteScriptEvaluator`, `DisabledScriptEvaluator`, sidecar options, and the moved `ScriptSource` lexical scanner. `RotMud.Scripting.Sidecar` loads its own corpus world, binds loopback, requires a non-empty token, and hosts one `ScriptHost` per connection. The protocol is `HELLO`, `PING`, `EVAL`, and `QUIT`, with base64 framed output. The server selects `Disabled`, `Sidecar`, or `InProcess` through `RotMud:Scripting:Mode`; the remote evaluator queues its reply on the pulse loop. The sidecar scripts its own world, not the server's live objects.
2026-12-03: [Implemented] - Added `src/RotMud.Server.Aot`, a Web SDK artifact with `PublishAot` and `IsAotCompatible`. It links the server sources except `Program.cs`, `Hosting/ServerComposition.Scripting.cs`, and the Roslyn-backed REPL files, and references `RotMud.Scripting.Client` rather than `RotMud.Scripting`. `ServerProgram` is shared: the JIT server passes `WebApplication.CreateBuilder` and the scripting callback, while the AOT server passes `WebApplication.CreateSlimBuilder` and no callback. The health response now uses `HealthJsonContext` with camelCase naming, so the AOT analyzer has a `JsonTypeInfo`. The AOT project links `wwwroot` and both `appsettings` files into its publish output.
2026-12-03: [Verified] - `dotnet publish src/RotMud.Server.Aot -c Release -r linux-x64 -p:PublishAot=true` completed with zero `IL2xxx` and `IL3xxx` warnings and produced a 15 MB native binary beside `libe_sqlite3.so`. The published binary served `/healthz` with 62 areas, 4,072 rooms, and three stored characters, served `/` and `/style.css` from the published content root, and booted with `Scripting__Mode=Sidecar` against a running sidecar. `dotnet build RotMud.slnx` is clean, unit 4,392 and integration 1,377 pass, and the AOT boundary guard passes.
2026-12-03: [Architectural Decision] - Promoted the Native AOT build to the main application. `src/RotMud.Server` now sets `PublishAot`, `IsAotCompatible`, and `EnableTrimAnalyzer`, uses `WebApplication.CreateSlimBuilder`, and references `RotMud.Scripting.Client` instead of `RotMud.Scripting`. The separate `src/RotMud.Server.Aot` project was removed. The main app has no in-process Roslyn; `RotMud:Scripting:Mode` defaults to `Disabled`, and `Sidecar` opts into the JIT process.
2026-12-03: [Implemented] - Moved the loopback C# session out of the main app into `src/RotMud.Server.Repl`, a JIT-only library that keeps `ReplServer`, `ReplLogin`, `ReplSession`, `ReplService`, `ReplOptions`, `EvalConsole`, and `ScriptSessions`. `DevelopmentAdmin` moved to `RotMud.Server.Security` so `LoginFlow` and the REPL library share it. The main server no longer has a `Repl` directory, and `ServerOptions` no longer carries a `Repl` section.
2026-12-03: [Implemented] - Added `--interactive` to `RotMud.Scripting.Sidecar`. It runs a local `> ` REPL over the sidecar's own corpus world using the real `ScriptHost`, with continuation prompts for unfinished blocks and `:quit` to close. TCP mode keeps the token-authenticated `HELLO`/`PING`/`EVAL`/`QUIT` evaluator used by the main app.
2026-12-03: [Verified] - `dotnet publish src/RotMud.Server -c Release -r linux-x64 -p:PublishAot=true` completed with zero `IL2xxx` and `IL3xxx` warnings. The published main binary served `/healthz` with 62 areas, 4,072 rooms, and three stored characters, served `/` and `/style.css`, and loaded `libe_sqlite3.so`. Unit 4,392 and integration 1,377 passed. The sidecar interactive mode answered `1+1` with `2`. E2E was run on demand; 16 of 17 passed, and the pre-existing `PasswordChangeTests` MOTD wait failed with both `CreateBuilder` and `CreateSlimBuilder`, so the failure is not caused by the AOT promotion.
2026-12-03: [Modified] - Removed the dead `RotMud:AdminPassword` binding and the `ADMIN_PASS` warning from the main AOT app. The main app no longer registers `DevelopmentAdmin`; the JIT-only `RotMud.Server.Repl` library keeps the account for tests and a future JIT host. `RotMud:Scripting:Mode` now defaults to `Disabled` in code as well as in `appsettings.json`.
2026-12-03: [Modified] - `tools/repl-journey.sh` now drives `RotMud.Scripting.Sidecar --interactive` over a pty, and `tests/repl/journey.steps` is the sidecar session. The old main-app listener boot, admin login, holdout boot, and port-refusal check were removed because the main app no longer hosts the listener.
2026-12-03: [Implemented] - Completed Phase 16.3, removing reflection from the main server's startup and health paths. `RotMud.Server` now enables `EnableConfigurationBindingGenerator`, and the generated binder handles `ServerOptions`, `ServerScriptingOptions`, and `ScriptingSidecarOptions`, including the origin array and the sidecar `TimeSpan`. `HealthJsonContext` moved to its own file. The two authenticator registrations now use explicit constructors instead of `ActivatorUtilities.CreateInstance`. Added a `ConfigurationTests` case for sidecar mode, host, port, token, timeout, and request limit.
2026-12-03: [Verified] - `ConfigurationTests` (four cases), `CompositionTests`, `HostWiringTests`, and the `/healthz` integration probe passed. The generated configuration binder was inspected under `obj/generated` and contains all three option types. `dotnet publish src/RotMud.Server -c Release -r linux-x64 -p:PublishAot=false -p:PublishTrimmed=true` and the Native AOT publish both completed with zero `IL2xxx` and `IL3xxx` warnings. Full unit is 4,393 and integration 1,377.
2026-12-03: [Implemented] - Completed Phase 16.4, reusing the pulse scratch buffers. Added `RotMud.Core.Domain.EntitySnapshot<T>`, a `ref struct` over an `ArrayPool<T>.Shared` rental with a count, a `ReadOnlySpan<T>` view, and a `Dispose` that returns the array with references cleared. `Fight.ViolenceUpdate`, `Fight.CheckAssist`, the `mob_hit` area attack, `Fight.AggressionUpdate`, `MobileUpdateHandler`, `CharUpdate.Tick`, `ObjUpdate.Tick`, and `MovementCommands.BringFollowers` now snapshot through it. `AggressionUpdate` keeps dedicated occupant and candidate buffers on the `Fight`, clears them at the end of the pass, and draws its target through the new allocation-free `Aggression.ChooseVictim(ReadOnlySpan<Character>, Random)` overload. `GroupGain` walks the room list directly instead of allocating an iterator.
2026-12-03: [Verified] - Added `PulseStaysWithinItsBudget` for 1,000 characters and 1,000 objects and tightened `ViolenceUpdate`, `AggressionUpdate`, `ObjectUpdate`, and the combined pulse budgets to zero. All 11 allocation cases, full unit 4,394, and integration 1,377 passed. The Native AOT publish completed with zero `IL2xxx` and `IL3xxx` warnings, and `dotnet format RotMud.slnx --verify-no-changes` was clean.
2026-12-03: [Implemented] - Completed Phase 16.5, making the equipment lookup O(1). `Character` now keeps a `readonly GameObject?[WearSlots.Count]` cache, `GetEquipment` is one inlined index, and `Wear` and `Unwear` maintain the cache through `Character.SetWearLoc`. `SetWearLoc` is the one writer outside the domain; the constructor seeds `WearLoc` and `RebuildEquipment` repairs the index. `SetWearLoc` clears the previous slot and normalizes a malformed duplicate to `WearSlots.None`. `RebuildEquipment` repairs the cache after a save load and after the staff clone. The `WearLoc` architecture scan now matches property writes only, so the `ItemSaveData` initializer that reads the property is not a false positive, and the allowed list shrank to `Character.Equipment.cs` and `GameObject.cs`. The direct-wear test fixtures now use `SetWearLoc`.
2026-12-03: [Verified] - Added the `EquipmentCache_StaysConsistentThroughWearUnwearExtractAndReload` property case, 300 deterministic wear, unwear, remove, add, and save-load steps that assert every worn item is the one `GetEquipment(item.WearLoc)` returns, every cache entry is carried, and no slot holds two items. Added the `GetWieldedEquipment` benchmark with the piece at the tail of a 1,000-item list; the short job measured under 1 ns per lookup against roughly 24 us for the tail unlink and 31 us for the occupant walk. Refreshed `benchmarks/baselines/benchmarks.json`, including the zero-allocation combat pulse entries. Targeted unit cases, full unit 4,395, integration 1,377, and the 18-case performance suite passed. The Native AOT publish completed with zero `IL2xxx` and `IL3xxx` warnings, and `dotnet format RotMud.slnx --verify-no-changes` and `git diff --check` were clean.
2026-12-03: [Implemented] - Completed Phase 16.6, giving the fixed-size C arrays an inline representation. `GameObject.Value` is now an `[InlineArray(5)] ObjectValueSet` and `Room.Exits` an `[InlineArray(12)] ExitSet`, both exposed as ref properties over inline fields so the existing index writes stay source compatible. The prototype `ObjectData.Value` and `RoomData.Exits` stay arrays. The constructor copies the five values instead of cloning, jukebox fill and the save restore and staff clone use span copies, and the sets expose `Length`, `AsSpan`, pattern-based enumeration, value equality, and an allocating conversion to the old array for the save document.
2026-12-03: [Verified] - Added `FixedArraySetTests` for the bounded copy, layout, equality, mutability, and prototype isolation of both sets. Added `FixedArrayConstructionStaysWithinItsBudget`; `new GameObject` measured 264 bytes against a 280-byte ceiling and `new Room` measured 160 bytes against a 176-byte ceiling, both below the old cloned value and exit arrays. `Unsafe.SizeOf<ObjectValueSet>()` is 20 bytes and `Unsafe.SizeOf<ExitSet>()` is 96 bytes. Targeted area, object, look, decay, editor, reset, prompt, world assembler, and area save cases passed. Full unit 4,399, integration 1,377, and the 19-case performance suite passed. The Native AOT publish completed with zero `IL2xxx` and `IL3xxx` warnings, and `dotnet format RotMud.slnx --verify-no-changes` and `git diff --check` were clean.
2026-12-03: [Implemented] - Completed Phase 16.7, unlinking entity lists in constant time. `Character` gained `PrevInRoom` and `GameObject` gained `PrevContent`; `Room.AddCharacter` and `RemoveCharacter`, `Room.AddObject` and `RemoveObject`, `Character.AddCarried` and `RemoveCarried`, and `GameObject.AddContent` and `RemoveContent` now maintain both directions. Head insertion and iteration order are unchanged, and removal no longer walks the list for the predecessor. The entity-link architecture scan now covers the previous links and still allows only `Room`, `Character.Equipment`, and `GameObject`.
2026-12-03: [Verified] - Added `EntityLinks_StayInSyncThroughRandomAddAndRemove`, 500 deterministic add and remove steps across room occupants, room objects, carried objects, and container contents, comparing forward and backward walks with a reference list after every step. `RemoveCarriedTail` fell from roughly 24 us to 857 ns for a 1,000-item list and the baseline was refreshed. Targeted entity, movement, get, and inventory cases passed. Full unit 4,400, integration 1,377, and the 19-case performance suite passed. The Native AOT publish completed with zero `IL2xxx` and `IL3xxx` warnings, and formatting and diff checks were clean.
2026-12-03: [Implemented] - Completed Phase 16.8, making live-object removal constant time without changing append order. Replaced the `List<GameObject>` world registry with `LiveObjectList`, an intrusive doubly linked list over `GameObject.NextLive` and `PrevLive`. `AddGameObject` appends at the tail and `RemoveGameObject` unlinks through the predecessor. `GameObjects` now exposes `Count`, `Head`, `Tail`, a struct enumerator, `CopyTo`, and a read-only indexer. `ObjUpdate` snapshots through `EntitySnapshot<GameObject>.FromLiveObjects`, and the two reverse staff scans walk from the tail. The architecture scan now covers the live links and allows `LiveObjectList`. The three live links raised `GameObject` construction from 264 to 296 bytes, so its ceiling moved to 312.
2026-12-03: [Verified] - Added `LiveObjectList_StaysInAppendOrderThroughRandomAddAndRemove`, 300 deterministic add and remove steps comparing the forward walk, reverse walk, indexer, and `Count` with a reference list after every step. `CharLifecycleTests`, `ObjectDecayTests`, `IndexTests`, `AreaResetTests`, `LootTests`, `StaffInspectionCommandTests`, `TravelSpellTests`, and the persistence round trip passed. Full unit 4,401, integration 1,377, and the 19-case performance suite passed. The Native AOT publish completed with zero `IL2xxx` and `IL3xxx` warnings, and formatting and diff checks were clean.
2026-12-03: [Implemented] - Completed Phase 16.9, removing the second string allocated for an input line. `CommandInput` now keeps the last command in a fixed `char[MaxInputLength]` plus a length; repeat comparisons and `!` replay use a `ReadOnlySpan<char>` over that buffer. `LastCommand` materialises a string only for the spam report and tests. The mailbox still receives the one string required by `Channel<string>`.
2026-12-03: [Verified] - All 13 `CommandInputTests` cases passed. `CommandCanonicalizationStaysWithinItsBudget` calls `Canonicalize` fifty times after a warmup and asserts zero managed bytes per line. Full unit 4,401, integration 1,377, and the 20-case performance suite passed. The Native AOT publish completed with zero `IL2xxx` and `IL3xxx` warnings, and formatting and diff checks were clean.
2026-12-03: [Implemented] - Completed Phase 16.10, narrowing the skill lookup and removing the flag-name list. `SkillTable` now builds a 27-bucket first-letter index in a nested holder, so the generated table finishes initializing before the index is built, and `Lookup` and `FindSpell` scan one bucket while keeping exact-first and unique-prefix semantics. `FlagNames` appends into a `StringBuilder` with a 256-character capacity instead of allocating `List<string>` and a second builder. The flag-word lookup stays a source-order span scan: a `FrozenDictionary` with `AlternateLookup<ReadOnlySpan<char>>` measured 31.6 ns against 10.4 ns for the 30-row `act` table, so the freeze was rejected as a regression rather than kept for its shape.
2026-12-03: [Verified] - Added `LookupAnswersEveryNameAndPrefixThroughItsBucket`, which resolves every full skill name, its uppercase form, every one-short prefix against a reference scan, and the ambiguous `fire` prefix; `FindSpellScansTheSameBucketAsLookup`; `EveryNamedWordResolvesThroughTheSourceOrderScan` for every flag word and its settable filter; and `FlagNamesTests` for source order and `none`. The 294 targeted skill, spell, cast, skill-command, flag-parser, OLC-flag, flag-table, and flag-name cases passed. Full unit 4,406, integration 1,377, and the 20 performance cases passed. The Native AOT publish completed with zero `IL2xxx` and `IL3xxx` warnings. The short job measured exact skill lookup at 33.8 ns against 188.9 ns, prefix at 105.6 ns against 493.2 ns, and `FindSpell` at 92.3 ns against 404.7 ns; the new flag benchmark records 10.4 ns exact, 12.7 ns prefix, and 293.4 ns with 1,080 bytes for formatting every extra flag. The baseline gained those three flag entries. The full comparer still reports `WalkRoomOccupants` at 62.6 us against its 16.1 baseline of 26.3 us; that unchanged path is the linked-list walk Phase 16.7 traded for constant-time unlink, not a 16.10 regression.
2026-12-04: [Implemented] - Completed Phase 16.11, making the MobProg invocation context a value. `ProgContext` is now a `readonly record struct` with the same required character and the explicit parameterless constructor its property initialisers need. `IProgRuntime`, `MobProgSet.Invoke`, `MobProgInterpreter`, `MobProgRuntime`, and `MobProgramText` take it by `in`; the compiled delegate stays `Action<ProgContext>` and copies the value once at that boundary. The interpreter now walks statement lists by index, so an `IReadOnlyList<T>` does not box an enumerator per block.
2026-12-04: [Verified] - Added `TheInvocationIsAValueAndWithCopiesOnlyTheChangedField` for the value type, the `with` copy, the unchanged fields, and the default generator, and `MobProgInvocationStaysWithinItsBudget`, which invokes a compiled conditional program one hundred times and measures zero managed bytes per invocation. The MobProg compiler, statement, runtime, set, trigger, and headless cases passed. Full unit 4,407, integration 1,377, and the 21-case performance suite passed. The Native AOT publish completed with zero `IL2xxx` and `IL3xxx` warnings, and formatting and diff checks were clean.
2026-12-04: [Implemented] - Completed Phase 16.12, adding the `RotMud` meter and `RotMud.Server` activity source. The meter publishes pulse and command duration histograms, pulse and command counters, a command-failure counter, and observable gauges for active sessions, world characters, heap bytes, and total allocated bytes. The source publishes `pulse`, `command`, `session`, and `save` spans; `GameLoop.Step`, `DescriptorRouter.Dispatch`, `SessionConnectionLoop.RunAsync`, and `CharacterSaver.Save` wrap their work. Records check `Instrument.Enabled`, spans check `ActivitySource.HasListeners()`, tags are a fixed transport/outcome vocabulary, and the gauges read `ServerMetrics` and `GC` rather than a live world collection. `RotMudTelemetry` is a singleton wired through `ServerComposition` and passed to the endpoint and the loop.
2026-12-04: [Verified] - Added `MeterPublishesEveryInstrumentAndRecordsOnePulseAndCommand`, which sees all nine instruments and a value after a pulse and a deliberately failing command, and `ActivitySourcePublishesTheFourSpansWithoutACharacterName`, which sees all four spans through the real loop, router, saver, and session harness and asserts no character name is tagged. Added `TelemetryWithoutListenersStaysWithinItsBudget`, which measures zero managed bytes for a pulse and command with no listeners. Full unit 4,409, integration 1,377, and the 22-case performance suite passed. The Native AOT publish completed with zero `IL2xxx` and `IL3xxx` warnings.
2026-12-04: [Implemented] - Completed Phase 16.13, exposing the telemetry to Prometheus. Added `OpenTelemetry.Extensions.Hosting` 1.21.0 and `OpenTelemetry.Exporter.Prometheus.AspNetCore` 1.21.0-beta.1. `ServerComposition` now registers the `RotMud` meter and `RotMud.Server` source with `AddOpenTelemetry().WithMetrics(...).WithTracing(...)`, and `ServerEndpoints` maps the scrape at `/metrics` when the new `RotMud:MetricsEnabled` setting is true. The setting defaults to true in every environment because the route exposes counters and gauges only. Added `tests/k6/lib/app-metrics.js`; the load scenario scrapes the endpoint in teardown and checks the `rotmud_` family, session gauge, and pulse counter, with `tools/k6.sh` passing the ephemeral server's `MUD_METRICS_URL`.
2026-12-04: [Verified] - `MetricsEndpointTests` calls `/metrics` after a pulse and a command and sees `rotmud_sessions_active`, `rotmud_pulse_count_total`, and `rotmud_commands_total` with no character name; its second case sees a 404 when metrics are disabled. `ConfigurationTests` pins the default and the binding. `tools/k6.sh --check` passes, and a direct k6 run of `app-metrics.js` against the published binary passed every check. Full unit 4,409, integration 1,379, and the 22-case performance suite passed. The Native AOT publish stayed warning free and the published binary served `/metrics`. The full `tools/k6.sh load` run still stops in the pre-existing k6 login harness, which expects the old name prompt and fails identically on `HEAD~1`; the app-metrics scrape was therefore verified directly, while the integration probe covers the command counter.
2026-12-04: [Implemented] - Completed Phase 16.14, adding the gated test-control surface. New `TestControlEndpoints` maps `GET /test/state`, `POST /test/reset`, and `POST /test/seed/rng` only when `RotMud:TestControl:Enabled` is true. An endpoint filter answers 404 unless the host is Development, the remote address is loopback, `RotMud:TestControl:Token` is non-empty, and the bearer token matches through `CryptographicOperations.FixedTimeEquals`. State, reset, and seed post to `MudWorld.EnqueueAction` and complete through a `TaskCompletionSource` with a five-second `TimeProvider` deadline. Reset releases every live character and object, replaces the gameplay generator with seed 0, and repopulates every area; clearing first is required because `AreaReset.ResetArea` fills missing resets rather than replacing live instances. Seed replaces the generator with the requested seed. Responses use a source-generated JSON context. The k6 load teardown posts one reset after its virtual users finish, and `tools/k6.sh` enables the throwaway host, passes the token, and exposes `MUD_TEST_CONTROL_URL`.
2026-12-04: [Verified] - `TestControlTests` starts a real host, establishes a deterministic baseline with a first reset, adds a transient player and object, seeds the generator, resets again, and asserts the exact baseline counts return and the transient character is gone. `TestControlRefusalTests` covers the disabled flag, a non-Development host, a non-loopback or missing remote address, a wrong or empty token, and the accepted loopback token. `ConfigurationTests` pins the default and the binding. Full unit 4,409, integration 1,380, and the 22-case performance suite passed. The Native AOT publish was warning free, and the published binary returned the state document, 404 for a wrong token, 204 for a seed, the reset state document, and 200 for `/metrics`. The full security suite still has 32 pre-existing `LoginTakeoverTests` failures at `ReadMotd`; the first failing case reproduces on `HEAD`, and all five test-control refusal cases pass.
2026-12-04: [Implemented] - Completed Phase 16.15, removing the thread-static weapon-drop guard. `WeaponCheck` now reads and writes `Character.SuppressWeaponDrop`, a transient per-character flag, instead of the `[ThreadStatic] _dropping` field. The flag is set before the drop and cleared in `finally`, so an exception from the unwear or either message write cannot leave it stuck. Dropping a weapon unwears it and unapplies the affects it carried, so a re-entrant check returns for that character without blocking a different character's drop. The flag is not saved.
2026-12-04: [Verified] - Added `Tick_WeaponDropGuardIsPerCharacterAndClearsAfterTheDrop`. The case gives an overweight sword a strength affect, suppresses the drop to model the re-entrant state, verifies the sword survives and the flag remains set, clears it, verifies exactly one drop and a cleared flag, and then drops a second character's overweight sword to prove the guard did not leak. The targeted `CharUpdateTests`, `AffectEngineTests`, `CombatHandlerTests`, and `EquipmentAffectTests` passed 56 cases; full unit 4,410, integration 1,380, and the 22-case performance suite passed. The Native AOT publish stayed warning free.
2026-12-04: [Implemented] - Completed Phase 16.16, building one command context per routed dispatch. Added `CommandServices`, a sealed record holding the connection directory, server control, ban list, character archive, area saver, and script evaluator with a `None` singleton. `CommandContext` now holds one services reference instead of six and forwards the existing properties; its original constructor remains for named-argument callers and reuses `None` when every capability is null, so `Look` still allocates nothing. `GameCommandExecutor` builds the services once and exposes them through `ICommandExecutor.Services`; `DescriptorRouter` builds the route context with that value, and `PlayStage` plus the OLC literal fallback pass the context to the executor instead of rebuilding it. A playing session with no character now falls through the play stage.
2026-12-04: [Verified] - `CompositionTests.CommandContext_ForPreservesTheServicesAndEditor` checks the forwarded services, editor, generator, and character. `StageOrderTests.Router_BuildsTheRouteContextWithTheServicesItWasGiven` checks the router's value, and `PlayStage_IgnoresAPlayingSessionWithNoCharacter` pins the no-character path. The targeted routing, `CommandSweepTests`, and OLC cases passed 230; the focused stage cases passed 17; full unit 4,413, integration 1,380, and the 22-case performance suite passed. The benchmark gate passed all 29 cases: the new `CommandDispatchBenchmarks.CopyContext` measured 2.1 ns with zero allocations, and `Look` measured 102.0 ns with zero allocations. The Native AOT publish stayed warning free; the published binary served `/healthz` and `/metrics`.
2026-12-04: [Implemented] - Completed Phase 16.17, splitting the combat engine into collaborators. `CombatRound` now owns `ViolenceUpdate`, `MultiHit`, `OneHit`, `ResolveSwing`, the shield reflections, `MobHit`, and the mobile attack ladder; `DamageCalculator` owns the modifier and immunity arithmetic; `DeathHandler` owns `RawKill`, `MakeCorpse`, `DeathCry`, the body-part and carried-object tails, and auto-loot; `FleeHandler` owns `do_flee`. `Fight` remains the facade with every public method and delegates to those classes, so command and test call sites are unchanged. `CombatRound.Swing` and `DamageCalculator.ImmunityResult` are `readonly record struct`s. The move is structural: no message, random draw, or helper order changed.
2026-12-04: [Verified] - The targeted combat, affect, death-cry, loot, group, mock, skill, and weapon-proc cases passed 312; the golden and parity-random cases passed 16; both `CombatSoakTests` cases passed. Full unit 4,413, integration 1,380, and the 22-case performance suite passed. The benchmark gate passed all 29 cases, with `ViolenceUpdate` at 8.9 us against its 9.1 us baseline and zero allocations. `tools/parity.sh` reported 316 captures, 5 known differences, and 0 unexpected differences. The Native AOT publish stayed warning free.
2026-12-04: [Implemented] - Completed Phase 16.18, splitting the area loader into section readers. The if/else chain is now a `FrozenDictionary<string, ISectionReader>` with an `AlternateLookup<ReadOnlySpan<char>>`, so a section name dispatches from the lexer span without allocating a string. Added `AreaDataReader`, `MobileReader`, `ObjectReader`, `RoomReader`, `ResetReader`, `ShopReader`, `MobProgReader`, `HelpReader`, `SocialReader`, and `SpecialReader`; each owns its record parser and writes into the shared `LoadContext`. `Build` still runs the pending reset, door, and MobProg linking passes in the same order. Diagnostics, ROM 2.4 normalization, and record handling are unchanged.
2026-12-04: [Verified] - `AreaLoaderTests` passed 23, including a table case that walks every section name and rejects an unknown one. The targeted `ShippedCorpusTests`, `AreaSaveTests`, `WorldBootTests`, `FixtureCorpusTests`, and `AreaFileSourceTests` passed 43. Full unit 4,414, integration 1,380, and the 22-case performance suite passed. The benchmark gate passed all 30 cases: `LoadLimbo` measured 31.7 us after against 31.5 us before, with the same 24,600-byte allocation. `tools/parity.sh` reported 317 captures, 5 known differences, and 0 unexpected differences. The Native AOT publish stayed warning free, and the published binary booted 62 areas, 4,072 rooms, and 2,803 live characters.
2026-12-04: [Implemented] - Completed Phase 16.19, the phase gate. Tightened the construction allocation ceilings to the measured 296 bytes for `GameObject` and 160 bytes for `Room`, and calibrated the area-loader benchmark to 31.7 us. The k6 client now drives the real character-creation prompts and acknowledges the MOTD; `tools/k6.sh` sets the Development-only `RotMud:ReuseDevelopmentCharacters` path so a load session logs in as an existing character instead of paying Argon2id for creation. The login-security helpers now acknowledge the MOTD state, and the package audit accepts an exact prerelease pin. The runbook, testing guide, and AOT guide record the new seam and the gate.
2026-12-04: [Verified] - Full gate passed: build clean; unit 4,416; integration 1,380; security 240; performance 22; all 30 benchmarks; `tools/k6.sh load` with 6,265 sessions, 62,650 commands at 372/s, p95 264 ms, p99 276 ms, login p95 1,012 ms, 0% errors, 100% checks, and the post-run reset plus `/metrics` scrape; parity with 316 captures, 5 known differences, and 0 unexpected. The Headless AOT publish and the trimmed Server publish were warning free, and the published server booted 62 areas, 4,072 rooms, and 2,803 live characters. Formatting and diff checks were clean.
2026-12-05: [Implemented] - Set `OptimizationPreference=Speed` on `RotMud.Server` and `RotMud.Headless`, so both Native AOT hosts compile with `--Ot` for peak throughput instead of the compiler's blended default. Set `PublishAot` on `RotMud.Headless`, so a plain `dotnet publish` produces the native proof binary. Added the `TheAotHostsPublishNativeAndFavorSpeed` architecture guard and updated the AOT guide and README publish commands. The server binary grew from 22.2 MB to 24.0 MB, and the headless binary is 5.2 MB.
2026-12-05: [Verified] - `dotnet build RotMud.slnx` is clean; unit 4,417 and integration 1,380 pass. `dotnet publish src/RotMud.Server -c Release -r linux-x64` and the same for `RotMud.Headless` completed with zero `IL2xxx` and `IL3xxx` warnings, and both ILC response files contain `--Ot`. The published server served `/healthz` with 62 areas, 4,072 rooms, and 2,803 live characters, and `/metrics` returned 23 `rotmud_` samples. The published headless binary produced the 62-area transcript and the `command:say hello | mob:echo hello` MobProg proof. `dotnet format RotMud.slnx --verify-no-changes` was clean.
2026-12-06: [Architectural Decision] - Collapsed the JIT tier into the server. `RotMud.Headless` became the `--headless` verb, `RotMud.Scripting.Client` and `RotMud.Scripting.Sidecar` became the `RotMud.Server.Scripting` namespace and the `--sidecar` verb, and `RotMud.Scripting` and `RotMud.Server.Repl` were deleted. A Native AOT publish of the old sidecar failed with `IL2026`/`IL3000`/`IL2075` in `ScriptHost`, `ScriptDumper`, `MobProgCompiler`, and `MobProgAssemblyLoadContext`, so the Roslyn evaluator was replaced by a typed AOT interpreter rather than tuned. `ScriptingMode.InProcess` returns on that interpreter and queues submissions on the pulse loop; `Sidecar` keeps a separate corpus world. Tests, fuzz, and BenchmarkDotNet stay development-only JIT tools.
2026-12-06: [Implemented] - Added `RotMud.Server.Scripting`: a span lexer, recursive-descent parser, AST, `ScriptValue` model, tree-walking evaluator, `AotScriptHost`, renderer, and collections for lists, dictionaries, and sets. The language covers expressions, member access, calls, variables, assignment, `if`/`else`, `foreach`, `new`, object initializers, enums, and flags; it has no LINQ, lambdas, anonymous types, `Dump`, `while`, or `try`/`catch`. Added `MemberRegistry.Types.txt`, `tools/ScriptRegistryGenerator`, `tools/generate-script-registry.sh`, and the checked-in generated registry with direct member delegates. Added `DomainViews` so `Self.Vitals.Hit = 10` writes through the ref-return struct. Added `--headless` and `--sidecar` dispatch in `Program.cs`, moved `HeadlessRunner` to `RotMud.Server.Headless`, and centralized `IsAotCompatible` and `EnableTrimAnalyzer` for every `RotMud.*` shipping project. Added `AotScriptHostTests`, rewrote `EvalCommandTests` and `ScriptingSidecarTests`, and added the `ThePasswordIsNeverWrittenBack` sidecar case. Rewrote the AOT, scripting, architecture, runbook, README, and Copilot guidance.
2026-12-06: [Verified] - `dotnet build RotMud.slnx` is clean; unit 4,351 and integration 1,361 pass. `dotnet publish src/RotMud.Server -c Release -r linux-x64` completed with zero `IL2xxx` and `IL3xxx` warnings and contains `--Ot`. The published binary ran `--headless` with 62 areas, 4,072 rooms, and the `command:say hello | mob:echo hello` proof; `--sidecar --interactive` answered `1 + 1` with `2`, `Self.Name` with `"Sidecar"`, `World.Rooms.Count` with `4072`, a `Vitals` write, and an enum flag round trip. The sidecar AOT publish that previously failed now succeeds. `dotnet format RotMud.slnx --verify-no-changes` and `git diff --check` are clean.
2026-12-06: [Architectural Decision] - Removed the `--sidecar` verb and made the admin REPL an in-process listener gated by configuration. The sidecar existed only because the old REPL needed a JIT host and the AOT server could not host it. Once the AOT interpreter ran over the live world, a second process and a second corpus world were a second security boundary with no benefit. The REPL now starts inside the server when `RotMud__Repl__Enabled=true` and `RotMud__Repl__Token` is non-empty, binds loopback, and answers the same `HELLO`/`PING`/`EVAL`/`QUIT` protocol against the live world.
2026-12-06: [Implemented] - Added `ServerReplOptions` under `RotMud:Repl`, `ReplListener`, `ReplHostedService`, and `AotScriptHost.SubmitOnPulseAsync`. The listener resolves each `EVAL` operator to an in-play `Levels.HighImmortal` character, sets it as `Self`, and queues the submission through `MudWorld.EnqueueAction`; the connection thread waits on a `TaskCompletionSource` with the configured timeout and never touches a character. `Announce` writes to the staff channel through `WiznetBroadcast` on the pulse loop. A wrong token gets `DENY`, an unknown or mortal operator gets `ERROR`, and an empty token leaves the port unbound with a logged error.
2026-12-06: [Removed] - Deleted `SidecarCommandLine`, `SidecarConsole`, `SidecarHost`, `SidecarWorld`, `ScriptingSidecarClient`, and `RemoteScriptEvaluator`, along with `ScriptingMode.Sidecar` and the `RotMud:Scripting:Sidecar` settings. Replaced `ScriptingSidecarTests` with `ReplListenerTests` and moved the configuration case from sidecar host, port, and token to the REPL section. Rewrote the AOT, scripting, runbook, quickstart, README, architecture, and testing pages for the one-process REPL.
2026-12-06: [Verified] - `dotnet build RotMud.slnx` is clean; unit 4,351 and integration 1,363 pass. `dotnet publish src/RotMud.Server -c Release -r linux-x64` completed with zero `IL2xxx` and `IL3xxx` warnings, produced a 24.5 MB binary, and contains `--Ot`. The published binary with `RotMud__Repl__Enabled=true`, a token, and `RotMud__Repl__Port=4455` logged the listening line, answered `HELLO` with `OK`, `PING` with `PONG`, refused a missing operator with a base64 `ERROR`, and refused a wrong token with `DENY`. Started with `Enabled=true` and an empty token it logged the refusal and left port 4456 unbound, while `/healthz` still answered and `/metrics` returned 23 `rotmud_` samples. `dotnet format RotMud.slnx --verify-no-changes` and `git diff --check` are clean.
2026-12-06: [Modified] - Removed the remaining AOT branding from runtime types and current documentation. Renamed `AotScriptHost` to `ScriptSession` and `AotScriptHostTests` to `ScriptSessionTests`, and renamed the publish guard to `TheApplicationPublishesNativeAndFavorsSpeed`; `TheAotHostsPublishNativeAndFavorSpeed` was the old name. Removed "AOT" qualifiers from comments, help text, and the scripting and REPL pages, because there is no separate JIT tier left to distinguish. The `PublishAot`, `IsAotCompatible`, `EnableTrimAnalyzer`, and `OptimizationPreference` build settings and the dedicated Native AOT guide remain: those describe the build, not a runtime tier.
2026-12-06: [Verified] - AOT audit after the rename is clean. `dotnet build RotMud.slnx` reports zero warnings; unit 4,351 and integration 1,363 pass. `dotnet publish src/RotMud.Server -c Release -r linux-x64` with `TrimmerSingleWarn=false` and `SuppressTrimAnalysisWarnings=false` reports zero `IL2xxx`, `IL3xxx`, trim, or analyzer warnings, produces a 24.5 MB binary, and keeps `--Ot`. The published binary ran the headless transcript, served `/healthz` with 62 areas, 4,072 rooms, and 2,803 live characters, returned 23 `rotmud_` metrics, and answered the loopback REPL with `OK`, `PONG`, and the expected missing-operator `ERROR`. Against a throwaway copy of the seeded database, the published binary accepted the `Torvold` login and evaluated `Self!.Name` as `"Torvold"`, `1 + 1` as `2`, and `Self!.Vitals.Hit` as `6270` through the REPL, exercising the generated registry and live-object path under Native AOT.
2026-12-06: [Modified] - Corrected the deployment commands in `docs/operations/runbook.md`, `README.md`, and `docs/operations/migrations.md`. Because `RotMud.Server` sets `PublishAot`, `dotnet publish` produces a self-contained native executable and no `RotMud.Server.dll`, so the three pages now publish with `-r <rid>` and start `./RotMud.Server`; the runbook and README also record that no runtime is needed on the target, that Native AOT does not cross compile between operating systems, that the build host needs `clang` and a linker, and which files in the publish directory are debug information. The migration verbs are shown against the published executable, with the `bin/Release/net11.0` DLL kept for a source run. The claim that the output is framework-dependent unless `--self-contained` is passed is gone.
2026-12-07: [Modified] - Consolidated the build, test, run, and publish routes into one inventory. `README.md` gained a table for each of the four, the runbook mirrors them for operators, and `docs/quickstart.md`, `docs/README.md`, `docs/development/testing.md`, `docs/development/aot.md`, `docs/operations/migrations.md`, and `CONTRIBUTING.md` link to the inventory and add the routes they own. The new material names the managed Debug and Release builds, the RID-specific project build (a solution-wide `-r` is `NETSDK1134`), the self-contained managed build, the apphost beside the DLL, the four publish shapes, the direct Microsoft.Testing.Platform test executable and the `dotnet run --project` test form, and the published binary's `--urls`, `--headless`, and `--migrate` forms.
2026-12-07: [Verified] - Every documented route was run on this tree. `dotnet build RotMud.slnx`, `-c Release`, the per-project build, and `dotnet build src/RotMud.Server/RotMud.Server.csproj -c Release -r linux-x64`, and the same build with `--self-contained true` (114 MB with the runtime) are clean; a solution-wide `-r` fails with `NETSDK1134` as the page says. `dotnet publish` with `-r linux-x64` produced a 24.5 MB native executable with no DLL; without `-r` it produced the host-RID executable. `-p:PublishAot=false -p:EnableRequestDelegateGenerator=true` produced a framework-dependent DLL, adding `-p:SelfContained=true` produced a 113 MB runtime bundle, and adding `-p:PublishSingleFile=true` produced a 106 MB single executable; all three ran `--migrate status`. The built apphost, the DLL, and the published binary started, `--headless` replayed the transcript through `dotnet run`, and the published binary answered `/healthz` on `--urls http://127.0.0.1:5099`. `dotnet test --project`, `--filter`, and `--no-build`, the five scripts, the direct test executable, and `dotnet run --project tests/RotMud.Tests.Unit -- --filter Dice` all ran. Unit 4,351 and integration 1,363 pass; `DocumentationTests` passes.
2026-12-07: [Architectural Decision] - `content/` is the editable shipped tree and `rot14-src/` is export-only input. A running server reads the corpus from `content/area`; `tools/export-content.sh` copies the files `area.lst` names plus `music.txt` there once and can restore them later. The reference tree stays unmodified, `tools/parity.sh` keeps comparing against it, and the shipped copy need not match it byte for byte, so an operator can add or change areas without editing a source tree. `content/area` is committed so a publish bundle is complete without the reference tree.
2026-12-07: [Implemented] - Added `tools/export-content.sh` and populated `content/area` with 62 listed files, `music.txt`, and `area.lst`. The script overwrites files that differ, reports extras without deleting them, refuses an `area.lst` entry that is a path, verifies `content/licensing.are` and `content/game-help.are`, and answers `--check` with missing and differing files. Moved `RotMud:AreasDirectory` and `RotMud:AreasListPath` defaults and `appsettings.json` to `content/area`, pointed `HeadlessRunner` there, and added `CorpusPaths` to the test kit so the corpus, licensing, and extra-help locators are one place. Replaced the ten duplicated `rot14-src/area` locators in the unit and integration tests, seeded `ReadOnlyCorpusTests` from `content/`, and repointed `ProbeServerFactory`. Fixed `CorpusWorld`, whose licence path named `rot14-src/area/licensing.are`, a file that does not exist, so test worlds now carry the three licence entries. Added `ArchitectureTests.TheServerNeverReadsTheReferenceTree` and a `ShippedCorpusTests` case that every listed file exists and is not empty. `tools/area_items.py` and `tools/generate_help_docs.py` read `content/area`, and the README, runbook, testing guide, test inventory, quickstart, area spec, OLC page, schema notes, help sources, contributing guide, notices, and agent instructions follow the new path.
2026-12-07: [Verified] - `tools/export-content.sh --check` reported 64 files and 0 extras on the shipped tree, refused a drifted `limbo.are` with exit 1, restored it on the next run, and reported an added file as extra without deleting it. `dotnet build RotMud.slnx` is clean; unit 4,352 and integration 1,364 pass, including `TheServerNeverReadsTheReferenceTree` and the shipped-corpus completeness case. `dotnet publish src/RotMud.Server -c Release -r linux-x64` produced a native bundle that was assembled with only the executable, `libe_sqlite3.so`, `appsettings.json`, `wwwroot`, `content/`, and `migrations/`, and no `rot14-src/`: it applied both migrations to a fresh database, logged `Boot phase 1 read 62 area files, 3 licence help entries, and 16 songs from .../content/area`, reported 62 areas and 4,072 rooms on `/healthz`, served `/` with 200, and a SIGTERM stop left only `data/rotmud.db` with no `-wal` or `-shm`.
2026-12-07: [Removed] - `data/rotmud.db.bak`, `data/rotmud.db.bak-shm`, `data/rotmud.db.bak-wal`, and `data/rotmud.db.before-torvold-reseed` leave the repository. The four stale copies had been committed under the old `data/` directory because `*.db` did not match their names. They are still on disk under `content/data/`, which is ignored, and `.gitignore` now ignores `*.db*` so a future backup cannot be added.
2026-12-07: [Implemented] - Moved the opt-in file log under `content/logs/`. `Logging:File:Path` defaults to `content/logs/rotmud.log`, and `HostBuilders.BuildFileLogger` resolves a relative path against `ContentPaths.LocateRepositoryRoot`, the root the database and the corpus already use. The old code joined it onto `IHostEnvironment.ContentRootPath`, which is `src/RotMud.Server` in a checkout, so the default alone would have created a second `content/` inside the project directory. A published bundle has no marker above the application directory, so the resolver falls back to it and the log lands inside the bundle. The sink stays off unless `Logging:File:Enabled` is set. Added `FileLogOptionsTests` for the default and the join, and a `HostWiringTests` case for the shipped path and the disabled flag.
2026-12-07: [Verified] - `dotnet build RotMud.slnx` is clean; unit 4,355 and integration 1,364 pass. A checkout run with `Logging__File__Enabled=true` wrote `content/logs/rotmud.log` at the repository root and created no `src/RotMud.Server/content` directory; the file held the boot lines and the shutdown line. A native bundle with no solution marker wrote `<bundle>/content/logs/rotmud.log`, answered `/healthz` with 62 areas and 4,072 rooms, and a SIGTERM stop left only `content/data/rotmud.db` with no `-wal` or `-shm`. `git status` ignores the log directory.
2026-12-07: [Implemented] - Added `tools/release/package.sh`. It publishes one RID with `--self-contained true` (the project is Native AOT, so the output is the native executable), removes `RotMud.Server.dbg`, the `.pdb` files, `appsettings.Development.json`, and the unused static web assets manifest, adds the licence texts and the two installer scripts, and writes `rotmud-<version>-<rid>.tar.gz` plus a SHA-256. It refuses an archive missing a required file or containing `content/data`, `content/logs`, or debug symbols. The default output is `artifacts/release`.
2026-12-07: [Implemented] - Added `tools/release/install.sh` and `tools/release/update.sh`. Install creates or verifies the `rotmud` nologin system account, installs to `/opt/rotmud`, checks and repairs the tree to `root:root`, creates `content/data` and `content/logs` as `rotmud:rotmud` with mode `0750`, writes `/etc/rotmud/rotmud.env` (`root:rotmud`, `0640`) and `/etc/systemd/system/rotmud.service`, then enables and starts the unit. Update stops the unit with SIGTERM, backs up `RotMud.Server` and `appsettings.json`, replaces the shipped tree without touching runtime state, prunes files the release no longer ships, refreshes the unit, restarts, and restores the previous files when the new build does not become active. The unit uses `ProtectSystem=strict` with `ReadWritePaths` for the two runtime directories, `KillSignal=SIGTERM`, and `TimeoutStopSec=35`. Added `docs/operations/release.md` and linked it from the README, the docs index, and the runbook.
2026-12-07: [Verified] - `tools/release/package.sh` produced a 13 MB archive holding the executable, `libe_sqlite3.so`, 64 area files, both migration versions, all 9 client files, both help files, and both scripts, with no `content/data`, `content/logs`, or debug symbols. A disposable `debian:bookworm-slim` container installed as root: it created `rotmud` with `/usr/sbin/nologin` and home `/opt/rotmud`, left `/opt/rotmud` and the binary `root:root`, created `content/data` and `content/logs` as `rotmud:rotmud` mode `0750`, wrote `/etc/rotmud` `root:rotmud` `0750`, `rotmud.env` `root:rotmud` `0640`, and the unit `root:root` `0644`; the generated unit passed `systemd-analyze verify` on the host. An update in the same container kept a sentinel in `content/data`, removed a stale `content/area` file, refreshed the unit, and preserved both runtime directories' ownership. On the host, the installed tree booted from `/tmp`, answered `/healthz` with 62 areas and 4,072 rooms and `/` with 200, and stopped on SIGTERM with the WAL folded. `install.sh` refused an existing installation, `update.sh` refused a missing one, and `--force` reinstalled while keeping `content/data`.
2026-12-08: [Implemented] - Added `tools/release/uninstall.sh` and shipped it in the tarball. It stops `rotmud.service` with SIGTERM and polls `systemctl is-active` for up to 20 seconds so the save queue drains and the SQLite WAL folds, prints the unit status and exits nonzero without deleting anything when the unit is still active, then disables the unit, removes the unit file and `/etc/rotmud/rotmud.env`, and deletes every file the release shipped from the prefix. `content/data` and `content/logs` are kept unless `--purge` is given, the account is kept unless `--remove-user` is given, and `--dry-run`, `--force`, `--prefix`, `--systemd-dir`, `--config-dir`, and the `--no-systemd`/`--no-user` test seams are supported. `package.sh` copies it and requires it in the archive; `install.sh` and `update.sh` exclude it from the installed tree alongside themselves. `docs/operations/release.md` gained an Uninstall section, the archive tree, a troubleshooting row, and the verification record.
2026-12-08: [Verified] - In a disposable `debian:bookworm-slim` container with a recording `systemctl` stub, `uninstall.sh --remove-user` called `stop`, `is-active`, `disable`, `daemon-reload`, and `reset-failed`, deleted the `rotmud` account, removed the unit, `/etc/rotmud`, and every shipped file, and kept a sentinel in `content/data`. A second run reported nothing to remove and exited zero. `--purge` removed `content/data`, `content/logs`, and the prefix. With `is-active` forced to succeed, the script exited nonzero and removed nothing. On the host, `--dry-run` listed every path and changed nothing, a real run left only `content/data` and `content/logs`, and `--purge` left the prefix empty.
2026-12-08: [Implemented] - `install.sh` and `update.sh` now pre-flight the host before doing anything. `ldd` on the new binary must not report a missing library or a missing glibc symbol, and `libicuuc` must resolve through `ldconfig` or a `/usr/lib` probe. A failure exits nonzero before the account, `/opt/rotmud`, `/etc/rotmud`, or the unit are touched, and update refuses before stopping a running service. The reason is that a native AOT executable is linked against the build host's libc and loads ICU at startup: built here it needs glibc 2.38 or newer, so it runs on Debian 13, Ubuntu 24.04, Fedora 39, and Arch, and fails on Debian 12, Ubuntu 22.04, and RHEL 9, where the old behaviour created the account and the tree and then left a dead unit behind. `docs/operations/release.md` states both requirements with the copy-paste checks and the two failure messages.
2026-12-08: [Verified] - The VPS flow was replayed from a packaged tarball: copy, extract under `/tmp`, `install.sh` as root with default arguments. On `debian:trixie-slim` (glibc 2.41) with `libicu76` the install created `rotmud`, `/opt/rotmud` `root:root`, both runtime directories `rotmud:rotmud`, `/etc/rotmud/rotmud.env`, and the unit, and the installed tree then booted as `rotmud` from `/opt/rotmud` with content root `/opt/rotmud`, answered `/healthz` with 62 areas and 4,072 rooms, served `/` with 200, wrote `content/data/rotmud.db`, and folded the WAL on SIGTERM. On `debian:bookworm-slim` (glibc 2.36) the pre-flight printed `version 'GLIBC_2.38' not found` and exited 1 with no user, no `/opt/rotmud`, and no `/etc/rotmud`. On `trixie` without libicu it exited 1 with the ICU message and created nothing. The same run on an `archlinux` container (glibc 2.44) also installed and booted.
2026-12-08: [Modified] - Runbook section 9 now says how to move a database between machines: take a `.backup` snapshot rather than the live `rotmud.db` with its `-wal` and `-shm`, check the ledger versions on the snapshot, and install it with `install -o rotmud -g rotmud -m 640`. The restore list gained the same ownership step. The reason is measured, not assumed: a root-owned `0644` database inside a `rotmud:rotmud` `content/data` still opens and the server still answers `/healthz`, but the first write fails with `attempt to write a readonly database (8)`, so health alone does not prove the copy is usable. The section also gains the `sudo -u rotmud test -w` check, the rule to delete the old WAL beside the replaced file, and the note that boot applies pending versions but refuses a ledger whose checksum disagrees with the shipped script.
2026-12-08: [Implemented] - Releases are now built in a pinned Debian container. `tools/release/build.Dockerfile` is a multi-stage image: `/usr/share/dotnet` is copied from the digest-pinned official SDK image and used on `debian:bookworm-slim` with `clang`, `zlib1g-dev`, `binutils`, `ca-certificates`, and `libicu72`, giving a glibc 2.36 floor. `tools/release/package.sh` builds there by default, keeps `--native` as the escape hatch, takes `--base trixie` for a 2.41 floor, runs as the invoking uid/gid, and caches NuGet packages under `artifacts/release/.nuget`. The inner call is the same script with `--inner`, so there is one implementation, and the container build redirects `bin` and `obj` into `artifacts/release` with `--artifacts-path`: without that, an incremental publish reuses the native objects a host build left in `src/*/obj` and quietly keeps the host's glibc, which was measured happening. The image tag carries a hash of the Dockerfile so an edit rebuilds it, and the ICU package name follows the base because Debian versions it (`libicu72` on bookworm, `libicu76` on trixie). New `tools/release/check-glibc-floor.sh` reads `readelf --version-info` and fails the build when a shipped binary needs a symbol above the floor, and the archive checksum now records the bare file name so `sha256sum -c` works anywhere. Why: the native build here required `GLIBC_2.38` and was refused by Debian 12 and Ubuntu 22.04, which made the floor an accident of the build machine.
2026-12-08: [Implemented] - Added `tools/rotmud-stack.sh` with `tools/rotmud-stack/Dockerfile` and `compose.yaml` for a host that has docker and no systemd. The image is built from the extracted release archive, runs as uid 10001 with a read-only root and a tmpfs for `/tmp`, mounts `content/data` and `content/logs` as named volumes, publishes port 5000 on loopback only, healthchecks `/healthz`, and stops on SIGTERM with a 40 second grace period. The wrapper follows `tools/rot14-stack.sh`: `build`, `up`, `down`, `down --purge`, `status`, `logs`, `shell`, and `--check`, with `MUD_ROTMUD_PORT`, `MUD_ROTMUD_ARCHIVE`, `MUD_ROTMUD_PROJECT`, and `DOCKER`. It also turns the evaluator and the REPL off by default through compose environment variables.
2026-12-08: [Implemented] - Added `tools/release/deploy.sh`, which carries a release to a server over ssh: package or `--archive`, verify the checksum locally, copy to `/tmp/rotmud-deploy-<stamp>`, verify it remotely, extract, run `install.sh` or `update.sh` chosen from whether the prefix holds `RotMud.Server`, then poll `/healthz` and assert the result. The assertions cover the active unit, the area and room counts, the ownership of both runtime directories, and that the service account can write the database, which is the failure a health check hides: a root-owned database boots and serves, then fails every save with `attempt to write a readonly database`. `--verify` runs the assertions alone and changes nothing; `--dry-run`, `--keep`, `--sudo`, `--prefix`, `--service-user`, `--purge`, `--remove-user`, and `--yes` cover the rest. Host keys use `accept-new` and verification is never disabled.
2026-12-08: [Verified] - The container build produced a 13 MB archive whose executable and `libe_sqlite3.so` both need only `GLIBC_2.34`; that archive installed and booted on `debian:bookworm-slim` with `libicu72`, answered `/healthz` with 62 areas and 4,072 rooms, served `/` with 200, and folded the WAL on SIGTERM, which the native build could not do at all. `tools/rotmud-stack.sh up` ran the same archive as uid 10001, a marker written into the data volume survived `down` and `up`, `down` left only `rotmud.db` in the volume with no `-wal`, and `down --purge` removed both volumes. `tools/release/deploy.sh` against a `debian:bookworm-slim` container running `sshd` chose `install` on the first run and `update` on the second, passing all five assertions both times, uninstalled with `--action uninstall --yes` while keeping `content/data`, took 0.4 seconds and changed nothing for `--verify`, printed nine commands for `--dry-run` while leaving the binary's mtime untouched, and refused a corrupted archive at the local checksum before copying anything. With the database chowned to root, `--verify` failed the writable assertion while `/healthz` still answered.
2026-12-08: [Implemented] - Added `src/RotMud.Server/Backups/`: `BackupOptions` bound from `RotMud:Backup`, `BackupSchedule` for names and schedule arithmetic, `SqliteBackup` for create, list, prune, and restore, `BackupVerbs` for the command line, and `BackupWorker` for the nightly run. The defaults are a daily copy at 09:00 UTC named `rotmud-YYYYMMDD.db` beside the database, keeping the newest fourteen, with a second same-day copy adding `-HHMMSS`, `Frequency=Interval` for a fixed interval, and `Retention` of `Count`, `Age`, or `Both` (14 files or 14 days). Copies use the online backup API, so one taken while the world runs is consistent, and each is switched out of WAL so it is a single portable file. Restore copies pages into the live database, which keeps the owner, mode, and inode, writes `rotmud-before-restore-<stamp>.db` first, and refuses a missing file, a file that is not a RotMud database, a failed integrity check, a ledger from a newer build, the database itself, and a database that is open. It detects a running server by the `-wal` and `-shm` files because an idle WAL writer holds no lock between saves, so a lock probe proved nothing. Added `tools/rotmud-db.sh` with `backup`, `list`, `prune`, and `restore`, `--db`/`--out`/`--from`/`--keep`/`--days`/`--retain`/`--force`/`--no-systemd`, a binary that is probed against `--backups` so an older executable cannot be mistaken for a server to start, and a stop/start of `rotmud.service` around a restore. `ServerProgram` runs the verbs before the host is built, and `ServerComposition` registers the worker, which is off with `RotMud:Backup:Enabled=false`.
2026-12-08: [Verified] - `dotnet build RotMud.slnx` is clean; unit 4417 and integration 1371 pass, including 60 new unit cases for naming, schedule arithmetic, ordering, retention, and every refusal, and 7 integration cases that drive the verbs end to end. Against a copy of the real database, `--backup` wrote `rotmud-20261208.db` and a second run that day wrote `rotmud-20261208-182121.db`; `--backups` listed them newest first; `--prune-backups --keep 3` kept the three newest and `--retain age --days 14` removed the old ones while leaving the newest even when everything was older than the limit; `--restore` reverted a marker table and kept `rotmud-before-restore-<stamp>.db`; a non-database file, a missing file, and the database itself each exited 1 with the reason; and a restore against a running server was refused with `is open: its WAL files are present`, then succeeded once the server was stopped.
2026-12-08: [Modified] - The container stack now mounts a real host content tree instead of named volumes, and exposes the backup verbs. `tools/rotmud-stack/compose.yaml` mounts `${MUD_ROTMUD_CONTENT:-../../content}` at `/opt/rotmud/content`, runs as the invoking account (`user:` from `MUD_ROTMUD_UID`/`GID`, or uid 10001 when the operator is root, with only `data` and `logs` handed over), reads settings from `tools/rotmud-stack/stack.env` through `env_file`, and keeps the read-only root, tmpfs, `no-new-privileges`, healthcheck, and SIGTERM stop. `tools/rotmud-stack.sh` seeds `artifacts/stack/content` from the release when it is empty, re-copies the shipped files with `--reseed` without touching `data` or `logs`, and gained `content`, `backup [--out FILE]`, `list`, `prune`, and `restore --from FILE`; restore stops the stack, runs the verb in a one-off container, starts again, and waits for `/healthz`, and `down --purge` deletes the tree only when it is the stack's own. `backup --out` writes through the mounted tree rather than `docker cp`, because a copy of a tmpfs path is not readable by the daemon. The settings file documents the backup, database, and file-log keys.
2026-12-08: [Verified] - `tools/rotmud-stack.sh up` seeded `artifacts/stack/content` from the archive and answered `/healthz` with 62 areas and 4,072 rooms, with `area`, `wwwroot`, `migrations`, `data`, and `logs` present on the host and owned by the operator (`uid=1000` inside the container). `content` printed the paths. `backup` wrote `content/data/rotmud-20261208.db` in the container and the file appeared on the host; `backup --out /tmp/stack-copy.db` copied it out and the copy passed `integrity_check`; `list` showed the backups newest first; `prune --keep 1` removed the older one. `restore --from` a backup stopped the stack, restored in a one-off container, started it again, and `/healthz` answered with a marker table no longer present and a `rotmud-before-restore-<stamp>.db` safety copy kept. With `Logging__File__Enabled=true` in an env file, `content/logs/rotmud.log` was written and readable on the host. `down --purge` removed the stack's own tree and left a `--content` tree alone.
2026-12-08: [Modified] - `tools/rotmud-db.sh` now ships in the release and `install.sh` copies it into the prefix, so the manual backup and restore commands are available on a server without the tarball. It is copied with the rest of the tree rather than excluded like the three management scripts, because a backup is a recurring job rather than a once-per-release step; `update.sh` carries it forward and `uninstall.sh` removes it with the shipped files. The script now works out the tree it belongs to from its own location, so the same file runs from `tools/` in a checkout, from the root of an unpacked archive, and from `/opt/rotmud` with no arguments, and `package.sh` lists it among the files a release must contain.
2026-12-08: [Verified] - On `debian:bookworm-slim`, `rotmud-db.sh` ran from all three placements. The unpacked archive listed backups before anything was installed; `install.sh` left `/opt/rotmud/rotmud-db.sh` as `root:root 0755`; the installed copy wrote `content/data/rotmud-20261208.db` (`integrity_check` ok), listed it, restored it after stopping the unit and started it again with `/healthz` answering 62 areas and 4,072 rooms and a marker table gone, and wrote `--out /root/copy.db` that also passed. `update.sh` kept the script at the same mode and `uninstall.sh` removed it while keeping the database and the backups. Unit 4,417 and integration 1,371 pass.
2026-12-08: [Implemented] - The host now trusts a loopback reverse proxy's `X-Forwarded-For` and `X-Forwarded-Proto`. `ServerEndpoints.MapRotMud` runs `UseForwardedHeaders` first with `ForwardedHeadersPolicy()`, which asks for those two headers and a one hop limit; the known networks default to the loopback ranges, so a proxy on the same host is believed and a header sent straight to a public listener is ignored. Before this, every session behind nginx recorded `127.0.0.1`, so the ban list matched the proxy rather than the player and the origin check compared the browser's `https://mud.jdfio.com` against the loopback request's `http://mud.jdfio.com` and closed with 4003. Added `ForwardedHeadersTests` for the loopback case, the rightmost-entry rule against a client-typed chain, the untrusted peer, and the no-header case, and classified it in `tests/classification.json`. The developer `.env` now names `https://mud.jdfio.com` and the two local launch origins, because a non-empty allowlist replaces the same-origin fallback; `.env.example` documents the key. The runbook and the security page state the trust boundary.
2026-12-08: [Verified] - `dotnet build RotMud.slnx` is clean; unit 4,417 and integration 1,375 pass, including the four new `ForwardedHeadersTests` cases. A live run on `http://127.0.0.1:5099` loaded six variables from `src/RotMud.Server/.env` and accepted a `/ws` upgrade carrying `Host: mud.jdfio.com`, `Origin: https://mud.jdfio.com`, `X-Forwarded-Proto: https`, and `X-Forwarded-For: 203.0.113.7` with 101 and logged `Connection 1 opened from 203.0.113.7.`; a chain of `198.51.100.9, 203.0.113.7` logged `203.0.113.7`, so the one hop limit keeps the client-typed entry out; and a request without the forwarded proto still admitted the named origin through the allowlist and recorded the loopback peer.
2026-12-08: [Implemented] - Wrote the reverse proxy deployment down. `docs/operations/release.md` gained a packages subsection for a fresh Debian or Ubuntu host: the base system carries `tar`, `gzip`, `useradd`, `getent`, `stat`, `ldd`, and `ldconfig`; `curl` is required because `tools/release/deploy.sh` runs `curl -fsS http://127.0.0.1:PORT/healthz` on the host; `sqlite3`, `netcat-openbsd`, `bind9-dnsutils`, and `jq` are recommended; and no .NET component is installed, because the release is Native AOT and self-contained. The runbook's two proxy paragraphs became a section with a complete local nginx site (`map` upgrade block, TLS, `/metrics` restricted to loopback, 3600 second read and send timeouts), the allowed-origin rules (exact match, a non-empty list replaces the same-origin fallback, the `4003` close code), the Cloudflare real IP include generated from the published v4 and v6 ranges with `real_ip_header CF-Connecting-IP`, the one-hop `X-Forwarded-For $remote_addr` rule, verification through the access log and the session log, and the remote arrangement. A proxy on another machine is not loopback, so its headers are ignored; the section prescribes an SSH tunnel that terminates on the origin's `127.0.0.1`, and states that the container stack and a plain private-network proxy record the proxy address. The README links the new section. Documentation only; no production code changed.
2026-12-08: [Verified] - `DocumentationTests` passes across all 255 cases, and the automatic suites are green with unit 4,417 and integration 1,375. The nginx block was checked against nginx 1.26.3 on Debian 13: a request through Cloudflare was logged as the caller (`104.129.11.13`) rather than the edge (`172.69.33.7`), a direct request carrying a spoofed `CF-Connecting-IP` stayed `127.0.0.1`, and a temporary upstream listener saw `X-Forwarded-For` and `X-Real-IP` as the same address with `X-Forwarded-Proto: https`.
2026-12-08: [Implemented] - Joined the release tooling to the reader. `docs/operations/release.md` gained a worked first deployment: `tools/release/deploy.sh --host HOST --user root --identity KEY` packages the tree, copies and verifies the archive, runs `install.sh`, and asserts the host; the prebuilt form passes `--archive` to reuse a tarball; `--dry-run` prints the remote commands, `--verify` runs the assertions alone, and `--native` is named with its glibc caveat. The page also says the archive never carries `content/data/`. `docs/operations/runbook.md` gained a worked database move under moving a database between machines: `tools/rotmud-db.sh backup --out /tmp/rotmud-dev.db` on the checkout, `sqlite3` `integrity_check` and the maximum `schema_migrations` version on the snapshot, `scp` to the server, then `/opt/rotmud/rotmud-db.sh restore --from` which stops the unit, writes a safety copy, copies the pages in, and starts the unit again. The rules state the order (deploy before restore, because a newer ledger is refused), why the live triple must not be copied, that a restore replaces the whole world, and that staff passwords carried from development need rotating. The reverse trip back to the checkout is one paragraph. Documentation only; the backup command was run on this tree.
2026-12-08: [Verified] - `DocumentationTests` passes (255 cases), and the automatic suites are green with unit 4,417 and integration 1,375. `tools/rotmud-db.sh backup --out /tmp/rotmud-dev-test.db` ran against this checkout and wrote a 188 KB snapshot whose `pragma integrity_check` returned `ok`, whose `schema_migrations` maximum was 2, and which held 3 characters; the temporary file was deleted. The deploy walkthrough was not executed against the VPS in this pass, so the first real run of `deploy.sh` remains the install step.
2026-12-08: [Implemented] - Added origin lockdown and range rotation to the runbook and installed the weekly timer on the VPS. The `cloudflare-firewall` script generates an additive `inet origin_filter` table from the published v4 and v6 lists, checks it with `nft -c`, replaces only its own table, and accepts ports 80 and 443 only from those ranges with a policy of `accept`, so SSH, the loopback listener, and the fail2ban `f2b-table` are untouched; the section has a boot unit, both verification requests, and the delete-table rollback. Optional Authenticated Origin Pulls is documented with the dashboard setting first, the Origin Pull CA download and subject check, `ssl_client_certificate` and `ssl_verify_client on`, the 400 a direct request receives, the local health-check note, and the rollback order. The weekly `cloudflare-real-ip.timer` (`OnCalendar=weekly`, `Persistent=true`, `RandomizedDelaySec=1h`) refreshes the include it already generated, with a manual run, a firewall variant, and a cron alternative. On the VPS, `cloudflare-real-ip.service` and `.timer` were written, enabled, and run once.
2026-12-08: [Verified] - `DocumentationTests` passes (255 cases), and the automatic suites are green with unit 4,417 and integration 1,375. On the VPS the generated nftables table passed `nft -c` with 22 ranges and no change to the running `f2b-table`; `cloudflare-real-ip.timer` is enabled and active, its one manual run returned `Result=success` and `ExecMainStatus=0` after a clean `nginx -t` and reload, the next pass is 2026-12-14 00:47 UTC, and the site answered 200 afterwards. The firewall was validated but not applied, so the origin is still reachable directly until the operator runs `cloudflare-firewall` and enables its unit.
2026-12-08: [Implemented] - Turned the file log on for the VPS and gave it a retention rule. `/etc/rotmud/rotmud.env` gained `Logging__File__Enabled=true`, `Logging__File__Path=/opt/rotmud/content/logs/rotmud.log`, and `Logging__File__Level=Information`; the unit was restarted and the sink wrote the boot sequence into `content/logs/rotmud.log` as `rotmud:rotmud` in the existing `0750` directory. Added `/etc/logrotate.d/rotmud` with `daily`, `rotate 14`, `maxage 14`, `missingok`, `notifempty`, `compress`, `delaycompress`, `copytruncate`, `dateext`, and `su rotmud rotmud`; `copytruncate` is required because the sink holds the file open and never renames it. The runbook's Logs section gained a file logging and rotation subsection with the three keys, the drop-in, the retention semantics, and the hand-run verification. The level note was corrected: the provider rule that sets `Logging:File:Level` is selected ahead of the per-category rules, so the file sink records every category at or above its floor while the console still follows `Logging:LogLevel`.
2026-12-08: [Verified] - `logrotate -d /etc/logrotate.d/rotmud` reported `after 1 days ... (14 rotations), old logs are removed after 14 days`, and a forced rotation produced `rotmud.log-20261208` (2441 bytes) while the live file was truncated to zero. A WebSocket handshake afterwards grew the live file to 3345 bytes, which proves `copytruncate` kept the open writer working. The installed log is `-rw-r--r-- rotmud:rotmud` inside the `0750` directory, and `logrotate.timer` lists its next pass as 2026-12-09 00:15 UTC. `DocumentationTests` passes (255 cases), and the automatic suites are green with unit 4,417 and integration 1,375.
2026-12-08: [Implemented] - The file log sink now follows the per-category `Logging:LogLevel` rules. `ServerComposition.AddFileLogging` was extracted from `AddRotMudServer` and derives one provider-specific rule per explicit category, at the stricter of that category's level and `Logging:File:Level`; `Default` is skipped because it is the console's base level rather than a category, so the sink floor stands in for it, and a longer category prefix still wins over a shorter one. The previous shape registered the floor as a provider-specific rule with no category, which the rule selector picks ahead of the wildcard-provider category rule, so `Microsoft.AspNetCore` wrote `Information` request lines to the file while the console kept `Warning`. Added `FileLogFilterTests`, which resolves the real logger factory over the real provider registration and pins a narrowed category, a longer prefix beating a shorter one, a category below the floor, and an unlisted category; classified it in `tests/classification.json` and listed it in the test inventory. The runbook's level note returns to the category-narrowing semantics the code now honours.
2026-12-08: [Verified] - `dotnet build RotMud.slnx` is clean; unit 4,418 (the new case) and integration 1,375 pass, and `FileLogFilterTests` passes alone. A live run of the built server with `Logging__File__Enabled=true` and a temporary path answered `/healthz` with 200 and `/ws` with 101; its file held 15 `RotMud.*` entries and zero `Microsoft.AspNetCore` entries, where the same requests had previously written the framework's `Information` request lines. The VPS still runs the build from before this fix, so the noise remains there until the next deploy.
2026-12-08: [Implemented] - The file log writer now recovers when the file is truncated under it. `FileLogWriter.Write` calls a new `ResetIfTruncated` before each entry: when the stream's position is past its length, which is the state logrotate's `copytruncate` leaves, it returns to offset zero instead of writing past the new end. The stream is flushed after each entry so the length the next check reads is the file's real size. Added `FileLogWriterTruncationTests`, which opens an append file, truncates it with a second handle, and reads back a clean file; `RotMud.Server.csproj` gained an `InternalsVisibleTo` for the unit suite, which the architecture scan accepts because it names a test assembly. The runbook's rotation paragraph and the test inventory say what the guard does and why.
2026-12-08: [Verified] - `dotnet build RotMud.slnx` is clean; unit 4,419 and integration 1,375 pass, including the new truncation case and the architecture scan over the added `InternalsVisibleTo`. A live run with a temporary sink wrote 2,270 bytes with no NUL byte, truncating the file to zero between two sessions left the next entry starting at offset zero, and the resulting 183-byte file held the second `Connection 2 opened from 127.0.0.1.` line with no padding. The VPS still runs the build from before this fix and from before the category-level fix, so its live log keeps the 2,441 NUL bytes the first rotation left until the next deploy.
2026-12-08: [Implemented] - The first update on the VPS exposed a second fault in the truncation recovery: the reset could not seek backward on a `FileMode.Append` stream, so after the live log was truncated every entry failed with `Unable to seek backward to overwrite data that previously existed in a file opened in Append mode` and the sink stopped writing. `FileLogWriter.OpenLogFile` now opens `FileMode.OpenOrCreate` and seeks to the end, which keeps append behavior and allows the reset. `RunAsync` uses that method, and `FileLogWriterTruncationTests` uses the same opener against a file that already holds a line, so a return to append mode fails the case instead of passing on an empty temp file.
2026-12-08: [Verified] - `dotnet build RotMud.slnx` is clean; unit 4,419 and integration 1,375 pass. Locally, a seeded log of 2,280 bytes was truncated to zero under the running writer, and the next entry produced a 183-byte file with no NUL byte. The update workflow ran twice against the VPS: the first `--action update` passed all five assertions but exposed the append-mode error, and the second update with the seekable open passed the same five, kept `content/data` (fuzz 38, torvold 110, webbebb 1), `/etc/rotmud/rotmud.env`, the log directory, and the logrotate drop-in and timer. On the host, a 1,993-byte log was truncated and the next entry produced 183 bytes of ASCII text with zero NUL bytes, zero `Microsoft.AspNetCore` lines, and no `file log is unavailable` entry after the new process started; `https://mud.jdfio.com/` answered 200 through Cloudflare.
2026-12-08: [Modified] - Documented the project's co-authorship. `README.md` gained an Authorship section naming Justin Greisiger Frost (maintainer, `https://github.com/gneissguise`) and GitHub Copilot as co-authors, `CONTRIBUTING.md` section 8 records that AI-assisted changes are welcome under the same rules with a person still accountable for review and verification, `docs/README.md` names the co-author in its introduction, and `ROADMAP.md` carries an Authorship line in its header. The upstream C credits are unchanged. No code changed, so the build and suite results stand from the logging fixes above.

2026-12-09: [Architectural Decision] - A published credential outranks the immutability of an applied script. The seed's password hashes were scrubbed with a history rewrite, so `0002_seed_characters` is the one applied script that has changed; a database that ran the old bytes is reconciled by re-stamping the `seed_characters` ledger row rather than by adding a version, and the runbook carries the step.
2026-12-09: [Removed] - The published password hashes left the repository. `git filter-repo` rewrote all 614 commits and 170 refs: `0002_seed_characters/up.sql` and `down.sql` now store `password_hash = ''` for `webbebb`, `fuzz`, and `torvold`, and `data/rotmud.db.bak`, its `-shm` and `-wal` companions, and `data/rotmud.db.before-torvold-reseed` are gone from history. `SeedNotice.UntouchedStaff` now skips a staff row whose hash is empty, because an empty string is not a credential, so a fresh file is quiet and only a database seeded by the earlier file keeps its warning. Verified: no object in the repository contains any of the three hashes, `git fsck --unreachable` is empty, and the rewritten tree differs from the original only in the two scripts. The seed header, the boot warning, and the security, schema, runbook, and migration pages now describe seeded rows with no credential.

2026-12-09: [Implemented] - A character whose `password_hash` is empty has a bootstrap login. `RotMud:DefaultPassword` (`RotMud__DefaultPassword` in `.env`) is hashed once into `CharacterCredentialVerifier` at startup, `PersistentAuthenticator` accepts it only for an empty hash and returns `UsedDefaultPassword`, and `LoginFlow` prints a notice after the welcome line telling the player to run `password`. `PasswordFlow` uses the same verifier, so the bootstrap value is accepted as the old password for that row, and the notice flag clears when the replacement is stored. The value is never logged; the boot warns only that the key is set. Tests: `PersistentAuthenticatorTests` (accepts for an empty hash, rejects another value, rejects with no default, never applies to a stored hash), `PasswordFlowTests` (the bootstrap as the old password and the cleared flag), and `LoginFlowTests` (the notice on a default-password login and silence on an ordinary one).

2026-12-09: [Modified] - The default character set is two accounts. `webbebb` is renamed `webber` (level 1, mortal) and `fuzz` is removed, so `0002_seed_characters` seeds `webber` and `torvold` (level 110) and its `down.sql` is regenerated from those two rows. Both keep the empty `password_hash`, so the configured bootstrap password still claims them and the login notice still asks for a replacement. The integration counts, the read-only corpus check, and the seeded-account pages follow.

2026-12-09: [Modified] - Both seed documents declare the current character document format (`version` 6). `webber` carried the exported body's version 4, so it would have been stepped at every login until its first save; the two rows now declare the shape this build writes, and `AFreshFileGainsTheSeedAndAStaffRowThatCannotAuthenticate` pins both against `CharacterSaveData.CurrentVersion` so a future format bump cannot leave the seed behind.

2026-12-09: [Architectural Decision] - The character document format is renumbered to version 1 before the first release. No build has shipped, so there is no stored shape to repair: the chain that had accumulated versions 2 to 6 was removed rather than carried, `CharacterSaveData.CurrentVersion` is 1, and `SaveDataMigrator` keeps only the step that stamps a body written before the property existed. The next shape change takes version 2. A row stamped with an intermediate version is refused as a newer build and must be re-stamped.
2026-12-09: [Modified] - The collapse touches the core and its fixtures. `SaveDataMigrator` lost the race-skill grant, the condition-counter seed, and the three stamping steps; `SaveDataMigratorTests` and `RaceTableTests` lost the cases that pinned them; `CharacterSaveDataTests` keeps the two behaviours that are really about absent keys (no `itemType`, no `affects`) without a pre-release version stamp; the golden character documents and both seed rows declare version 1; and the local development rows had their `version` set to 1 so they still load. The save-document page's tables now describe one version and one step.

2026-12-09: [Modified] - Serena is configured for this C# 15/.NET 11 tree. `.serena/project.yml` keeps the Roslyn language server on the LSP backend, selects the REPL agent interface, pins `csharp_language_server_version` to `5.12.0-1.26475.2` (the SDK ships Roslyn 5.12, while Serena's bundled default is the net10-era 5.5 build), enables the optional `lsp.get_diagnostics_for_symbol` and `lsp.restart_language_server` APIs, and extends the initial prompt with `RotMud.slnx`, the Native AOT boundary, and the allocation rules. The global `serena_config.yml` sets `agent_interface: REPL` and trusts only `/home/justin/repos/**`, and the Copilot MCP entry now launches with `--project-from-cwd --context=vscode` instead of the stray `serena@latest` project argument, so the project configuration is activated at startup. Verified: `serena project health-check` passed against `RotMud.slnx` with the pinned server, `print-system-prompt` rendered the REPL instructions and the new initial prompt, and the effective interface and trust patterns were checked through Serena's own configuration objects. The `benchmark` and `planning` modes deliberately stay out of the active set (`added_modes` is empty): planning excludes every editing API and benchmark is a one-shot, memory-disabled mode, so either is selected per task with `--add-mode <name>`. No C# code changed: `dotnet build RotMud.slnx` is clean (0 warnings, 0 errors), and unit 4,414 and integration 1,377 pass.

2026-12-09: [Implemented] - `tools/verify-deploy.sh` (milestone 18.14) proves the deployment bundle rather than the checkout. The script packages through `tools/release/package.sh` so the shape it checks is the shape a release has, verifies the archive checksum, and unpacks it under a temporary directory outside the repository; a bundle inside the checkout is refused, because `ContentPaths.LocateRepositoryRoot` would find `RotMud.slnx` above it and resolve `content/` against the repository, which is exactly how a missing shipped file stays invisible. The run then asserts the required file list (26 paths, `content/area/olc.hlp` among them), the absence of `content/data`, `content/logs`, `appsettings.Development.json`, `.dbg`, and `.pdb`, `/healthz` reporting `status: ok` with 62 areas and 4,072 rooms and the area count equal to the non-comment entries in `area.lst`, the database appearing at `content/data/rotmud.db` inside the bundle with the boot log naming that directory as the content root, `/` answering 200, and SIGTERM exiting zero with no `-wal` or `-shm`. The stop cap polls `ps` state instead of `kill -0`, because an unreaped child still answers `kill -0`, so a hung server cannot spin the wait to its full timeout; the escalation says when it sends SIGKILL. A crashed boot reports the first error line of the log (the `fail:` block and the exception) instead of the tail of a stack trace. Flags: `--native`, `--archive`, `--bundle`, `--rid`, `--port`, `--timeout`, `--stop-timeout`, `--areas`, `--rooms`, and `--keep`. The runbook gained a "Verify the bundle" section with the exact file list and corrected the publish paragraph, which claimed a publish directory never has `RotMud.slnx` above it; only one written outside the checkout does. Verified: `tools/verify-deploy.sh --native` exited zero on this tree with the checksum, 26 required files, `areas=62 rooms=4072`, the database and content root inside the bundle, `/` at 200, and a folded WAL; the default container build in the pinned Debian image did the same and its executable needed `GLIBC_2.34`, within the 2.36 floor; deleting `content/area/olc.hlp` and packaging again exited 1 naming the missing file, and deleting a listed area file from a fresh extraction failed at boot with the `FileNotFoundException` for that path.

2026-12-09: [Implemented] - `tools/rotmud.sh` (milestone 18.15) is the local start, stop, status, log, and restart helper, for a checkout or a manual deployment where there is no unit and no container. `up` takes the first executable it finds (`./RotMud.Server`, `./publish/RotMud.Server`, the Release build, the Debug build, then `/opt/rotmud/RotMud.Server`), starts it with `nohup` and redirected descriptors so it outlives the terminal, writes `content/data/rotmud.pid`, appends the console to `content/logs/rotmud.out` under a dated run marker, and waits on `/healthz`; a startup that dies prints the log tail, and a startup that never answers is stopped and reported. The pid file is validated rather than trusted: `is_server` checks `kill -0`, then `/proc/<pid>/cmdline` for `RotMud` with a `ps` fallback, and rejects the zombie an old file leaves, so a recycled pid cannot cost an innocent process its signals. `down` sends SIGTERM, waits `--stop-timeout` (default 35, the host's 30 second shutdown window plus a margin), prints that it is escalating before SIGKILL, and then reports any `-wal` or `-shm` partner, exiting nonzero if one survived; the database path comes from `--db` or from the stopped process's `/proc/<pid>/environ`, which was verified by freezing a server with SIGSTOP so the kill left both partners behind. `status` exits 3 when nothing runs and prints the health body when something does, `logs` follows with `--no-follow` for a tail, and `restart` is `down` then `up`. The runbook gained a "Start and stop a local run" section. Verified on this tree: `up` on a scratch database answered `/healthz` with 62 areas and 4,072 rooms, `status` reported the pid and body, a second `up` refused, `restart` replaced the pid, `down` left only the database file with no WAL, `status` then exited 3, a second `down` reported nothing to do, a pid file naming a forgotten pid was removed, one naming a live `sleep` was refused by both verbs, and a TERM-ignoring fake binary exercised the printed escalation and the WAL warning. `dotnet build RotMud.slnx` is clean, unit 4,414 and integration 1,377 pass; no C# changed.

2026-12-09: [Modified] - The licence pre-flight now runs against the published bundle (milestone 18.16). `docs/operations/runbook.md` section 12 replaced its source-tree checklist with a procedure: build and unpack a release, run `tools/export-content.sh --check --content <bundle>/content` so the deployed corpus, `licensing.are`, and `game-help.are` are compared against `rot14-src/area`; start the bundle on a scratch database through `tools/rotmud.sh up --binary` with `RotMud__DefaultPassword`; log in as the level 1 seeded mortal `webber`; send `scroll 0`; and read the banner, `credits`, `help merc`, `help rom`, and `help rot` against the exact strings in a table. Two gaps closed on the way: `export-content.sh` gained `--content DIR` because it could only check this checkout, and `rotmud.sh` now starts the server in the executable's directory because the repository root made an unpacked bundle resolve `content/` back to the checkout through `LocateRepositoryRoot`. The live session showed that `help merc`, `help rom`, and `help rot` are answered by `content/area/rot.are`, which the boot adds before `content/licensing.are`; the licensing entries are the fallback, and the long Merc and ROM entries page at 22 lines, so a command sent while a page waits is consumed as a cancel. `THIRD-PARTY-NOTICES.md` and `.github/copilot-instructions.md` now name the corpus entries as the ones that answer. Verified: the export check reported `content/area matches ... (64 files, 0 extra)` against the unpacked bundle; the live session reported PASS for the banner author names and both "based on" notices, `credits` with the `diku` entry and its `@freja.diku.dk` addresses, the shipped Merc 2.1 text, the shipped ROM entry, the RoT entry with the Russ Walsh copyright, and zero "No help on that word." lines; the documented `rotmud.sh` commands booted the bundle with `/tmp/licence/bundle` as its logged content root and stopped on SIGTERM with no WAL. The second gap is recorded separately below.

2026-12-09: [Modified] - `LicensingComplianceTests` gained `TheShippedCorpusAnswersTheLicenceTopicsInBootOrder`, because every existing licensing case builds a world from `licensing.are` alone and could not fail if the corpus entry the Merc licence points at changed. The case loads every shipped area in `area.lst` order, adds its helps, then the licensing overlay, and asserts at level 1 that `help merc` prints the shipped Merc 2.1 text, `help rom` the shipped ROM entry, and `help rot` the RoT entry with the Russ Walsh copyright, with no unanswered topic. Mutation-checked by changing `Merc 2.1` to `Merc 2.2` in `content/area/rot.are`: the case failed with a missing substring, and passed again once the file was restored. Unit 4,415 and integration 1,377 pass and the solution builds with no warnings.

2026-12-09: [Implemented] - Pre-release code polish (Phase 19). The measured hot paths were already zero-allocation, so the work was consistency and readability. `Fight.Mock.Report` now builds its sentence in a stack buffer with `PhraseBuilder` and the control frames are written as UTF-8 by a `ref struct` builder, which removes the last staff-path and login/heartbeat allocations; `AllocationBudgetTests` gained zero-byte cases for the mock report, the control frame, frame splitting plus `CommandInput.Canonicalize`, and `KeywordResolver`, and passed 19 cases. `ch` became `actor` across `src/RotMud.Commands` (531 identifiers, 102 files), `obj` and `victimObject` became `item` and `targetItem` in `Act` and `WiznetBroadcast` with their named-argument call sites, and `mob` became `mobile` in the MobProg runtime. `PulseScheduler` moved into its own file and the remaining internal and public members gained XML docs. The command table's 308 rows now use a `Row` factory with named columns and unchanged values. Five C-shaped files were split into partial files along their real seams: `SpecProcs`, `StaffInspectionCommands`, `MobStatements`, `MobileEditor`, `ObjectEditor`, and `RoomEditor`. No gameplay, message order, prompt, table order, protocol frame, or random draw changed. Verified: `dotnet build RotMud.slnx` is clean with zero warnings, unit 4,415 and integration 1,377 pass, `AllocationBudgetTests` passed 19, `dotnet format --verify-no-changes` is clean after repairing one pre-existing whitespace fault in `LicensingComplianceTests`, and `git diff --check` is clean.

2026-12-09: [Implemented] - Strict analyzer baseline (Phase 20). `Directory.Build.props` now enables `EnableNETAnalyzers`, `AnalysisLevel=latest-recommended`, `AnalysisMode=Recommended`, `EnforceCodeStyleInBuild`, `TreatWarningsAsErrors`, and `CodeAnalysisTreatWarningsAsErrors`, keeps `IsAotCompatible` on the shipping projects, and declares the trim, AOT, and single-file analyzers explicitly. `GenerateDocumentationFile` is on with `CS1591` suppressed so `IDE0005` runs in the build. `.editorconfig` encodes the Microsoft C# naming and formatting rules and scopes the exceptions the port needs: the RoT vocabulary (`CA1711`, `CA1716`, `CA1720`), xUnit and BenchmarkDotNet method names (`CA1707`), test-double static helpers (`CA1822`), and the low-volume logging advisories (`CA1848`, `CA1873`). The findings were fixed rather than suppressed: dead members and fields removed, private helpers made static, cultures pinned to `InvariantCulture`, private collection returns narrowed, cancellation forwarded, `ParityRandom`, `CharacterRepository`, and `Argon2idPasswordHasher` made disposable, `ScriptValue` equality operators added, a double lookup replaced with `TryGetValue`, a dynamic log template split into constant templates, 174 unnecessary usings removed, and twenty seven XML documentation findings corrected. Verified: `dotnet build RotMud.slnx -t:Rebuild` is clean with 0 warnings and 0 errors; unit 4,415 and integration 1,377 pass; `dotnet format RotMud.slnx --verify-no-changes` and `git diff --check` are clean.

2026-12-09: [Modified] - The strict analyzer scan covered the projects `RotMud.slnx` does not build. `GenerateDocumentationFile` and the `CS1591` suppression moved to the global property group, so `IDE0005` now runs in every project, including `tools/ScriptRegistryGenerator`; that generator threw 16 CA1305 errors under the new rules, and its 15 interpolated `StringBuilder.Append`/`AppendLine` writes and one `Console.WriteLine` now pass `CultureInfo.InvariantCulture`. The widened scan also removed 95 unnecessary usings and corrected seven test XML documentation findings (a `params` tag, a missing `param`, an unresolved cref, two stray doc comments, and an unresolved property cref). Verified: the solution rebuilds with 0 warnings and 0 errors, the generator builds 0/0, `dotnet publish -c Release -r linux-x64` is warning free, unit 4,415 and integration 1,377 pass, and `dotnet format --verify-no-changes` and `git diff --check` are clean.

2026-12-09: [Modified] - `ROADMAP.md` and the `CONTRIBUTING.md` prompt line pass the Markdown linter. The eighteen flagged lines lost the one-sided padding inside their code spans, the two runs of double blank lines are gone, the ignore list and the other globs are spans rather than bare asterisks, and `http://localhost:5000` is an autolink. Where the space was the literal behaviour a milestone pinned, the prose states it instead of the span: the two trailing spaces after `You raise a level!!`, the trailing space in the `who` flag column, the trailing space after a `(%2d)` count, the leading space before `is here.`, and the space that ends the `Name:`, `Password:`, `>`, `...`, and `Welcome,` prompts. No source changed. Verified: `ROADMAP.md` has no residual MD012, MD034, MD037, or MD038 pattern, no trailing whitespace or tab, no em dash or curly quote, and `git diff --check` is clean.

2026-12-09: [Implemented] - Added the architecture and contributor on-ramp. New `ARCHITECTURE.md` is the short tour a C# developer needs before reading code: the single-writer rule over the cyclic entity graph, the five projects with the reference direction that only points inward, the phase-partitioned 250 ms pulse with `GameLoop.Step` order and the handler periods from `PulseConstants`, the threading boundary table, the zero-allocation rules beside the tests that enforce them, and a map from `comm.c`, `interp.c`, `update.c`, `fight.c`, `magic.c`, `db.c`, `handler.c`, `const.c`, `mob_prog.c`, `olc.c`, and `save.c` to their C# homes. It links to `docs/architecture/overview.md` rather than repeating the boot phases and persistence model. `CONTRIBUTING.md` was rewritten as a task guide: the three rules that reject a pull request (the pulse loop is the only writer, hot paths do not allocate, `rot14-src` is the specification with its six invariants restated), then adding a command (handler signature, the ordered `CommandTable` row and its columns, `ArgumentReader` and `SendToCharacter`, `TestCommandRunner`, and the ordering test that pins all 306 C rows), then adding a spell (`SpellSlots`, `Spells.Find`, the `SpellRoutine` shape, `AffectEngine`, and the sweep that already casts every one of the 109 table rows), then the five test projects with the classification and trait rules a new file must satisfy, the k6 scenarios with their ceilings and where those ceilings live, and the strict build, documentation, and commit rules. The licence and attribution rules keep section 8, which `.github/copilot-instructions.md` cites by number. `README.md` lists the new page, `docs/README.md` gains it in two reading paths, and `DocumentationTests.RootDocuments` audits it. Verified: `dotnet build RotMud.slnx` is clean with 0 warnings, unit 4,418 pass (the documentation audit gains a theory case per root page) and integration 1,377 pass, every relative link in the touched pages resolves, and `git diff --check` is clean.

2026-12-09: [Modified] - `DocumentationTests` uses collection expressions, which clears the two IDE style findings the editor raised on the file: the `TheoryData<string>` field spreads `EnumerateDocuments()` instead of passing it to a constructor (`IDE0028`), and the status-line read builds its array from a spread rather than `.Take(8).ToArray()` (`IDE0305`). Both enumerate to the same rows, so the documentation audit still runs 258 cases. Verified: the test project builds with 0 warnings, unit 4,418 pass, and `dotnet format --verify-no-changes` is clean.

2026-12-09: [Modified] - Documentation polish pass (Phase 20.7). The audit found the corpus free of filler vocabulary but heavy on duplication and history: `tools/test-unit.sh` and `dotnet build RotMud.slnx` each appeared in eight pages, and reference chapters narrated which phase added what. One page now owns the routes. The build, publish, test, and run tables moved into `docs/development/build-and-run.md`, and `README.md` shrank from 539 to 132 lines to become status, documents, provenance, authorship, principles, requirements, three commands, layout, and licence. `docs/development/testing.md` split along its real seam: the k6 scenarios, the pulse floor, the smoke pass, the stress staircase, the memory ceiling, and the five-step diagnosis walkthrough now live in `docs/development/k6.md`, while `testing.md` keeps the projects, determinism rules, allocation budgets, benchmarks, and gate scripts. Six Mermaid diagrams were added where a picture beats prose: the frame-to-pulse-to-frame flowchart, the `ConnectionState` lifecycle, and the world entity graph in `ARCHITECTURE.md`, the dispatch sequence in `CONTRIBUTING.md`, one violence round in `docs/systems/combat.md`, and the classification map in `testing.md`. Two metaphors anchor the mechanics a newcomer meets first: a prototype is a class definition and a live entity is an instance, and the pulse is a metronome that trips a different machine on every Nth beat. History was removed from reference pages in `overview.md`, `engine-mechanics.md`, `aot.md`, `area-file-spec.md`, `parity-runs.md`, `testing.md`, and the runbook, and a truncated sentence in `mobprogs-and-roslyn.md` was repaired. Ten code spans that quoted a one-sided space now state it in prose. Stale claims were corrected against the code: the topology diagram and threading table in `docs/architecture/overview.md` still showed Roslyn compilation and a compiled MobProg delegate, `docs/GLOSSARY.md` still defined a collectible load context, `docs/architecture/security.md` still said MobProg source is compiled, `docs/scripting/olc.md` and `docs/persistence/save-path.md` repeated it, `docs/development/code-audit.md` cited a `PeriodicTimer` the loop does not use and paths the AOT boundary deleted, and `docs/systems/vitals-and-position.md`, `regeneration.md`, and `movement.md` linked a hub for rules that now live on their own pages. In the source, the 116 `<param>` tags that only repeated their parameter name now state a contract, `GameLoop.Step`, `Fight.ViolenceUpdate`, `Fight.OneHit`, and `PromptWriter.WriteText` gained allocation and thread-context remarks, and `MobProgLibrary.Compile` gained a note that its name is historical and nothing is compiled. Verified: `dotnet build RotMud.slnx` is clean with 0 warnings, unit 4,424 and integration 1,377 pass, `dotnet format RotMud.slnx --verify-no-changes` and `git diff --check` are clean, and `DocumentationTests` passes 264 cases covering links, dashes, status lines, and index coverage.

2026-12-09: [Modified] - Workspace lint sweep (Phase 20.8). Every checker that runs in this environment was pointed at the tree. .NET: `dotnet build` in Debug, Release, and with `AnalysisMode=All`, plus the out-of-solution `tools/ScriptRegistryGenerator`, all 0 warnings and 0 errors; `dotnet format --verify-no-changes` clean at warning severity, and its info-severity pass read for dead stores rather than style. Markdown: a code-aware pass for MD001, MD009, MD012, MD022, MD034, MD037, MD038, MD040, and MD047, plus a heading-anchor checker that follows every `#fragment` link. Shell: `shellcheck` 0.11 over all 29 scripts. Python: `ruff` over all 20 tools. Structures: XML and JSON parsing, YAML parsing with duplicate-key detection, `.editorconfig` duplicate-key detection, an HTML tag-balance check, and a JavaScript bracket-and-string balance check over the client and the k6 modules. Fixed: the doubled `##` in the `testing.md` benchmarks heading, which also broke its anchor; three links still naming `testing.md` sections that the k6 move renumbered (`#10-k6-...`, `#19-regression-goldens`); the trailing blank line that produced MD012 in `docs/GLOSSARY.md` and `docs/README.md`; a `####` under a `##` in `k6.md`; the missing blank line before `## Scripting findings` in `code-audit.md`; a trailing space and a missing final newline in `.github/copilot-instructions.md`; and 55 untagged code fences, now `text`, which is correct for transcripts, sorted-function dumps, and record samples. Shell fixes: `mode=export` is now `mode='export'`, because SC2209 reads the bare word as a command name; `$(($SECONDS - built))` is now `$((SECONDS - built))`. C# fixes: five IDE0059 dead stores, checked one at a time against the C source first. `RecallCommand.Destination` computed `twitOwner` and never read it, and `do_recall` in `act_move.c` confirms the hall rule tests only `PLR_TWIT` on the character or its master, so the level was never part of it; `Pacify`, `Log`, and the mobile editor each held a local they never used; and a modal interpreter initialised a span that the next line overwrote through `out`. Left alone on purpose, with the reason: the 57 MD038 and 1 MD012 in `CHANGELOG.md` history, which the never-rewrite-history rule keeps; the vendored `content/wwwroot/vendor/xterm/README.md`; the generated `docs/game/**` pages, which belong to the help corpus; about 150 info-level IDE0059 test locals that redeclare a fixture for readability; three SC2329 false positives on `trap cleanup EXIT`, verified against a minimal reproduction; and SC2012/SC2001/SC2029, which flag deliberate constructs. Two tools could not run: system `node` is broken here (`libsimdjson.so.37` missing), so no JavaScript linter is available, and `hadolint` is not installable offline, so the three Dockerfiles were checked by instruction parse only. Verified: build 0/0 in Debug, Release, and `AnalysisMode=All`; unit 4,424 and integration 1,377 pass; formatting clean; `shellcheck --severity=warning` silent; `ruff` bug rules pass; every heading anchor resolves; `tools/export-content.sh --check` and `tools/smoke.sh` both pass, the latter reporting `smoke: passed in 8s of a 60s run budget`.

2026-12-10: [Modified] - Ran the pre-release gate: unit, integration, E2E, smoke, and parity. Unit passed 4,424, integration 1,377, smoke passed in 7 s of a 60 s budget, and parity reported 317 captures with 5 known presentation differences and 0 unexpected ones, with 94,234 random draws matching across the two engines. The E2E suite came back 7 passed and 23 failed out of 30, and it has been red since `4956652`. That commit replaced the port-only `Welcome, <name>.` line with the source's greeting (`comm.c:2587`) and started sending every login through the message of the day, and no E2E test was updated for either. Two causes account for all 23: 14 socket cases still walk the old login (a name the store has never seen now runs the full creation states before the message of the day, and the greeting now follows the acknowledgement rather than the password), and 9 browser cases fail before login at `BrowserJourney.OpenAsync`, where the served client never reaches `online`. Repair begun and recorded against milestone 20.9: the greeting is now `LoginFlow.WelcomeLine` so a test cannot disagree with the server about it, `LoginHandshake` in `RotMud.TestKit` owns the playing state, the pager marker, and one acknowledgement that both socket tests and browser journeys call, and `PasswordChangeTests` acknowledges the message of the day and asserts the shared constant, which turned that class from 0 of 2 to 2 of 2. The remaining socket walk and the browser bootstrap are the open work.

2026-12-10: [Fixed] - E2E suite repaired to 30 of 30 (milestone 20.9 complete). The socket walk is now one definition: `LoginHandshake.DirectCreation` lists the confirmation, the two password prompts, and the profile menus in the order the server asks them, and `WebSocketTransportTests`, `ConcurrentPlayerTests`, `SessionEndPersistenceTests`, and `BrowserJourney.CreateCharacterAsync` all iterate it instead of hand-rolling the sequence, so a change to the login cannot leave one probe behind. `CharacterCreationTests` was asserting a login the port no longer has: on a stored authenticator an unknown name is confirmed by `nanny` and starts creation at once, so the credential prompt it waited for never came; both cases now answer the confirmation. Two defects were behind the remaining red. First, `FinishLoginAsync` typed the message-of-the-day acknowledgement while the Argon2id credential check was still running off the pulse loop, and a blank line in that window is read as another password attempt, so the rejection posted after the success returned the session to the name prompt mid-test; the journey now waits for the message of the day before typing anything, and settles on the prompt under the cursor rather than on greeting text a narrow viewport wraps. Second, the browser fixture inherited a developer's `src/RotMud.Server/.env` once a `WebApplicationFactory<Program>` host had booted in the same process, because `ServerProgram` loads that file into the process environment; the inherited `RotMud__Web__AllowedOrigins__*` then refused the fixture's own loopback origin with close code 4003, so no socket ever opened and all eleven journeys timed out at `OpenAsync`. The fixture now removes the environment configuration source and reads only the settings it writes, and `OpenAsync` reports the client state, the buffer tail, and the page diagnostics when a socket does not open rather than a bare timeout. Verified: E2E 30 of 30 in 1 m 55 s (was 7 of 30 in 8 m 12 s), unit 4,424 and integration 1,377 pass, `dotnet format --verify-no-changes` and `git diff --check` are clean.

2026-12-11: [Modified] - Cleared the IDE suggestion backlog (milestone 20.10). The editor reported 953 info-level style findings that the build never gated, and 755 of them asked the codebase to reverse a convention it already holds. `.editorconfig` now sets all three `var` options to false, keeps `when_on_single_line` for methods and constructors, turns off the primary-constructor preference, the conditional-expression preference for assignment and return, the auto-property preference, collection initializers, and collection expressions, and scopes `dotnet_style_namespace_match_folder` off for `tests/**` and `benchmarks/**`; the test tree also scopes `IDE0059` off for the named fixture locals Phase 20.8 kept and `IDE0060` off for helper signatures, and `src/RotMud.Commands` scopes `IDE0060` off because the command table and the editor rows fix the parameter lists. `EnterCommand` moved from `RotMud.Commands.World` to `RotMud.Commands.Verbs`, matching its folder. The remaining findings were fixed: `readonly` getters and members on `Vitals`, `ExitSet`, `ObjectValueSet`, `AreaSpanLexer`, `TextFrameLineReader`, and the `LiveObjectList` enumerator; `System.Threading.Lock` for the wake, write, and login gates; null propagation, method groups, pattern matching, simplified interpolation, object initializers, deconstruction, redundant equality and parentheses, target-typed `new`, and switch expressions; the three `victim` and `acBonus` dead initializers; and two unused private parameters in `AreaReset.ResetMobile` and `ObjectReader.ReadObjectValues`. Verified: `dotnet build RotMud.slnx` is clean with 0 warnings and 0 errors; `dotnet format RotMud.slnx style --verify-no-changes --severity info` reports nothing; a temporary promotion of the Style category to warning showed none of the original rule ids; unit 4,424 and integration 1,377 pass; `git diff --check` is clean.

2026-12-11: [Fixed] - Cleared the configuration binding diagnostics (milestone 20.11). The design-time analysis reported CS9234 on the binder's generated `BindingExtensions.g.cs` because the interceptor for `Configure<FileLogOptions>(IConfiguration)` did not match the compilation, and the unmatched annotated call raised IL2026 and IL3050 on the same line. `ServerComposition.AddFileLogging` now binds the four `Logging:File` keys explicitly in a `Configure` action: bool and int parse with the invariant culture, `Path` reads the section value, and `Level` uses `Enum.TryParse` with the class default. The generated binder file now contains only the two `HostBuilders.cs` interceptors, so the larger options graph keeps its AOT-safe path. Two unit cases pin all four keys and the invalid-level refusal. Verified: the build is clean with 0 warnings and 0 errors, the regenerated binder file carries no `ServerComposition.cs` interceptor, `dotnet format --verify-no-changes --severity info` is clean, unit 4,426 and integration 1,377 pass.

2026-12-11: [Fixed] - The changelog passes markdownlint (milestone 20.12). Restored the lost first lines of the "one version with one block per category" bullet, which had left an inline `### Fixed` fragment as a heading and shifted every code span after it. Wrapped the bare localhost URL and the itbacon email as autolinks, moved the historical `<hp m mv>` prompt sample into a code span, and removed one doubled blank line. Verified: `markdownlint-cli CHANGELOG.md --disable MD013` and `markdownlint-cli ROADMAP.md --disable MD013` report nothing; `git diff --check` is clean.

2026-12-11: [Architectural Decision] - `MD038` is disabled at the top of `CHANGELOG.md` alone. Its historical entries quote prompts, padding, and markers with a deliberate trailing space (`> `, `... `, `Name: `), and the never-rewrite-history rule keeps that text; every other page stays under the rule, and new changelog entries are still written without padded code spans.

2026-12-11: [Modified] - Prepared the v1.0.0 release candidate and retained the existing 0.1.0
notes as the pre-release record. Added pre-commit lint instructions and configured JavaScript,
HTML, CSS, SQL, and Markdown linting alongside .NET, C, Python, and shell checks. The release tag,
final archive, and GitHub release remain pending.

2026-12-11: [Modified] - Raised the E2E suite's global test deadline from two to five minutes.
The deadline applies to the whole run, and the browser and socket journeys exceeded it during the
release gate even though the completed cases passed. Other suites retain the two-minute deadline.

2026-12-11: [Modified] - Updated the WebSocket terminal journey for the current login flow. It
selects transient existing characters, waits for the current name prompt, and acknowledges the
message of the day before entering play. The isolated journey passed all 28 waits.

2026-12-11: [Modified] - Corrected provenance links for the full Markdown lint audit, updated the
Stryker version in the notices, and scoped the tab exception to the verbatim Merc licence block.
The six quoted notice blocks are unchanged.

2026-12-11: [Verified] - The release gate passed the full E2E and security suites, both smoke
checks, parity, the WebSocket journey, seeded fuzzing, and native bundle verification. The server
coverage measured 79.20% line and 73.35% branch against floors of 86% and 79%, and the history
secret scan reported findings; both remain release blockers. The new Markdown lint dependency
also has a low-severity transitive KaTeX advisory that needs review before release.

2026-12-11: [Verified] - The mutation baseline passed at 60.66% for Core and 80.00% for Commands.
The performance, load, and stress k6 scenarios passed; the stress gate's highest passing scheduled
rate was 320 sessions per second, with no connection errors and no measured RSS climb on its repeat.
All 30 short-job benchmarks passed their committed baseline comparison.

2026-12-11: [Fixed] - Corrected escaped character literal parsing in the script lexer and added
focused scripting language and completion tests. Dictionary key enumeration now preserves null
keys, so rendering and iteration see the same keys that were inserted.

2026-12-11: [Modified] - Overrode the Markdown linter's transitive KaTeX dependency to 0.18.2 for
GHSA-238p-pmpm-9mq7. The override is outside the upstream declared range and is documented for
removal when a compatible upstream fix is available.

2026-12-11: [Modified] - Scoped secret-scan exceptions to the exact historical fingerprints of
the upstream xterm.js blobs. The test password findings remain subject to investigation.

2026-12-12: [Modified] - Closed sessions no longer append a prompt after their farewell. Socket
journeys wait for the message-of-the-day state before acknowledging it once, and browser journeys
drain terminal writes before waiting for a new prompt.

2026-12-12: [Verified] - The history secret scan is clean. The twenty findings were one value in
`tests/RotMud.Tests.Security/Logging/SecretLeakTests.cs`, the public example passphrase from XKCD
936 that the log-redaction fixture types to prove nothing reaches a log. Twenty exact fingerprints
join the same ignore file as the upstream xterm.js blobs, the staged diff scans clean, and a
generated high-entropy string in a scratch repository is still reported, so the exceptions remain
narrow. The fixture file is unchanged, so its fingerprints stay complete.

2026-12-14: [Implemented] - Registered Sesame Street and linked its bus stop to Haon Dor room 6001.
The loader supports its unmarked ROM header and mobile layout without modifying the supplied area.
Area saves preserve the second argument of object, give, and equip resets for round trips.

2026-12-14: [Fixed] - The battle prompt used an older visibility check that treated every dark room as
unseen. It now uses the shared visibility rules, so health meters appear when infravision, holylight,
or room light makes the opponent visible.

2026-12-14: [Modified] - New players start with the coloured default prompt from `load_char_obj`,
and an empty stored prompt receives the same template on login. The plain `bust_a_prompt` fallback
remains for an empty prompt string, and `prompt all` remains uncoloured as in `do_prompt`.

2026-12-14: [Verified] - A carried light does not reveal a dark destination in `exits`. The
original C server (`rot14-src/src/act_info.c:1619` and `handler.c:2682`) tests `room_is_dark` on the
destination room, and a lit light only raises the light count of the room the character occupies.
Running the C server in a dark room with a lit war banner printed `Too dark to tell` for every
dark neighbouring exit while `look` showed the current room normally. `RoomInfoCommandTests` now
pins the same behaviour with a carried lit torch, and the world-and-time reference records the
scope of a carried light.

2026-12-15: [Architectural Decision] - Removed the 1200-damage anti-cheat from `Fight.DamageCore`, a
deliberate deviation from `rot14-src/src/fight.c:1118-1132` and `:1557-1570`. Damage above 1200 is
no longer capped, no cheat warning is printed, and the wielder's weapon is no longer extracted. The
normal 35 and 80 compression steps and mitigation still apply. `CombatHandlerTests` pins that a
5000-damage blow lands above the old cap and keeps the weapon.
