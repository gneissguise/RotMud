# Item Cookbook

**Status:** Operator guide. Worked recipes for the four things an immortal does with
items: finding one that already exists, cloning one, building a new prototype from an
old one, and retuning its stats. The vocabularies live on the
[item authoring](item-authoring.md), [item editing](item-editing.md), and
[item flags](item-flags.md) pages; this page is the sequence. Checked against the port
on 2026-11-08.

Every transcript here was captured through the OLC test harness against the shipped
area corpus, with ANSI and the `\r` half of each line break stripped. The room and
area numbers are real. Where a dump is trimmed, the page says so.

## 1. Find an item

Four ways in, from loosest to most exact:

| You have | Command | Answers |
| --- | --- | --- |
| A word from the name | `vnum obj <word>` | One line per prototype: vnum and short line |
| An object in front of you | `stat obj <keyword>` | The instance's full record |
| A vnum | `oedit <vnum>` then `show` | The prototype's full record |
| A vnum, inside `redit` | `oshow <vnum>` | The prototype's full record |

`vnum obj` is the one to start with, because it searches the whole prototype table
rather than the room:

```text
> vnum obj longsword
[ 3428] the pitch-black flaming longsword
[ 5100] a commoner's longsword
[ 5101] a noble's longsword
[ 5105] a black longsword
[ 7802] an elven longsword
[11634] a diamond longsword
[11775] a finely balance adamantite longsword
```

The words are matched as a keyword list with prefix semantics, so `vnum obj sword`
returns more than `longsword` and `vnum obj elven` returns anything carrying `elven`.
There is no count and no paging, so a very common word prints a long list.

When you only have the object in front of you, `stat obj` names the vnum, which is
the handle everything else needs:

```text
> load obj 7802
Ok.
> stat obj longsword
Name(s): longsword elven sword long
Vnum: 7802  Format: new  Type: weapon  Resets: 25
Short description: an elven longsword
Wear bits: take wield
Extra bits: magic
Level: 13  Cost: 670  Condition: 100  Timer: 0
Values: 1 3 3 3 0
Weapon type is sword
Damage is 3d3 (average 6)
Damage noun is slash.
Affects hit roll by 1, level 13.
```

The dump is trimmed to the lines that carry information. Two of them matter more than
the rest. `Name(s)` is the keyword list, so `elven`, `sword`, and `long` all reach this
object. `Values` is `v0` to `v4`, so this is weapon class 1 (sword), 3d3, damage type 3
(slash), no special flags.

The biggest finds are offline. `vnum obj` has no filter, while the CSVs can be sorted
and grepped:

```bash
grep ',weapon,' docs/items/weapons.csv | sort -t, -k6 -nr | head -n 10
grep -i 'longsword' docs/items/weapons.csv
grep ',armor,' docs/items/armor.csv | awk -F, '$7+$8+$9+$10 <= -20'
```

## 2. Clone an item

`clone` copies a live object, so it must be in your hands or in the room. The copy
carries every instance value the original has, including edits made with `set obj`.

```text
> clone longsword
You clone an elven longsword.
```

The copy goes into your inventory when the original is carried, and into the room when
the original is on the ground. That is the only difference between cloning a carried
object and cloning one you just saw on the floor.

What comes along: keywords, short and long lines, weight, extra flags, level, cost,
timer, wear flags, clan, class, the enchanted switch, all five values, the instance
affect list, and the instance extra descriptions. A container is cloned with its
contents, recursively.

The rank ladder is `MayClone`, and it is about the object's level, not yours.
`Levels.God` (106) and above clones anything; 105 (`Levels.HighImmortal`) reaches level
105, 104 (`Levels.Demi`) reaches 100, 103 (`Levels.Knight`) reaches 20, and
`Levels.Immortal` (102) reaches level 5 only.

Refusals: `Clone what?`, `You don't see that here.`,
`Your powers are not great enough for such a task.`, `You cannot clone an exit
object.`, and `You can only clone mobiles.` for a player target.

A clone is not a prototype. It dies with the object, and a reset replaces it with
whatever the prototype says, which is why recipe 3 exists.

## 3. Build a new prototype from an old one

There is no copy verb for prototypes. The recipe is: read the source, create the new
vnum, retype the fields, save. Start by reading the source record:

```text
> oedit 7802
> show
Name:        [longsword elven sword long]
Area:        [   41] Valley of the Elves
Vnum:        [ 7802]
Type:        [weapon]
Level:       [   13]
Wear flags:  [take wield]
Extra flags: [magic]
Material:    [oldstyle]
Condition:   [  100]
Weight:      [   30]
Cost:        [  670]
Short desc:  an elven longsword
Long desc:
     A shiny blade is on the floor.
Number Modifier Affects
------ -------- -------
[   0] 1        hitroll
[v0] Weapon class:   sword
[v1] Number of dice: [3]
[v2] Type of dice:   [3]
[v3] Type:           slash
[v4] Special type:   none
```

Then create the new vnum in an area you may build in, and set the fields in the order
below. `type` clears all five values, so it has to come before the `v` rows:

```text
> oedit create 3055
Object Created.
> name longsword runed
Name set.
> short a runed longsword
Short description set.
> long A runed longsword lies here.
Long description set.
> material steel
Material set.
> type weapon
Type set.
> wear take
Wear flag toggled.
> wear wield
Wear flag toggled.
> v0 sword
WEAPON CLASS SET.
> v1 3
NUMBER OF DICE SET.
> v2 7
TYPE OF DICE SET.
> v3 slash
WEAPON TYPE SET.
> v4 flaming
SPECIAL WEAPON TYPE TOGGLED.
> level 35
Level set.
> weight 45
Weight set.
> cost 2200
Cost set.
> condition 100
Condition set.
> addaffect hitroll 3
Affect added.
```

`show` then reads back the same record with the new values, and the affect list holds
the one row you added. Three notes on the sequence:

- `wear take` is not optional. A created record has no flag vectors at all, so
  without `take` the object cannot be picked up and without `wield` a player cannot
  wield it. The source's own `oedit create` leaves both vectors empty.
- The `condition 100` line is not decoration. A record created in the editor starts at
  100, and `condition` is the only row that writes the field, so setting it explicitly
  is how you know what the stored record says.
- The new record reports `Format: old` in `stat obj`, which is faithful: `oedit_create`
  never sets `new_format`. That has one visible consequence, and it works in your favour.
  The source's `create_object` honours the level argument of `load obj` only for an
  old-format record, so a level typed against a prototype you created does take effect,
  while a level typed against a shipped record does not. The port matches both halves.

Finally, save. `asave <area vnum>` answers `Area saved.`, `asave area` saves the area
you are editing and says nothing, and `asave changed` saves every area marked dirty.
Until one of them runs, the prototype lives in memory and a restart takes it away.

## 4. Edit and set stats on an item

Two routes, and the choice is the whole lesson: `oedit` changes the prototype for
every future copy, `set obj` changes one live copy and is never saved.

### On a live copy

```text
> load obj 3055
Ok.
> set obj runed v1 4
> set obj runed v2 9
> set obj runed level 40
> set obj runed weight 40
> stat obj runed
Name(s): longsword runed
Vnum: 3055  Format: old  Type: weapon  Resets: 0
Short description: a runed longsword
Long description: A runed longsword lies here.
Wear bits: take wield
Extra bits: none
Number: 1/1  Weight: 40/40/40 (10th pounds)
Level: 40  Cost: 2200  Condition: 100  Timer: 0
In room: 0  In object: (none)  Carried by: Torvold  Wear_loc: -1
Values: 1 4 9 3 1
Weapon type is sword
Damage is 4 to 9 (average 6)
Damage noun is slash.
Weapons flags: flaming
Affects hit roll by 3, level 35.
```

Four `set obj` lines, no output at all, and the dump shows every one of them. The
`1 4 9 3 1` is `v0` to `v4` after the edit, and `Damage is 4 to 9` is the new dice.

### On the prototype

The same four numbers through `oedit`, which reaches every copy spawned afterwards
and survives a save:

```text
> oedit 3055
> v1 4
NUMBER OF DICE SET.
> v2 9
TYPE OF DICE SET.
> level 40
Level set.
> weight 40
Weight set.
```

`asave <area vnum>` is what makes that permanent. The forms are in
[item authoring](item-authoring.md), section 6.

### The fields worth knowing

| Goal | Prototype | Instance |
| --- | --- | --- |
| Damage dice | `v1 <count>`, `v2 <size>` | `set obj <name> v1 <count>` and `v2 <size>` |
| Weapon class and damage type | `v0 <class>`, `v3 <type>` | `set obj <name> v0 <class>` and `v3 <type>` |
| Armor class | `v0` to `v3`, negative is better | `set obj <name> v0` to `v3` |
| Level | `level <n>` | `set obj <name> level <n>`, with the rank ladder |
| Weight, cost, decay | `weight`, `cost`, `condition` | `set obj <name> weight`, `cost`, `timer` |
| Bonuses | `addaffect <location> <modifier>` | Not possible; change the prototype |
| Flags | `extra`, `wear`, `v4` | `flag obj <name> extra`, `wear`, `weapon` |

Weight is in tenths of a pound everywhere, so 45 is four and a half pounds. Level is
what gates the quaff and wear checks, not the value slots.

### Two cautions

- **A live-copy edit is invisible to the next spawn.** `set obj` writes one instance;
  a reset destroys it and the prototype is unchanged.
- **`oedit` on a live-copy's vnum does not fix the copy.** The affect list is read at
  wear time, so an `addaffect` does reach copies already in play, but the value slots
  and the flag vectors are copied at creation. Retune the prototype for the future and
  `set obj` for the copies that already exist.

## 5. Build a newbie survival pack

The pack a new character receives is object vnum `1203`, a container. The constant and
the contents live in `NewbieEquipment`: `SurvivalPackVnum` is 1203, and
`GiveSurvivalPack` fills whatever prototype that vnum names with a fixed list of 24
supplies, each at level `SupplyLevel` (5). The `pack` verb is the staff front end for
that routine.

Read the current record first. It is a plain container, and every number in it is the
container's, not the supplies':

```text
> oedit 1203
> show
Type:        [container]
Level:       [    0]
Wear flags:  [take body hold]
Extra flags: [magic burn_proof]
Weight:      [   90]
Cost:        [  100]
[v0] Weight:     [750 kg]
[v1] Flags:      [none]
[v2] Key:     none [0]
[v3] Capacity    [50]
[v4] Weight Mult [50]
```

The dump is trimmed to the fields that matter. Those five slots are the whole design of
a pack:

| Slot | Value here | Means |
| --- | --- | --- |
| `v0` | 750 | Weight of contents the pack may hold |
| `v1` | 0 | Container flags: `closeable`, `pickproof`, `closed`, `locked` |
| `v2` | 0 | Key vnum, or 0 for none |
| `v3` | 50 | How many objects may sit inside |
| `v4` | 50 | Contents count at 50% of their weight, which is what makes the pack useful |

The two flag words are `take`, without which the pack cannot be picked up, and `body`
plus `hold`, which is what lets it be worn as a cloak or held. `magic` and `burn_proof`
are why a newbie does not lose it to the first fireball.

One naming trap: `stat obj` prints the same two numbers with the labels swapped. It
calls `v0` the capacity and `v3` the maximum weight, while `oedit` calls `v0` the
weight and `v3` the capacity. Both are the source's own words. Read `v0` as "how heavy
a load" and `v3` as "how many things".

Hand one over with `pack`. The recipient sees the delivery line and the giver sees
`Ok.`:

```text
> pack newbie
Ok.
a survival pack suddenly appears in your inventory.
```

The second line is the newbie's, not yours. The refusals are `Send a survival pack to
whom?`, `They already have a survival pack.`, and `They don't need one at thier level.`
for a target of level 10 or more when the giver is below `Levels.Demi`. The row is
second tier, so a hero can run it as well as an immortal.

The pack arrives full. `look in pack` from the recipient lists 34 objects, which is the
24-entry supply list with the seven slices of pizza and the pairs counted out:

```text
> look in pack
a survival pack holds:
a water jug
a brown cloak
a brown cloak
an elven longsword
...
a slice of pizza
a slice of pizza
```

The contents are abridged; the supply list is `NewbieEquipment.SurvivalContents`, and
`stat obj pack` on the delivered copy reports `Number: 1/34` with a weight of 730 at
the 50% multiplier against a true weight of 1370.

### A brand new pack

Building a replacement is the same recipe as any container, with the same descriptive
rows as recipe 3 and `type container` before the value slots, because `type` clears
them. The transcript below keeps only the rows that a pack needs and a weapon does not:

```text
> oedit create 3056
Object Created.
> type container
Type set.
> v0 750
WEIGHT CAPACITY SET.
> v3 50
CONTAINER MAX WEIGHT SET.
> v4 50
WEIGHT MULTIPLIER SET.
> extra magic
Extra flag toggled.
> extra burn_proof
Extra flag toggled.
> wear take
Wear flag toggled.
> wear body
Wear flag toggled.
> wear hold
Wear flag toggled.
```

Two things stop that from being a new newbie pack by itself.

- **`pack` always uses vnum 1203.** `GiveSurvivalPack` looks up
  `NewbieEquipment.SurvivalPackVnum`, so a new prototype is never handed out by the
  verb however it is named. To change what newbies get, edit `1203` in place with
  `oedit 1203`; to change the supplies, edit `SurvivalContents` and rebuild. A new
  vnum is a pack you place yourself.
- **A prototype has no contents.** Only resets give an object contents, so fill the new
  pack where it spawns. `redit` in that room, then:

```text
> oreset 1304 3056
```

  That adds one `P` reset placing object 1304 inside the pack, and loads a copy now. Run
  it once per supply and per quantity: 1304 seven times for the pizza, 7802 twice for
  the swords, and so on down the supply list. The container has to be in the room when
  the line runs, which is how `redit oreset` resolves the second word.

`asave <area vnum>` afterwards, or the pack and its reset list both vanish on the next
restart.
