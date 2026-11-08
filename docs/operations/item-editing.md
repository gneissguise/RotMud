# Item Editing

**Status:** Operator guide. How an immortal gives an existing weapon or piece of armor
its affects and its extra, wear, and weapon flags, how every field of `set obj`
behaves on a live copy, and what `string obj` covers. Building a new prototype is on
the [item authoring](item-authoring.md) page. Checked against the port on 2026-11-08.

Two verbs edit an object after it exists: `oedit`, which writes the prototype, and
`set obj`, which writes one live copy. Affects belong to the prototype, so a weapon
gains them through `oedit` even when the copy the players are carrying is what you had
in mind. Flags have a route through both verbs, and the prototype one is the one that
lasts. Nothing here is saved until `asave` runs, and `set obj` is never saved at all.

## 1. What a change reaches

| Verb | Reaches | Fields |
| --- | --- | --- |
| `oedit <vnum>` | The prototype and every copy spawned afterwards | Everything, including affects |
| `set obj <name> <field> <value>` | One instance | `v0` to `v4`, `level`, `weight`, `cost`, `timer`, `clan`, `guild` |
| `string obj <name> <field> <text>` | One instance, except `extended` | `name`, `short`, `long`, `extended` |
| `flag obj <name> <field> <flags>` | One instance | `extra`, `wear`, `weap` |

An instance copies the name, short line, long line, level, weight, cost, condition,
value slots, and flag vectors from the prototype when it is created, so a prototype
edit reaches only objects spawned afterwards for those fields. Two things are read at
use time instead:

- The affect list is read from the prototype when the piece is worn, so an affect
  added now applies to copies already in the world.
- Extra descriptions are read from the prototype when somebody looks, so a new entry
  is readable at once.

The three `set obj`, `string obj`, and `flag obj` verbs resolve a name with
`WorldSearch.FindObject`, which checks the speaker's hands and the current room first
and then sweeps every live object in the world, so you do not have to stand next to
the object.

## 2. Affects for a weapon or armor

This is the one thing `set obj` cannot do. The source's `do_oset` has no affect field,
so an affect word prints the usage block and changes nothing:

```
> set obj longsword affect 2
Syntax:
  set obj <object> <field> <value>
  Field being one of:
    value0 value1 value2 value3 value4 (v1-v4)
    level weight cost timer clan guild
```

Affects are prototype data, so they are added inside `oedit` with two rows and then
saved with `asave`. `addaffect` is the common case: it adds one modifier against one
apply location. The transcript below is the real handler output.

```
> oedit 3500
> addaffect hitroll 3
Affect added.
> addaffect damroll 2
Affect added.
> addaffect strength 2
Affect added.
> addaffect ac -4
Affect added.
> show
Number Modifier Affects
------ -------- -------
[   0] -4       ac
[   1] 2        strength
[   2] 2        damroll
[   3] 3        hitroll
```

Newest first: each row is inserted at the head of the list, so the numbering in
`show` runs backwards from the order you typed. `delaffect <n>` takes that number,
and the removal renumbers everything below it:

```
> delaffect 4
Affect removed.
```

The location word is the third column, and `addaffect` with a word it does not know
prints the whole vocabulary. The useful ones:

| Location | Does |
| --- | --- |
| `hitroll`, `damroll` | Adds to the wearer's attack and damage rolls |
| `ac` | Adds to armor class, and negative is better |
| `strength`, `dexterity`, `intelligence`, `wisdom`, `constitution` | Raises the attribute |
| `hp`, `mana`, `move` | Raises the maximum |
| `saves` | Shifts the saving throws |
| `savingspell`, `savingbreath`, `savingrod`, `savingpetri` | One save each |
| `level`, `age`, `height`, `weight`, `gold`, `experience`, `sex`, `class` | The odd ones |

`addapply` is the other row, and it carries a flag vector as well as a modifier. All
four arguments are required, in this order:

```
addapply <type> <location> <modifier> <bit>
```

```
> addapply affects none 0 infrared
Apply added.
> addapply adds none 0 infrared
Invalid apply type. Valid apply types are:
affects object immune resist vuln weapon
> addapply resist none 0 fire
Apply added.
> addapply weapon none 0 shocking
Apply added.
```

`none` and `0` are the placeholder location and modifier when you only want the bit.
The type word chooses which vector the bit is read from:

| Type | Vector | Example bit |
| --- | --- | --- |
| `affects` | `affected_by` | `infrared`, `detect_invis`, `sneak` |
| `resist` | `res_flags` | `fire`, `cold`, `magic`, `weapon` |
| `vuln` | `vul_flags` | `fire`, `cold`, `light`, `iron` |
| `immune` | `imm_flags` | `fire`, `cold`, `magic`, `weapon` |
| `weapon` | `weapon_type2` | `flaming`, `shocking`, `vorpal`, `sharp` |
| `object` | the apply table | the same locations `addaffect` takes |

An apply row stores its location and modifier in the affect, so `oedit show` prints
`[n] 0 none` for a row that only carries a bit. That is not an error, but it means
`show` cannot tell you what the bit does. `stat obj` on any live copy can:

```
> stat obj longsword
Affects hit roll by 9, level 35.
Affects none by 0, level 35.
Adds shocking weapon flags.
Affects none by 0, level 35.
Adds resistance to fire.
Affects none by 0, level 35.
Adds infrared affect.
Affects strength by 2, level 35.
Affects damage roll by 2, level 35.
Affects hit roll by 3, level 35.
```

Armor class has two routes and they are not the same field. An `armor` item's class
rating comes from `v0` to `v3`, one per damage class, while an `ac` apply is a flat
adjustment any item type can carry. The four classes are separate, so `v0 -2` with
`v3 +1` on one piece is a legitimate trade.

An affect added to the prototype reaches copies already in play, because the list is
read when the piece is worn. A copy that has been enchanted is the exception:
`GameObject.Enchanted` makes the instance list the whole truth and the prototype list
is skipped. Armor takes the same rows:

```
> oedit 3502
> addaffect ac -5
Affect added.
> addapply immune none 0 fire
Apply added.
> asave area
```

`asave` is what makes any of it permanent. The forms are in
[item authoring](item-authoring.md), section 6.

## 3. `set obj` in full

`set obj` is the one-off editor for a live copy. It cannot add or remove affects, and
it cannot touch strings or flags, which `string obj` and `flag obj` own.

| Field | Argument | Behaviour |
| --- | --- | --- |
| `value0` to `value4`, `v0` to `v4` | Number or word | Sets one value slot; `value0` is clamped per type, `value2` for a drink or fountain, `value3` for a weapon |
| `level` | Number | Sets the object level, clamped 0 to 110, with the ladder below |
| `weight` | Number | Sets weight in tenths of a pound |
| `cost` | Number | Sets the shop value |
| `timer` | Number | Sets the decay counter; 0 never decays |
| `clan` | Clan name or `none` | Sets the clan that may use it |
| `guild` | Class name or `none` | Sets the class that may use it |
| `extra`, `wear` | anything | Refused with `Use the flag command instead.` |

Each row acts on the instance alone, so `set obj` is the tool for a repair or a
one-off gift, not for a permanent change.

```
> set obj longsword v1 5
> set obj longsword v2 8
> set obj longsword v3 2
> set obj longsword level 40
> set obj longsword weight 75
> set obj longsword cost 3000
> set obj longsword timer 500
> set obj longsword clan loner
> set obj longsword guild thief
```

Every one of those succeeded and printed nothing. The refusals are the useful part of
the verb, and the usage block is the catch-all:

```
> set obj longsword extra magic
Use the flag command instead.
> set obj longsword wear wield
Use the flag command instead.
> set obj longsword affect 2
Syntax:
  set obj <object> <field> <value>
  Field being one of:
    value0 value1 value2 value3 value4 (v1-v4)
    level weight cost timer clan guild
> set obj longsword clan nosuch
No such clan exists.
```

An unknown guild answers `No such guild exists.` Every affect word reaches the usage
block, because the field does not exist at all.

`set obj level` is the only field with a ladder, and it is measured against the
prototype's own level:

| Actor trust | How far down it may go |
| --- | --- |
| Below `Levels.Creator` (109) | 5 levels |
| Exactly 109 | 10 levels |
| `Levels.Implementor` (110) | No limit |

The prototype here is level 35, so a level 108 builder is refused below 30 and a 109
is refused below 25:

```
> set obj longsword level 1
You may not lower an item more than 5 levels!
> set obj longsword level 30
> set obj longsword level 24
You may not lower an item more than 10 levels!
```

Both refusals are skipped for a character holding `PLR_KEY`.

One fidelity note. The source ends its level branch with `UMIN(0, obj->level)` after
clamping to `MAX_LEVEL`, which would force every positive level to zero; the port
clamps to 0 through 110 instead, so `set obj ... level 40` stores 40.

The result is visible through `stat obj`, which reports the instance rather than the
prototype. This is the state after the nine commands above, from the same capture. The
room number is the harness fixture's.

```
> stat obj longsword
Name(s): longsword steel
Vnum: 3500  Format: old  Type: weapon  Resets: 0
Short description: a steel longsword
Long description: A steel longsword lies here.

Wear bits: wield
Extra bits: none
Number: 1/1  Weight: 75/75/75 (10th pounds)
Level: 40  Cost: 3000  Condition: 100  Timer: 500
In room: 3001  In object: (none)  Carried by: (none)  Wear_loc: -1
Values: 1 5 8 2 0
Weapon type is sword
Damage is 5 to 8 (average 6)
Damage noun is stab.
```

## 4. Flags

Three vectors ride on every object: extra, wear, and weapon. Each has a prototype
route through `oedit` and a live-copy route through `flag obj`, and the two do not
share vocabulary in every case. The word tables, the four operations, and the
spelling traps are on their own page:

- [Item flags](item-flags.md): the extra, wear, and weapon vocabularies, `+`, `-`,
  `=`, and toggle, the `torso` versus `body` slot trap, and `two-handed` versus
  `twohands`.

## 5. Strings

`string obj` rewrites the text, and it acts on the instance:

| Verb | Fields |
| --- | --- |
| `string obj <name> <field> <text>` | `name`, `short`, `long`, `extended` |

`string obj extended <keyword> <text>` is the exception to the table in section 1.
Extra descriptions are inserted on the prototype list, and `look` checks the instance
list first and then the prototype's, so the new entry is readable on every instance
that already exists. `name`, `short`, and `long` write the instance only.

`restring` is not part of this workflow. It is the player verb: it needs a trainer,
costs six quest points, and rewrites only the short line.

## 6. Pitfalls

- **An affect word in `set obj` changes nothing.** Use `oedit` and `addaffect`, then
  `asave`.
- **`oedit show` hides bits.** A row that carries only a flag prints as `[n] 0 none`.
  `stat obj` names the bit and the vector.
- **`delaffect` numbers run newest first, and shift after every removal.** Re-`show`
  before removing a second row.
- **An enchanted copy ignores its prototype's affects.** `GameObject.Enchanted` makes
  the instance list the whole truth.
- **`set obj` is never saved.** It writes one instance, and a reset or a restart
  discards it. Change the prototype if the change must last.
- **`set obj level` refuses a big drop** below `Levels.Implementor`, and the refusal
  quotes the limit that applied.
- **`weight` is in tenths of a pound.** `stat obj` prints the stored figure and the
  unit to remind you.
- **Flag edits live on their own page.** [Item flags](item-flags.md), section 6,
  carries the `torso` versus `body` slot trap, the `two-handed` spelling, prefix
  matching, and the unsettable bits.
