# Schema Migrations

**Status:** Operator guide. The six `--migrate` verbs, which one to reach for, the
snapshot workflow, the refusals, and how to verify a release. The script format
itself is `content/migrations/README.md`. Checked against the port on 2026-12-07.

The database starts as an empty file. Its shape comes from the ordered scripts under
`RotMud:MigrationsDirectory`, which boot applies before anything reads a store, recording each
version in `schema_migrations(version, name, checksum, applied_at)` and mirroring the newest one into
`PRAGMA user_version`.

Two rules sit under everything below: an applied script is never edited, and boot never rolls
back. A restart can only move a database forward, so an unplanned restart can never delete a row.

## 1. The six verbs

All six exit without serving. Run them from the publish directory, where the
native executable is:

```bash
./RotMud.Server --migrate status
./RotMud.Server --migrate up [--to N] [--dry-run]
./RotMud.Server --migrate down [--to N] [--dry-run] [--force]
./RotMud.Server --migrate dump --table T
./RotMud.Server --migrate snapshot --table T
./RotMud.Server --migrate verify [--dry-run]
```

A source build runs from `src/RotMud.Server`, where the verbs take the same
form against the framework-dependent build output:

```bash
dotnet bin/Release/net11.0/RotMud.Server.dll --migrate status
./bin/Release/net11.0/RotMud.Server --migrate status
```

The apphost beside the DLL is the same build without the `dotnet` prefix. A framework-dependent
publish keeps the DLL form, `dotnet publish-fd/RotMud.Server.dll --migrate status`, and a
self-contained runtime bundle runs its apphost, `./publish-sc/RotMud.Server --migrate status`.
Only the native AOT publish has no DLL, so it uses `./RotMud.Server` as above.

Put host arguments, such as `--urls`, before `--migrate`; everything after the switch belongs to the
verb. Settings resolve exactly as they do for a normal run, so `RotMud__DatabasePath` and a `.env`
file both apply.

## 2. Which verb for which situation

| Situation | What to do |
| --- | --- |
| A release adds versions | Nothing. Start the server; the boot applies them and logs one line per version |
| You want to see where a file stands | `--migrate status`, which prints every version with its `applied_at` or `pending` |
| A release must be rolled back | `--migrate down --to N --dry-run`, then the same without `--dry-run`, after a backup |
| You want to undo the newest version only | `--migrate down`, with no target |
| You are about to ship new versions | `--migrate verify`, which applies and reverts them on a throwaway replay of the history |
| A development file must be emptied | `--migrate down --to 0 --force`. This runs the baseline's `down.sql`, so every table goes |
| You want a table as a committed snapshot | `--migrate snapshot --table T`, which writes and proves the version |
| The file was seeded by a snapshot | Delete the seeded accounts before the server is reachable, and rotate any row an older seed left with a hash. See [Security posture](runbook.md#11-security-posture) |

Back up before a downgrade. A `down.sql` is destructive by definition: a schema revert drops columns
and the data in them, and a content revert deletes rows. The rule for writing one is that it removes
only what its own `up.sql` put there, which is what `0002_seed_characters` demonstrates by comparing
the row before it deletes it, but a backup is what makes a mistake recoverable.

## 3. Taking a content snapshot

The rows a fresh world needs are migrations too, so a deployment gets its content from the same
review as its code. One verb writes the version:

```bash
# See what is actually in the table before you export it.
sqlite3 content/data/rotmud.db "SELECT COUNT(*) FROM wizlist;"

# Write the next free version, with a guarded up script and a matching down, and prove it.
./RotMud.Server --migrate snapshot --table wizlist

# Read both files, then commit them.
cat content/migrations/0003_seed_wizlist/up.sql content/migrations/0003_seed_wizlist/down.sql
```

The verb makes every decision that a hand-written snapshot gets wrong. It writes the exported rowid
down rather than shipping it, because a surrogate id belongs to one file and not to a row; it guards
each row on the table's natural key, so the version fills gaps in a database that already holds those
rows instead of failing on a `UNIQUE` constraint; and its down script deletes a row only while every
column still holds the seeded value, so a rollback can only remove what rolling forward puts back. It
then proves both halves on a fresh file that replays the earlier versions: the rows appear, the down
script removes exactly them, and applying again restores them. A version that cannot prove itself is
deleted rather than left behind, and the refusals name what to do instead.

Two rules remain. An applied snapshot is never edited, even by one byte: the checksum refuses it, and
the fix is a new version that changes the same thing. And one table gets one seed version, because
content in migrations is append only: a second snapshot of the same table would ship the union of
both, and its down script could not tell the rows the earlier version wrote from its own. The verb
refuses that case and says so.

`--migrate dump --table T` is still there for a table the verb will not snapshot, or when you want
the raw `INSERT` statements to shape by hand. It writes nothing at all: redirect it into
the next free version yourself, and write a `down.sql` that deletes the same keys.

When a snapshot was taken by hand, the ledger stops a version running twice, but that is not enough
on its own: the file it was exported from is already migrated and already holds those rows.
`content/migrations/0002_seed_characters` is the worked example of the guards the verb now generates.

`dump` writes to standard output and never to a file. `snapshot` is the one verb that writes: the two
scripts it generates go into the migrations directory, and the temporary file it proves them on is
deleted before the command returns. That is a checkout-and-commit workflow, not something that runs
inside the serving image, which is why the one-writable-path rule still describes the process that
plays the game.

## 4. Refusals, and why they are refusals

- **A checksum mismatch, in either file.** An applied script was edited. History cannot be
  rewritten, because a database that ran the old statement has a different shape, and the way out
  of a version is history too: the ledger keeps a hash of `down.sql` beside the one for `up.sql`,
  so editing either is refused the same way. Add a new version that changes the same thing. The one
  recorded exception is the rewrite that blanked the seed's published hashes, which changes neither
  shape nor rows; the runbook has the one-time re-stamp for a database that applied the old file.
- **A ledger and a `user_version` stamp that disagree.** `PRAGMA user_version` is written with every
  apply and revert so an outside tool can read the level with one query, and it is checked against
  the ledger on every run. Two records of one fact that drifted apart means the file was written by
  something that did not keep them in step, and neither can be trusted.
- **A ledger this build does not know.** The file was migrated by a newer build. Use the release
  that wrote it, or restore a backup.
- **A target below the baseline without `--force`.** That is every table gone. The command says so
  before it asks.
- **A failing statement.** Each version runs in one transaction, so the file stays at the version
  before it and the boot or the verb stops with the script and the error named.

The first two are what `status` checks before it prints anything, and it exits non-zero when either
is the answer: a health check that reported `applied` for a file the next boot will reject would be
worse than no check at all.

## 5. Verifying a release

`--migrate verify` answers the question a `down.sql` cannot answer about itself: has it ever run?
It replays the shipped history into a throwaway file up to the version the live database has
installed, captures the shape and the row count of every table, applies everything newer, captures
again, reverts to the installed version, and compares. Then it applies once more and compares
again.

```bash
./RotMud.Server --migrate verify --dry-run   # what it would exercise
./RotMud.Server --migrate verify             # do it
```

It never writes to the live file, so it is safe to run against production before a release. When
nothing is pending it takes the newest applied version and proves its round trip instead, which is
what an operator wants to know before a downgrade. A failure names the version and what did not come
back, and there are two things to look for: a shape that did not return, and a table whose row count
did not, which means a down script did not remove what its up script inserted.

`verify` proves the scripts round trip. The other half of a release check proves that the server
which ships them serves the upgraded file, and that is the smoke gate's release variant:

```bash
tools/smoke.sh --release --database rotmud.db
```

It copies the file with SQLite's backup, applies the pending versions to the copy, requires `status`
to report `0 pending`, counts the copy against the source so a migration that dropped rows fails
before the server is allowed to serve it, and then boots the server against the copy and plays one
session. It reads the live file once and never writes it, so it is as safe against production as
`verify` is. The pass itself, its budgets, and what it does not prove are in
[testing](../development/testing.md#the-smoke-pass).

## 6. In a container

`content/migrations/` is an image input, like the corpus: baked into the image, opened read only, and never
written by the process. That is what keeps the running container to one writable path, the SQLite
file. `status`, `up`, `down`, and `dump` only read the scripts, so none of them needs write access to
them, and `ReadOnlyCorpusTests` boots a fresh database from a scripts directory with every write
permission removed, which is the proof that a container can migrate at all. `snapshot` is the
exception: it writes the scripts it generates, so it belongs on a machine with a checkout. The image
never needs it, because a version has to be reviewed and committed either way.

## Related

- [Runbook](runbook.md): build, ports, configuration, startup, shutdown, health, backup, and incidents.
- [Schema](../persistence/schema.md): what the versions are building.
- `content/migrations/README.md`: the script format and the loader's rules.
