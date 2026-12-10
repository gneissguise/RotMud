# OLC Editors

**Status:** Reference. All five editors work: `aedit`, `redit`, `oedit`, `medit`,
and `mpedit`, with the modal stack, the string editor, the save and listing rows,
and the area writer. This page is both the reference for the ROT 1.4 behavior and
the record of the port's own design decisions. Checked against the port on
2026-11-04.

OLC (online creation) edits areas, rooms, objects, mobiles, and MobProgs while
the server runs. The source is `rot14-src/src/olc.c`, `olc_act.c`,
`olc_save.c`, and `olc.h`.

An editor is a modal stack on the descriptor, not a pile of flags on the
character: `redit` pushes an interpreter, `done` pops it, and the player is back
at the ordinary command set with no state left to clean up.

## 1. Entry points

| Command | Editor | C function |
| --- | --- | --- |
| `edit area` | `ED_AREA` | `do_aedit` |
| `edit room` | `ED_ROOM` | `do_redit` |
| `edit object` | `ED_OBJECT` | `do_oedit` |
| `edit mobile` | `ED_MOBILE` | `do_medit` |
| `edit mpcode` | `ED_MPCODE` | `do_mpedit` |

The direct aliases `aedit`, `redit`, `oedit`, `medit`, and `mpedit` are also in
the command table. Every entry has table `level` 0, so the command table itself
does not gate OLC. Authorization is normally `IS_BUILDER`:

```c
( !IS_SWITCHED(ch)
  && ( ch->pcdata->security >= Area->security
    || strstr(Area->builders, ch->name)
    || strstr(Area->builders, "All") ) )
```

Two editors add their own checks: `mpedit` requires
`pcdata->security >= 7`, and `aedit create` requires `>= 9`. The port should
keep these checks and add an explicit immortal gate.

## 2. Editor state

The C descriptor stores:

- `editor`: `ED_AREA`, `ED_ROOM`, `ED_OBJECT`, `ED_MOBILE`, `ED_MPCODE`.
- `pEdit`: an untyped pointer to the record being edited.

`run_olc_editor` dispatches to the matching interpreter before the normal
command interpreter runs. `done` clears both fields.

Port design, as built in 4.6:

- `OlcSession` on the descriptor holds `editor` and `pEdit`, and `StringEditor` holds
  `pString`. The session hangs off the connection, so a dropped session leaves no modal
  state behind.
- One editor per descriptor, as in the source: a second `edit` replaces rather than nests.
  The `IEditSession` stack sketched earlier was not needed, because nothing in the source
  keeps a modal stack.
- `pEdit` is stored as a vnum rather than as an untyped pointer. Every editor either looks
  the record up again (area, object, mobile) or reads the room the builder stands in
  (`EDIT_ROOM` ignores `pEdit`), so a vnum is enough and cannot dangle.
- `ModalInterpreters.Run` runs before the game interpreter, after a waiting page and after a
  string capture. A line it does not recognise is handed to the interpreter with no alias
  substitution, which is what the source does.
- All edits mutate live records on the pulse loop. Long saves are snapshotted and written
  off the loop, which is the area writer's job in 4.9.
- Every editor carries the three shared rows this milestone can serve: `commands`, `?`, and
  `version`, plus the `done` its interpreter compares before it reaches the table. Each
  editor's field words arrive with its own milestone and are listed by `commands` when they
  do.

## 3. Editor commands

Every editor supports `commands`, `?`, and `version`, and its own `done`. All except
`mpedit` also support `version`. Unknown commands fall through to the normal interpreter, so
a builder can still `look` or `say` while editing.

The tables below are the source's full command sets. Every row of all five tables is bound:
the room, mobile, object, and area editors landed in 4.7 to 4.9, and the MobProg editor with
the rest of `olc_mpcode.c` in 5.7.

### `aedit` (area)

| Command | Purpose |
| --- | --- |
| `create <vnum>` | Create an area, security 9 required |
| `name <text>` | Area name |
| `filename <name>` | Save file name |
| `credits <text>` | Credits string |
| `builder <names>` | Builder list |
| `security <0-9>` | Minimum security to edit |
| `vnum <n>`, `lvnum <n>`, `uvnum <n>` | Area and vnum bounds |
| `age <n>` | Reset age |
| `reset` | Reset the area now |
| `show` | Display the header |

Every row above is bound. `vnum`, `lvnum`, and `uvnum` share one handler that sets the lower
end before the upper, and it refuses an upper end below the lower one, a range that spans any
other area's range, and either end that another area already claims, which are the four
refusals the source prints.

### `redit` (room)

| Command | Purpose |
| --- | --- |
| `create <vnum>` | Create a room and move into it |
| `name <text>`, `desc` | Name and description |
| `ed` | Line editor for the description |
| `format` | Reformat the description |
| `heal <n>`, `mana <n>` | Regen rates |
| `clan <name>` | Clan owner |
| `owner <name>` | Room owner |
| `north`, `south`, `east`, `west`, `up`, `down` | Edit an exit |
| `mreset`, `oreset` | Add a mobile or object reset |
| `mlist`, `olist`, `rlist` | List resets or vnums |
| `mshow`, `oshow` | Inspect a mobile or object |
| `show` | Display the room |

Every row above is bound. `mshow` prints a mobile through the same dump `medit show` uses. A word
with no row falls through to the game interpreter, which is how the source handles it too.

`oreset <vnum>` alone puts the object on the floor as an `O` record, `oreset <vnum> <container>`
puts it inside a container as a `P` record, and `oreset <vnum> <mobile> <wear_loc>` gives it to a
mobile as a `G` record, or wears it as an `E`. The wear location is one of the words
`wear_loc_flags` holds, spelled exactly: `none`, `light`, `lfinger`, `rfinger`, `neck1`, `neck2`,
`body`, `head`, `legs`, `feet`, `hands`, `arms`, `shield`, `about`, `waist`, `lwrist`, `rwrist`,
`wielded`, `hold`, `floating`. Two of the twenty behave oddly because the source does. `light`
demands the object be takeable, since the table maps the slot to the item type constant rather than
to a wear bit, and `floating` can never be met, because the table has no row for it. A shopkeeper's
stock is created at the level ladder for its item type rather than at the keeper's own level, and a
`G` piece is marked as stock.

`edit room reset` runs the room's reset list again and answers `Room reset.` It is `do_redit`'s own
`reset` word rather than a `redit_table` row, so it works from the game interpreter and not from
inside the editor, where the word falls through.

Three details of `redit` are worth knowing before editing it:

- A bare room flag word toggles that bit, and a bare sector word sets that column, before the
  table is consulted at all. That order is the source's, which is why `dark` toggles a flag
  rather than being looked for in the table.
- An empty line prints the record, again before the table. It shows the fields, the extra
  description keywords, the room's occupants and contents by first keyword, and one block per
  door with its destination, key, and flags. A door flag that the room's reset baseline does
  not carry prints in upper case, which is how a door a player has forced open reads.
- The six direction words take a subcommand: `link <vnum>` joins two rooms both ways,
  `room <vnum>` joins one way, `dig <vnum>` creates and joins, `delete` removes both sides,
  `key <vnum>` needs a key object, `name <keywords>` and `name none` set or clear the door
  words, `description` captures the door description, and a flag word such as `door` toggles
  that bit on both halves. A bare word with no subcommand walks the builder through the door.

### `oedit` (object)

| Command | Purpose |
| --- | --- |
| `create <vnum>` | Create an object |
| `name`, `short`, `long`, `material` | Descriptions |
| `type <item type>` | Item type |
| `extra <flags>`, `wear <flags>` | Flag vectors |
| `v0` to `v4` | Value slots |
| `level`, `weight`, `cost`, `condition` | Scalar fields |
| `addaffect`, `delaffect`, `addapply` | Affects and applies |
| `ed` | Add, edit, or delete an extra description |
| `show` | Display the object |

Every row above is bound. `oedit_table` has no MobProg row, so the MobProg
bindings live in the mobile editor's `prog` row and in `mpedit`, not here. Two
details worth knowing:

- The five value slots are one row with a slot number rather than five rows, and `type`
  clears all five before the new type is stored, which is what `set_obj_values` does. Each
  slot is then edited with the wording its item type needs: a weapon class word, an attack
  word, a liquid name, a spell name, or a plain number.
- `short` lower-cases the first letter and `long` upper-cases it, so the pair reads correctly
  in a room listing without the builder thinking about it.

### `medit` (mobile)

| Command | Purpose |
| --- | --- |
| `create <vnum>` | Create a mobile |
| `name`, `short`, `long`, `desc` | Descriptions |
| `race`, `level`, `alignment`, `sex` | Identity |
| `act`, `affect`, `off`, `imm`, `res`, `vuln`, `form`, `part` | Flag vectors |
| `armor`, `hitroll`, `hitdice`, `manadice`, `damdice`, `damtype` | Combat |
| `position`, `wealth`, `size`, `material`, `group` | Misc |
| `spec <name>` | Special procedure |
| `shop` | Shopkeeper data |
| `addmprog`, `delmprog` | Bind or unbind a program |
| `show` | Display the mobile |

Every row above is bound. `addmprog` and `delmprog`, the two that bind and unbind a
`#MOBPROGS` program, waited on the programs themselves and landed with their editor in 5.7. Three
details worth knowing:

- `medit` edits the record the session's target vnum names, not the room the builder stands in,
  so a builder can keep editing one mobile while walking around.
- `medit_table` has no row for the shield vector. `medit_shield` exists in `olc_act.c` and
  toggles `shielded_by`, but the table never names it, so `show` prints the column and
  `flag mob <x> shd` is the editor that changes it.
- `armor` writes the stored values the dump prints rather than tenths, which is why `show` reads
  back what a builder typed even though the area file column is ten times larger.

### `mpedit` (MobProg)

| Command | Purpose |
| --- | --- |
| `create <vnum>` | Create a program |
| `code` | Append to the source |
| `show` | Inspect |

`code` is an append rather than a replace, because `string_append` keeps the existing source and
lets a builder add to it; the terminator is `@`, since `string_add` smashes a tilde before it tests
for one. `mpedit` is also the one editor with no `version` row, and the one that refuses on
security seven rather than on `IS_BUILDER`: a program runs with the engine's privileges.

## 4. Saving

`asave` modes:

| Form | Behavior |
| --- | --- |
| `asave <vnum>` | Save one area, builder check |
| `asave area` | Save the area being edited |
| `asave changed` | Save areas with `AREA_CHANGED` |
| `asave world` | Save every area the caller may edit |
| `asave list` | Rewrite `area.lst` |

Autosave calls `do_asave(NULL, ...)` and saves every area on a timer. The port does not
copy that: `asave` is a builder's command and nothing writes an area on a schedule, so a
save only ever happens because somebody typed one.

Port save design, as built in 4.9:

1. `AreaWriter.Write` renders the area to text in `RotMud.IO.Area`, beside the loader and
   using the same name tables, so the two cannot disagree about a column.
2. `asave` reaches storage through `IAreaSaver`, which `RotMud.Server` implements as
   `AreaSaver`. The command layer never touches a file or a database. The area's text is rendered
   on the pulse thread, because that is pure string work, and the row is written by
   `AreaSaveWorker` so the loop never waits on SQLite.
3. The write replaces a row in `area_documents`, keyed by the area file name. Nothing is written
   to the filesystem: the corpus is read-only ground truth, and a container has one writable
   path, the database. The row holds the same text `AreaWriter.Write` produces, so a stored area
   is parsed by the same loader the corpus uses.
4. The guard against a bad write is the test suite rather than runtime validation.
   `AreaSaveTests` loads all 62 files on the shipped `area.lst`, writes each one, reads the
   text back with the same loader, and compares every column of every record. `AreaOverlay`
   reads a stored document at boot and ignores one that no longer parses, leaving the corpus
   copy live.
5. Nothing writes into `content/area/`. The loader reads the corpus, `asave` writes a row, and
   `alist` prints a `[Source]` column saying which copy is live: `corpus` or `database`.

## 5. Validation before save

`AreaWriter` writes what the world holds; the loader is the strict side. For a
saved area to load again, it must satisfy these rules:

- Area vnum bounds include every record in the area.
- Every room exit target resolves or is intentionally null.
- Every reset references an existing mobile, object, or room.
- Every `M` record's program vnum exists.
- Every MobProg parses.
- Flag letters and numbers are within the 64-bit domain.
- No string contains a bare `~` that would terminate a record early.

A violation is rejected at load with a line and column rather than repaired,
which is why the corpus round trip is a test rather than a runtime gate.

## 6. Reloading

After a save, the area can be reloaded without a restart:

1. Compile the new MobProgs in a fresh collectible context.
2. Build new index records in a staging world.
3. Swap the area on the loop at a pulse boundary.
4. Drop the old programs and unload their context.
5. Preserve live characters in the area. If a room or object disappears, move
   characters to a safe room and log it.

## 7. Tests

- Entry gating: builder by security, builder by name substring, the literal `All`, a switched
  immortal rejected.
- `done` pops the session and never reaches the game interpreter.
- A word no editor claims falls through to the game interpreter and leaves the editor open.
- A string capture takes every line, and only `@` ends it: the source smashes `~` before it
  tests for one, so the tilde terminator it advertises can never fire.
- `format_string` collapses whitespace, pads two spaces after a full stop, capitalises each
  sentence, and wraps at 77 columns.
- Each editor's `show` renders without throwing on a minimal record, once it exists.
- Save roundtrip: load, edit, save, reload, compare.
- Validation rejects a reset that points at a missing vnum.
- Area swap keeps player characters valid.

## Related

- [Area file specification](../formats/area-file-spec.md)
- [MobProgs and the Roslyn pipeline](mobprogs-and-roslyn.md)
