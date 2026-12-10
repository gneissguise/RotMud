# Item Authoring

**Status:** Operator guide. How an immortal builds a new prototype for a weapon, an
armor piece, or a consumable with `oedit`, copies one that already exists, and writes
the result with `asave`. Changing an item that is already in play is
[item editing](item-editing.md). Checked against the port on 2026-11-08.

An item in RotMud is two records. The prototype is what a builder writes and what
`asave` stores. An instance is one copy in the world, with its own condition and
timer. This page covers the prototype: making one, filling it in, and saving it. The
verbs that change a live copy are on the [item editing](item-editing.md) page, because
they reach a different record and are lost at the next reset.

## 1. Prototype and instance

| Record | Type | Written by | Survives a restart |
| --- | --- | --- | --- |
| Prototype | `ObjectData` | `oedit` | Yes, through `asave` |
| Instance | `GameObject` | `load obj`, `clone`, an area reset | Only if a player carries it into a save |

`oedit` reads and writes prototypes only. An instance copies its name, short line,
long line, level, weight, cost, condition, value slots, and flag vectors from the
prototype when it is created, so a prototype edit reaches objects spawned afterwards
and not the ones already lying in a room. Two things are read at use time rather than
copied, the affect list and the extra descriptions, which is why an affect added now
still reaches copies already in the world. The full reach table is in
[item editing](item-editing.md), section 1.

## 2. Builder security comes first

`oedit` has no level gate. Its authorization is `OlcEditors.IsBuilder`: the
character must not be switched into a mobile, must not be a mobile, and must pass
one of three tests against the area.

```text
security >= area security   OR   name appears in the builders list   OR   the list holds "All"
```

The two string tests are case sensitive. `All` opens an area to everybody; `all`
opens nothing, and a builder named `Jo` matches a list holding `John`.

Every one of the 57 booted areas has security 9 and a builders string of `None`, so
a fresh implementor with security 0 is refused on every vnum in the game, with the
line `OEdit:  Vnum in an area you cannot build in.`

`set char <name> security 9` cannot fix this by itself, because it refuses any value
above the actor's own security. The bootstrap is the REPL, which writes the field
that `IsBuilder` reads directly:

```text
eval Self.Security = 9;
```

`alist` is the check afterwards. The Sec and Builders columns are the gate, and the
trailing `[Source]` column says whether the area you are about to overwrite came
from the corpus file or from a stored document.

## 3. Find the item you want to copy

Four ways in, depending on what you know:

| You know | Command |
| --- | --- |
| A word in the name | `vnum obj <word>` |
| The object is in the room | `stat obj <keyword>` |
| The vnum, and want it now | `oedit <vnum>` |
| The vnum, inside `redit` | `oshow <vnum>` |

`vnum obj` searches the whole prototype table and prints vnum, level, and a short
line per match, which is the quickest way to find a base to copy. `oedit <vnum>`
opens it and `show` dumps it, in the format the transcripts below use.

The CSV catalogues in `docs/items/` are the offline equivalent, and they are faster
when you want to compare rather than inspect:

```bash
grep ',weapon,' docs/items/weapons.csv | sort -t, -k6 -nr | head -n 10
grep ',armor,' docs/items/armor.csv | grep -i 'plate'
grep -i 'potion' docs/items/consumables.csv
```

`weapons.csv` carries `dice` as `count d sides` and `avg_damage`, which is what the
in-game `v1` and `v2` slots hold. `armor.csv` carries the four AC columns that map to
`v0` to `v3`. `consumables.csv` carries the type-specific value block in words.

## 4. Craft a weapon

`oedit create <vnum>` needs a vnum inside an area you may build in, and one no
prototype already claims. The record it makes is empty: name `new object`, material
`none`, condition 100, and no item type at all, so `type` is the first field to set.

This transcript is the real handler output, captured through the OLC test harness
instead of a socket, with the line breaks normalised and no ANSI codes because the
sink writes plain lines.

```text
> oedit create 3500
Object Created.
> name grimfang axe
Name set.
> short a grimfang axe
Short description set.
> long a notched grey axe lies here.
Long description set.
> material steel
Material set.
> type weapon
Type set.
> extra magic
Extra flag toggled.
> wear wield
Wear flag toggled.
> v0 axe
WEAPON CLASS SET.

[v0] Weapon class:   axe
[v1] Number of dice: [0]
[v2] Type of dice:   [0]
[v3] Type:           none
[v4] Special type:   none
> v1 4
NUMBER OF DICE SET.
> v2 9
TYPE OF DICE SET.
> v3 cleave
WEAPON TYPE SET.
> v4 flaming
SPECIAL WEAPON TYPE TOGGLED.
> level 35
Level set.
> weight 60
Weight set.
> cost 2500
Cost set.
> condition 100
Condition set.
> addaffect hitroll 3
Affect added.
> addaffect damroll 5
Affect added.
> show
Name:        [grimfang axe]
Area:        [    0] Test
Vnum:        [ 3500]
Type:        [weapon]
Level:       [   35]
Wear flags:  [wield]
Extra flags: [magic]
Material:    [steel]
Condition:   [  100]
Weight:      [   60]
Cost:        [ 2500]
Short desc:  a grimfang axe
Long desc:
     A notched grey axe lies here.
Number Modifier Affects
------ -------- -------
[   0] 5        damroll
[   1] 3        hitroll
[v0] Weapon class:   axe
[v1] Number of dice: [4]
[v2] Type of dice:   [9]
[v3] Type:           cleave
[v4] Special type:   flaming
```

Each `v` row echoes the whole block afterwards, which the transcript trims after the
first one. The two `addaffect` rows at the end are covered in
[item editing](item-editing.md), section 2. The five slots mean this for a weapon:

| Slot | Field | Vocabulary |
| --- | --- | --- |
| `v0` | Weapon class | `exotic`, `sword`, `dagger`, `spear`, `mace`, `axe`, `flail`, `whip`, `polearm` |
| `v1` | Number of dice | A number |
| `v2` | Type of dice | A number |
| `v3` | Damage type | `slice`, `stab`, `slash`, `whip`, `claw`, `blast`, `pound`, `crush`, `bite`, `pierce`, `charge`, `slap`, `punch`, `cleave`, `chop`, `sting`, `smash`, `thrust`, `shock`, `flame`, `chill` |
| `v4` | Special type | `flaming`, `frost`, `vampiric`, `sharp`, `vorpal`, `twohands`, `shocking`, `poison` |

The dice are not the final damage. A landed blow rolls `v1`d`v2` and scales it by the
wielder's percentage in that weapon class, so a 4d9 axe in untrained hands hits far
softer than the average suggests. `hitroll` and `damroll` come from the affect list,
never from the dice.

Two value words deserve care. `twohands` in `v4` is enforced when the weapon is
wielded: a two-hander refuses a shield or a second weapon in hand, with exemptions for
mobiles, large characters, and the caster classes in `WearCommand`. `v0 exotic` means
the weapon trains nobody's class skill, which makes it a poor choice for anything
players will fight with.

## 5. Armor and consumables

Armor stores four AC numbers, one per damage class, and negative is better:

```text
> oedit 3502
> show
Type:        [armor]
Wear flags:  [shield]
[v0] Ac pierce       [-2]
[v1] Ac bash         [-1]
[v2] Ac slash        [0]
[v3] Ac exotic       [1]
```

A consumable stores a spell level and up to four spells. Setting a spell is by name,
and the block echoes back:

```text
> oedit 3501
> show
Type:        [potion]
[v0] Level:  [10]
[v1] Spell:  reserved
[v2] Spell:  reserved
[v3] Spell:  reserved
[v4] Spell:  reserved
> v1 heal
SPELL TYPE 1 SET.
> v2 cure critical
SPELL TYPE 2 SET.
> v4 bless
SPELL TYPE 4 SET.
```

`reserved` is skill slot zero, which is not a spell, and the cast loop skips any slot
at or below zero. A quaff casts slots one to four in order at `v0` as the caster
level, so the level is what scales `cure critical` and friends. `heal` itself is a
flat 100 points at any level.

Both dumps above are trimmed to the fields under discussion. A full record prints the
same header the weapon dump shows, through `Long desc:` and then the value block.

The vocabulary per item type, which the editor prints for whatever record you have
open:

| Type | `v0` | `v1` | `v2` | `v3` | `v4` |
| --- | --- | --- | --- | --- | --- |
| `light` | unused | unused | hours, `-1` for eternal | unused | unused |
| `weapon` | class | dice count | dice size | damage type | special flags |
| `armor` | AC pierce | AC bash | AC slash | AC exotic | unused |
| `potion`, `pill`, `scroll` | spell level | spell 1 | spell 2 | spell 3 | spell 4 |
| `wand`, `staff` | spell level | charges total | charges left | spell | unused |
| `container`, `pit` | capacity weight | container flags | key vnum | capacity count | weight multiplier |
| `drink`, `fountain` | total | remaining | liquid | poisoned | unused |
| `food` | food hours | full hours | unused | poisoned | unused |
| `furniture` | max people | max weight | furniture flags | heal bonus | mana bonus |
| `portal` | charges | exit flags | portal flags | destination vnum | unused |

`type` clears all five slots before it stores the new type, so set the type before
you set the values, not after. The same table appears in the editor's own help and in
[the OLC reference](../scripting/olc.md).

## 6. Saving

Nothing a builder changes in a prototype persists until `asave` runs, and `asave`
writes prototypes. A live instance is stored only if a player carries it into a
character save, which is why an edit made with `set obj` on a ground object vanishes
at the next reset.

| Form | Writes |
| --- | --- |
| `asave <vnum>` | One area, if you are its builder |
| `asave area` | The area you are editing |
| `asave changed` | Every area marked changed |
| `asave world` | Every area you may edit |
| `asave list` | The area listing |

The write replaces a row in `area_documents` and nothing is written under
`rot14-src/`, which stays read-only ground truth. `alist` tells you which copy is
live afterwards, and a stored document that no longer parses is ignored at boot so
the corpus copy stays in service. The format rules a saved area must satisfy are in
[the OLC reference](../scripting/olc.md), section 5.

## 7. Pitfalls

- **`oedit create` needs an unused vnum inside a buildable area.** All three refusals
  name the reason: no area, not your area, vnum already taken.
- **`type` wipes the values.** Set the type first.
- **`short` lower-cases and `long` upper-cases the first letter.** That is deliberate,
  so the pair reads correctly in a room listing.
- **`load obj` honours the level you type only for a prototype you made.**
  `create_object` applies the argument to an old-format record and keeps the
  prototype's own level for a new-format one, which is every record in a shipped area
  file. So `load obj 14503 70` still makes a level 1 potion, because that record is new
  format, while `load obj <vnum> 70` on an `oedit create` prototype makes a level 70
  object. A takeable object lands in your inventory and everything else lands in the
  room, and there is no flag argument. [The item cookbook](item-cookbook.md) has the
  transcript.
- **Quaffing is gated on the object level, not the spell level.** The refusal is
  `This liquid is too powerful for you to drink.`
- **A prototype edit does not reach copies already in play**, for everything an
  instance copies at creation. Affects are the exception, and
  [item editing](item-editing.md) says why.
- **Instance edits survive neither a restart nor an area reset.** Change the prototype
  if the change must last, then `asave`.
