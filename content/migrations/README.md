# Migrations

The database is empty by default. Its shape arrives from the scripts in this directory, applied in
order at boot, and every version that runs is recorded in the `schema_migrations` table so the same
file can be brought forward again and taken back on purpose.

## The format

One directory per version, named `<NNNN>_<name>`:

```text
content/migrations/
  0001_initial_schema/
    up.sql      what applying this version does
    down.sql    what taking it back out does
  NNNN_name/    the next concern, in its own directory
    up.sql
    down.sql
```

Rules the loader enforces:

- The leading digits are the version. They are compared as a number, so `9_thing` comes before
  `10_other` even though a string sort would not. Zero padding is conventional, not required.
- Both files are required. A version a database cannot leave is a version nobody can test, so a
  missing `down.sql` fails the boot rather than the day an operator needs the way out.
- Two directories may not claim the same version.
- The directory is an immutable input, like the area corpus. The server reads it and never writes
  it, and it is baked into the image rather than mounted.

## What the runner does

1. Opens the file and creates `schema_migrations(version, name, checksum, applied_at)` if it is not
   there. That is the only schema the C# owns.
2. Reads the ledger and checks it against the scripts on disk. The ledger has to be a prefix of the
   scripts: the same versions, in the same order, with the same checksums.
3. Applies each pending `up.sql` inside one `BEGIN IMMEDIATE` transaction, which also inserts the
   ledger row and moves `PRAGMA user_version` to that version. A statement that fails rolls the
   whole script back, so the file stays at the version before it and the boot stops with the script
   named.
4. Logs one line per applied version.

Two situations are refused rather than repaired:

| Situation | Why it stops |
| --- | --- |
| A ledger checksum does not match the script on disk | An applied script is history. Editing one forks the database, so the fix is a new version that changes the same thing. |
| The ledger holds versions this build does not ship | The file was migrated by a newer build. Going back needs the scripts that build shipped. |

Boot only rolls forward. Rolling back is an operator verb with a target version and a printed plan,
which lands with the CLI milestone.

## Writing one

- One concern per version. A version that adds a column does not also seed a table.
- Never edit a version that has run anywhere. Add the next number.
- Write the `down.sql` at the same time as the `up.sql`, while the shape is in your head.
- Prefer `INSERT` with every column named and rows in primary-key order, so a diff of the script
  reads like a diff of the table.
- `0001_initial_schema` is the whole baseline and uses `IF NOT EXISTS` so replaying it over a
  database that predates the ledger is how that database is credited with version 1. Do not copy
  that habit into a later version: a new version should fail loudly if the thing it creates is
  already there.
- A snapshot of content is `--migrate dump --table T` redirected into a new directory, with a
  `down.sql` that deletes the same keys. Do not commit an empty snapshot as a placeholder: an
  applied script can never be edited, so the first real snapshot gets its own number.
- Both files are hashed into the ledger, so editing either an applied `up.sql` or its `down.sql` is
  refused as a fork. `--migrate verify` proves the newest versions apply and revert on a throwaway
  replay of the history, which is the one check a `down.sql` cannot make about itself; run it before
  a release ships a version.
- Prefer `--migrate snapshot --table T`, which writes the directory for you: a guarded `up.sql` with
  no exported rowid, a `down.sql` that compares before it deletes, and a round trip on a fresh file
  before the command returns. It refuses a table an earlier `seed_` version already covers, because
  content here is append only and a second seed would ship the union of both. `dump` stays for the
  cases the verb will not take.
- A content snapshot meets files that are already played, including the one it was exported from,
  so it is not a bulk copy. Two edits turn `dump` output into a default set: drop the exported
  `id` so SQLite assigns the rowid, and guard each row with
  `INSERT ... SELECT ... WHERE NOT EXISTS` on its natural key. `0002_seed_characters` is the
  worked example. Its `down.sql` compares the credential and the document before deleting, so a
  row somebody has changed since is left alone.

## Ten minutes to a fresh database

```bash
rm -f content/data/rotmud.db content/data/rotmud.db-wal content/data/rotmud.db-shm
dotnet run --project src/RotMud.Server/RotMud.Server.csproj
```

The boot log reports the version it reached and how many scripts it applied.
