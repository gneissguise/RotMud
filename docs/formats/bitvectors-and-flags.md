# Bitvectors and Flags

**Status:** Reference. Describes `src/RotMud.Core/Flags/` and
`src/RotMud.IO/Lexing/AreaSpanLexer.ReadFlag`. Checked against the port on
2026-11-04.

ROT stores every flag set as a bitvector. The file format writes letters, one
character per bit. The port stores `ulong` and exposes each set as a distinct
`[Flags] enum : ulong`.

## 1. The letter encoding

`flag_convert` in `rot14-src/src/db.c` defines the mapping:

| Token | Bit | Value |
| --- | --- | --- |
| `A` to `Z` | 0 to 25 | `1UL << (c - 'A')` |
| `a` to `z` | 26 to 51 | `1UL << (26 + c - 'a')` |

So:

```text
A = 1 << 0   = 1
Z = 1 << 25  = 33,554,432
a = 1 << 26  = 67,108,864
g = 1 << 32  = 4,294,967,296
z = 1 << 51  = 2,251,799,813,685,248
```

### Multi-letter names are C macros, not file tokens

The header defines `aa`, `bb`, ... `gg` as macro names for readability. The
file reader does not parse two-character tokens: `fread_flag` loops one
character at a time and adds `flag_convert(c)` for each letter. Therefore:

- On disk, bit 26 is the single token `a`, bit 27 is `b`, and bit 32 is `g`.
- The string `aa` in a file means `a + a`, which is `2 << 26` (bit 27), and is
  almost certainly a bug in that file.
- `PLR_LONER` is written as `g`, not `gg`.

The C macro names are still useful for the C# enum member names. A table of
`gg = 1UL << 32` is correct; a parser that looks for the substring `gg` is not.

### Why the double letters

The file alphabet has only 52 single-character tokens: `A` to `Z` for bits 0 to
25 and `a` to `z` for bits 26 to 51. When the C authors needed readable macro
names for bits above 25, they continued the visual sequence with `aa`, `bb`,
`cc`, `dd`, `ee`, `ff`, and `gg`. Each name maps to exactly one bit:

| Macro | Bit | Value |
| --- | --- | --- |
| `aa` | 26 | 67,108,864 |
| `bb` | 27 | 134,217,728 |
| `cc` | 28 | 268,435,456 |
| `dd` | 29 | 536,870,912 |
| `ee` | 30 | 1,073,741,824 |
| `ff` | 31 | 2,147,483,648 |
| `gg` | 32 | 4,294,967,296 |

This is where the 32-bit boundary matters. `ee` is the last bit that fits in a
signed positive `int`. `ff` is the sign bit: setting it makes the `int`
negative. `gg` does not fit at all. On disk those bits are the single tokens
`a` through `g`, so `PLR_LONER` (`gg`) is written as `g`. A 64-bit `ulong`
expresses all of them without sign ambiguity, which is why the port cannot keep
the legacy `int`.

### Why 64 bits

The C code accumulates into a signed `int`:

```c
int number;
number += flag_convert(c);
```

That overflows at bit 30 and turns bit 31 into a sign bit. `PLR_LONER` is
`1 << 32`, which cannot be represented. The legacy saver `print_flags` makes
this concrete: it loops `count < 32`, emits `A + count` for bits 0 to 25 and
`a + (count - 26)` for bits 26 to 31, and silently drops anything above bit 31.
The port must use `ulong` end to end and must not inherit that truncation.

## 2. Parsing rules

`fread_flag` semantics that the port must preserve:

| Input | Result |
| --- | --- |
| `A` | `1UL << 0` |
| `AB` | `(1UL << 0) \| (1UL << 1)` |
| `g` | `1UL << 32` |
| `100` | `100` |
| `100\|A` | `101` |
| `A\|100` | `101` |
| `-AB` | `-(1 + 2) = -3`; as a `ulong`, `0UL - 3UL` (two's complement sign extension) |
| `-1` | Negative mask; see note below |

Notes:

- The leading `-` applies to the whole expression and returns `-number` in C.
  In a `ulong` domain, convert the parsed magnitude first, then apply two's
  complement, `0UL - value`. `~value` would be one less.
- Chained values are added, not OR-ed: `A|A` is 2. For disjoint bits the result
  is the same as OR.
- Letters and digits can be mixed in one expression. The C reader consumes
  letters first, then digits, then an optional `|` recurse.
- Unknown letters contribute zero. They are not an error.
- `fread_number` has its own `|` chaining and does not accept letters.

## 3. `ActFlags`

Used for both mobiles and players. `IS_NPC` selects whether the `ACT_*` or
`PLR_*` interpretation applies. This shared field is intentional.

| Token | Bit | Value | Macro |
| --- | --- | --- | --- |
| `A` | 0 | 1 | `ACT_IS_NPC` / `PLR_IS_NPC` |
| `B` | 1 | 2 | `ACT_SENTINEL` / `PLR_COLOUR` |
| `C` | 2 | 4 | `ACT_SCAVENGER` / `PLR_AUTOASSIST` |
| `D` | 3 | 8 | `ACT_KEY` / `PLR_AUTOEXIT` |
| `E` | 4 | 16 | `ACT_RANGER` / `PLR_AUTOLOOT` |
| `F` | 5 | 32 | `ACT_AGGRESSIVE` / `PLR_AUTOSAC` |
| `G` | 6 | 64 | `ACT_STAY_AREA` / `PLR_AUTOGOLD` |
| `H` | 7 | 128 | `ACT_WIMPY` / `PLR_AUTOSPLIT` |
| `I` | 8 | 256 | `ACT_PET` / `PLR_NOTRAN` |
| `J` | 9 | 512 | `ACT_TRAIN` / `PLR_AUTOPEEK` |
| `K` | 10 | 1,024 | `ACT_PRACTICE` |
| `L` | 11 | 2,048 | `ACT_DRUID` / `PLR_NORESTORE` |
| `M` | 12 | 4,096 | `ACT_NO_BODY` / `PLR_NOTITLE` |
| `N` | 13 | 8,192 | `ACT_NB_DROP` / `PLR_HOLYLIGHT` |
| `O` | 14 | 16,384 | `ACT_UNDEAD` |
| `P` | 15 | 32,768 | `ACT_VAMPIRE` / `PLR_CANLOOT` |
| `Q` | 16 | 65,536 | `ACT_CLERIC` / `PLR_NOSUMMON` |
| `R` | 17 | 131,072 | `ACT_MAGE` / `PLR_NOFOLLOW` |
| `S` | 18 | 262,144 | `ACT_THIEF` |
| `T` | 19 | 524,288 | `ACT_WARRIOR` |
| `U` | 20 | 1,048,576 | `ACT_NOALIGN` / `PLR_PERMIT` |
| `V` | 21 | 2,097,152 | `ACT_NOPURGE` |
| `W` | 22 | 4,194,304 | `ACT_OUTDOORS` / `PLR_LOG` |
| `X` | 23 | 8,388,608 | `ACT_IS_SATAN` / `PLR_DENY` |
| `Y` | 24 | 16,777,216 | `ACT_INDOORS` / `PLR_FREEZE` |
| `Z` | 25 | 33,554,432 | `ACT_IS_PRIEST` / `PLR_TWIT` |
| `a` | 26 | 67,108,864 | `ACT_IS_HEALER` |
| `b` | 27 | 134,217,728 | `ACT_GAIN` / `PLR_KEY` |
| `c` | 28 | 268,435,456 | `ACT_UPDATE_ALWAYS` / `PLR_NOCLAN` |
| `d` | 29 | 536,870,912 | `ACT_IS_CHANGER` / `PLR_REROLL` |
| `e` | 30 | 1,073,741,824 | `PLR_MARRIED` |
| `f` | 31 | 2,147,483,648 | `PLR_SETTITLE` |
| `g` | 32 | 4,294,967,296 | `PLR_LONER` |

Player-only gaps: bits 18 and 19 are reserved and unused. Mobile-only semantics
apply to all bits, but many are not used by the shipped areas.

## 4. `AffectedBy`

| Token | Bit | Value | Macro |
| --- | --- | --- | --- |
| `A` | 0 | 1 | `AFF_BLIND` |
| `B` | 1 | 2 | unused |
| `C` | 2 | 4 | `AFF_DETECT_EVIL` |
| `D` | 3 | 8 | `AFF_DETECT_INVIS` |
| `E` | 4 | 16 | `AFF_DETECT_MAGIC` |
| `F` | 5 | 32 | `AFF_DETECT_HIDDEN` |
| `G` | 6 | 64 | `AFF_DETECT_GOOD` |
| `H` | 7 | 128 | unused (ROM `AFF_SANCTUARY`; see section 14) |
| `I` | 8 | 256 | `AFF_FAERIE_FIRE` |
| `J` | 9 | 512 | `AFF_INFRARED` |
| `K` | 10 | 1,024 | `AFF_CURSE` |
| `L` | 11 | 2,048 | `AFF_FARSIGHT` |
| `M` | 12 | 4,096 | `AFF_POISON` |
| `N` | 13 | 8,192 | unused |
| `O` | 14 | 16,384 | unused |
| `P` | 15 | 32,768 | `AFF_SNEAK` |
| `Q` | 16 | 65,536 | `AFF_HIDE` |
| `R` | 17 | 131,072 | `AFF_SLEEP` |
| `S` | 18 | 262,144 | `AFF_CHARM` |
| `T` | 19 | 524,288 | `AFF_FLYING` |
| `U` | 20 | 1,048,576 | `AFF_PASS_DOOR` |
| `V` | 21 | 2,097,152 | `AFF_HASTE` |
| `W` | 22 | 4,194,304 | `AFF_CALM` |
| `X` | 23 | 8,388,608 | `AFF_PLAGUE` |
| `Y` | 24 | 16,777,216 | `AFF_WEAKEN` |
| `Z` | 25 | 33,554,432 | `AFF_DARK_VISION` |
| `a` | 26 | 67,108,864 | `AFF_BERSERK` |
| `b` | 27 | 134,217,728 | `AFF_SWIM` |
| `c` | 28 | 268,435,456 | `AFF_REGENERATION` |
| `d` | 29 | 536,870,912 | `AFF_SLOW` |

Bits `B`, `H`, `N`, and `O` are gaps. Do not invent effects for them.

## 5. `ShieldFlags` (`shielded_by`)

ROT moved sanctuary and the protections out of `affected_by` into a dedicated
vector.

| Token | Bit | Value | Macro |
| --- | --- | --- | --- |
| `A` | 0 | 1 | `SHD_PROTECT_VOODOO` |
| `B` | 1 | 2 | `SHD_INVISIBLE` |
| `C` | 2 | 4 | `SHD_ICE` |
| `D` | 3 | 8 | `SHD_FIRE` |
| `E` | 4 | 16 | `SHD_SHOCK` |
| `H` | 7 | 128 | `SHD_SANCTUARY` |
| `N` | 13 | 8,192 | `SHD_PROTECT_EVIL` |
| `O` | 14 | 16,384 | `SHD_PROTECT_GOOD` |

## 6. `WearFlags`

Read from `#OBJECTS` and `#OBJOLD`. `ITEM_TAKE` is bit `A`, so a takeable item
usually has `A` plus one or more wear locations.

| Token | Bit | Value | Macro |
| --- | --- | --- | --- |
| `A` | 0 | 1 | `ITEM_TAKE` |
| `B` | 1 | 2 | `ITEM_WEAR_FINGER` |
| `C` | 2 | 4 | `ITEM_WEAR_NECK` |
| `D` | 3 | 8 | `ITEM_WEAR_BODY` |
| `E` | 4 | 16 | `ITEM_WEAR_HEAD` |
| `F` | 5 | 32 | `ITEM_WEAR_LEGS` |
| `G` | 6 | 64 | `ITEM_WEAR_FEET` |
| `H` | 7 | 128 | `ITEM_WEAR_HANDS` |
| `I` | 8 | 256 | `ITEM_WEAR_ARMS` |
| `J` | 9 | 512 | `ITEM_WEAR_SHIELD` |
| `K` | 10 | 1,024 | `ITEM_WEAR_ABOUT` |
| `L` | 11 | 2,048 | `ITEM_WEAR_WAIST` |
| `M` | 12 | 4,096 | `ITEM_WEAR_WRIST` |
| `N` | 13 | 8,192 | `ITEM_WIELD` |
| `O` | 14 | 16,384 | `ITEM_HOLD` |
| `P` | 15 | 32,768 | `ITEM_NO_SAC` |
| `Q` | 16 | 65,536 | `ITEM_WEAR_FLOAT` |
| `R` | 17 | 131,072 | `ITEM_WEAR_FACE` |

## 7. `RoomFlags`

| Token | Bit | Value | Macro |
| --- | --- | --- | --- |
| `A` | 0 | 1 | `ROOM_DARK` |
| `C` | 2 | 4 | `ROOM_NO_MOB` |
| `D` | 3 | 8 | `ROOM_INDOORS` |
| `J` | 9 | 512 | `ROOM_PRIVATE` |
| `K` | 10 | 1,024 | `ROOM_SAFE` |
| `L` | 11 | 2,048 | `ROOM_SOLITARY` |
| `M` | 12 | 4,096 | `ROOM_PET_SHOP` |
| `N` | 13 | 8,192 | `ROOM_NO_RECALL` |
| `O` | 14 | 16,384 | `ROOM_IMP_ONLY` |
| `P` | 15 | 32,768 | `ROOM_GODS_ONLY` |
| `Q` | 16 | 65,536 | `ROOM_HEROES_ONLY` |
| `R` | 17 | 131,072 | `ROOM_NEWBIES_ONLY` |
| `S` | 18 | 262,144 | `ROOM_LAW` |
| `T` | 19 | 524,288 | `ROOM_NOWHERE` |
| `X` | 23 | 8,388,608 | `ROOM_LOCKED` |

The vnum hacks in the loader add `ROOM_LAW` for vnums 2900 to 3399 and
`ROOM_NOWHERE` for vnums 20000 to 20999. See the
[area file specification](area-file-spec.md#vnum-hacks).

## 8. `ExtraFlags` (objects)

Read from `#OBJECTS` and `#OBJOLD` as `extra_flags`. Bit `X` is unused.

| Token | Bit | Value | Macro |
| --- | --- | --- | --- |
| `A` | 0 | 1 | `ITEM_GLOW` |
| `B` | 1 | 2 | `ITEM_HUM` |
| `C` | 2 | 4 | `ITEM_DARK` |
| `D` | 3 | 8 | `ITEM_LOCK` |
| `E` | 4 | 16 | `ITEM_EVIL` |
| `F` | 5 | 32 | `ITEM_INVIS` |
| `G` | 6 | 64 | `ITEM_MAGIC` |
| `H` | 7 | 128 | `ITEM_NODROP` |
| `I` | 8 | 256 | `ITEM_BLESS` |
| `J` | 9 | 512 | `ITEM_ANTI_GOOD` |
| `K` | 10 | 1,024 | `ITEM_ANTI_EVIL` |
| `L` | 11 | 2,048 | `ITEM_ANTI_NEUTRAL` |
| `M` | 12 | 4,096 | `ITEM_NOREMOVE` |
| `N` | 13 | 8,192 | `ITEM_INVENTORY` |
| `O` | 14 | 16,384 | `ITEM_NOPURGE` |
| `P` | 15 | 32,768 | `ITEM_ROT_DEATH` |
| `Q` | 16 | 65,536 | `ITEM_VIS_DEATH` |
| `R` | 17 | 131,072 | `ITEM_NOSAC` |
| `S` | 18 | 262,144 | `ITEM_NONMETAL` |
| `T` | 19 | 524,288 | `ITEM_NOLOCATE` |
| `U` | 20 | 1,048,576 | `ITEM_MELT_DROP` |
| `V` | 21 | 2,097,152 | `ITEM_HAD_TIMER` |
| `W` | 22 | 4,194,304 | `ITEM_SELL_EXTRACT` |
| `Y` | 24 | 16,777,216 | `ITEM_BURN_PROOF` |
| `Z` | 25 | 33,554,432 | `ITEM_NOUNCURSE` |
| `a` | 26 | 67,108,864 | `ITEM_QUEST` |
| `b` | 27 | 134,217,728 | `ITEM_FORCED` |
| `c` | 28 | 268,435,456 | `ITEM_QUESTPOINT` |

## 9. `OffenseFlags` (mobiles)

Read from `#MOBILES` as `off_flags`. Bits `W` to `Z` are unused.

| Token | Bit | Value | Macro |
| --- | --- | --- | --- |
| `A` | 0 | 1 | `OFF_AREA_ATTACK` |
| `B` | 1 | 2 | `OFF_BACKSTAB` |
| `C` | 2 | 4 | `OFF_BASH` |
| `D` | 3 | 8 | `OFF_BERSERK` |
| `E` | 4 | 16 | `OFF_DISARM` |
| `F` | 5 | 32 | `OFF_DODGE` |
| `G` | 6 | 64 | `OFF_FADE` |
| `H` | 7 | 128 | `OFF_FAST` |
| `I` | 8 | 256 | `OFF_KICK` |
| `J` | 9 | 512 | `OFF_KICK_DIRT` |
| `K` | 10 | 1,024 | `OFF_PARRY` |
| `L` | 11 | 2,048 | `OFF_RESCUE` |
| `M` | 12 | 4,096 | `OFF_TAIL` |
| `N` | 13 | 8,192 | `OFF_TRIP` |
| `O` | 14 | 16,384 | `OFF_CRUSH` |
| `P` | 15 | 32,768 | `ASSIST_ALL` |
| `Q` | 16 | 65,536 | `ASSIST_ALIGN` |
| `R` | 17 | 131,072 | `ASSIST_RACE` |
| `S` | 18 | 262,144 | `ASSIST_PLAYERS` |
| `T` | 19 | 524,288 | `ASSIST_GUARD` |
| `U` | 20 | 1,048,576 | `ASSIST_VNUM` |
| `V` | 21 | 2,097,152 | `OFF_FEED` |

The assist bits share the offense vector even though they are not attacks.

## 10. `ImmunityFlags`, `ResistanceFlags`, `VulnerabilityFlags`

All three vectors use the same alphabet. Bits `U`, `V`, and `W` are unused.

| Token | Bit | Value | Macro suffix |
| --- | --- | --- | --- |
| `A` | 0 | 1 | `SUMMON` |
| `B` | 1 | 2 | `CHARM` |
| `C` | 2 | 4 | `MAGIC` |
| `D` | 3 | 8 | `WEAPON` |
| `E` | 4 | 16 | `BASH` |
| `F` | 5 | 32 | `PIERCE` |
| `G` | 6 | 64 | `SLASH` |
| `H` | 7 | 128 | `FIRE` |
| `I` | 8 | 256 | `COLD` |
| `J` | 9 | 512 | `LIGHTNING` |
| `K` | 10 | 1,024 | `ACID` |
| `L` | 11 | 2,048 | `POISON` |
| `M` | 12 | 4,096 | `NEGATIVE` |
| `N` | 13 | 8,192 | `HOLY` |
| `O` | 14 | 16,384 | `ENERGY` |
| `P` | 15 | 32,768 | `MENTAL` |
| `Q` | 16 | 65,536 | `DISEASE` |
| `R` | 17 | 131,072 | `DROWNING` |
| `S` | 18 | 262,144 | `LIGHT` |
| `T` | 19 | 524,288 | `SOUND` |
| `X` | 23 | 8,388,608 | `WOOD` |
| `Y` | 24 | 16,777,216 | `SILVER` |
| `Z` | 25 | 33,554,432 | `IRON` |

Prefixes are `IMM_`, `RES_`, and `VULN_`. `check_imm` resolves a damage type to
normal, immune, resistant, or vulnerable.

## 11. `FormFlags` and `PartFlags`

Used by `#MOBILES` to describe body shape and anatomy.

### Form flags

Bits `F`, `T`, and `U` are unused.

| Token | Bit | Value | Macro |
| --- | --- | --- | --- |
| `A` | 0 | 1 | `FORM_EDIBLE` |
| `B` | 1 | 2 | `FORM_POISON` |
| `C` | 2 | 4 | `FORM_MAGICAL` |
| `D` | 3 | 8 | `FORM_INSTANT_DECAY` |
| `E` | 4 | 16 | `FORM_OTHER` |
| `G` | 6 | 64 | `FORM_ANIMAL` |
| `H` | 7 | 128 | `FORM_SENTIENT` |
| `I` | 8 | 256 | `FORM_UNDEAD` |
| `J` | 9 | 512 | `FORM_CONSTRUCT` |
| `K` | 10 | 1,024 | `FORM_MIST` |
| `L` | 11 | 2,048 | `FORM_INTANGIBLE` |
| `M` | 12 | 4,096 | `FORM_BIPED` |
| `N` | 13 | 8,192 | `FORM_CENTAUR` |
| `O` | 14 | 16,384 | `FORM_INSECT` |
| `P` | 15 | 32,768 | `FORM_SPIDER` |
| `Q` | 16 | 65,536 | `FORM_CRUSTACEAN` |
| `R` | 17 | 131,072 | `FORM_WORM` |
| `S` | 18 | 262,144 | `FORM_BLOB` |
| `V` | 21 | 2,097,152 | `FORM_MAMMAL` |
| `W` | 22 | 4,194,304 | `FORM_BIRD` |
| `X` | 23 | 8,388,608 | `FORM_REPTILE` |
| `Y` | 24 | 16,777,216 | `FORM_SNAKE` |
| `Z` | 25 | 33,554,432 | `FORM_DRAGON` |
| `a` | 26 | 67,108,864 | `FORM_AMPHIBIAN` |
| `b` | 27 | 134,217,728 | `FORM_FISH` |
| `c` | 28 | 268,435,456 | `FORM_COLD_BLOOD` |

### Part flags

Bits `R`, `S`, `T`, and `Z` are unused.

| Token | Bit | Value | Macro |
| --- | --- | --- | --- |
| `A` | 0 | 1 | `PART_HEAD` |
| `B` | 1 | 2 | `PART_ARMS` |
| `C` | 2 | 4 | `PART_LEGS` |
| `D` | 3 | 8 | `PART_HEART` |
| `E` | 4 | 16 | `PART_BRAINS` |
| `F` | 5 | 32 | `PART_GUTS` |
| `G` | 6 | 64 | `PART_HANDS` |
| `H` | 7 | 128 | `PART_FEET` |
| `I` | 8 | 256 | `PART_FINGERS` |
| `J` | 9 | 512 | `PART_EAR` |
| `K` | 10 | 1,024 | `PART_EYE` |
| `L` | 11 | 2,048 | `PART_LONG_TONGUE` |
| `M` | 12 | 4,096 | `PART_EYESTALKS` |
| `N` | 13 | 8,192 | `PART_TENTACLES` |
| `O` | 14 | 16,384 | `PART_FINS` |
| `P` | 15 | 32,768 | `PART_WINGS` |
| `Q` | 16 | 65,536 | `PART_TAIL` |
| `U` | 20 | 1,048,576 | `PART_CLAWS` |
| `V` | 21 | 2,097,152 | `PART_FANGS` |
| `W` | 22 | 4,194,304 | `PART_HORNS` |
| `X` | 23 | 8,388,608 | `PART_SCALES` |
| `Y` | 24 | 16,777,216 | `PART_TUSKS` |

## 12. Communication flags

### `CommFlags`

Used for both players and mobiles. Bit `e` is the macro `ee`, which is bit 30.

| Token | Bit | Value | Macro |
| --- | --- | --- | --- |
| `A` | 0 | 1 | `COMM_QUIET` |
| `B` | 1 | 2 | `COMM_DEAF` |
| `C` | 2 | 4 | `COMM_NOWIZ` |
| `D` | 3 | 8 | `COMM_NOOOC` |
| `E` | 4 | 16 | `COMM_NOGOSSIP` |
| `F` | 5 | 32 | `COMM_NOASK` |
| `G` | 6 | 64 | `COMM_NOMUSIC` |
| `H` | 7 | 128 | `COMM_NOCLAN` |
| `I` | 8 | 256 | `COMM_NOQUOTE` |
| `J` | 9 | 512 | `COMM_SHOUTSOFF` |
| `K` | 10 | 1,024 | `COMM_TRUE_TRUST` |
| `L` | 11 | 2,048 | `COMM_COMPACT` |
| `M` | 12 | 4,096 | `COMM_BRIEF` |
| `N` | 13 | 8,192 | `COMM_PROMPT` |
| `O` | 14 | 16,384 | `COMM_COMBINE` |
| `P` | 15 | 32,768 | `COMM_TELNET_GA` |
| `Q` | 16 | 65,536 | `COMM_SHOW_AFFECTS` |
| `R` | 17 | 131,072 | `COMM_NOGRATS` |
| `S` | 18 | 262,144 | `COMM_WIPED` |
| `T` | 19 | 524,288 | `COMM_NOEMOTE` |
| `U` | 20 | 1,048,576 | `COMM_NOSHOUT` |
| `V` | 21 | 2,097,152 | `COMM_NOTELL` |
| `W` | 22 | 4,194,304 | `COMM_NOCHANNELS` |
| `X` | 23 | 8,388,608 | `COMM_NOCGOSSIP` |
| `Y` | 24 | 16,777,216 | `COMM_SNOOP_PROOF` |
| `Z` | 25 | 33,554,432 | `COMM_AFK` |
| `a` | 26 | 67,108,864 | `COMM_LONG` |
| `b` | 27 | 134,217,728 | `COMM_STORE` |
| `c` | 28 | 268,435,456 | `COMM_NOQGOSSIP` |
| `d` | 29 | 536,870,912 | `COMM_NOSOCIAL` |
| `e` | 30 | 1,073,741,824 | `COMM_NOANNOUNCE` |

### `WiznetFlags`

Bits `U` to `Z` are unused.

| Token | Bit | Value | Macro |
| --- | --- | --- | --- |
| `A` | 0 | 1 | `WIZ_ON` |
| `B` | 1 | 2 | `WIZ_TICKS` |
| `C` | 2 | 4 | `WIZ_LOGINS` |
| `D` | 3 | 8 | `WIZ_SITES` |
| `E` | 4 | 16 | `WIZ_LINKS` |
| `F` | 5 | 32 | `WIZ_DEATHS` |
| `G` | 6 | 64 | `WIZ_RESETS` |
| `H` | 7 | 128 | `WIZ_MOBDEATHS` |
| `I` | 8 | 256 | `WIZ_FLAGS` |
| `J` | 9 | 512 | `WIZ_PENALTIES` |
| `K` | 10 | 1,024 | `WIZ_SACCING` |
| `L` | 11 | 2,048 | `WIZ_LEVELS` |
| `M` | 12 | 4,096 | `WIZ_SECURE` |
| `N` | 13 | 8,192 | `WIZ_SWITCHES` |
| `O` | 14 | 16,384 | `WIZ_SNOOPS` |
| `P` | 15 | 32,768 | `WIZ_RESTORE` |
| `Q` | 16 | 65,536 | `WIZ_LOAD` |
| `R` | 17 | 131,072 | `WIZ_NEWBIE` |
| `S` | 18 | 262,144 | `WIZ_PREFIX` |
| `T` | 19 | 524,288 | `WIZ_SPAM` |

## 13. `ExitFlags` (doors)

Doors are not read with `fread_flag`. The loader maps the numeric `locks` value
(0 to 4) to these bits, and `D` resets add `EX_CLOSED` and `EX_LOCKED` at boot.
Bits 3 and 4 are unused.

| Token | Bit | Value | Macro |
| --- | --- | --- | --- |
| `A` | 0 | 1 | `EX_ISDOOR` |
| `B` | 1 | 2 | `EX_CLOSED` |
| `C` | 2 | 4 | `EX_LOCKED` |
| `F` | 5 | 32 | `EX_PICKPROOF` |
| `G` | 6 | 64 | `EX_NOPASS` |
| `H` | 7 | 128 | `EX_EASY` |
| `I` | 8 | 256 | `EX_HARD` |
| `J` | 9 | 512 | `EX_INFURIATING` |
| `K` | 10 | 1,024 | `EX_NOCLOSE` |
| `L` | 11 | 2,048 | `EX_NOLOCK` |

## 14. Normalization and table identity

- `AffectedBy` bit `H` is unused in ROT. Legacy ROM `AFF_SANCTUARY` also uses
  `H`, but its meaning moved. Normalization clears the affected bit and sets
  `ShieldFlags.Sanctuary` (`H` in the shield vector).
- The same letter means different things in different tables. `H` is
  `AFF_SANCTUARY` in ROM, `SHD_SANCTUARY` in ROT shields, `ITEM_WEAR_HANDS` in
  wear flags, and `ROOM_LAW` in room flags. Always parse into a typed set, never
  into a bare integer that can be passed to the wrong check.
- `mprog_flags` are numeric triggers (`TRIG_ACT = A = 1`, through
  `TRIG_SURR = P = 32,768`) modeled by `MobProgTrigger`, but area files store
  the trigger as a word (`act`, `speech`, and so on). Do not parse them with the
  letter reader.

## 15. C# representation

Use a distinct type per vector. Example:

```csharp
[Flags]
public enum RoomFlags : ulong
{
    None = 0,
    Dark = 1UL << 0,
    NoMob = 1UL << 2,
    Indoors = 1UL << 3,
    Private = 1UL << 9,
    Safe = 1UL << 10,
    // ...
    Law = 1UL << 18,
    Nowhere = 1UL << 19,
    Locked = 1UL << 23,
}
```

Guidelines:

- Store flags as `ulong` in domain records and JSON, never `int` or `long`.
- Parse with a stack loop over the span. Do not build strings per letter.
- `FlagParser` accepts `-`, `|`, letters, and digits exactly as `fread_flag`.
- Keep unused bits defined as no member. A set bit with no member must survive
  a round trip unchanged.
- When logging, render the canonical letters for bits 0 to 51. Do not use
  `print_flags`, because it truncates at bit 31.

## Related

- [Area file specification](area-file-spec.md)
- [Command dispatch](../reference/commands.md)
