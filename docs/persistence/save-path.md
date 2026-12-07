# Persistence: character documents

**Status:** Reference. How a character travels from the pulse loop to the store and
back: the write path, stopping, session end, the read and creation paths, the
deviations from ROT, and the operating notes. Checked against the port on
2026-11-04.

Three pages cover this area: [`schema.md`](schema.md) for the database contract,
[`save-document.md`](save-document.md) for the JSON body itself, and this page for
how a character actually travels from the pulse loop to disk.

## 0. The read path, and the boot order

The write path below is per character. The world itself is read once, by `WorldBoot`, after one
step that is neither phase:

0. **The shape.** `BuildDatabase` opens the file, sets WAL, and runs `MigrationRunner.Apply`
   against the scripts under `RotMud:MigrationsDirectory`, logging
   `Migrations: {Applied} applied, {Pending} pending, at version {Version}.` before anything reads a
   store. The scripts are immutable inputs: read only, baked into the image, never written.

   A change to a stored shape is a new version, never an edit: a new column is a new script, and an
   applied script is history because the ledger's checksum refuses the change. The same rule
   covers the document body, where `SaveDataMigrator` steps an older body per row at login.
1. **Files only.** The area corpus in `area.lst` order, `content/licensing.are`, and the song
   file beside the corpus. A missing corpus directory aborts the boot; a missing licence file or
   song file warns.
2. **Database only.** `area_documents` replaces the corpus copies, the `world_documents` listing
   reorders the areas, `notes` and `wizlist` load the boards and the roster (importing the legacy
   `content/data/boards` files once, when a table is empty), and the MobProgs compile against the finished
   world.

Each phase logs one line with what it produced. The rule for a new store is the point of the
split: a store in phase one can never see what phase two applied, and a store in phase two always
arrives after the corpus and can override it. Nothing in `rot14-src/` or `content/` is ever
written; the database is the only writable path.

## 1. The write path

```text
save / quit (pulse thread)
    -> ICommandSink.SaveCharacter(character)
        -> CharacterSaver.Save(character)          snapshots to CharacterSaveData
            -> bounded Channel<CharacterSaveData>   capacity 512, drop-oldest
                -> CharacterSaveWorker              IHostedService loop
                    -> CharacterRepository.SaveAsync
                        -> UPDATE characters ...

PULSE_TICK (every 240 pulses, 60 s)
    -> AutosaveHandler.Execute() -> CharacterSaver.Save(each player)
```

Three rules make this safe:

1. **Snapshot on the loop, write off it.** A character's fields are only coherent
   on the pulse thread, so `CharacterSaver.Save` reads them there and produces an
   immutable document. Everything after that point touches no live object.
2. **One writer.** SQLite in WAL mode allows a single writer, so writes are
   serialised twice: by the queue/worker pair and by a semaphore inside the
   repository. Contention becomes ordering, not `SQLITE_BUSY` retries.
3. **Drop the oldest snapshot.** Two pending saves of one character differ only
   in age. Dropping the older one keeps the row converging on the newest state
   and bounds memory during a save storm.

A failed write is logged and the worker continues. Losing one snapshot mid-session
is recoverable at the next save; stopping the worker would silently end persistence
for everyone.

## 1a. Stopping

The one moment that rule does not cover is a stop, because the queue a halt fills
has no next save. `ServerControl.Halt` snapshots every attached player and then
calls `StopApplication`, so the drain has to happen after the token is cancelled:

```text
SIGTERM / shutdown (pulse thread)
    -> ServerControl.Halt -> CharacterSaver.Save(each player)
    -> host stop
        -> CharacterSaveWorker.StopAsync
            -> CharacterSaver.Complete()          closes the writer
            -> await the loop                     reads to the end of the queue
                -> CharacterRepository.SaveAsync  CancellationToken.None
```

All three persistence queues (`CharacterSaver`, `CharacterDeleter`, and
`BanStore`) therefore expose `Complete()` and a `ReadAllAsync()` that takes no
token, and each worker creates its loop with `Task.Run`, keeps the task, and awaits
it. None of them derives from `BackgroundService`: that base class defers the start
of `ExecuteAsync` and its `StopAsync` returns on the first of the loop task or the
stopping token, so a drain built on it can report success without draining.
`HostOptions.ShutdownTimeout` is 30 seconds, which is room for a full 512 entry
queue at the project's write cost.

A host that has to know a character is durable does not poll the table:
`CharacterSaver.WaitForWriteAsync` completes after the loop stores a snapshot, and
`CharacterSaveWorker` reports each write back to the saver. Any stored snapshot
wakes every waiter, which is enough because the waiter re-reads its own row. Take
the task before reading the row, so a write that lands in between is not missed.

## 1b. Session end

A socket that dies is a session that ends, and the character leaves the world as
soon as it does. ROT 1.4 never has this problem: a lost client link goes link-dead
and stays in the world until `check_reconnect` collects it, so the player file is
still on disk and still current. The port detaches immediately, so the snapshot is
queued first:

```text
socket dropped (receive loop ends)
    -> world.EnqueueAction(teardown)            runs on the pulse thread
        -> CharacterSaver.Save(character)       snapshot while it still owns things
        -> character.LeaveRoom()
        -> world.RemoveCharacter(character)
        -> ReleaseCarried(character.Carrying)   drops the object tree from the index
```

The order is the same one `quit` uses, and it matters: `ReleaseCarried` detaches the
carried objects from the world list right after the snapshot, so a save taken later
would describe a character who owns nothing. The next login rebuilds the tree from
the document.

`Program` also resolves `ServerOptions` from `IConfiguration` after the host is
built, rather than binding a copy on the line after `CreateBuilder`, because a
configuration source added by a test host is merged during `Build`. The probe
fixtures depend on that: `RotMudServerFactory` and `PersistentLoginServerFactory`
keep their database in a temporary file and choose the authenticator, and before
this the eager copy ignored both.

## 2. The read path

`PersistentAuthenticator` runs the whole attempt on the thread pool, because
Argon2id at the project floor costs tens of milliseconds:

1. Normalise the name (`trim`, invariant lowercase).
2. Read `password_hash`. A missing name returns `NewCharacter` so the creation
   sequence can run; nothing is written yet.
3. Otherwise verify the password with Argon2id and `LoadAsync` the document.
4. Return the document; `LoginFlow` mints the runtime id, applies the document
   onto a fresh `Character`, and places it in the saved room.

The room follows the landing ladder in `nanny`: a brand-new character goes to the
school room, and a returning one goes back to the room it saved in. Only when the
world no longer loads that room does the ladder run, with an immortal landing in
the chat room (`1200`), an evil character in the evil temple (`3365`), and
everybody else in the temple (`3001`). Should a reduced world hold none of those,
the character takes the first room the world has, which is the one place the port
departs from the source: `char_to_room(ch, NULL)` would leave a roomless character
that crashes on the next `look`.

## 2a. The creation path

An unused name runs the `nanny` states from `CON_GET_NEW_PASSWORD` to
`CON_GET_ALIGNMENT`:

| State | Input | Notes |
| --- | --- | --- |
| `GetNewPassword` | password | At least five characters, matching the C `strlen` check |
| `ConfirmNewPassword` | the same password again | Mismatch returns to the previous state |
| `GetNewRace` | race word | Nineteen playable races from `race_table`, prefix matched |
| `GetNewSex` | `M`, `F`, or `N` | Maps to sex 1, 2, or 0 |
| `GetNewClass` | class word | Only the first seven classes, since a new player has no tier |
| `GetAlignment` | `G`, `N`, or `E` | 750, 0, or -750 |

Each password entry is hashed and verified on the thread pool, so the plaintext
lives only as long as the line that produced it and the descriptor keeps only
the PHC string. `CharacterRegistrar` commits the finished document and the
credential in one `INSERT`, and a duplicate name is a rejection rather than an
overwrite. The finished character then walks the normal attach path.

The creation flow covers the whole `nanny` sequence, including the customization
menu (`CON_DEFAULT_CHOICE` through `CON_PICK_WEAPON`), the group and skill
handouts, and the starting equipment. See
[progression](../systems/progression.md).

## 3. What is stored

`CharacterSaveData` carries everything `save_char_obj` writes, and more: identity,
the four description strings, level and trust, class, race, true and current sex,
position, the `act`/`affected_by`/`shielded_by`/`comm`/`wiznet` vectors, prompt,
prefix, colour and channel colours, experience, alignment, hit roll, damage dice
and damage type, the four armour classes, the offence/immunity/resistance/
vulnerability/form/parts vectors, size, material, group, security, staff
invisibility levels, the six vitals, the four conditions, the wimpy threshold and
saving throw, the three currency tiers, quest points, practices, training, the
dense `learned` array, known groups, note read stamps, aliases and forgotten
names, the bamf lines and goto point, the pager length, the room vnum, time played
and the last level stamp, the carried tree with every instance field, one record
per active affect, and the pet's body.

Deliberately absent:

- **Round state.** `Stun`, `Wait`, `Daze`, and `Fighting` are cleared or rebuilt
  on login, because a restart is not a combat round.
- **Derived values.** Hit roll, damage roll, and armour class are recomputed from
  equipment and affects when the character wears them again.
- **`logon`.** Stamped when the session attaches, because it measures the session
  rather than the character.

## 4. Deviations from ROT

| ROT | RotMud | Why |
| --- | --- | --- |
| `fread_player`/`fwrite_player` flat text file per player | One JSON document in a relational row | Single index seek, no recursive parse |
| `save_char_obj` on a timer plus `do_save`/`do_quit` | Same triggers, asynchronous write, plus a `PULSE_TICK` autosave | Disk latency never reaches the pulse loop |
| Customization, group, and weapon menus after alignment | Finished character goes straight to play | No skill, group, or object system yet |
| `crypt()` password hashes in the player file | Argon2id PHC strings in the relational shell | 1990s hashes are unsalted and broken; old hashes are never imported |

## 5. Operating notes

- The file is `RotMud:DatabasePath`, `content/data/rotmud.db` by default, resolved
  against the repository root. `*.db`, `*.db-wal`, and `*.db-shm` are gitignored.
- Back up by copying the database after a clean shutdown, or use
  `sqlite3 content/data/rotmud.db ".backup backup.db"` while running.
- `/healthz` reports `storedCharacters` next to `characters`, which is the number
  of live characters. A gap between them is expected and healthy.
