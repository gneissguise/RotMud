# Persistence and Database Design

**Status:** Reference. Implemented through milestones 6.1 to 6.26. The store lives in
`RotMud.Server/Persistence`, the document type in `RotMud.Core/Serialization`, and the schema plus
its content in `migrations/`. This page is the contract; the code implements it.

| Piece | Type | Job |
| --- | --- | --- |
| `SqliteDatabase` | `RotMud.Server.Persistence` | Connection string, WAL and connection pragmas, and the call that applies the migrations |
| `MigrationRunner` | `RotMud.Server.Persistence.Migrations` | Applies the ordered scripts in `migrations/` and records each one in `schema_migrations` |
| `MigrationLedger` | `RotMud.Server.Persistence.Migrations` | The `schema_migrations` table: what ran, when, and against which checksum |
| `CharacterRepository` | `RotMud.Server.Persistence` | `LoadAsync`, `LoadPasswordHashAsync`, `CreateAsync`, `SaveAsync`, `CountAsync` |
| `CharacterSaver` | `RotMud.Server.Persistence` | Snapshots a character on the pulse thread into a bounded queue |
| `CharacterSaveWorker` | `RotMud.Server.Persistence` | Drains the queue and writes, one row at a time, off the loop |
| `CharacterSaveData` | `RotMud.Core.Serialization` | The JSON document plus its source-generated context |
| `AreaStore` | `RotMud.Server.Persistence` | Reads and writes the area documents a builder saved |
| `AreaSaver` | `RotMud.Server.Persistence` | Renders an area on the pulse thread and queues the row |
| `AreaSaveWorker` | `RotMud.Server.Persistence` | Drains the area queue off the loop |
| `AreaOverlay` | `RotMud.Server.Persistence` | Lays the stored documents over the parsed corpus at boot |
| `NoteRepository` | `RotMud.Server.Persistence` | Note board rows, and the legacy record parser the import uses |
| `WizListRepository` | `RotMud.Server.Persistence` | Roster rows, and the legacy `wizlist.txt` parser |
| `LegacyImport` | `RotMud.Server.Persistence` | Imports the old board and roster files once, when a table is empty |

## 1. Shape of the store

Player characters use a hybrid layout:

- A small relational shell for identity, lookup, and cross-player queries.
- One JSON document per character for the full object graph.

The goal is a single clustered index seek to hydrate a player, with no joins,
no per-skill rows, and no recursive object-table traversal. SQLite in WAL mode
is the default engine. PostgreSQL `jsonb` is an acceptable alternative with the
same column contract.

## 2. SQLite configuration

Applied on every connection open:

```sql
PRAGMA journal_mode = WAL;
PRAGMA synchronous = NORMAL;
PRAGMA foreign_keys = ON;
PRAGMA busy_timeout = 5000;
PRAGMA temp_store = MEMORY;
```

Notes:

- WAL allows one writer and concurrent readers. Keep a single writer task so
  write transactions never contend.
- `synchronous = NORMAL` is the usual WAL balance: durable against process
  crashes, small exposure on power loss. Use `FULL` for a financial-grade
  deployment if that trade is acceptable.
- `busy_timeout` prevents transient `SQLITE_BUSY` failures during checkpoints.

## 3. Schema

The shape is not written in C# any more. A brand new database is an empty file, and the boot replays
the ordered scripts under `migrations/` through `MigrationRunner`, which records each version in
`schema_migrations(version, name, checksum, applied_at, down_checksum)` and mirrors the newest one into
`PRAGMA user_version`. The format and the rules for writing a version are in `migrations/README.md`;
the statements themselves are the contract from here on, and the DDL below is a transcription of
`migrations/0001_initial_schema/up.sql` kept for readers.

A database that already has tables and no ledger predates the runner, so it is adopted rather than
migrated. `SchemaShape` captures the live objects with `sqlite_master` and `PRAGMA table_info`, applies
the first script to a scratch database in memory, and compares the two. Equal shapes mean the version
is recorded without running it; a difference means the boot refuses and names the object or column,
because crediting a file that is nearly right would hide the column that is missing for good. The
comparison is structural on purpose: SQLite stores statement text exactly as written, and the retired
C# constant indented every statement by eight spaces, so two identical shapes do not have identical
`sqlite_master` text. A refusal writes nothing at all, not even the ledger table.

Content is a version too. The rows a fresh world needs are `INSERT` statements in a migration, so the
boards, the roster, a saved area, or a report list ships in the repository rather than in whatever
file a particular machine happened to keep. `--migrate dump --table T` prints those statements; the
operator redirects them into the next free version and writes a `down.sql` that deletes the same keys.
The legacy `data/boards` import still runs when its table is empty, which is how a database that
predates the snapshots converges: once a snapshot carries roster entries the table is no longer empty
and the import does nothing, so there is one rule rather than two.

`0002_seed_characters` is the shipped example, and the reason it is not the export verbatim. It
meets databases that already hold those rows, including the one it came from, so it assigns no ids
and inserts each row only when no character of that name exists: a default set fills gaps. Its
`down.sql` deletes a row only while the row is still byte-identical to the snapshot, so a rollback
can only remove what rolling forward puts back. The rows carry Argon2id hashes for a published
password and one is an implementor, which is recorded in `docs/architecture/security.md` and paid for
by a boot warning that names a seeded staff row until somebody saves it.

`--migrate snapshot --table T` writes a version with those properties already in it: the exported
rowid is dropped, each row is guarded on the table's natural key, the down script compares before it
deletes, and the pair is proved on a fresh file that replays the earlier versions. It refuses a table
that an earlier `seed_` version already covers, since content in migrations is append only and two
seeds of one table would ship their union.

### Which phase a new store belongs to

One rule decides where a new table is read. A store that ships with the build, is identical on every
machine, and must be replayed rather than edited is read in phase one and never written: the corpus,
the licence file, the songs, and the migration scripts themselves. A store whose contents are
players' or builders' facts is read in phase two and written as rows: areas, the saved area order,
boards, reports, the roster, bans. Phase one runs first and cannot see what phase two applies; phase
two arrives after and can override it. A character is the exception that proves it, read at login
rather than in either phase. The migration pass itself runs before phase one, because it is what
makes the shape those readers rely on.

### The script format

A version is a directory, `migrations/<NNNN>_<name>/`, holding `up.sql` and `down.sql`. Both are
required. Versions apply in ascending numeric order and roll back in reverse, each inside one
`BEGIN IMMEDIATE` transaction that also records its ledger row and moves `PRAGMA user_version`, so a
failing statement leaves the file at the version before it. `migrations/README.md` is the format and
the rules for writing one; this paragraph is only the summary.

The ledger records a hash of both files, `checksum` for `up.sql` and `down_checksum` for `down.sql`,
because the way out of a version is history too. A row written before the second column existed reads
as null and is not blamed for a hash it never had; the column is added by the runner when it opens an
older ledger, since the ledger is the one table it owns outright and cannot migrate itself.

Three refusals keep the ledger honest. A checksum that no longer matches either script on disk means
an applied version was edited, which forks history, so it is refused with both hashes printed. A
ledger that is not a prefix of the scripts means a newer build wrote the file, which is refused the
same way a character document from a newer build is. And `PRAGMA user_version` is checked against the
ledger on every run: it is written with each apply and revert so an outside tool can read the level in
one query, and a file where the two disagree is a file something wrote without keeping them in step.
`status` asks the same three questions before it prints, so the health check cannot report `applied`
for a file the next boot will reject. Boot only ever rolls forward; `--migrate down --to N` is an
operator verb with a printed plan and a backup first, and `--migrate verify` proves the newest
versions apply and revert on a throwaway replay before a release ships them.

```sql
CREATE TABLE characters (
    id              INTEGER PRIMARY KEY,
    name_normalized TEXT    NOT NULL,
    account_id      INTEGER,
    level           INTEGER NOT NULL DEFAULT 0,
    clan_id         INTEGER,
    password_hash   TEXT    NOT NULL,
    updated_at      TEXT    NOT NULL,
    data            TEXT    NOT NULL,
    CHECK (length(name_normalized) BETWEEN 1 AND 32),
    CHECK (level BETWEEN 0 AND 110)
);

CREATE UNIQUE INDEX ux_characters_name   ON characters (name_normalized);
CREATE INDEX        ix_characters_level  ON characters (level);
CREATE INDEX        ix_characters_clan   ON characters (clan_id);
```

| Column | Rule |
| --- | --- |
| `id` | Stable surrogate key. Never reuse. |
| `name_normalized` | Player name lowercased with the invariant culture, trimmed. This is the login key. |
| `account_id` | Optional account grouping. `NULL` for standalone characters. |
| `level` | Cached from `data` for ranking queries. Not authoritative. |
| `clan_id` | Cached from `data` for clan rosters. Not authoritative. |
| `password_hash` | Argon2id PHC string. Never a legacy `crypt` hash. |
| `updated_at` | ISO 8601 UTC, for example `2026-10-24T14:05:11Z`. |
| `data` | `CharacterSaveData` JSON. Opaque to SQL. |

Index rationale:

- `ux_characters_name` makes login a unique index seek.
- `ix_characters_level` supports who lists and leaderboards without parsing
  JSON.
- `ix_characters_clan` supports clan rosters.

Do not add indexes on JSON fields. If a field becomes a query target, promote it
to a column and keep it in sync in the same transaction.

### The ban list

Bans live in the same file, in a table of their own, rather than in the
`ban.txt` the source used. One store, one backup procedure, and one set of WAL
settings is worth more than file-format compatibility for a list this small.

```sql
CREATE TABLE bans (
    id     INTEGER PRIMARY KEY,
    name   TEXT    NOT NULL,
    level  INTEGER NOT NULL DEFAULT 0,
    flags  INTEGER NOT NULL DEFAULT 0
);

CREATE UNIQUE INDEX ux_bans_name ON bans (name COLLATE NOCASE);
```

- `flags` is the six-bit `BAN_*` vector, stored as an integer because it never
grows past six bits.
- `level` is the trust of whoever set the record, which is the ceiling for
changing or lifting it.
- Only a record carrying `BAN_PERMANENT` is written, so a temporary ban
disappears on restart. That filter is the only difference between `ban` and
`permban`.
- The table is rewritten from the newest snapshot inside one transaction, so a
write lost to a crash self-corrects on the next change.
- `BanStore` reads the table once at boot into an in-memory snapshot. The login
path reads that snapshot and never queries the table.
- This table raised `PRAGMA user_version` to 2.

### Area documents

`asave` used to write `.are` files. It writes rows now: the corpus under `ROT1_4Src/area` is
read-only ground truth, and a container has exactly one writable path, the database.

```sql
CREATE TABLE area_documents (
    file_name  TEXT    PRIMARY KEY,
    area_vnum  INTEGER NOT NULL,
    text       TEXT    NOT NULL,
    updated_at TEXT    NOT NULL,
    CHECK (length(file_name) BETWEEN 1 AND 128)
);

CREATE TABLE world_documents (
    name       TEXT PRIMARY KEY,
    text       TEXT NOT NULL,
    updated_at TEXT NOT NULL
);
```

- `file_name` is the corpus identity of an area: the name `area.lst` lists and the loader records
  in the header. The OLC number (`area_vnum`) is derived from load order, so it is a value here
  rather than part of the key; a row that matched the wrong area would be worse than one that
  matches none.
- `text` is the full `AreaWriter.Write` output, so the row is parsed by the same `AreaLoader` the
  corpus uses and nothing else has to know where an area came from.
- `world_documents` holds the small named texts that are neither an area nor a character. The one
  key in use is `area.lst`, the load order `asave list` saves; when it is absent the file on disk
  is the seed.
- `AreaOverlay` applies every row after the corpus is parsed and before the world is assembled, so
  each area is registered exactly once. A row that no longer parses, or that names a file the
  corpus does not have, is logged and skipped, and the corpus copy stays live.
- This table raised `PRAGMA user_version` to 3.

### Boards, reports, and the roster

The note boards, the `bug`, `typo`, `dump`, and `shutdown` reports, and the immortal roster were
files under `data/boards`. They are rows now, so a container has one writable path.

```sql
CREATE TABLE notes (
    kind      INTEGER NOT NULL,
    seq       INTEGER NOT NULL,
    sender    TEXT    NOT NULL,
    date      TEXT    NOT NULL,
    stamp     INTEGER NOT NULL,
    recipient TEXT    NOT NULL,
    subject   TEXT    NOT NULL,
    body      TEXT    NOT NULL,
    PRIMARY KEY (kind, seq),
    CHECK (kind BETWEEN 0 AND 5),
    CHECK (seq >= 0)
);

CREATE TABLE reports (
    id      INTEGER PRIMARY KEY AUTOINCREMENT,
    channel TEXT    NOT NULL,
    stamp   TEXT    NOT NULL,
    author  TEXT    NOT NULL,
    text    TEXT    NOT NULL
);

CREATE INDEX ix_reports_channel ON reports (channel, id);

CREATE TABLE wizlist (
    ordinal INTEGER PRIMARY KEY,
    name    TEXT    NOT NULL COLLATE NOCASE,
    level   INTEGER NOT NULL,
    CHECK (level BETWEEN 0 AND 110)
);

CREATE UNIQUE INDEX ux_wizlist_name ON wizlist (name);
```

- `notes` holds one row per posted note, in board order. `kind` is the board and `seq` its
  position, which is what lets the listings number from the head without a sort. A board write
  replaces every row inside one transaction, the file rewrite the source did without the file.
- `reports` is append-only: `bugs`, `typos`, the `mem.txt` dump, and `shutdown.txt` are channels,
  and the id keeps posting order.
- `wizlist` is the roster in display order, one row per immortal. An empty roster is an empty
  table; the source unlinked the file instead.
- A legacy file is imported once, when its table is empty, by `LegacyImport`. After that the
  database is the source and `RotMud:BoardsDirectory` is never read or written again.
- This table raised `PRAGMA user_version` to 4.

## 4. JSON document: `CharacterSaveData`

The document carries its shape in a `version` property, which is the field
`CharacterSaveData.CurrentVersion` writes. `SaveDataMigrator` decides what the read path does
with it:

| Stored version | Result |
| --- | --- |
| Above `CurrentVersion` | Refused as `NewerBuild`. The login answers with
  `LoginFlow.IncompatibleCharacterMessage` and closes with 4003, and the row is left exactly as
  it was, so a downgrade costs nothing but the session. |
| Equal to `CurrentVersion` | Returned as it stands, with no copy and no step. |
| `0`, or no `version` property at all | Walked through the ordered step list and returned at the
  current version. The source-generated reader leaves an absent member at default, so a body
  written before the property existed is the same case as an explicit zero. |
| Below `0` | Refused as `UnknownOlder`, because no build has ever written it. |

The migrated document is the login's working copy; the row keeps its old version until the
character is next saved. Nothing on the read path writes.

The step list is a chain, one entry per version it produces:

| Step | What it repairs |
| --- | --- |
| 1 | Stamps the version, so a body that predates the property has a starting point. |
| 2 | Grants the bonus skills the character's race hands out, which `fread_char` re-adds on every load in the source. A skill already trained is left alone. |
| 3 | Seeds the four condition counters on a body that has no `conditions` array, which would otherwise log in hungry. A body that carries them keeps them. |
| 4 | Stamps the version that introduced the instance half of a carried object. Nothing is rewritten: an item body without the new keys restores each of them from its prototype. |
| 5 | Stamps the version that introduced the character affect list. An older body has no such key, so it loads with no affects and keeps the `affectedBy` and `shieldedBy` vectors it stored, because a bit can be justified by worn equipment that the login re-wears. |

**Do not copy the sample below.** It shows an older shape, with named skill keys
and an `equipment` object, and the port stores neither: skills live in one dense
`learned` array and a worn object is a carried object with a wear slot. The
sample is kept to show the intent. The authoritative key list is
`CharacterSaveData` itself, and `docs/persistence/save-path.md` summarizes it.

```json
{
  "version": 1,
  "name": "Aragorn",
  "race": "human",
  "class": "warrior",
  "vitals": {
    "hit": 420,
    "maxHit": 420,
    "mana": 100,
    "maxMana": 100,
    "move": 300,
    "maxMove": 300,
    "stun": 0
  },
  "currency": { "platinum": 2, "gold": 17, "silver": 640 },
  "attributes": { "str": 18, "int": 13, "wis": 12, "dex": 15, "con": 16 },
  "flags": {
    "act": "512",
    "affectedBy": "0",
    "shieldedBy": "128",
    "comm": "33554432",
    "wiznet": "0"
  },
  "skills": { "sword": 95, "parry": 80, "rescue": 74 },
  "affects": [
    {
      "type": "bless",
      "where": "affects",
      "level": 20,
      "duration": 12,
      "modifier": 0,
      "location": "none",
      "bitvector": "0"
    }
  ],
  "equipment": {
    "wield": { "vnum": 3021, "condition": 90, "contents": [] },
    "body":  { "vnum": 3010, "condition": 75, "contents": [] }
  },
  "inventory": [
    { "vnum": 3030, "condition": 100, "contents": [] }
  ],
  "roomVnum": 3001,
  "timestamps": { "createdAt": "2026-01-04T09:00:00Z", "lastPlayedAt": "2026-10-24T13:58:02Z" }
}
```

Rules:

- **Flag vectors are unsigned decimal strings.** `ulong` values above 2^53
  lose precision if a consumer parses them as JSON numbers in JavaScript.
  Strings keep the full 64 bits explicit. Convert with a `JsonConverter<ulong>`
  that uses `ulong.TryParse` and `ToString` on the invariant culture.
- **Vitals use `int` and cap at 32,767.** `maxHit`, `maxMana`, `maxMove` are
  derived from class, level, and constitution, but the saved maxima are
  authoritative for restoring the character.
- **`stun` is a round counter**, not a vital. It is an `int` with no maximum.
- **Currency is 3-tier.** Platinum, gold, and silver only. `Currency.Normalize`
  runs before save so no field exceeds its base: silver < 100, gold < 100.
- **Played time is a banked counter.** `played` and `lastLevel` are the source's
  `Plyd` and `LLev` keys, both whole numbers. The bank is raised at write time by
  adding the session that is ending, so nothing has to be flushed on a logout. The
  session's own start, `logon`, is deliberately absent: it is a host timestamp for
  the current connection, not part of the character.
- **A carried object carries its own half.** `items` holds one entry per object, nested for
  contents, and each entry keeps what an edit can change: `keywords`, `shortDescription`, and
  `description` (which `set obj` and `restring` write), `extraDescriptions` (which `sign`
  writes), `affects` (where an enchant and acid's `APPLY_AC` etch live), `extraFlags`,
  `wearFlags`, `clan`, `class`, `cost`, and `weight`. Every one of those is nullable and null
  means "take the prototype's value", because a restring may legitimately write an empty string
  and the fallback cannot be inferred from the value.
- **A character's affects travel too.** `affects` holds one entry per live affect on the character
  and on the pet, the `Affc` line of `fwrite_char` and `fwrite_pet`: the skill slot, `where`,
  level, duration, modifier, location, and bit vector. A duration of `-1` is a permanent effect.
  The record is what lets a flag expire and what the poison tick reads, so it outweighs the
  vectors: two of the seven fields would restore the flags alone and nothing would ever wear off.
  A spell's numeric modifier is not applied again on load, because the stored armour class, hit
  roll, damage roll, stat modifiers, and saving throw already include it.
- **Hunger, the wimp threshold, and the saving throw are carried.** `conditions`
  is the four-counter `Cnd` key in the source's order (drunk, full, thirst,
  hunger), `wimpy` is `Wimp`, and `savingThrow` is `Save`. All three are live
  state rather than derived figures, so a character who logs out hungry logs in
  hungry, and the wimp-out they set survives. A body that predates the keys keeps
  a new character's counters and zero for the other two.
- **Skills are a dense `learned` array.** `CharacterSaveData.Learned` holds one
  percentage per `skill_table` slot, in table order, because the generated table
  is fixed at build time and a slot index is what every skill check needs. A
  document written by a table of a different length is normalised on load by
  taking the shorter of the two. The earlier plan to key skills by name was
  dropped with the generated table: a name lookup would cost a scan on the read
  path for a case the build already prevents.
- **Held groups are a parallel `knownGroups` array.** `CharacterSaveData.KnownGroups`
  holds one flag per `group_table` slot, in table order, for the same reason and
  with the same normalisation. It is not derived from `learned`: a character can
  hold a group while one of its members is still at one percent, and `gain`
  refuses a group that is already held.
- **The `wiznet` vector and the `who` card travel with the character.** `CharacterSaveData.Wiznet`
  is the twenty-bit staff preference word the `wiznet` command toggles, and `WhoDescription` is the
  ten-column card `string <name> who` writes. Both are preferences a player would expect to survive
  a reconnect, and neither is derivable from anything else in the document.
- **Board read state is six stamps, not six lists.** `CharacterSaveData.NoteReadStamps`
  holds the newest posting stamp the character has read on each board, dense by
  board kind. A note is unread when its own stamp is newer, so nothing per note
  has to be stored and `catchup` is one assignment. The boards themselves are not
  in the character document: they are world state, stored in the `notes` table.
- **Carried objects are persisted as a recursive item tree.** `CharacterSaveData`
  stores a flat `items` list in carrying order, and each entry nests its own
  `contents`. An entry keeps the prototype vnum, the per-instance level, the wear
  slot, the timer, the enchanted flag, and the five `value` slots, because those
  are the only things that can differ from the prototype. Hydration goes through
  `ApplyTo(character, world)`: the world turns each vnum back into an instance, and
  an entry whose vnum is no longer loaded is dropped rather than guessed at.
  Equipment is not a separate list; a worn object is a carried object whose
  `wearLoc` is not `WearSlots.None`.
- **The example above is still aspirational in two places.** It shows named skill
  keys and an `equipment` object; the implemented document uses the dense
  `learned` array and the single `items` tree instead.
- **Affects mirror `AFFECT_DATA`**: type, where, level, duration, modifier,
  location, bitvector.
- **Containers are recursive.** `contents` may nest. Enforce the legacy
  `MAX_NEST` limit of 100 while saving and refuse deeper graphs with a
  diagnostic.
- **`version` is mandatory on write and tolerated when absent.** Every document this build writes
  carries `CurrentVersion`. A stored body that names a version this build does not know is refused
  whole rather than read halfway, and a body with no version at all is stepped forward from the
  oldest shape.
- **Player preferences travel with the character.** `title`, `description`, `prefix`, `color`,
  `channelColours`, `aliases`, and `forgotten` are the state the preference verbs write. `aliases`
  is an ordered list of name and substitution pairs, capped at five on load as well as on write,
  and `forgotten` is the list of names the channel broadcast skips. `channelColours` is a short
  byte array in palette order, where 0 keeps the channel's own colour; a document with more
  entries than the palette has slots is trimmed rather than rejected.

## 5. Read path

```sql
SELECT data FROM characters WHERE name_normalized = @name LIMIT 1;
```

Steps:

1. Normalize the requested name.
2. Execute the unique index seek on a pooled connection.
3. Deserialize `data` with the source-generated `JsonSerializerContext`.
4. Rehydrate the entity graph: create the `Character`, attach vitals, currency,
   flags, skills, affects, inventory, and equipment.
5. Rebind room and object references through `MudWorld` indexes. Objects store
   vnums in JSON and become live instances during rehydration.
6. Step the document forward with `SaveDataMigrator`, or refuse the login if this build cannot
   read it, then queue the character for the loop.

The read runs off-loop and completes by enqueuing the hydrated character. The
loop never awaits the database.

## 6. Write path

```sql
INSERT INTO characters
    (name_normalized, account_id, level, clan_id, password_hash, updated_at, data)
VALUES
    (@name, @account, @level, @clan, @hash, @updated, @data)
ON CONFLICT(name_normalized) DO UPDATE SET
    account_id    = excluded.account_id,
    level         = excluded.level,
    clan_id       = excluded.clan_id,
    password_hash = excluded.password_hash,
    updated_at    = excluded.updated_at,
    data          = excluded.data;
```

Ordering rules:

1. On the pulse loop, build a `CharacterSaveData` snapshot. This is the only
   step that reads live entity state.
2. Hand the immutable DTO to the single writer task.
3. Serialize and execute the statement in one transaction.
4. On failure, log and retry once with backoff. Never retry on the loop.

Autosave runs on a tick counter (not wall clock) and writes dirty characters
only. Quit and link-death saves are queued ahead of autosave work. A clean
shutdown drains the writer queue with a bounded timeout.

## 7. Legacy ASCII pfile migration

Legacy files live in `ROT1_4Src/player/` (git-ignored). They are tag based, for
example:

```
#PLAYER
Name Aragorn~
Pass <crypt output>~
Levl 30
Clas warrior~
Race human~
HMV  420 420 100 100 300 300
Plat 2
Gold 17
Silv 640
Act  B
AfBy A
ShBy H
Sk 95 'sword'
Affc 'bless'   1  20  12   0   0          0
End
```

Mapping:

| Pfile tag | Destination |
| --- | --- |
| `Name` | `name_normalized` and `name` |
| `Pass` | Not imported; see below |
| `Levl` | `level` and `vitals` derivation input |
| `Clas`, `Race`, `Sex` | `class`, `race`, `sex` |
| `HMV` | `vitals.hit`, `maxHit`, `mana`, `maxMana`, `move`, `maxMove` |
| `HMVP` | Permanent maxima, retained for recalculation |
| `Plat`, `Gold`, `Silv` | `currency` |
| `Act`, `AfBy`, `ShBy` | `flags.act`, `affectedBy`, `shieldedBy` |
| `Comm`, `Wizn` | `flags.comm`, `flags.wiznet` |
| `Sk <n> '<name>'` | `skills[name] = n` |
| `Gr '<group>'` | Group membership list |
| `Affc '<type>' ...` | `affects[]` |
| `Alias`, `Forget`, `Dupes` | String arrays |
| `Cnd` | Condition array |
| `Attr` | `attributes` |
| `Pet` block | Nested pet document or a separate row |
| `Room` | `roomVnum` |
| `LogO` | `timestamps.lastPlayedAt` |

Password migration:

- `Pass` is a 1990s Unix DES `crypt` hash (13 characters, unsalted in practice).
  It must not be carried forward as the active verifier.
- Import the row with `password_hash` set to a sentinel such as
  `"!legacy-reset"` and force a password reset on first login.
- Never re-hash the DES output. That would preserve the weak input.
- Optionally verify the old password once at import time and immediately
  replace it with Argon2id, but only on a trusted offline machine.

Import behavior:

- Idempotent upsert by `name_normalized`.
- `--dry-run` prints counts and conflicts without writing.
- Report unmapped tags instead of silently dropping them.
- Preserve the original pfile bytes in a read-only archive directory.

## 8. Password hashing

Parameters:

| Parameter | Minimum |
| --- | --- |
| Algorithm | Argon2id (hybrid) |
| Salt | 16 bytes from `RandomNumberGenerator.GetBytes` |
| Memory | 65,536 KiB (64 MiB) |
| Iterations | 3 |
| Parallelism | 2 |
| Output | 32 bytes |

Store the PHC string:

```
$argon2id$v=19$m=65536,t=3,p=2$<base64 salt>$<base64 hash>
```

Verification:

1. Parse the PHC string. Reject unknown algorithms or versions.
2. Recompute with the stored salt and parameters.
3. Compare with `CryptographicOperations.FixedTimeEquals`.
4. If the stored parameters are below the current policy, rehash the plaintext
   after a successful verify and update the row in the same transaction.

Additional rules:

- `RandomNumberGenerator` only. Never `System.Random` for salts, tokens, or
  secrets.
- Never log passwords, hashes, or salts. Log the outcome and the account id.
- Rate-limit login attempts per account and per source address.
- The hash is stored in the relational shell, never inside the JSON document.

## 9. Backup and retention

- Back up with `sqlite3 path.db ".backup backup.db"` or the online backup API,
  not by copying a live WAL file pair.
- Run `PRAGMA wal_checkpoint(TRUNCATE)` on clean shutdown.
- Keep daily backups for 14 days and a monthly archive for 12 months.
- Character deletion is a soft delete (`deleted_at`) with a 30-day grace window,
  then a hard delete that also removes the row.

## Related

- [Security model](../architecture/security.md)
- [Operations runbook](../operations/runbook.md)
