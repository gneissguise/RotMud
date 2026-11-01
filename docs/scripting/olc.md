# OLC Editors

**Status:** the modal stack and the string editor are in place (milestone 4.6); the four
editor command sets, the area writer, and the MobProg program editor are milestones 4.7 to
4.9 and 5.7. This document is both the reference for the ROT 1.4 behavior and the record of
the port's own design decisions.

OLC (online creation) edits areas, rooms, objects, mobiles, and MobProgs while
the server runs. The source is `ROT1_4Src/src/olc.c`, `olc_act.c`,
`olc_save.c`, and `olc.h`.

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

The tables below are the source's full command sets. The rows marked with an editor
milestone are not bound yet, so `commands` lists only the shared four until they land.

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

Every row above is bound except `oshow`, which prints an object record and so waits for
`oedit show` in 4.9. `mshow` prints a mobile through the same dump `medit show` uses. A word
with no row falls through to the game interpreter, which is how the source handles it too, so
`oshow` currently answers `Huh?` rather than printing anything.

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
| `show` | Display the object |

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

Every row above is bound except `addmprog` and `delmprog`, which bind and unbind a `#MOBPROGS`
program and land with `mpedit` in Phase 5. Three details worth knowing:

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
| `code` | Edit the source |
| `show` | Inspect |

## 4. Saving

`asave` modes:

| Form | Behavior |
| --- | --- |
| `asave <vnum>` | Save one area, builder check |
| `asave area` | Save the area being edited |
| `asave changed` | Save areas with `AREA_CHANGED` |
| `asave world` | Save every area the caller may edit |
| `asave list` | Rewrite `area.lst` |

Autosave calls `do_asave(NULL, ...)` and saves every area. The port should not
copy that behavior blindly. Rewriting every file on a timer is a data-loss risk
if a save is interrupted.

Port save design:

1. Serialize the area to a temporary file in the same directory.
2. Validate the result by parsing it back and comparing vnum ranges and record
   counts.
3. Flush and rename over the target.
4. Keep the previous file as a numbered backup.
5. Never write into `ROT1_4Src/area/`. Treat the shipped corpus as read-only.

## 5. Validation before save

- Area vnum bounds include every record in the area.
- Every room exit target resolves or is intentionally null.
- Every reset references an existing mobile, object, or room.
- Every `M` record's program vnum exists.
- Every MobProg parses and compiles.
- Flag letters and numbers are within the 64-bit domain.
- No string contains a bare `~` that would terminate a record early.

A failed validation blocks the save and reports the record.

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
