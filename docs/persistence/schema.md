# Persistence and Database Design

**Status:** design contract for Phase 6 (milestones 6.1 to 6.5). The schema
below is the target; no persistence code exists yet.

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

## 4. JSON document: `CharacterSaveData`

The document is versioned. `schemaVersion` is the first field and drives
migration on load.

```json
{
  "schemaVersion": 1,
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
- **Skills are keyed by stable names**, not C `skill_table` indexes. Names
  survive reordering of the table; indexes do not.
- **Affects mirror `AFFECT_DATA`**: type, where, level, duration, modifier,
  location, bitvector.
- **Containers are recursive.** `contents` may nest. Enforce the legacy
  `MAX_NEST` limit of 100 while saving and refuse deeper graphs with a
  diagnostic.
- **`schemaVersion` is mandatory.** Unknown versions are refused, not guessed.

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
6. Apply ROM 2.4 or schema migrations in memory, then queue the character for
   the loop.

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
