# OLC Editors

**Status:** reference manual and design contract. OLC is not scheduled in
`ROADMAP.md`; this document records the ROT 1.4 behavior so the decision can be
made with the facts in hand.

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

Port design:

- Replace the untyped pointer with a typed `IEditSession` (`AreaEditSession`,
  `RoomEditSession`, and so on).
- Push the session onto the descriptor's modal stack. Input goes to the top
  session; `done` pops it and restores normal commands.
- One session per descriptor. A second `edit` while a session is open is
  rejected or replaces the session after confirmation.
- All edits mutate live records on the pulse loop. Long saves are snapshotted
  and written off-loop.

## 3. Editor commands

Every editor supports `commands` and `?`. All except `mpedit` also support
`version`. Unknown commands fall through to the normal interpreter, so a
builder can still `look` or `say` while editing.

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

- Entry gating: builder by security, builder by name, `All`, switched immortal
  rejected.
- `aedit create` requires security 9; `mpedit` requires security 7.
- `done` pops the session and restores normal commands.
- Each editor's `show` renders without throwing on a minimal record.
- Save roundtrip: load, edit, save, reload, compare.
- Validation rejects a reset that points at a missing vnum.
- Area swap keeps player characters valid.

## Related

- [Area file specification](../formats/area-file-spec.md)
- [MobProgs and the Roslyn pipeline](mobprogs-and-roslyn.md)
