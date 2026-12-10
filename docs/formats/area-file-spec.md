# Area File Specification

**Status:** Reference. Describes the format read by
`src/RotMud.IO/Area/AreaLoader.cs` through
`src/RotMud.IO/Lexing/AreaSpanLexer.cs`. Checked against the port on 2026-11-04.

The files under `content/area/` are the shipped corpus the server reads, copied from
`rot14-src/area/` by `tools/export-content.sh`. The loader never rewrites them. All
behavior below is taken from `rot14-src/src/db.c`, `rot14-src/src/db2.c`, and
`rot14-src/src/merc.h`.

## 1. Cursor primitives

The C loader is a character cursor over `FILE *`. The port is a `ref struct`
cursor over `ReadOnlySpan<char>` with the same semantics and no allocation.

| Primitive | Behavior | Failure case |
| --- | --- | --- |
| `fread_letter` | Skips whitespace, returns the next single character. | EOF returns the EOF value; the caller reports a boot error. |
| `fread_number` | Skips whitespace. Accepts an optional `+` or `-`. Reads decimal digits. If the next character is `\|`, recursively reads another number and adds it. | Any non-digit after the sign is a fatal "bad format" error. |
| `fread_flag` | Skips whitespace. Accepts a leading `-` for negation. Reads a run of ASCII letters as bit tokens, then decimal digits, then an optional `\|` followed by another flag expression. | None; characters outside the letter and digit ranges end the token and are pushed back. |
| `fread_word` | Skips whitespace, then reads one whitespace-delimited token. Accepts `'...'` and `"..."` quoted forms. | Overlong word is a fatal error. |
| `fread_string` | Skips leading whitespace. Reads until `~`. Interior `\n` is stored as `\n\r`; `\r` is dropped. A leading `~` yields the empty string. | EOF before `~` is a boot error. |
| `fread_to_eol` | Consumes the rest of the current line. | None. |

The same reads in the port, over the file's own buffer with no intermediate string per token:

```csharp
ReadOnlySpan<char> text = File.ReadAllText(path).AsSpan();
AreaSpanLexer lexer = new(text, path);

char marker = lexer.ReadLetter();               // '#'
ReadOnlySpan<char> section = lexer.ReadWordSpan();  // "ROOM"
int vnum = lexer.ReadNumber();                  // 3001
ReadOnlySpan<char> title = lexer.ReadTildeString();
ulong flags = lexer.ReadFlag();                 // 64 bits, unlike the C int
```

The spans point into `text` and live only as long as it does, which is why a loader keeps the file
buffer alive for the whole record rather than copying each field.

Examples:

```text
3d8+12        read as 3, 'd', 8, '+', 12 by the caller
100|5         fread_number returns 105
A             fread_flag returns 1 << 0
Zh            fread_flag returns (1 << 25) + (1 << 33)
-AB           fread_flag returns -((1 << 0) + (1 << 1))
"two handed"  fread_word returns two handed
```

`fread_flag` accumulates into a C `int`, so the original code overflows above
bit 30. The port must accumulate into `ulong`; see
[bitvectors and flags](bitvectors-and-flags.md).

## 2. File skeleton and section dispatch

`boot_db` reads `#`, then a word, then dispatches on that word. A word starting
with `$` ends the file.

| Section | Loader | Purpose |
| --- | --- | --- |
| `#AREA` | `load_area` | Legacy area header |
| `#AREADATA` | `new_load_area` | OLC area header (preferred) |
| `#HELPS` | `load_helps` | Help entries |
| `#MOBOLD` | `load_old_mob` | Legacy mobile records |
| `#MOBILES` | `load_mobiles` | Modern mobile records |
| `#MOBPROGS` | `load_mobprogs` | MobProg source blocks |
| `#OBJOLD` | `load_old_obj` | Legacy object records |
| `#OBJECTS` | `load_objects` | Modern object records |
| `#RESETS` | `load_resets` | Repop instructions |
| `#ROOMS` | `load_rooms` | Rooms, exits, extra descriptions |
| `#SHOPS` | `load_shops` | Shopkeeper data |
| `#SOCIALS` | `load_socials` | Social commands |
| `#SPECIALS` | `load_specials` | Special procedure bindings |

Sections may appear in any order after the header, but records within a section
must be complete. Files are read in the order `content/area/area.lst` gives,
which is the list the corpus probe loads, all 62 entries in order. The
`startup` script beside it is a relaunch helper, not a load list.

## 3. Area headers

### `#AREADATA` (current format)

```text
#AREADATA
Name Limbo~
Builders None~
VNUMs 1 54
Credits { NONE} Diku    Limbo~
Security 9
End
```

Keys are matched case-insensitively by `fread_word`. `Name`, `Builders`, and
`Credits` use `fread_string`. `Security` uses `fread_number`. `VNUMs` takes two
numbers. `End` terminates the block.

### `#AREA` (legacy format)

```text
#AREA
ROT v1.2 format~
aarak.are~
Aarakocran City~
{25 40} Slash   Aarakocran city~
5600 5699
```

Five tilde/number fields in this order: a discarded format string, the file
name, the display name, the credits string, and the two vnum bounds. The C
loader reads and discards the first string; the port does the same so both
formats share one header record.

## 4. `#MOBILES` (current format)

Each record is `#<vnum>` followed by fields in this exact order. A record with
vnum 0 ends the section.

| Field | Reader | Notes |
| --- | --- | --- |
| `player_name` | string | Space-delimited keywords, `is_name` semantics |
| `short_descr` | string | Stored as written |
| `long_descr` | string | First character upper-cased |
| `description` | string | First character upper-cased |
| `race` | string | Resolved with `race_lookup`; unknown becomes human |
| `act` | flag | OR-ed with `ACT_IS_NPC` and the race `act` bits |
| `affected_by` | flag | OR-ed with the race `aff` bits |
| `shielded_by` | flag | OR-ed with the race `shd` bits; ROT-only field |
| `alignment` | number | |
| `group` | number | |
| `level` | number | |
| `hitroll` | number | |
| `hit` | dice | `NdS+B`, stored as three numbers with `d` and `+` letters |
| `mana` | dice | `NdS+B` |
| `damage` | dice | `NdS+B` |
| `dam_type` | word | `attack_lookup`, for example `slash` |
| `ac[0..3]` | number x4 | Stored as `value * 10` |
| `off_flags` | flag | OR-ed with the race `off` bits |
| `imm_flags` | flag | OR-ed with the race `imm` bits |
| `res_flags` | flag | OR-ed with the race `res` bits |
| `vuln_flags` | flag | OR-ed with the race `vuln` bits |
| `start_pos` | word | `position_lookup` |
| `default_pos` | word | `position_lookup` |
| `sex` | word | `sex_lookup` |
| `wealth` | number | Stored as given (unlike `#MOBOLD`) |
| `form` | flag | OR-ed with the race `form` bits |
| `parts` | flag | OR-ed with the race `parts` bits |
| `size` | word | `size_lookup` |
| `material` | word | |

After `material`, the record has optional letter-tagged blocks until a letter
that is not recognized. The loader pushes the letter back and ends the record.

| Letter | Fields | Effect |
| --- | --- | --- |
| `F` | `<field> <flag>` | Removes bits from `act`, `aff`, `shd`, `off`, `imm`, `res`, `vul`, `for`, or `par`. Field names are prefix-matched. |
| `D` | string | Death cry |
| `T` | string | Say phrase, first character upper-cased |
| `M` | `<trigger> <prog vnum> <phrase>` | Binds a MobProg; `trigger` is a `mprog_flags` name |

## 5. `#MOBOLD` (legacy format)

Same opening `#<vnum>`, four strings instead of five: `player_name`,
`short_descr`, `long_descr`, `description`. There is no race field; the race is
derived from the first keyword. The first character of `long_descr` and
`description` is upper-cased. Then: `act`, `affected_by`, `alignment`, the
sentinel letter `S`, `level`, the unused stat block, `wealth`, xp, `start_pos`,
`default_pos`, `sex`. The sentinel letter must be `S`; anything else is a fatal
load error.

The unused block is still consumed, in this order: three numbers, `d`, number,
`+`, number, number, `d`, number, `+`, number. In `#MOBOLD`, `wealth` is
divided by 20. `start_pos` and `default_pos` below `POS_SLEEPING` become
`POS_STANDING`. There is no `shielded_by`, `group`, `hitroll`, dice, AC, form,
parts, size, or material field.

After the record is read, `convert_mobile` adds `ACT_WARRIOR`, derives hit,
mana, and damage dice from the level, and sets size to medium and material to
`none`. The old loader copies `off`, `imm`, `res`, `vuln`, `form`, and `parts`
from the race table, but it does not OR race bits into `act`, `affected_by`, or
`shielded_by`.

## 6. `#OBJECTS` (current format)

Each record is `#<vnum>` followed by:

| Field | Reader | Notes |
| --- | --- | --- |
| `name` | string | Keywords |
| `short_descr` | string | Stored as written |
| `description` | string | Stored as written |
| `material` | string | |
| `item_type` | word | `item_lookup` |
| `extra_flags` | flag | |
| `wear_flags` | flag | |
| `value[0..4]` | mixed | Layout depends on `item_type`, see below |
| `level` | number | |
| `weight` | number | |
| `cost` | number | |
| `condition` | letter | See the condition table |

`value[]` layouts:

| Item type | value[0] | value[1] | value[2] | value[3] | value[4] |
| --- | --- | --- | --- | --- | --- |
| `weapon` | weapon type word | number | number | attack type word | flag |
| `container`, `pit` | number | flag | number | number | number |
| `drink_con`, `fountain` | number | number | liquid word | number | number |
| `wand`, `staff` | number | number | number | skill word | number |
| `potion`, `pill`, `scroll` | number | skill word | skill word | skill word | skill word |
| anything else | flag | flag | flag | flag | flag |

Optional blocks follow, in any order, until the first unrecognized letter:

| Letter | Fields | Effect |
| --- | --- | --- |
| `A` | `<location> <modifier>` | Object affect with `TO_OBJECT` |
| `F` | `<where> <location> <modifier> <flag>` | Where is `A` (affects), `I` (immune), `R` (resist), `V` (vulnerable), or `S` (shield) |
| `E` | two strings | Extra description keyword and text |
| `C` | string | Clan name; also rewrites armor and weapon values for clan gear |
| `G` | string | Guild/class name |

## 7. `#OBJOLD` (legacy format)

Four strings: `name`, `short_descr`, `description`, and a discarded action
description. Then numeric `item_type`, `extra_flags`, `wear_flags`, four plain
numbers (`value[0]` to `value[3]`; `value[4]` is set to 0), `weight`, `cost`,
and a discarded cost-per-day.

Legacy quirks the loader must reproduce:

- The first character of `short_descr` is lower-cased and the first character of
  `description` is upper-cased.
- `value[4]` starts at 0. A weapon whose keywords contain `two`, `two-handed`,
  or `claymore` gets `WEAPON_TWO_HANDS` set in `value[4]`.
- For armor, the C code copies `value[0]` into `value[1]` and then `value[1]`
  into `value[2]`, which makes all three equal to the original `value[0]`.
- Spell slot numbers in potions, pills, scrolls, wands, and staves are
  translated through `slot_lookup`.

`#OBJOLD` has no level or condition; the loader sets level 0 and condition 100.
After all areas load, `convert_objects` walks the resets and derives an old
object's level from the mobile or container it is placed with, then
`convert_object` rewrites the record into the modern in-memory layout. Both
steps need resets, mobiles, and shops from every area, so the port performs
them during world assembly, before old objects are exposed to gameplay. The single-file loader returns the pre-conversion record.
Optional `A` and `E` blocks match the modern form but without the `F`, `C`, and
`G` blocks.

## 8. `#ROOMS`

```text
#3
The Corner~
You are standing with your nose in the corner. ...~
0 40964 1
S
```

Fields in order:

1. Room name (`fread_string`).
2. Description (`fread_string`).
3. Area number (read and discarded; the loader uses the current area).
4. Room flags (`fread_flag`).
5. Sector type (`fread_number`).

Then letter-tagged blocks until `S`:

| Letter | Fields | Meaning |
| --- | --- | --- |
| `D` | `<door> <desc~> <keywords~> <locks> <key vnum> <target vnum>` | Exit |
| `E` | `<keywords~> <description~>` | Extra description |
| `H` | number | Heal rate, default 100 |
| `M` | number | Mana rate, default 100 |
| `C` | string | Clan name |
| `O` | string | Room owner |
| `S` | none | End of room |

`door` is accepted in the range 0 to 11. `MAX_DIR` is 6, so directions 0 to 5
are the normal exits; the loader still accepts the legacy upper range and the
reset validator uses `MAX_DIR` when it checks `D` and `R` records.

`locks` maps to exit flags:

| `locks` | Exit flags |
| --- | --- |
| 0 | none |
| 1 | `EX_ISDOOR` |
| 2 | `EX_ISDOOR \| EX_PICKPROOF` |
| 3 | `EX_ISDOOR \| EX_NOPASS` |
| 4 | `EX_ISDOOR \| EX_NOPASS \| EX_PICKPROOF` |

Sector types: 0 inside, 1 city, 2 field, 3 forest, 4 hills, 5 mountain,
6 water (swimmable), 7 water (unswimmable), 8 unused, 9 air, 10 desert. The
movement cost table is indexed by sector and capped at `SECT_MAX` (11).

### Vnum hacks

The loader forcibly sets flags based on vnum, after reading the room flags:

- `2900 <= vnum < 3400` sets `ROOM_LAW`.
- `20000 <= vnum < 21000` sets `ROOM_NOWHERE`.

These are intentional and must be preserved. They are why a room can appear to
have flags that are absent from its text line.

### Post-load exit fixup

After all area files are read, `fix_exits` resolves every exit target vnum. An
exit whose vnum is zero or does not resolve to a room gets a null target. If a
room ends up with no valid exits at all, the loader sets `ROOM_NO_MOB` on it.
That flag is therefore not always present in the file. The port must apply the
same fixup before the first reset.

## 9. `#RESETS`

Each line starts with a command letter. `*` is a comment to end of line. `S`
ends the section.

| Letter | arg1 | arg2 | arg3 | arg4 |
| --- | --- | --- | --- | --- |
| `M` | mob vnum | max in world | room vnum | max in that room |
| `O` | object vnum | read, unused | room vnum | 0 |
| `P` | object vnum | max in world | container object vnum | count to place inside |
| `G` | object vnum | max in world | 0 | 0 |
| `E` | object vnum | max in world | 0 | 0 |
| `D` | room vnum | door number | lock state | 0 |
| `R` | room vnum | door number | 0 | 0 |

`O` resets do not use `arg2` in ROT; the room is skipped when any object of
that vnum is already present. `P` puts `arg4` copies into the container named
by `arg3`. For `P`, an `arg2` above 50 is treated as an old-format record with
a limit of 6, and `-1` means no limit.

The `if_flag` field is read and ignored. Trailing text on the line is
discarded. `arg3` is read only when the letter is not `G` or `R`; `arg4` only
for `P` and `M`. For `D`, lock state 0 leaves the door alone, 1 sets
`EX_CLOSED`, and 2 sets `EX_CLOSED | EX_LOCKED`.

## 10. `#MOBPROGS`

```text
#MOBPROGS
#1001
if ispc($n)
  say Hello, $N.
endif~
#0
```

Each record is `#<vnum>` followed by the program source as a tilde string. The
source keeps its line breaks. A record with vnum 0 ends the section. Mobile
records bind programs with `M <trigger> <vnum> <phrase>`; the loader resolves
the vnum to source after every area file has been read.

Triggers: `act`, `bribe`, `death`, `entry`, `fight`, `give`, `greet`, `grall`,
`kill`, `hpcnt`, `random`, `speech`, `exit`, `exall`, `delay`, `surr`. The
`phrase` is a substring for speech and act triggers, a percentage for `random`
and `hpcnt`, and a minimum amount for `bribe`.

## 11. Help, shop, social, and special sections

### `#HELPS`

`#HELPS` records are `<level> <keyword~> <text~>`. The section ends when the
keyword string begins with `$`; the text is not read for that record. The 352
records the shipped files produce are reproduced, page by page, in
[the game help manual](../game/README.md).

### `#SHOPS`

`#SHOPS` records are `<keeper vnum> <buy type x5> <profit buy> <profit sell>
<open hour> <close hour>`. Keeper vnum 0 ends the section. Each buy type is a
numeric item type.

### `#SPECIALS`

`#SPECIALS` records are `M <mobile vnum> <procedure name>`; `S` ends the
section and `*` starts a comment line. The name is matched as a prefix against
the `spec_table` rows, so `spec_breath_` resolves to `spec_breath_any`; the port
does this once at load time and stamps a `SpecFun` on the mobile prototype.

### `#SOCIALS`

`#SOCIALS` records begin with a name token; any remaining text on that line is
ignored. Eight lines follow, each of which may be `$` for no message:

1. `char_no_arg`
2. `others_no_arg`
3. `char_found`
4. `others_found`
5. `vict_found`
6. `char_not_found`
7. `char_auto`
8. `others_auto`

A line containing `#` ends the record early. A line containing `#0` ends the
section. Social strings are read to end of line, not to `~`.

`social.are` supplies every record the game ships, 244 of them, and it is the
only file in `area.lst` with a `#SOCIALS` section. The port keeps them in file
order in `MudWorld.Socials`, so a prefix match resolves to the first entry, the
same order the C `social_table` fills in.

## 12. Object condition letters

| Letter | Condition |
| --- | --- |
| `P` | 100 (perfect) |
| `G` | 90 (good) |
| `A` | 75 (average) |
| `W` | 50 (worn) |
| `D` | 25 (damaged) |
| `B` | 10 (broken) |
| `R` | 0 (ruined) |
| anything else | 100 |

## 13. ROM 2.4 normalization

Vintage ROM area files use the same letter encoding but a different semantic
table in places. The normalizer (`Rom24Normalizer`) detects the
flavor and applies these rules:

1. **Flavor detection.** A legacy `#AREA` header starts with a format string.
   If the string starts with `ROM`, the file is `AreaFlavor.Rom24`; otherwise
   it is `AreaFlavor.Rot14`. Modern `#AREADATA` files are always ROT 1.4. The
   detected value is stored in `AreaFile.Flavor`.
2. **Sanctuary.** ROM `AFF_SANCTUARY` is `H`, `1 << 7`. ROT moved sanctuary to
   `shielded_by` as `SHD_SANCTUARY`, also `H`, `1 << 7`. The normalizer clears
   the legacy `affected_by` bit and sets `ShieldFlags.Sanctuary`.
3. **Affected-by gaps.** ROT leaves bits `B`, `H`, `N`, and `O` unused in
   `affected_by`. The normalizer clears those bits so a ROM value cannot alias
   an unrelated ROT effect. Sanctuary (`H`) is the only gap bit with a ROT
   destination in this milestone; the others are dropped.
4. **Stun.** ROT stores `int Stun` as a round counter. ROM has no equivalent.
   Stun is runtime state on the character, initialized to 0 when the character
   is created; the normalizer adds no prototype stun field.
5. **Section names.** `#MOBOLD`/`#OBJOLD` and `#AREA` indicate older content;
   `#MOBILES`/`#OBJECTS` and `#AREADATA` indicate current content. Both may
   appear in one file.
6. **Race tables.** Modern records OR race bits into `act`, `affected_by`,
   `shielded_by`, and the flag groups. Normalization must not double-apply them
   when a record is reloaded.

The normalizer adjusts flag semantics on records the ROT loader already parsed.
It does not introduce a second field-order parser for raw ROM records whose
column layout differs from ROT.

## 14. Port checklist

- Read files in place; never rewrite or normalize the source `.are`.
- Reject a missing `#` or an unknown section with a diagnostic that includes
  the file name and line number.
- Preserve record order, reset order, and the area list order.
- Store vnums as `int`, dice as triples, and flags as `ulong`.
- Keep all string handling allocation-free on the cursor path.
- Treat `$` as the only end-of-file marker.
- Run the full corpus (`area.lst`) with zero exceptions and nonzero counts for
  mobiles, objects, and rooms.

## Related

- [Bitvectors and flags](bitvectors-and-flags.md)
- [OLC editors](../scripting/olc.md)
- [Classes, races, and progression](../systems/progression.md)
